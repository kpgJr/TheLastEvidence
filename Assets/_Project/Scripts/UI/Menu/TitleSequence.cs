using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;
using UnityEngine.UI;

namespace LastEvidence
{
    /// <summary>
    /// Écran titre de la scène MainMenu, inspiré de l'affiche :
    ///  1. le titre apparaît en fondu ;
    ///  2. « Appuyez sur un bouton pour commencer » pulse lentement (n'importe quel bouton des manettes,
    ///     touche du clavier ou clic de souris) ;
    ///  3. le joueur avance en ligne droite jusqu'au tableau d'enquête (accélération et décélération douces).
    ///     Confort RV : seul le rig est déplacé, la rotation de la tête n'est jamais modifiée ;
    ///  4. les post-its du menu apparaissent sur le tableau.
    /// Au retour au menu (depuis la pause ou la fin), le joueur est placé directement devant le tableau.
    /// </summary>
    public class TitleSequence : MonoBehaviour
    {
        public enum ModeConfort { Vignette, FonduAuNoir, Aucun }

        [Tooltip("Racine du tableau d'enquête (son +Z pointe vers la pièce). Porte le composant PostItMenu.")]
        [SerializeField] private Transform tableau;

        [Header("Titre")]
        [SerializeField] private string titre = "THE LAST EVIDENCE";
        [SerializeField] private string sousTitre = "Une enquête de l'inspecteur indépendant";
        [SerializeField] private string invitation = "Appuyez sur un bouton pour commencer";
        [SerializeField] private Color couleurTitre = new Color(0.91f, 0.58f, 0.18f);
        [SerializeField] private Color couleurTexte = new Color(0.85f, 0.73f, 0.54f);
        [Tooltip("Distance du titre devant le point de départ (m).")]
        [SerializeField] private float distanceTitre = 2.4f;
        [SerializeField] private float dureeApparitionTitre = 1.5f;
        [Tooltip("Délai avant l'apparition de l'invitation (s).")]
        [SerializeField] private float delaiInvitation = 1.2f;
        [Tooltip("Durée d'un cycle de pulsation de l'invitation (s).")]
        [SerializeField] private float periodePulsation = 2f;

        [Header("Trajet vers le tableau")]
        [Tooltip("Durée du trajet (s). Plus long = plus lent et plus confortable.")]
        [SerializeField, Range(2f, 4f)] private float dureeTrajet = 3f;
        [Tooltip("Distance entre les yeux et le tableau à l'arrivée (m).")]
        [SerializeField] private float distanceArrivee = 1.15f;
        [Tooltip("Vignette pendant le trajet, fondu au noir (pas de mouvement visible) ou rien.")]
        [SerializeField] private ModeConfort confort = ModeConfort.Vignette;
        [SerializeField, Range(0f, 1f)] private float intensiteVignette = 0.7f;

        /// <summary>Vrai après la première séquence : les retours au menu vont directement au tableau.</summary>
        public static bool DejaJoue { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reinitialiser() => DejaJoue = false;

        private enum Etape { Titre, Invitation, Trajet, Menu }

        private Etape etape;
        private PostItMenu menu;
        private PlayerRig rig;
        private Camera cam;
        private ComfortVignette vignette;
        private CanvasGroup groupeTitre;
        private TextMeshProUGUI texteInvitation;
        private float debut;
        private float debutEtape;
        private Vector3 deplacement;
        private float progressionPrecedente;
        private bool placementDirect;

        private void Start()
        {
            menu = tableau != null ? tableau.GetComponent<PostItMenu>() : null;
            rig = PlayerRig.Current;
            cam = rig != null ? rig.ViewCamera : Camera.main;
            if (tableau == null || cam == null) { menu?.Afficher(); enabled = false; return; }

            debut = Time.unscaledTime;
            if (DejaJoue)
            {
                // Retour au menu : pas de titre, placement devant le tableau dès que la tête est suivie.
                placementDirect = true;
                etape = Etape.Trajet;
                return;
            }
            vignette = ComfortVignette.Creer(cam);
            CreerTitre();
            etape = Etape.Titre;
        }

        private void Update()
        {
            float maintenant = Time.unscaledTime;
            switch (etape)
            {
                case Etape.Titre:
                    groupeTitre.alpha = Mathf.SmoothStep(0f, 1f, (maintenant - debut) / dureeApparitionTitre);
                    if (maintenant - debut > dureeApparitionTitre + delaiInvitation) { etape = Etape.Invitation; debutEtape = maintenant; }
                    break;

                case Etape.Invitation:
                    // Apparition puis pulsation lente de l'opacité.
                    float entree = Mathf.Clamp01((maintenant - debutEtape) / 0.6f);
                    float pulse = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Cos((maintenant - debutEtape) * 2f * Mathf.PI / periodePulsation));
                    texteInvitation.alpha = entree * pulse;
                    if (BoutonPresse()) DemarrerTrajet();
                    break;

                case Etape.Trajet:
                    if (placementDirect) { MettreAJourPlacementDirect(maintenant); break; }
                    MettreAJourTrajet(maintenant);
                    break;
            }
        }

        // ------------------------------------------------------------------ Trajet

        private void DemarrerTrajet()
        {
            etape = Etape.Trajet;
            debutEtape = Time.unscaledTime;
            progressionPrecedente = 0f;
            deplacement = CalculerDeplacement();
        }

        /// <summary>Déplacement horizontal qui amène les yeux à « distanceArrivee » du tableau, droit devant lui.</summary>
        private Vector3 CalculerDeplacement()
        {
            Vector3 cible = tableau.position + tableau.forward * distanceArrivee;
            Vector3 d = cible - cam.transform.position;
            d.y = 0f;
            return d;
        }

        private void MettreAJourTrajet(float maintenant)
        {
            float t = maintenant - debutEtape;
            // Le titre s'efface pendant la première demi-seconde.
            if (groupeTitre != null) groupeTitre.alpha = 1f - Mathf.Clamp01(t / 0.5f);

            if (confort == ModeConfort.FonduAuNoir)
            {
                // Fondu au noir (0,45 s), déplacement instantané dans le noir, retour de l'image (0,45 s).
                const float fondu = 0.45f;
                float noir = t < fondu ? t / fondu : 1f - Mathf.Clamp01((t - fondu - 0.15f) / fondu);
                vignette.Regler(0f, noir);
                if (t >= fondu && progressionPrecedente < 1f) { Deplacer(deplacement); progressionPrecedente = 1f; }
                if (t >= 2f * fondu + 0.15f) Arriver();
                return;
            }

            float p = Mathf.Clamp01(t / dureeTrajet);
            // Courbe « smootherstep » : vitesse nulle au départ et à l'arrivée, sans à-coup d'accélération.
            float s = p * p * p * (p * (p * 6f - 15f) + 10f);
            Deplacer(deplacement * (s - progressionPrecedente));
            progressionPrecedente = s;

            if (confort == ModeConfort.Vignette)
            {
                float rampe = Mathf.Min(1f, p / 0.12f, (1f - p) / 0.12f);
                vignette.Regler(intensiteVignette * Mathf.SmoothStep(0f, 1f, rampe), 0f);
            }
            if (p >= 1f) Arriver();
        }

        private void MettreAJourPlacementDirect(float maintenant)
        {
            // En RV, le suivi de la tête démarre quelques images après le chargement : on attend un peu.
            if (maintenant - debut < 0.3f) return;
            Deplacer(CalculerDeplacement());
            Arriver();
        }

        /// <summary>
        /// Déplace uniquement la racine du joueur (XR Origin ou rig bureau) : la tête n'est jamais tournée.
        /// Le trajet est dégagé par construction du décor ; le déplacement est donc exact (pas de collisions
        /// qui freineraient), puis la physique est resynchronisée pour le CharacterController.
        /// </summary>
        private void Deplacer(Vector3 delta)
        {
            if (rig == null || delta.sqrMagnitude < 1e-12f) return;
            rig.transform.position += delta;
            Physics.SyncTransforms();
        }

        private void Arriver()
        {
            etape = Etape.Menu;
            DejaJoue = true;
            if (vignette != null) vignette.Regler(0f, 0f);
            if (groupeTitre != null) Destroy(groupeTitre.gameObject);
            menu?.Afficher();
            UIRoot.Instance?.RecenterModal(); // Les fenêtres Paramètres / Crédits s'ouvriront devant le tableau.
        }

        // ------------------------------------------------------------------ N'importe quel bouton

        /// <summary>
        /// Vrai si un bouton vient d'être pressé sur n'importe quel appareil : gâchettes, grips, A/B/X/Y,
        /// Menu des manettes, touches du clavier, boutons de la souris, manette de jeu.
        /// Les capteurs (contact du doigt, suivi, présence du casque) sont ignorés.
        /// </summary>
        private static bool BoutonPresse()
        {
            foreach (var appareil in InputSystem.devices)
            {
                if (!appareil.enabled || appareil is XRHMD) continue;
                foreach (var controle in appareil.allControls)
                {
                    if (!(controle is ButtonControl bouton) || bouton.synthetic || bouton.noisy) continue;
                    if (!bouton.wasPressedThisFrame) continue;
                    string nom = bouton.name.ToLowerInvariant();
                    if (nom.Contains("touch") || nom.Contains("tracked") || nom.Contains("presence")) continue;
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ Titre

        private void CreerTitre()
        {
            Vector3 avant = rig != null ? rig.transform.forward : cam.transform.forward;
            avant.y = 0f;
            avant.Normalize();
            Vector3 depart = rig != null ? rig.transform.position : cam.transform.position;

            var go = new GameObject("Titre", typeof(RectTransform));
            go.transform.position = depart + avant * distanceTitre + Vector3.up * 1.6f;
            go.transform.rotation = Quaternion.LookRotation(avant, Vector3.up);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = cam;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(2000, 760);
            rt.localScale = Vector3.one * 0.0011f;
            groupeTitre = go.AddComponent<CanvasGroup>();
            groupeTitre.alpha = 0f;
            groupeTitre.blocksRaycasts = false;

            var t = Texte(rt, titre, new Vector2(0, 150), new Vector2(1950, 240), 168f, couleurTitre, FontStyles.Bold);
            t.characterSpacing = 6f;
            // Lueur ambrée douce derrière les lettres (comme la lampe de l'affiche).
            var mat = t.fontMaterial;
            mat.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            mat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0.95f, 0.45f, 0.08f, 0.55f));
            mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.7f);
            mat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.4f);

            var trait = new GameObject("Trait", typeof(RectTransform)).AddComponent<Image>();
            trait.rectTransform.SetParent(rt, false);
            trait.rectTransform.anchoredPosition = new Vector2(0, 20);
            trait.rectTransform.sizeDelta = new Vector2(900, 4);
            trait.color = new Color(couleurTitre.r, couleurTitre.g, couleurTitre.b, 0.7f);
            trait.raycastTarget = false;

            Texte(rt, sousTitre, new Vector2(0, -45), new Vector2(1800, 90), 52f, couleurTexte, FontStyles.Italic);
            texteInvitation = Texte(rt, invitation, new Vector2(0, -230), new Vector2(1800, 110), 64f, couleurTexte, FontStyles.Italic);
            texteInvitation.alpha = 0f;
        }

        private static TextMeshProUGUI Texte(RectTransform parent, string texte, Vector2 pos, Vector2 taille, float police,
            Color couleur, FontStyles style)
        {
            var go = new GameObject("Texte", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchoredPosition = pos;
            rt.sizeDelta = taille;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.font = GraphiquesMenu.PoliceTitre;
            tmp.text = texte;
            tmp.fontSize = police;
            tmp.fontStyle = style;
            tmp.color = couleur;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
