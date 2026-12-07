using System;
using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Objet interactif de l'introduction (téléphone, dossier, radio, clés, porte). Il n'est utilisable que
    /// lorsque le metteur en scène l'active ; il peut aussi afficher un document à lire.
    /// </summary>
    public class IntroInteractable : InteractableBase
    {
        [SerializeField] private string prompt = "Utiliser";
        [SerializeField] private string documentTitle;
        [TextArea(4, 20)] [SerializeField] private string documentBody;
        [SerializeField] private bool playSound = true;
        [SerializeField] private SfxType sound = SfxType.Click;
        [Tooltip("Désactivé après la première utilisation (téléphone, clés, porte).")]
        [SerializeField] private bool singleUse = true;

        private bool active;
        private Collider[] colliders;

        public event Action Used;

        public bool IsActive => active;
        public bool WasUsed { get; private set; }
        public string Prompt => prompt;

        public void Configure(string promptText, bool oneShot, SfxType sfx, bool withSound = true,
            string docTitle = null, string docBody = null)
        {
            prompt = promptText; singleUse = oneShot; sound = sfx; playSound = withSound;
            documentTitle = docTitle; documentBody = docBody;
        }

        private void Awake()
        {
            colliders = GetComponentsInChildren<Collider>(true);
            Apply();
        }

        /// <summary>Rend l'objet visable et utilisable (ou non). Inactif, il n'est ni surligné ni proposé.</summary>
        public void SetActive(bool on)
        {
            active = on;
            Apply();
        }

        private void Apply()
        {
            if (colliders == null) return;
            foreach (var c in colliders) if (c != null) c.enabled = active;
        }

        public override bool CanInteract() => active;

        protected override string GetAvailablePrompt() => active ? prompt : string.Empty;

        protected override void OnInteract(PlayerRig player)
        {
            if (!active) return;
            if (playSound) AudioManager.Instance?.PlaySfxAt(sound, transform.position);
            if (singleUse) SetActive(false);
            if (!string.IsNullOrEmpty(documentBody) && DocumentUI.Instance != null)
                DocumentUI.Instance.Show(documentTitle, documentBody, MarkUsed);
            else MarkUsed();
        }

        private void MarkUsed()
        {
            WasUsed = true;
            Used?.Invoke();
        }
    }
}
