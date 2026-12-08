using System.Globalization;
using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Verre qui se brise en éclats quand il heurte quelque chose trop fort (chute, lancer).
    /// Les éclats sont de vrais corps physiques ; l'état « brisé » et l'endroit sont sauvegardés.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class BreakableGlass : MonoBehaviour, ISaveable
    {
        [SerializeField] private float breakSpeed = 2.2f;
        [SerializeField] private int shardCount = 14;
        [SerializeField] private Material shardMaterial;
        [Tooltip("Son du bris : verre (tintements aigus) ou céramique (choc mat, morceaux).")]
        [SerializeField] private SfxType breakSound = SfxType.GlassBreak;

        public bool IsBroken { get; private set; }
        private Vector3 brokenAt;
        private static Mesh shardMesh;

        public void Configure(Material material, float speed = 2.2f, int shards = 14, SfxType sound = SfxType.GlassBreak)
        {
            shardMaterial = material; breakSpeed = speed; shardCount = shards; breakSound = sound;
        }

        public SfxType BreakSound => breakSound;

        private void OnCollisionEnter(Collision collision)
        {
            if (IsBroken || StorySaveManager.IsRestoring || SaveManager.IsRestoring) return;
            var g = GetComponent<GrabbableObject>();
            if (g != null && g.IsHeld) return; // tenu en main : on ne casse pas en frôlant le bureau
            if (collision.relativeVelocity.magnitude >= breakSpeed) Break(GetComponent<Rigidbody>().linearVelocity, true);
        }

        /// <summary>Brise le verre (aussi utilisé par les tests).</summary>
        public void Break(Vector3 velocity, bool withSound)
        {
            if (IsBroken) return;
            IsBroken = true;
            brokenAt = transform.position;
            var bounds = new Bounds(transform.position, Vector3.one * 0.05f);
            foreach (var r in GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
            if (withSound) AudioManager.Instance?.PlaySfxAt(breakSound, transform.position);
            SpawnShards(bounds, velocity, withSound);
            gameObject.SetActive(false);
            StorySaveManager.RequestSave();
        }

        private void SpawnShards(Bounds b, Vector3 velocity, bool scatter)
        {
            if (shardMesh == null) shardMesh = BuildShardMesh();
            var root = new GameObject(name + "_Eclats").transform;
            root.position = b.center;
            var rng = new System.Random(name.GetHashCode());
            float size = Mathf.Max(b.size.x, b.size.z);
            for (int i = 0; i < shardCount; i++)
            {
                var s = new GameObject("Eclat");
                s.transform.SetParent(root, false);
                Vector3 dir = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() * 0.6f, (float)rng.NextDouble() - 0.5f).normalized;
                s.transform.localPosition = Vector3.Scale(dir, b.extents) * 0.6f;
                s.transform.localRotation = Quaternion.Euler(rng.Next(360), rng.Next(360), rng.Next(360));
                float k = size * (0.25f + (float)rng.NextDouble() * 0.3f);
                s.transform.localScale = new Vector3(k, k * (0.6f + (float)rng.NextDouble()), k * 0.15f);
                s.AddComponent<MeshFilter>().sharedMesh = shardMesh;
                var mr = s.AddComponent<MeshRenderer>();
                mr.sharedMaterial = shardMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var col = s.AddComponent<BoxCollider>();
                col.size = new Vector3(1f, 1f, 0.5f);
                var rb = s.AddComponent<Rigidbody>();
                rb.mass = 0.02f;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                if (scatter) rb.linearVelocity = velocity * 0.3f + dir * (0.6f + (float)rng.NextDouble());
            }
        }

        /// <summary>Éclat : prisme triangulaire irrégulier (2 faces + tranches), de 1 × 1 × 1 avant mise à l'échelle.</summary>
        private static Mesh BuildShardMesh()
        {
            var a = new Vector3(-0.5f, -0.5f, 0); var b = new Vector3(0.5f, -0.3f, 0); var c = new Vector3(0.05f, 0.5f, 0);
            Vector3 dz = new Vector3(0, 0, 0.5f);
            var v = new[] { a - dz, b - dz, c - dz, a + dz, b + dz, c + dz };
            var m = new Mesh { name = "Eclat" };
            m.vertices = v;
            m.triangles = new[] { 0, 2, 1, 3, 4, 5, 0, 1, 4, 0, 4, 3, 1, 2, 5, 1, 5, 4, 2, 0, 3, 2, 3, 5 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        public string CaptureState() => IsBroken
            ? string.Format(CultureInfo.InvariantCulture, "broken;{0};{1};{2}", brokenAt.x, brokenAt.y, brokenAt.z)
            : string.Empty;

        public void RestoreState(string state)
        {
            if (string.IsNullOrEmpty(state) || !state.StartsWith("broken")) return;
            var p = state.Split(';');
            if (p.Length == 4)
                transform.position = new Vector3(float.Parse(p[1], CultureInfo.InvariantCulture),
                    float.Parse(p[2], CultureInfo.InvariantCulture), float.Parse(p[3], CultureInfo.InvariantCulture));
            Break(Vector3.zero, false);
        }
    }
}
