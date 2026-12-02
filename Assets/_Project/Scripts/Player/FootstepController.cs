using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Bruits de pas : le clip « footsteps » (≈ 17 pas en 9 s) est joué en boucle tant que le joueur
    /// se déplace réellement, avec un fondu court au démarrage et à l'arrêt, et une vitesse de lecture
    /// adaptée à la vitesse de déplacement. Silence en pause, dans les menus et pendant l'examen d'un objet.
    /// (L'ancien pas synthétique SfxType.Footstep reste dans ProceduralAudio, il n'est plus utilisé ici.)
    /// </summary>
    [RequireComponent(typeof(PlayerRig))]
    public class FootstepController : MonoBehaviour
    {
        public const string CheminClip = "Audio/footsteps";

        [Header("Volume")]
        [Tooltip("Volume des pas (0 à 1), multiplié par les curseurs Général et Effets. 0,35 ≈ −9 dB.")]
        [SerializeField, Range(0f, 1f)] private float volume = 0.35f;

        [Header("Détection du déplacement")]
        [Tooltip("En dessous de cette vitesse (m/s, lissée), le joueur est considéré immobile.")]
        [SerializeField] private float seuilVitesse = 0.25f;
        [Tooltip("Lissage de la vitesse (s) : évite les pas quand on bouge seulement la tête en VR.")]
        [SerializeField] private float lissage = 0.15f;

        [Header("Lecture")]
        [Tooltip("Vitesse (m/s) à laquelle le clip est joué à sa vitesse normale (≈ 1,9 pas par seconde).")]
        [SerializeField] private float vitesseReference = 1.8f;
        [SerializeField] private float pitchMin = 0.85f;
        [SerializeField] private float pitchMax = 1.2f;
        [Tooltip("Durée des fondus d'entrée et de sortie (s).")]
        [SerializeField] private float dureeFondu = 0.15f;

        private PlayerRig rig;
        private AudioSource source;
        private float vitesseLissee;
        private float gain;
        private float pitchSurface = 1f;
        private float volumeSurface = 1f;
        private float prochainTestSol;
        private float pasUniqueJusqua;

        private void Awake()
        {
            rig = GetComponent<PlayerRig>();

            // Principe 1 : la source est placée au niveau des pieds (5 cm au-dessus du sol, sous la tête).
            var pieds = new GameObject("Pieds_Audio");
            pieds.transform.SetParent(transform, false);
            pieds.transform.localPosition = new Vector3(0f, 0.05f, 0f);

            source = pieds.AddComponent<AudioSource>();
            source.clip = Resources.Load<AudioClip>(CheminClip);
            source.loop = true;
            source.playOnAwake = false;
            source.volume = 0f;
            source.spatialBlend = 1f;                          // Principe 1 : son 3D complet.
            source.rolloffMode = AudioRolloffMode.Logarithmic; // Principe 3 : −6 dB par doublement de distance.
            source.minDistance = 1f;
            source.maxDistance = 10f;
            source.dopplerLevel = 0f;
            if (source.clip == null) Debug.LogWarning($"[FootstepController] Clip introuvable : Resources/{CheminClip}");
        }

        /// <summary>
        /// Un pas isolé (≈ 0,55 s de la boucle), par exemple à l'arrivée d'une téléportation.
        /// Le jeu n'a pas de téléportation pour l'instant : la fonction est prête si elle est ajoutée.
        /// </summary>
        public void PasUnique() => pasUniqueJusqua = Time.unscaledTime + 0.55f;

        private void Update()
        {
            if (source.clip == null) return;
            var audio = AudioManager.Instance;
            // Principe 6 : routé vers le groupe « Effets » du mixer.
            if (audio != null && source.outputAudioMixerGroup == null) source.outputAudioMixerGroup = audio.SfxGroup;

            float dt = Time.unscaledDeltaTime;
            float v = Time.deltaTime > 0f ? rig.HorizontalSpeed : 0f;
            vitesseLissee = Mathf.Lerp(vitesseLissee, v, 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, lissage)));

            bool jeuActif = GameManager.Instance == null || GameManager.Instance.IsGameplayActive;
            bool marche = jeuActif && Time.timeScale > 0f && rig.IsGrounded && vitesseLissee > seuilVitesse;
            bool pasUnique = jeuActif && Time.unscaledTime < pasUniqueJusqua;

            if (marche && Time.unscaledTime >= prochainTestSol) DetecterSurface();

            // Fondu court : pas de démarrage ni d'arrêt brusque (clics).
            float vitesseFondu = dureeFondu > 0.01f ? 1f / dureeFondu : 1000f;
            gain = Mathf.MoveTowards(gain, marche || pasUnique ? 1f : 0f, dt * vitesseFondu);

            if (gain > 0f && !source.isPlaying)
            {
                source.UnPause();
                if (!source.isPlaying) source.Play();
            }
            else if (gain <= 0f && source.isPlaying) source.Pause(); // On reprendra au même endroit de la boucle.

            float vitesseLecture = marche ? Mathf.Clamp(vitesseLissee / vitesseReference, pitchMin, pitchMax) : 1f;
            source.pitch = vitesseLecture * pitchSurface;
            float facteur = audio != null ? audio.SfxVolumeFactor : 1f;
            source.volume = gain * volume * volumeSurface * facteur;
        }

        /// <summary>Légère variation selon le sol (carrelage plus sec, moquette plus étouffée).</summary>
        private void DetecterSurface()
        {
            prochainTestSol = Time.unscaledTime + 0.25f;
            SurfaceType surface = SurfaceType.Wood;
            if (Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, 0.6f,
                    ~0, QueryTriggerInteraction.Ignore))
            {
                var mat = hit.collider.GetComponent<SurfaceMaterial>();
                if (mat != null) surface = mat.surface;
            }
            pitchSurface = surface switch
            {
                SurfaceType.Tile => 1.06f,
                SurfaceType.Carpet => 0.94f,
                SurfaceType.Concrete => 1.03f,
                _ => 1f
            };
            volumeSurface = surface == SurfaceType.Carpet ? 0.6f : 1f;
        }
    }
}
