using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Frottement d'un meuble traîné sur le sol : boucle 3D dont le volume et la hauteur suivent la vitesse de glissement,
    /// seulement quand le meuble touche le sol. Muet au repos.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ScrapeSound : MonoBehaviour
    {
        [Tooltip("Vitesse de glissement (m/s) pour le volume maximal.")]
        [SerializeField] private float fullVolumeSpeed = 1.2f;
        [SerializeField] private float maxVolume = 0.7f;
        [SerializeField] private float basePitch = 1f;

        private Rigidbody body;
        private AudioSource source;
        private int floorContacts;

        /// <summary>Volume courant (0 à 1), pour les tests.</summary>
        public float CurrentVolume => source != null && source.isPlaying ? source.volume : 0f;

        public void Configure(float fullSpeed, float volume, float pitch)
        {
            fullVolumeSpeed = fullSpeed; maxVolume = volume; basePitch = pitch;
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            source = gameObject.AddComponent<AudioSource>();
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.minDistance = 1f;
            source.maxDistance = 12f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.volume = 0f;
        }

        private void Start()
        {
            if (AudioManager.Instance != null)
            {
                source.clip = AudioManager.Instance.GetAmbience(AmbienceType.Scrape);
                source.outputAudioMixerGroup = AudioManager.Instance.SfxGroup;
            }
        }

        private static bool IsFloor(Collision c) => c.collider.GetComponent<SurfaceMaterial>() != null || c.collider.name.StartsWith("Floor");

        private void OnCollisionEnter(Collision c) { if (IsFloor(c)) floorContacts++; }
        private void OnCollisionExit(Collision c) { if (IsFloor(c)) floorContacts = Mathf.Max(0, floorContacts - 1); }

        private void Update()
        {
            if (source.clip == null) return;
            Vector3 v = body.linearVelocity; v.y = 0f;
            float speed = floorContacts > 0 && !body.isKinematic ? v.magnitude : 0f;
            float target = speed < 0.05f ? 0f : Mathf.Clamp01(speed / fullVolumeSpeed) * maxVolume
                           * (AudioManager.Instance != null ? AudioManager.Instance.SfxVolumeFactor : 1f);
            source.volume = Mathf.MoveTowards(source.volume, target, Time.deltaTime * 4f);
            source.pitch = basePitch * Mathf.Lerp(0.8f, 1.25f, Mathf.Clamp01(speed / fullVolumeSpeed));
            if (source.volume > 0.001f && !source.isPlaying) source.Play();
            else if (source.volume <= 0.001f && source.isPlaying) source.Pause();
        }
    }
}
