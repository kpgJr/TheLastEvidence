using System;
using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Appareil marche/arrêt (ordinateur, radio) : lumières, écran (objets affichés), matériaux émissifs et son en boucle.
    /// L'état est sauvegardé (StorySaveManager).
    /// </summary>
    public class ToggleDevice : InteractableBase, ISaveable
    {
        [SerializeField] private string deviceName = "l'appareil";
        [SerializeField] private bool isOn;
        [SerializeField] private Light[] lights;
        [SerializeField] private GameObject[] shownWhenOn;
        [SerializeField] private Renderer[] emissiveRenderers;
        [SerializeField] private Color emissionColor = new Color(0.6f, 0.9f, 0.7f);
        [SerializeField] private AudioSource loop;
        [SerializeField] private SfxType toggleSound = SfxType.Switch;

        public bool IsOn => isOn;
        public event Action<ToggleDevice> Toggled;

        public void Configure(string name, Light[] l, GameObject[] shown, Renderer[] emissive, Color emission, AudioSource loopSource, SfxType sound, bool startOn = false)
        {
            deviceName = name; lights = l; shownWhenOn = shown; emissiveRenderers = emissive; emissionColor = emission;
            loop = loopSource; toggleSound = sound; isOn = startOn;
        }

        private void Start() => Apply(false);

        protected override string GetAvailablePrompt() => isOn ? $"Éteindre {deviceName}" : $"Allumer {deviceName}";

        protected override void OnInteract(PlayerRig player) => SetOn(!isOn);

        public void SetOn(bool on)
        {
            isOn = on;
            AudioManager.Instance?.PlaySfxAt(toggleSound, transform.position, 0.7f);
            Apply(true);
            Toggled?.Invoke(this);
            StorySaveManager.RequestSave();
        }

        private void Apply(bool fromPlayer)
        {
            if (lights != null) foreach (var l in lights) if (l != null) l.enabled = isOn;
            if (shownWhenOn != null) foreach (var g in shownWhenOn) if (g != null) g.SetActive(isOn);
            if (emissiveRenderers != null)
            {
                var block = new MaterialPropertyBlock();
                foreach (var r in emissiveRenderers)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(block);
                    block.SetColor("_EmissionColor", isOn ? emissionColor : Color.black);
                    r.SetPropertyBlock(block);
                }
            }
            if (loop != null)
            {
                if (isOn && !loop.isPlaying)
                {
                    // Pas de clip enregistré : grésillement radio synthétisé.
                    if (loop.clip == null && AudioManager.Instance != null) loop.clip = AudioManager.Instance.GetAmbience(AmbienceType.RadioStatic);
                    loop.volume = AudioManager.Instance != null ? AudioManager.Instance.SfxVolumeFactor * 0.6f : 0.6f;
                    loop.Play();
                }
                else if (!isOn) loop.Stop();
            }
        }

        public string CaptureState() => isOn ? "1" : "0";

        public void RestoreState(string state)
        {
            isOn = state == "1";
            Apply(false);
        }
    }
}
