using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace LastEvidence
{
    /// <summary>
    /// Menu principal en post-its sur le tableau d'enquête (canvas plat en World Space fixé sur le liège).
    /// Placé sur l'objet « TableauEnquete » de la scène MainMenu ; son axe +Z (forward) pointe vers la pièce.
    /// MainMenuUI fournit les options (Construire), TitleSequence déclenche l'apparition (Afficher).
    /// </summary>
    public class PostItMenu : MonoBehaviour
    {
        /// <summary>Une option du menu. Action nulle ou inactive = post-it visible mais non cliquable.</summary>
        public struct Option
        {
            public string Libelle;
            public Action Action;
            public string Note;
            public bool Actif;

            public Option(string libelle, Action action, bool actif = true, string note = null)
            {
                Libelle = libelle; Action = action; Actif = actif && action != null; Note = note;
            }
        }

        [Header("Tableau (en mètres)")]
        [SerializeField] private Vector2 tailleTableau = new Vector2(1.7f, 1.15f);
        [Tooltip("Distance du canvas devant la surface du liège (m).")]
        [SerializeField] private float decalageCanvas = 0.03f;

        [Header("Post-its")]
        [Tooltip("Couleur de chaque post-it, dans l'ordre des options.")]
        [SerializeField] private Color[] couleurs =
        {
            new Color(0.98f, 0.89f, 0.42f), // Jouer : jaune
            new Color(0.96f, 0.68f, 0.78f), // Mode histoire : rose
            new Color(0.66f, 0.90f, 0.63f), // Continuer : vert
            new Color(0.62f, 0.83f, 0.95f), // Options : bleu
            new Color(0.98f, 0.71f, 0.42f), // Crédits : orange
            new Color(0.95f, 0.56f, 0.53f), // Quitter : rouge pâle
        };
        [Tooltip("Côté d'un post-it en pixels du canvas (1000 px = 1 m).")]
        [SerializeField] private float taillePostIt = 270f;
        [Tooltip("Rotation aléatoire maximale (degrés).")]
        [SerializeField] private float rotationMax = 3.5f;
        [SerializeField] private float tailleTexte = 64f;
        [SerializeField] private Color couleurEncre = new Color(0.11f, 0.12f, 0.2f);

        private const float PixelsParMetre = 1000f;
        private static readonly Color FilRouge = new Color(0.69f, 0.13f, 0.12f);
        private static readonly Color Punaise = new Color(0.78f, 0.1f, 0.09f);

        private RectTransform racine;
        private RectTransform couchePostIts;
        private readonly List<PostItButton> postIts = new List<PostItButton>();
        private bool afficher;
        private float debutApparition;

        public Canvas Canvas { get; private set; }

        private void Awake() => CreerCanvas();

        // ------------------------------------------------------------------ Canvas et décor

        private void CreerCanvas()
        {
            var go = new GameObject("MenuPostIts", typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, decalageCanvas);
            // Le canvas se lit en regardant vers son +Z : il est tourné vers le tableau, face à la pièce.
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            Canvas = go.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.WorldSpace;
            Canvas.sortingOrder = 5;
            racine = (RectTransform)go.transform;
            racine.sizeDelta = tailleTableau * PixelsParMetre;
            racine.localScale = Vector3.one / PixelsParMetre;

            // Boutons cliquables au rayon des manettes (VR) et à la souris (mode bureau).
            if (PlatformMode.IsVR) go.AddComponent<TrackedDeviceGraphicRaycaster>();
            else go.AddComponent<GraphicRaycaster>();

            ConstruireDecor();
            couchePostIts = Rect("PostIts", racine, Vector2.zero, racine.sizeDelta);
        }

        private void Start()
        {
            var cam = PlayerRig.Current != null ? PlayerRig.Current.ViewCamera : Camera.main;
            if (cam != null) Canvas.worldCamera = cam;
        }

        /// <summary>Photos, note, fils rouges et punaises (aucun n'intercepte les rayons).</summary>
        private void ConstruireDecor()
        {
            var photoG = Photo(new Vector2(-640, 395), 4f, "Suspect n° 1 ?");
            var photoD = Photo(new Vector2(620, 385), -3f, "Gala, table 4");
            var photoB = Photo(new Vector2(-660, -440), -5f, "14 oct.");
            var note = Note(new Vector2(0, 440), 1.5f, new Vector2(560, 110), "AFFAIRE LEMAIRE", 58f);
            var noteB = Note(new Vector2(650, -440), 4f, new Vector2(230, 150), "23 h 40 ?\nqui a menti ?", 40f);

            Fil(photoG, note);
            Fil(note, photoD);
            Fil(photoD, noteB);
            Fil(photoG, photoB);
            Fil(photoB, noteB);
            foreach (var p in new[] { photoG, photoD, photoB, note, noteB }) Pastille(racine, p, 26f);
        }

        private Vector2 Photo(Vector2 pos, float angle, string legende)
        {
            var cadre = Img("Photo", racine, pos, new Vector2(200, 165), new Color(0.93f, 0.91f, 0.86f));
            cadre.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
            Ombre(cadre.rectTransform, new Vector2(200, 165));
            var tirage = Img("Tirage", cadre.rectTransform, new Vector2(0, 12), new Vector2(176, 118), new Color(0.24f, 0.22f, 0.2f));
            Img("Silhouette", tirage.rectTransform, new Vector2(0, -14), new Vector2(46, 70), new Color(0.12f, 0.11f, 0.1f));
            Img("Tete", tirage.rectTransform, new Vector2(0, 32), new Vector2(30, 30), new Color(0.12f, 0.11f, 0.1f)).sprite = GraphiquesMenu.Cercle;
            Texte(cadre.rectTransform, legende, new Vector2(0, -64), new Vector2(190, 36), 26f);
            return pos + new Vector2(0, 70);
        }

        private Vector2 Note(Vector2 pos, float angle, Vector2 taille, string texte, float police)
        {
            var papier = Img("Note", racine, pos, taille, new Color(0.9f, 0.85f, 0.74f));
            papier.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
            Ombre(papier.rectTransform, taille);
            Texte(papier.rectTransform, texte, Vector2.zero, taille - new Vector2(20, 10), police);
            return pos + new Vector2(0, taille.y / 2 - 16);
        }

        private void Fil(Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            var fil = Img("FilRouge", racine, (a + b) / 2, new Vector2(d.magnitude, 4f), FilRouge);
            fil.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        // ------------------------------------------------------------------ Post-its

        /// <summary>Crée un post-it par option (2 rangées de 3). Peut être appelé avant ou après Afficher().</summary>
        public void Construire(IList<Option> options)
        {
            foreach (Transform t in couchePostIts) Destroy(t.gameObject);
            postIts.Clear();
            var hasard = new System.Random(1234); // Rotations « aléatoires » mais identiques à chaque lancement.
            float pas = taillePostIt + 160f;
            for (int i = 0; i < options.Count; i++)
            {
                int col = i % 3, rang = i / 3;
                var pos = new Vector2((col - 1) * pas, rang == 0 ? 150f : -220f);
                float angle = ((float)hasard.NextDouble() * 2f - 1f) * rotationMax;
                Color couleur = couleurs.Length > 0 ? couleurs[i % couleurs.Length] : Color.yellow;
                postIts.Add(CreerPostIt(options[i], pos, angle, couleur));
            }
            if (afficher) debutApparition = Time.unscaledTime;
        }

        private PostItButton CreerPostIt(Option option, Vector2 pos, float angle, Color couleur)
        {
            var taille = new Vector2(taillePostIt, taillePostIt);
            var conteneur = Rect("PostIt_" + option.Libelle, couchePostIts, pos, taille);
            conteneur.localRotation = Quaternion.Euler(0, 0, angle);

            if (!option.Actif) couleur = Color.Lerp(couleur, new Color(0.6f, 0.58f, 0.55f), 0.45f);
            var ombre = Img("Ombre", conteneur, new Vector2(9, -13), taille + new Vector2(44, 44), new Color(0, 0, 0, 0.5f));
            ombre.sprite = GraphiquesMenu.Ombre;
            ombre.type = UnityEngine.UI.Image.Type.Sliced;

            var papier = Img("Papier", conteneur, Vector2.zero, taille, couleur);
            papier.raycastTarget = true; // Seul élément qui reçoit le rayon / la souris.
            var relief = Img("Relief", papier.rectTransform, Vector2.zero, taille, Color.white);
            relief.sprite = GraphiquesMenu.Papier;

            string texte = option.Libelle;
            if (!string.IsNullOrEmpty(option.Note)) texte += $"\n<size=58%>{option.Note}</size>";
            var tmp = Texte(papier.rectTransform, texte, new Vector2(0, -10), taille - new Vector2(30, 60), tailleTexte);
            tmp.fontStyle = FontStyles.Bold;
            if (!option.Actif) tmp.color = new Color(couleurEncre.r, couleurEncre.g, couleurEncre.b, 0.55f);

            // Punaise rouge en haut du post-it.
            Pastille(papier.rectTransform, new Vector2(0, taille.y / 2 - 24), 32f);

            var anim = conteneur.gameObject.AddComponent<PostItButton>();
            anim.Init(papier.rectTransform, ombre.rectTransform);
            anim.Survolable = option.Actif;

            if (option.Actif)
            {
                var bouton = papier.gameObject.AddComponent<Button>();
                bouton.transition = Selectable.Transition.None;
                bouton.navigation = new Navigation { mode = Navigation.Mode.None };
                var action = option.Action;
                bouton.onClick.AddListener(() =>
                {
                    AudioManager.Instance?.PlaySfx(SfxType.Click); // Son d'interface existant.
                    action?.Invoke();
                });
            }
            return anim;
        }

        // ------------------------------------------------------------------ Verrouillage (mode histoire)

        /// <summary>Vrai pendant le mode histoire : le menu reste affiché mais n'est plus cliquable.</summary>
        public bool Verrouille { get; private set; }

        /// <summary>
        /// Grise le menu et le rend insensible à la souris et au laser des manettes (les rayons le traversent),
        /// sans le cacher : il reste au mur, comme un vrai tableau d'enquête.
        /// </summary>
        public void Verrouiller(bool verrouiller)
        {
            Verrouille = verrouiller;
            var groupe = couchePostIts.GetComponent<CanvasGroup>();
            if (groupe == null) groupe = couchePostIts.gameObject.AddComponent<CanvasGroup>();
            groupe.interactable = !verrouiller;
            groupe.blocksRaycasts = !verrouiller;
            groupe.alpha = verrouiller ? 0.5f : 1f;
            foreach (var p in postIts) if (p != null) p.Survolable = !verrouiller && p.GetComponentInChildren<Button>() != null;
            // Plus de rayon d'interface : le laser VR ne « s'accroche » plus au canvas.
            var raycaster = Canvas.GetComponent<UnityEngine.EventSystems.BaseRaycaster>();
            if (raycaster != null) raycaster.enabled = !verrouiller;
        }

        // ------------------------------------------------------------------ Apparition

        /// <summary>Fait apparaître les post-its un par un (appelé à l'arrivée devant le tableau).</summary>
        public void Afficher()
        {
            if (afficher) return;
            afficher = true;
            debutApparition = Time.unscaledTime;
        }

        private void Update()
        {
            if (!afficher) return;
            float t = Time.unscaledTime - debutApparition;
            for (int i = 0; i < postIts.Count; i++)
                postIts[i].Apparition = Mathf.Clamp01((t - i * 0.12f) / 0.3f);
        }

        // ------------------------------------------------------------------ Petits outils

        private static RectTransform Rect(string nom, Transform parent, Vector2 pos, Vector2 taille)
        {
            var go = new GameObject(nom, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = taille;
            return rt;
        }

        private static Image Img(string nom, Transform parent, Vector2 pos, Vector2 taille, Color couleur)
        {
            var img = Rect(nom, parent, pos, taille).gameObject.AddComponent<Image>();
            img.color = couleur;
            img.raycastTarget = false;
            return img;
        }

        private void Ombre(RectTransform cible, Vector2 taille)
        {
            var o = Img("Ombre", cible.parent, cible.anchoredPosition + new Vector2(7, -10), taille + new Vector2(36, 36), new Color(0, 0, 0, 0.45f));
            o.sprite = GraphiquesMenu.Ombre;
            o.type = UnityEngine.UI.Image.Type.Sliced;
            o.rectTransform.localRotation = cible.localRotation;
            o.transform.SetSiblingIndex(cible.GetSiblingIndex()); // Derrière l'élément.
        }

        private TextMeshProUGUI Texte(RectTransform parent, string texte, Vector2 pos, Vector2 taille, float police)
        {
            var tmp = Rect("Texte", parent, pos, taille).gameObject.AddComponent<TextMeshProUGUI>();
            tmp.font = GraphiquesMenu.PoliceManuscrite;
            tmp.text = texte;
            tmp.fontSize = police;
            tmp.color = couleurEncre;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void Pastille(RectTransform parent, Vector2 pos, float diametre)
        {
            var ombre = Img("OmbrePunaise", parent, pos + new Vector2(3, -4), Vector2.one * diametre, new Color(0, 0, 0, 0.45f));
            ombre.sprite = GraphiquesMenu.Cercle;
            var tete = Img("Punaise", parent, pos, Vector2.one * diametre, Punaise);
            tete.sprite = GraphiquesMenu.Cercle;
        }
    }
}
