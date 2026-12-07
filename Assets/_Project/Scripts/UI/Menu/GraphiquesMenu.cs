using TMPro;
using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Petits visuels générés en code pour le menu (le projet n'a pas de textures) :
    /// pastille ronde (punaise), ombre douce, dégradé de papier, vignette de confort.
    /// Polices chargées depuis Resources/Fonts (Font Assets TextMeshPro générés par MenuAfficheSetup).
    /// </summary>
    public static class GraphiquesMenu
    {
        public const string CheminPoliceManuscrite = "Fonts/Caveat SDF";
        public const string CheminPoliceTitre = "Fonts/PlayfairDisplay SDF";

        private static Sprite cercle, ombre, papier, vignette;
        private static TMP_FontAsset manuscrite, titre;

        /// <summary>Police « marqueur » des post-its (Caveat, licence OFL).</summary>
        public static TMP_FontAsset PoliceManuscrite => manuscrite != null ? manuscrite : manuscrite = Police(CheminPoliceManuscrite);

        /// <summary>Police du titre, style affiche de film noir (Playfair Display, licence OFL).</summary>
        public static TMP_FontAsset PoliceTitre => titre != null ? titre : titre = Police(CheminPoliceTitre);

        private static TMP_FontAsset Police(string chemin)
        {
            var f = Resources.Load<TMP_FontAsset>(chemin);
            if (f == null) Debug.LogWarning($"[GraphiquesMenu] Police introuvable : Resources/{chemin} (police par défaut utilisée)");
            return f != null ? f : TMP_Settings.defaultFontAsset;
        }

        /// <summary>Disque plein, légèrement éclairé en haut à gauche (tête de punaise).</summary>
        public static Sprite Cercle => cercle != null ? cercle : cercle = Creer(64, 0, (u, v) =>
        {
            float dx = u - 0.5f, dy = v - 0.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
            float a = 1f - Mathf.SmoothStep(0.86f, 1f, r);
            float reflet = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(u, v), new Vector2(0.35f, 0.68f)) * 3.2f);
            float l = Mathf.Lerp(0.75f, 1f, reflet);
            return new Color(l, l, l, a);
        });

        /// <summary>Rectangle aux bords très flous (ombre portée douce), en 9 tranches.</summary>
        public static Sprite Ombre => ombre != null ? ombre : ombre = Creer(64, 24, (u, v) =>
        {
            float bord = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)) * 64f;
            float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(bord / 22f));
            return new Color(0f, 0f, 0f, a);
        });

        /// <summary>Léger dégradé (bas plus sombre) pour donner du relief au papier.</summary>
        public static Sprite Papier => papier != null ? papier : papier = Creer(64, 0, (u, v) =>
            new Color(0f, 0f, 0f, Mathf.Lerp(0.16f, 0f, Mathf.SmoothStep(0f, 0.6f, v))));

        /// <summary>Vignette : centre transparent, bords noirs (confort en RV).</summary>
        public static Sprite Vignette => vignette != null ? vignette : vignette = Creer(256, 0, (u, v) =>
        {
            float dx = u - 0.5f, dy = v - 0.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
            return new Color(0f, 0f, 0f, Mathf.SmoothStep(0.22f, 0.5f, r));
        });

        private static Sprite Creer(int taille, int bordure, System.Func<float, float, Color> pixel)
        {
            var tex = new Texture2D(taille, taille, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "GraphiqueMenu"
            };
            var pixels = new Color[taille * taille];
            for (int y = 0; y < taille; y++)
                for (int x = 0; x < taille; x++)
                    pixels[y * taille + x] = pixel((x + 0.5f) / taille, (y + 0.5f) / taille);
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, taille, taille), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(bordure, bordure, bordure, bordure));
        }
    }
}
