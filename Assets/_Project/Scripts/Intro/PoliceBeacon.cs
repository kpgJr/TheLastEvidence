using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Gyrophare : alterne l'éclat des optiques rouge et bleue (double éclat par demi-période).
    /// Avec des lumières ponctuelles (ConfigureLights), elles s'allument en alternance et éclairent les murs autour ;
    /// avec un rotor (Configure), les projecteurs tournent.
    /// </summary>
    public class PoliceBeacon : MonoBehaviour
    {
        [SerializeField] private Transform rotor;
        [SerializeField] private float degreesPerSecond = 300f;
        [SerializeField] private Renderer redLens;
        [SerializeField] private Renderer blueLens;
        [SerializeField] private float blinkPeriod = 0.5f;
        [SerializeField] private Light redLight;
        [SerializeField] private Light blueLight;
        [SerializeField] private float lightIntensity = 8f;

        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private MaterialPropertyBlock block;

        public bool RedPhase { get; private set; }

        public void Configure(Transform rotatingPart, Renderer red, Renderer blue)
        {
            rotor = rotatingPart; redLens = red; blueLens = blue;
        }

        public void ConfigureLights(Light red, Light blue, float intensity, float period)
        {
            redLight = red; blueLight = blue; lightIntensity = intensity; blinkPeriod = period;
        }

        private void Awake() => block = new MaterialPropertyBlock();

        private void Update()
        {
            if (rotor != null) rotor.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.Self);
            float t = Mathf.Repeat(Time.time, blinkPeriod) / blinkPeriod; // 0..1
            RedPhase = t < 0.5f;
            float local = Mathf.Repeat(t * 2f, 1f);                         // position dans la demi-période
            float flash = local < 0.3f || (local > 0.45f && local < 0.75f) ? 1f : 0.08f; // double éclat
            float red = RedPhase ? flash : 0.03f, blue = RedPhase ? 0.03f : flash;
            SetEmission(redLens, new Color(3f, 0.1f, 0.1f) * red + new Color(0.25f, 0.02f, 0.02f));
            SetEmission(blueLens, new Color(0.1f, 0.3f, 3f) * blue + new Color(0.02f, 0.05f, 0.25f));
            if (redLight != null) redLight.intensity = lightIntensity * red;
            if (blueLight != null) blueLight.intensity = lightIntensity * blue;
        }

        private void SetEmission(Renderer r, Color c)
        {
            if (r == null) return;
            r.GetPropertyBlock(block);
            block.SetColor(EmissionColor, c);
            r.SetPropertyBlock(block);
        }
    }
}
