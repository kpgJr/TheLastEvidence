using UnityEngine;

namespace LastEvidence
{
    /// <summary>Matière d'un objet physique : choisit le son de ses chocs.</summary>
    public enum ImpactMaterial { Wood, Metal, Ceramic, Glass, Soft, Paper }

    /// <summary>
    /// Son de choc d'un objet physique : volume proportionnel à la force du choc (impulsion rapportée à la masse),
    /// timbre selon la matière, hauteur selon la taille (un petit objet sonne plus aigu). Les frôlements sont muets.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ImpactSound : MonoBehaviour
    {
        [SerializeField] private ImpactMaterial material = ImpactMaterial.Wood;
        [Tooltip("Hauteur de base (1 = normale) ; réglée à la création selon la taille de l'objet.")]
        [SerializeField] private float pitch = 1f;
        [Tooltip("Vitesse d'impact (m/s) pour un son à plein volume.")]
        [SerializeField] private float fullVolumeSpeed = 3f;

        private const float MinSpeed = 0.25f;     // en dessous : contact de repos, aucun son
        private const float Cooldown = 0.07f;     // pas de mitraillage quand l'objet rebondit ou roule
        private float last = -1f;
        private Rigidbody body;

        public ImpactMaterial Material => material;
        /// <summary>Volume du dernier choc joué (0 à 1), pour les tests.</summary>
        public float LastVolume { get; private set; }
        public int ImpactCount { get; private set; }

        public void Configure(ImpactMaterial mat, float basePitch = 1f, float fullSpeed = 3f)
        {
            material = mat; pitch = basePitch; fullVolumeSpeed = fullSpeed;
        }

        private void Awake() => body = GetComponent<Rigidbody>();

        private void OnCollisionEnter(Collision c)
        {
            if (SaveManager.IsRestoring || StorySaveManager.IsRestoring) return;
            if (Time.time - last < Cooldown || Time.timeSinceLevelLoad < 0.5f) return;
            // Vitesse de choc le long de la normale (et non la vitesse totale : glisser n'est pas cogner).
            float speed = c.contactCount > 0 ? Mathf.Abs(Vector3.Dot(c.relativeVelocity, c.GetContact(0).normal)) : c.relativeVelocity.magnitude;
            if (speed < MinSpeed) return;
            last = Time.time;
            float volume = Mathf.Clamp01((speed - MinSpeed) / (fullVolumeSpeed - MinSpeed));
            // Un objet lourd sonne un peu plus fort à vitesse égale.
            volume = Mathf.Clamp01(volume * Mathf.Lerp(0.7f, 1.2f, Mathf.InverseLerp(0.1f, 10f, body.mass)));
            LastVolume = volume;
            ImpactCount++;
            Vector3 p = c.contactCount > 0 ? c.GetContact(0).point : transform.position;
            AudioManager.Instance?.PlaySfxAt(Sfx(material), p, volume, pitch * Random.Range(0.94f, 1.06f));
        }

        public static SfxType Sfx(ImpactMaterial m) => m switch
        {
            ImpactMaterial.Metal => SfxType.ImpactMetal,
            ImpactMaterial.Ceramic => SfxType.ImpactCeramic,
            ImpactMaterial.Glass => SfxType.ImpactCeramic,
            ImpactMaterial.Soft => SfxType.ImpactSoft,
            ImpactMaterial.Paper => SfxType.Paper,
            _ => SfxType.ImpactWood,
        };
    }
}
