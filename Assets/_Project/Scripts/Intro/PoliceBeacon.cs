using UnityEngine;

namespace LastEvidence
{
    /// <summary>Gyrophare : fait tourner les projecteurs rouge et bleu et alterne l'éclat des optiques.</summary>
    public class PoliceBeacon : MonoBehaviour
    {
        [SerializeField] private Transform rotor;
        [SerializeField] private float degreesPerSecond = 300f;
        [SerializeField] private Renderer redLens;
        [SerializeField] private Renderer blueLens;
        [SerializeField] private float blinkPeriod = 0.5f;

        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private MaterialPropertyBlock block;

        public void Configure(Transform rotatingPart, Renderer red, Renderer blue)
        {
            rotor = rotatingPart; redLens = red; blueLens = blue;
        }

        private void Awake() => block = new MaterialPropertyBlock();

        private void Update()
        {
            if (rotor != null) rotor.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.Self);
            bool redPhase = Mathf.Repeat(Time.time, blinkPeriod) < blinkPeriod * 0.5f;
            SetEmission(redLens, redPhase ? new Color(3f, 0.1f, 0.1f) : new Color(0.3f, 0.02f, 0.02f));
            SetEmission(blueLens, redPhase ? new Color(0.02f, 0.05f, 0.3f) : new Color(0.1f, 0.3f, 3f));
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
