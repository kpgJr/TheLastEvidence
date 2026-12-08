using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Télécommande de la télévision du salon. Seule la télécommande commande la télé :
    /// - posée : viser son bouton rouge et appuyer (E / gâchette) ;
    /// - tenue en main : touche d'examen (R au clavier, X en VR).
    /// </summary>
    [RequireComponent(typeof(GrabbableObject))]
    public class TvRemote : MonoBehaviour, IHeldAction
    {
        [SerializeField] private ToggleDevice television;

        private GrabbableObject grabbable;

        public ToggleDevice Television => television;
        public string HeldActionPrompt => television == null ? "" : television.IsOn ? "éteindre la télé" : "allumer la télé";

        public void Configure(ToggleDevice tv) => television = tv;

        private void Awake() => grabbable = GetComponent<GrabbableObject>();

        private void Update()
        {
            if (grabbable == null || !grabbable.IsHeld) return;
            bool active = GameManager.Instance == null || GameManager.Instance.IsGameplayActive;
            if (active && GameInput.Examine != null && GameInput.Examine.WasPressedThisFrame()) Press();
        }

        /// <summary>Appui sur le bouton marche/arrêt : clic de la télécommande, puis la télé s'allume ou s'éteint.</summary>
        public void Press()
        {
            AudioManager.Instance?.PlaySfxAt(SfxType.RemoteClick, transform.position, 0.6f);
            if (television != null) television.SetOn(!television.IsOn);
        }
    }
}
