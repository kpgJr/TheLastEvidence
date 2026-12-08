using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Gouttes de pluie sur le pare-brise, effacées par les essuie-glaces.
    /// Posé sur un quad (maillage Quad de Unity, échelle = taille du pare-brise en mètres) dans le plan des essuie-glaces.
    /// Une petite texture (eau par pixel) est mise à jour sur le CPU quelques dizaines de fois par seconde :
    /// de nouvelles gouttes tombent au hasard, et chaque balai efface le secteur qu'il vient de balayer.
    /// Coût : environ 65 000 tests de pixels par balai et par mise à jour (24 fois par seconde), et l'envoi d'une texture de 400 × 163.
    /// </summary>
    [RequireComponent(typeof(MeshRenderer))]
    public class WindshieldRain : MonoBehaviour
    {
        [Tooltip("Parties pivotantes des essuie-glaces (le balai suit leur axe Y local).")]
        [SerializeField] private Transform[] wipers;
        [SerializeField] private float bladeLength = 0.58f;
        [SerializeField] private int width = 400;
        [SerializeField] private float dropsPerSecond = 120f;
        [SerializeField] private float updatesPerSecond = 24f;
        [SerializeField] private int seed = 7;
        [Tooltip("Vitre de fenêtre (sans essuie-glace) : les gouttes sèchent et coulent (0 = pare-brise, l'eau reste).")]
        [SerializeField] private float dryPerSecond = 0f;

        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

        private Texture2D texture;
        private Color32[] pixels;
        private float[] water;
        private int height;
        private float[][] radius, angle; // par balai : distance (m) et angle (degrés) de chaque pixel au pivot
        private float[] lastAngle;
        private float[] minSeen, maxSeen;
        private float timer, pendingDrops;
        private System.Random random;
        private MaterialPropertyBlock block;
        private Renderer quad;

        public int DropCount { get; private set; }

        public void Configure(Transform[] wiperPivots, float blade)
        {
            wipers = wiperPivots; bladeLength = blade;
        }

        /// <summary>Vitre de fenêtre : pas d'essuie-glace, texture plus petite, gouttes qui sèchent et coulent.</summary>
        public void ConfigureWindow(int textureWidth, float drops, float dry, float updates)
        {
            wipers = new Transform[0]; width = textureWidth; dropsPerSecond = drops; dryPerSecond = dry; updatesPerSecond = updates;
        }

        private void Awake()
        {
            random = new System.Random(seed);
            quad = GetComponent<MeshRenderer>();
            Vector3 size = transform.lossyScale;
            height = Mathf.Max(8, Mathf.RoundToInt(width * Mathf.Abs(size.y / size.x)));
            texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "PareBrise_Gouttes",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            pixels = new Color32[width * height];
            water = new float[width * height];

            int n = wipers != null ? wipers.Length : 0;
            radius = new float[n][];
            angle = new float[n][];
            lastAngle = new float[n];
            minSeen = new float[n];
            maxSeen = new float[n];
            for (int w = 0; w < n; w++)
            {
                radius[w] = new float[pixels.Length];
                angle[w] = new float[pixels.Length];
                Vector2 pivot = Metric(wipers[w].position);
                for (int j = 0; j < height; j++)
                    for (int i = 0; i < width; i++)
                    {
                        Vector2 p = PixelMetric(i, j) - pivot;
                        radius[w][j * width + i] = p.magnitude;
                        angle[w][j * width + i] = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
                    }
                lastAngle[w] = BladeAngle(w);
                minSeen[w] = maxSeen[w] = lastAngle[w];
            }

            block = new MaterialPropertyBlock();
            quad.GetPropertyBlock(block);
            block.SetTexture(BaseMap, texture);
            quad.SetPropertyBlock(block);
            // Pare-brise déjà mouillé au démarrage.
            for (int k = 0; k < 420; k++) AddDrop();
            Upload();
        }

        private void OnDestroy()
        {
            if (texture != null) Destroy(texture);
        }

        /// <summary>Position (mètres) dans le plan du pare-brise, origine au centre.</summary>
        private Vector2 Metric(Vector3 world)
        {
            Vector3 local = transform.InverseTransformPoint(world);
            Vector3 s = transform.lossyScale;
            return new Vector2(local.x * Mathf.Abs(s.x), local.y * Mathf.Abs(s.y));
        }

        private Vector2 PixelMetric(int i, int j)
        {
            Vector3 s = transform.lossyScale;
            return new Vector2(((i + 0.5f) / width - 0.5f) * Mathf.Abs(s.x), ((j + 0.5f) / height - 0.5f) * Mathf.Abs(s.y));
        }

        private float BladeAngle(int w)
        {
            Vector2 d = Metric(wipers[w].position + wipers[w].up * bladeLength) - Metric(wipers[w].position);
            return Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        }

        private void Update()
        {
            pendingDrops += dropsPerSecond * Time.deltaTime;
            timer += Time.deltaTime;
            if (timer < 1f / updatesPerSecond) return;
            timer = 0f;

            if (dryPerSecond > 0f) Dry(1f / updatesPerSecond);
            while (pendingDrops >= 1f) { AddDrop(); pendingDrops -= 1f; }
            for (int w = 0; w < (wipers != null ? wipers.Length : 0); w++)
            {
                if (wipers[w] == null) continue;
                float a = BladeAngle(w);
                Wipe(w, lastAngle[w], a);
                lastAngle[w] = a;
                minSeen[w] = Mathf.Min(minSeen[w], a);
                maxSeen[w] = Mathf.Max(maxSeen[w], a);
            }
            Upload();
        }

        /// <summary>Séchage et ruissellement (vitre) : l'eau s'estompe, les grosses gouttes descendent d'un pixel.</summary>
        private void Dry(float dt)
        {
            float loss = dryPerSecond * dt;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int k = y * width + x;
                    float v = water[k];
                    if (v <= 0f) continue;
                    if (v > 0.9f && v < 1.5f && y > 0 && random.NextDouble() < 0.12)
                    {
                        // La goutte glisse vers le bas en laissant une traînée plus fine.
                        int below = k - width;
                        water[below] = Mathf.Max(water[below], v);
                        water[k] = v * 0.55f;
                        continue;
                    }
                    v -= loss;
                    water[k] = v < 0.08f ? 0f : v;
                }
        }

        private void AddDrop()
        {
            int cx = random.Next(width), cy = random.Next(height);
            // Rayon de 2 à 6 mm (quelques grosses gouttes de 9 mm).
            float r = 0.7f + (float)random.NextDouble() * (random.NextDouble() < 0.08 ? 2.2f : 0.9f);
            int ir = Mathf.CeilToInt(r);
            for (int y = -ir; y <= ir; y++)
                for (int x = -ir; x <= ir; x++)
                {
                    int px = cx + x, py = cy + y;
                    if (px < 0 || py < 0 || px >= width || py >= height) continue;
                    float d = Mathf.Sqrt(x * x + y * y) / r;
                    if (d > 1f) continue;
                    int k = py * width + px;
                    water[k] = Mathf.Max(water[k], 1f - d * d * 0.7f);
                }
            // Reflet : un pixel brillant en haut à gauche des gouttes assez grosses (valeur > 1).
            int hx = cx - Mathf.RoundToInt(r * 0.35f), hy = cy + Mathf.RoundToInt(r * 0.35f);
            if (r > 1.1f && hx >= 0 && hy < height) water[hy * width + hx] = 2f;
        }

        private void Wipe(int w, float from, float to)
        {
            float lo = Mathf.Min(from, to) - 1.5f, hi = Mathf.Max(from, to) + 1.5f;
            if (hi - lo > 180f) return; // passage par ±180° : impossible pour un essuie-glace
            float[] r = radius[w], a = angle[w];
            float maxR = bladeLength + 0.01f;
            for (int k = 0; k < water.Length; k++)
            {
                if (water[k] <= 0f || r[k] > maxR || a[k] < lo || a[k] > hi) continue;
                water[k] = 0f;
            }
        }

        private void Upload()
        {
            int drops = 0;
            for (int k = 0; k < water.Length; k++)
            {
                float v = water[k];
                if (v <= 0f) { pixels[k] = new Color32(0, 0, 0, 0); continue; }
                drops++;
                if (v > 1.5f) { pixels[k] = new Color32(235, 240, 250, 170); continue; } // reflet
                // Goutte presque transparente : bord un peu plus sombre et opaque (réfraction), centre clair et léger.
                float e = 1f - v;
                pixels[k] = new Color32((byte)(95 + 70 * v), (byte)(102 + 72 * v), (byte)(115 + 75 * v), (byte)(38 + 70 * e));
            }
            DropCount = drops;
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        /// <summary>
        /// Proportion de pixels mouillés dans la zone balayée par les essuie-glaces (swept = true) ou hors de leur portée (tests).
        /// La zone balayée est celle des angles réellement parcourus depuis le démarrage.
        /// </summary>
        public float WetFraction(bool swept)
        {
            int wet = 0, total = 0;
            for (int k = 0; k < water.Length; k++)
            {
                bool dedans = false, portee = false;
                for (int w = 0; w < radius.Length; w++)
                {
                    if (radius[w][k] > bladeLength * 0.95f) continue;
                    portee = true;
                    if (radius[w][k] > 0.08f && angle[w][k] > minSeen[w] + 4f && angle[w][k] < maxSeen[w] - 4f) dedans = true;
                }
                if (swept ? !dedans : portee) continue;
                total++;
                if (water[k] > 0f) wet++;
            }
            return total == 0 ? 0f : wet / (float)total;
        }

        /// <summary>Proportion de pixels mouillés dans le secteur balayé par un essuie-glace (tests).</summary>
        public float WetFractionInSweep(int w, float fromAngle, float toAngle)
        {
            int wet = 0, total = 0;
            for (int k = 0; k < water.Length; k++)
            {
                if (radius[w][k] > bladeLength * 0.9f || radius[w][k] < 0.1f) continue;
                if (angle[w][k] < Mathf.Min(fromAngle, toAngle) || angle[w][k] > Mathf.Max(fromAngle, toAngle)) continue;
                total++;
                if (water[k] > 0f) wet++;
            }
            return total == 0 ? 0f : wet / (float)total;
        }

        public float CurrentBladeAngle(int w) => BladeAngle(w);
    }
}
