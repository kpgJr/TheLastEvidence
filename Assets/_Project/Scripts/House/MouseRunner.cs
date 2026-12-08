using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Souris qui traverse le salon environ une fois par minute : vite, au ras du sol, devant le joueur et en bas de son champ
    /// de vision, avec un bruit de petits pas. Purement décorative : aucun collider physique (le rayon d'interaction et les
    /// objets l'ignorent), invisible entre deux passages, trajet choisi sans traverser de meuble.
    /// </summary>
    public class MouseRunner : MonoBehaviour
    {
        [Tooltip("Zone où la souris peut courir (le sol du salon), en coordonnées monde.")]
        [SerializeField] private Vector3 areaMin = new Vector3(-5.7f, 0f, 0.3f);
        [SerializeField] private Vector3 areaMax = new Vector3(5.7f, 0f, 7.7f);
        [SerializeField] private float floorY = 0f;
        [SerializeField] private Vector2 interval = new Vector2(45f, 75f);
        [SerializeField] private float speed = 2.6f;
        [Tooltip("Avant du modèle : −Z (convention des modèles du décor).")]
        [SerializeField] private bool frontIsMinusZ = true;

        private Renderer[] renderers;
        private AudioSource steps;
        private float nextRun;
        private Vector3 from, to;
        private float progress = -1f, length;

        /// <summary>Vrai pendant un passage (pour les tests).</summary>
        public bool IsRunning => progress >= 0f;
        public int Runs { get; private set; }
        public float NextRunIn => nextRun - Time.time;
        public Vector3 From => from;
        public Vector3 To => to;

        public void Configure(Vector3 min, Vector3 max, float floor, Vector2 delay, float runSpeed)
        {
            areaMin = min; areaMax = max; floorY = floor; interval = delay; speed = runSpeed;
        }

        private void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            foreach (var c in GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var t in GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2; // Ignore Raycast
            steps = gameObject.AddComponent<AudioSource>();
            steps.loop = true;
            steps.playOnAwake = false;
            steps.spatialBlend = 1f;
            steps.minDistance = 0.6f;
            steps.maxDistance = 9f;
            steps.rolloffMode = AudioRolloffMode.Linear;
            Show(false);
        }

        private void Start()
        {
            if (AudioManager.Instance != null)
            {
                steps.clip = AudioManager.Instance.GetAmbience(AmbienceType.MouseSteps);
                steps.outputAudioMixerGroup = AudioManager.Instance.SfxGroup;
            }
            nextRun = Time.time + Random.Range(interval.x, interval.y) * 0.5f; // premier passage un peu plus tôt
        }

        private void Show(bool on)
        {
            foreach (var r in renderers) if (r != null) r.enabled = on;
        }

        /// <summary>Lance un passage tout de suite (tests, débogage). Faux si aucun trajet libre devant le joueur.</summary>
        public bool RunNow()
        {
            var rig = PlayerRig.Current;
            if (rig == null || rig.ViewCamera == null) return false;
            var cam = rig.ViewCamera.transform;
            Vector3 eye = cam.position;
            if (!Inside(eye)) return false;
            Vector3 fwd = cam.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = rig.transform.forward;
            fwd.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, fwd);
            if (Random.value < 0.5f) side = -side;
            // En bas du champ de vision : la distance au sol qui place la souris un peu au-dessus du bord inférieur de l'image.
            float look = Mathf.Asin(Mathf.Clamp(-cam.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            float depression = Mathf.Clamp(look + rig.ViewCamera.fieldOfView * 0.5f - 7f, 8f, 70f);
            float ideal = Mathf.Clamp((eye.y - floorY) / Mathf.Tan(depression * Mathf.Deg2Rad), 1.2f, 4.5f);
            float[] distances = { ideal, ideal * 0.85f, ideal * 1.2f, ideal * 0.7f };
            foreach (float d in distances)
            {
                Vector3 centre = eye + fwd * d; centre.y = floorY;
                Vector3 a = Clamp(centre - side * 2.4f), b = Clamp(centre + side * 2.4f);
                if (Vector3.Distance(a, b) < 2f) continue;
                if (!PathClear(a, b)) continue;
                from = a; to = b;
                length = Vector3.Distance(a, b);
                progress = 0f;
                Runs++;
                transform.SetPositionAndRotation(a, Facing(b - a));
                Show(true);
                if (steps.clip != null)
                {
                    steps.volume = 0.8f * (AudioManager.Instance != null ? AudioManager.Instance.SfxVolumeFactor : 1f);
                    steps.pitch = Random.Range(0.95f, 1.1f);
                    steps.Play();
                }
                return true;
            }
            return false;
        }

        private Quaternion Facing(Vector3 dir) => Quaternion.LookRotation(frontIsMinusZ ? -dir : dir, Vector3.up);

        private bool Inside(Vector3 p) => p.x > areaMin.x && p.x < areaMax.x && p.z > areaMin.z && p.z < areaMax.z;

        private Vector3 Clamp(Vector3 p) => new Vector3(Mathf.Clamp(p.x, areaMin.x, areaMax.x), floorY, Mathf.Clamp(p.z, areaMin.z, areaMax.z));

        /// <summary>Aucun meuble, objet ou mur entre les deux points, à hauteur de souris.</summary>
        private static bool PathClear(Vector3 a, Vector3 b)
        {
            Vector3 up = Vector3.up * 0.06f;
            Vector3 d = b - a;
            return !Physics.SphereCast(a + up, 0.045f, d.normalized, out _, d.magnitude, ~(1 << 2), QueryTriggerInteraction.Ignore)
                && !Physics.CheckSphere(a + up, 0.045f, ~(1 << 2), QueryTriggerInteraction.Ignore);
        }

        private void Update()
        {
            if (progress < 0f)
            {
                if (Time.time >= nextRun && Time.timeScale > 0f)
                    nextRun = Time.time + (RunNow() ? Random.Range(interval.x, interval.y) : 5f);
                return;
            }
            progress += speed * Time.deltaTime;
            float t = Mathf.Clamp01(progress / length);
            Vector3 p = Vector3.Lerp(from, to, t);
            // Course saccadée : petits bonds et léger zigzag.
            float phase = progress * 38f;
            p.y = floorY + Mathf.Abs(Mathf.Sin(phase)) * 0.006f;
            transform.SetPositionAndRotation(p, Facing(to - from) * Quaternion.Euler(0f, Mathf.Sin(phase * 0.5f) * 6f, 0f));
            if (t >= 1f)
            {
                progress = -1f;
                Show(false);
                steps.Stop();
            }
        }
    }
}
