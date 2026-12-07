using System.Collections;
using UnityEngine;

namespace LastEvidence
{
    /// <summary>Éclairs d'orage : flash lumineux bref et irrégulier, suivi du tonnerre après un court délai.</summary>
    [RequireComponent(typeof(Light))]
    public class LightningFlash : MonoBehaviour
    {
        [SerializeField] private float minInterval = 9f;
        [SerializeField] private float maxInterval = 20f;
        [SerializeField] private float peakIntensity = 6f;
        [SerializeField] private bool automatic = true;
        [SerializeField, Range(0, 1)] private float thunderVolume = 0.8f;

        private Light flashLight;
        private float nextFlash;

        public void Configure(float peak, float min, float max, bool auto)
        {
            peakIntensity = peak; minInterval = min; maxInterval = max; automatic = auto;
        }

        private void Awake()
        {
            flashLight = GetComponent<Light>();
            flashLight.intensity = 0f;
        }

        private void OnEnable()
        {
            nextFlash = Time.time + Random.Range(minInterval * 0.4f, maxInterval * 0.6f);
            if (flashLight != null) flashLight.intensity = 0f;
        }

        private void Update()
        {
            if (automatic && Time.time >= nextFlash) Strike();
        }

        /// <summary>Déclenche un éclair immédiatement (moments dramatiques).</summary>
        public void Strike(float thunderDelay = -1f)
        {
            nextFlash = Time.time + Random.Range(minInterval, maxInterval);
            if (isActiveAndEnabled) StartCoroutine(FlashRoutine(thunderDelay < 0 ? Random.Range(0.4f, 1.6f) : thunderDelay));
        }

        private IEnumerator FlashRoutine(float thunderDelay)
        {
            float[] pattern = { 1f, 0.1f, 0.65f, 0f, 0.35f, 0f };
            float[] durations = { 0.05f, 0.06f, 0.07f, 0.12f, 0.05f, 0f };
            for (int i = 0; i < pattern.Length; i++)
            {
                flashLight.intensity = peakIntensity * pattern[i];
                if (durations[i] > 0) yield return new WaitForSeconds(durations[i]);
            }
            flashLight.intensity = 0f;
            yield return new WaitForSeconds(thunderDelay);
            AudioManager.Instance?.PlaySfx(SfxType.Thunder, thunderVolume);
        }
    }
}
