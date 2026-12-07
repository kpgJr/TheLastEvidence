using UnityEngine;
using UnityEngine.EventSystems;

namespace LastEvidence
{
    /// <summary>
    /// Animation d'un post-it, placé sur son conteneur (qui contient l'ombre puis le papier) :
    ///  - apparition : il se « pose » sur le tableau (léger zoom arrière + fondu) ;
    ///  - survol par le rayon de la manette ou la souris : le papier se soulève (agrandi, avancé vers
    ///    le joueur) et l'ombre s'éloigne.
    /// Le clic est géré par le Button Unity du papier.
    /// </summary>
    public class PostItButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [Tooltip("Agrandissement au survol (0,08 = +8 %).")]
        [SerializeField] private float agrandissementSurvol = 0.08f;
        [Tooltip("Décalage vers le joueur au survol, en pixels du canvas (10 px = 1 cm).")]
        [SerializeField] private float decalageSurvol = 12f;

        private RectTransform conteneur;
        private RectTransform papier;
        private RectTransform ombre;
        private CanvasGroup groupe;
        private Vector3 papierBase;
        private Vector2 ombreBase;
        private float survol;
        private bool survole;

        /// <summary>Faux pour un post-it non cliquable (ex. « Mode histoire – Bientôt »).</summary>
        public bool Survolable { get; set; } = true;

        /// <summary>Progression de l'apparition (0 = invisible, 1 = posé).</summary>
        public float Apparition { get; set; }

        public void Init(RectTransform papierPostIt, RectTransform ombrePortee)
        {
            conteneur = (RectTransform)transform;
            papier = papierPostIt;
            ombre = ombrePortee;
            papierBase = papier.localPosition;
            ombreBase = ombre.anchoredPosition;
            groupe = gameObject.AddComponent<CanvasGroup>();
            Appliquer();
        }

        public void OnPointerEnter(PointerEventData eventData) => survole = Survolable;
        public void OnPointerExit(PointerEventData eventData) => survole = false;

        private void OnDisable() => survole = false;

        private void Update()
        {
            // Temps réel : l'animation fonctionne aussi si le jeu est en pause.
            survol = Mathf.MoveTowards(survol, survole ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            Appliquer();
        }

        private void Appliquer()
        {
            if (conteneur == null) return;
            float h = Mathf.SmoothStep(0f, 1f, survol);
            float app = Mathf.SmoothStep(0f, 1f, Apparition);
            conteneur.localScale = Vector3.one * Mathf.Lerp(1.25f, 1f, app);
            papier.localScale = Vector3.one * (1f + agrandissementSurvol * h);
            // Vers le joueur = −Z du canvas.
            papier.localPosition = papierBase + new Vector3(0f, 0f, -decalageSurvol * h);
            ombre.anchoredPosition = ombreBase * (1f + 1.5f * h);
            ombre.localScale = Vector3.one * (1f + agrandissementSurvol * h);
            groupe.alpha = app;
            groupe.interactable = app > 0.95f;
            groupe.blocksRaycasts = app > 0.95f;
        }
    }
}
