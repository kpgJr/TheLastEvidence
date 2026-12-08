using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Caméra de surveillance : la tête balaie lentement de gauche à droite puis de droite à gauche (un passage = 10 s,
    /// départ et arrivée en douceur, courte pause aux extrémités). Voyant rouge clignotant, léger bruit de moteur 3D
    /// pendant la rotation. Purement décorative.
    /// </summary>
    public class SecurityCameraSweep : MonoBehaviour
    {
        [SerializeField] private Transform head;
        [Tooltip("Demi-amplitude du balayage (degrés) autour de la position de repos.")]
        [SerializeField] private float halfAngle = 35f;
        [SerializeField] private float passSeconds = 10f;
        [SerializeField] private float pauseSeconds = 1.2f;
        [SerializeField] private Renderer led;
        [SerializeField] private float ledPeriod = 1.2f;

        private Quaternion rest;
        private AudioSource motor;
        private float clock;

        /// <summary>Angle courant par rapport au repos (degrés), pour les tests.</summary>
        public float CurrentAngle { get; private set; }
        public bool LedOn => led != null && led.enabled;
        public float PassSeconds => passSeconds;
        public float HalfAngle => halfAngle;

        public void Configure(Transform rotatingHead, float half, float pass, float pause, Renderer ledRenderer)
        {
            head = rotatingHead; halfAngle = half; passSeconds = pass; pauseSeconds = pause; led = ledRenderer;
        }

        private void Awake()
        {
            if (head == null) head = transform;
            rest = head.localRotation;
            motor = gameObject.AddComponent<AudioSource>();
            motor.loop = true;
            motor.playOnAwake = false;
            motor.spatialBlend = 1f;
            motor.minDistance = 0.8f;
            motor.maxDistance = 7f;
            motor.rolloffMode = AudioRolloffMode.Linear;
            motor.volume = 0f;
        }

        private void Start()
        {
            if (AudioManager.Instance != null)
            {
                motor.clip = AudioManager.Instance.GetAmbience(AmbienceType.Servo);
                motor.outputAudioMixerGroup = AudioManager.Instance.SfxGroup;
                if (motor.clip != null) motor.Play();
            }
            clock = Random.Range(0f, passSeconds);
        }

        /// <summary>Angle (degrés) au temps t : aller de −A à +A en passSeconds, pause, retour, pause.</summary>
        public static float AngleAt(float t, float half, float pass, float pause, out float speed01)
        {
            float cycle = 2f * (pass + pause);
            t = Mathf.Repeat(t, cycle);
            float u; bool back = false;
            if (t < pass) u = t / pass;
            else if (t < pass + pause) { speed01 = 0f; return half; }
            else if (t < 2f * pass + pause) { u = (t - pass - pause) / pass; back = true; }
            else { speed01 = 0f; return -half; }
            // Courbe douce (dérivée nulle aux extrémités).
            float s = u * u * (3f - 2f * u);
            speed01 = 6f * u * (1f - u) / 1.5f;
            return back ? Mathf.Lerp(half, -half, s) : Mathf.Lerp(-half, half, s);
        }

        private void Update()
        {
            clock += Time.deltaTime;
            CurrentAngle = AngleAt(clock, halfAngle, passSeconds, pauseSeconds, out float speed);
            head.localRotation = rest * Quaternion.Euler(0f, CurrentAngle, 0f);
            if (led != null) led.enabled = Mathf.Repeat(clock, ledPeriod) < 0.18f;
            if (motor.clip != null)
                motor.volume = Mathf.Clamp01(speed) * 0.22f * (AudioManager.Instance != null ? AudioManager.Instance.SfxVolumeFactor : 1f);
        }
    }
}
