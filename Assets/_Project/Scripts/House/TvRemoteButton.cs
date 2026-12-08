using UnityEngine;

namespace LastEvidence
{
    /// <summary>Bouton rouge de la télécommande posée : visé au rayon, il allume ou éteint la télé.</summary>
    public class TvRemoteButton : InteractableBase
    {
        [SerializeField] private TvRemote remote;

        public void Configure(TvRemote r) => remote = r;

        protected override string GetAvailablePrompt() =>
            remote == null || remote.Television == null ? "" : remote.Television.IsOn ? "Éteindre la télé (télécommande)" : "Allumer la télé (télécommande)";

        protected override void OnInteract(PlayerRig player) { if (remote != null) remote.Press(); }
    }
}
