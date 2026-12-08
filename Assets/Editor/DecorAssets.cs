using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LastEvidence.EditorTools
{
    /// <summary>
    /// Préparation des assets du décor (Poly Haven, CC0, téléchargés par Tools/TelechargerDecor.ps1) :
    ///   Unity.exe -batchmode -quit -projectPath . -executeMethod LastEvidence.EditorTools.DecorAssets.Preparer
    ///  1. import des textures (2K maximum, 1K pour les petits objets, normal maps, compression, mipmaps) ;
    ///  2. import des FBX (axe Blender corrigé, échelle réelle vérifiée contre les dimensions Poly Haven) ;
    ///  3. matériaux URP/Lit dans Assets/Materials/Decor (smoothness = 1 − roughness, dans l'alpha de la map métal) ;
    ///  4. un prefab par modèle dans Assets/Prefabs/Decor (pivot au sol, centré, Box Collider, Static).
    /// Relançable sans risque.
    /// </summary>
    public static class DecorAssets
    {
        public const string DossierModeles = "Assets/Art/Decor/Modeles";
        public const string DossierSurfaces = "Assets/Art/Decor/Surfaces";
        public const string DossierMateriaux = "Assets/Materials/Decor";
        public const string DossierTexturesGenerees = "Assets/Materials/Decor/Textures";
        public const string DossierPrefabs = "Assets/Prefabs/Decor";

        /// <summary>Dimensions réelles (Poly Haven) en mètres : largeur X, hauteur Y, profondeur Z (axes Unity).</summary>
        public static readonly Dictionary<string, Vector3> Dimensions = new Dictionary<string, Vector3>
        {
            { "Television_01", new Vector3(0.600f, 0.457f, 0.471f) },
            { "metal_office_desk", new Vector3(2.000f, 0.788f, 0.947f) },
            { "vintage_wooden_drawer_01", new Vector3(1.715f, 1.091f, 1.007f) },
            { "painted_wooden_cabinet", new Vector3(1.195f, 1.182f, 0.617f) },
            { "mid_century_lounge_chair", new Vector3(1.009f, 1.169f, 1.190f) },
            { "plastic_monobloc_chair_01", new Vector3(0.642f, 0.880f, 0.628f) },
            { "sofa_03", new Vector3(2.731f, 1.118f, 0.925f) },
            { "desk_lamp_arm_01", new Vector3(0.617f, 0.879f, 0.408f) },
            { "vintage_grandfather_clock_01", new Vector3(0.997f, 2.191f, 0.795f) },
            { "fancy_picture_frame_01", new Vector3(0.603f, 0.464f, 0.020f) },
            { "postcard_set_01", new Vector3(0.677f, 0.545f, 0.0001f) },
            { "office_notepads", new Vector3(1.103f, 0.022f, 0.660f) },
            { "cigarette_case", new Vector3(0.323f, 0.024f, 0.101f) },
            { "ceramic_vase_02", new Vector3(0.220f, 0.309f, 0.221f) },
            { "wine_bottles_01", new Vector3(0.676f, 0.331f, 0.081f) },
            { "book_encyclopedia_set_01", new Vector3(0.551f, 0.237f, 0.163f) },
            { "cardboard_box_01", new Vector3(0.387f, 0.342f, 0.516f) },
            { "plastic_crate_03", new Vector3(0.481f, 0.266f, 0.265f) },
            { "wooden_ladder", new Vector3(0.959f, 1.335f, 0.500f) },
            { "metal_tool_chest", new Vector3(0.685f, 0.652f, 0.407f) },
            { "power_box_01", new Vector3(0.377f, 0.503f, 0.418f) },
            { "plastic_bottle_gallon", new Vector3(0.166f, 0.274f, 0.126f) },
            { "street_lamp_02", new Vector3(0.386f, 1.675f, 0.807f) },
            { "old_bed_frame", new Vector3(0.905f, 1.201f, 2.002f) },
            { "steel_frame_shelves_01", new Vector3(1.097f, 2.141f, 0.502f) },
            { "wooden_bookshelf_worn", new Vector3(1.374f, 2.063f, 0.581f) },
            { "modern_arm_chair_01", new Vector3(0.820f, 1.023f, 0.987f) },
            { "potted_plant_04", new Vector3(0.170f, 0.268f, 0.186f) },
            // Mode histoire : bureau du détective (Tools/telecharger_assets.py)
            { "wall_clock", new Vector3(0.320f, 0.320f, 0.047f) },
            { "korean_public_payphone_01", new Vector3(0.401f, 0.740f, 0.301f) },
            { "boombox", new Vector3(0.724f, 0.470f, 0.186f) },
            { "classic_laptop", new Vector3(0.652f, 0.543f, 0.486f) },
            { "drawer_cabinet", new Vector3(1.141f, 1.881f, 0.488f) },
            { "painted_wooden_chair_01", new Vector3(0.432f, 0.956f, 0.540f) },
            { "brass_vase_03", new Vector3(0.083f, 0.200f, 0.083f) },
            { "ceramic_vase_01", new Vector3(0.205f, 0.401f, 0.206f) },
            { "concrete_cat_statue", new Vector3(0.153f, 0.283f, 0.250f) },
            { "horse_statue_01", new Vector3(0.164f, 0.220f, 0.108f) },
            { "marble_bust_01", new Vector3(0.272f, 0.515f, 0.300f) },
            { "magnifying_glass_01", new Vector3(0.132f, 0.272f, 0.027f) },
            { "binder_notebook", new Vector3(0.584f, 0.025f, 0.200f) },
            { "standing_picture_frame_01", new Vector3(0.201f, 0.250f, 0.100f) },
            { "hanging_picture_frame_01", new Vector3(0.594f, 0.841f, 0.016f) },
            // Salon de la maison (scène 1)
            { "Chandelier_03", new Vector3(0.780f, 1.041f, 0.785f) },
            { "Ottoman_01", new Vector3(0.885f, 0.624f, 0.621f) },
            { "dining_table", new Vector3(2.256f, 0.877f, 1.390f) },
            { "dining_chair_02", new Vector3(0.434f, 0.973f, 0.576f) },
            { "modern_coffee_table_01", new Vector3(1.202f, 0.390f, 0.600f) },
            { "fancy_picture_frame_02", new Vector3(0.661f, 0.771f, 0.089f) },
            { "wooden_display_shelves_01", new Vector3(1.078f, 1.556f, 0.372f) },
            { "small_plastic_torch", new Vector3(0.100f, 0.055f, 0.227f) },
            { "security_camera_01", new Vector3(0.170f, 0.286f, 0.554f) },
            { "street_rat", new Vector3(0.032f, 0.034f, 0.148f) },
        };

        /// <summary>Petits objets : textures limitées à 1K.</summary>
        private static readonly HashSet<string> Petits = new HashSet<string>
        {
            "Television_01", "fancy_picture_frame_01", "postcard_set_01", "office_notepads", "cigarette_case", "ceramic_vase_02",
            "wine_bottles_01", "book_encyclopedia_set_01", "plastic_crate_03", "plastic_bottle_gallon", "potted_plant_04", "power_box_01",
            "wall_clock", "brass_vase_03", "ceramic_vase_01", "concrete_cat_statue", "horse_statue_01", "magnifying_glass_01",
            "binder_notebook", "standing_picture_frame_01", "classic_laptop", "boombox", "korean_public_payphone_01",
            "marble_bust_01", "small_plastic_torch", "security_camera_01", "street_rat",
        };

        /// <summary>Matériaux répétés dans les pièces : GPU Instancing.</summary>
        private static readonly HashSet<string> Repetes = new HashSet<string>
        {
            "cardboard_box_01", "Television_01", "plastic_monobloc_chair_01", "steel_frame_shelves_01", "book_encyclopedia_set_01", "plastic_crate_03",
        };

        [MenuItem("The Last Evidence/Décor/1. Préparer les assets")]
        public static void Preparer()
        {
            Dossier(DossierMateriaux); Dossier(DossierTexturesGenerees); Dossier(DossierPrefabs);
            ReglerTextures();
            var rapport = new List<string>();
            foreach (var id in Dimensions.Keys)
            {
                string fbx = $"{DossierModeles}/{id}/{id}.fbx";
                if (!File.Exists(fbx)) { Debug.LogError($"[Decor] FBX absent : {fbx} (lancer Tools/TelechargerDecor.ps1)"); continue; }
                ReglerModele(id, fbx, rapport);
                CreerPrefab(id, fbx);
            }
            foreach (var s in Surfaces) MateriauSurface(s);
            AssetDatabase.SaveAssets();
            File.WriteAllLines("Tools/decor_mesures.txt", rapport);
            Debug.Log("[Decor] Préparation terminée.\n" + string.Join("\n", rapport));
        }

        public static readonly string[] Surfaces =
        {
            "plank_flooring_02", "stone_block_wall", "beige_wall_001", "ceiling_interior",
            "dirty_carpet", "floor_tiles_06", "concrete_floor_worn_001",
            "dark_paneled_wood", "decrepit_wallpaper", "brown_leather",
        };

        // ------------------------------------------------------------------ Textures

        private static bool EstDonnee(string nom) =>
            nom.Contains("_rough") || nom.Contains("_metal") || nom.Contains("_arm_") || nom.Contains("_alpha") ||
            nom.Contains("_opacity") || nom.Contains("_mask");

        private static void ReglerTextures()
        {
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art/Decor" }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                    string nom = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                    string id = path.Split('/')[4];
                    bool normal = nom.Contains("_nor_gl");
                    bool donnee = EstDonnee(nom);
                    bool changed = false;
                    void Set<T>(T actuel, T voulu, System.Action<T> f) { if (!EqualityComparer<T>.Default.Equals(actuel, voulu)) { f(voulu); changed = true; } }

                    Set(ti.textureType, normal ? TextureImporterType.NormalMap : TextureImporterType.Default, v => ti.textureType = v);
                    Set(ti.sRGBTexture, !normal && !donnee, v => ti.sRGBTexture = v);
                    // Jamais lisibles (pas de copie CPU dans le build) : les maps combinées lisent les fichiers sources (Redimensionner).
                    Set(ti.isReadable, false, v => ti.isReadable = v);
                    Set(ti.mipmapEnabled, true, v => ti.mipmapEnabled = v);
                    Set(ti.maxTextureSize, Petits.Contains(id) ? 1024 : 2048, v => ti.maxTextureSize = v);
                    Set(ti.textureCompression, TextureImporterCompression.Compressed, v => ti.textureCompression = v);
                    Set(ti.alphaSource, TextureImporterAlphaSource.FromInput, v => ti.alphaSource = v);
                    if (changed) ti.SaveAndReimport();
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
        }

        private static Texture2D Tex(string dossier, string contient)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dossier }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(p).ToLowerInvariant().Contains(contient.ToLowerInvariant()))
                    return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            return null;
        }

        /// <summary>
        /// Map « métal + smoothness » au format URP : R = métal, G = occlusion, A = smoothness (= 1 − roughness).
        /// Sources possibles : maps séparées rough/metal, ou map ARM (R = AO, G = roughness, B = métal).
        /// </summary>
        private static Texture2D MapMetalSmooth(string nomSortie, Texture2D rough, Texture2D metal, Texture2D arm, int taille)
        {
            string chemin = $"{DossierTexturesGenerees}/{nomSortie}_MetalSmooth.png";
            var existante = AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);
            if (existante != null) return existante;
            if (rough == null && arm == null) return null;

            int n = Mathf.Min(taille, (arm ?? rough).width);
            Color[] Lire(Texture2D t) => t == null ? null : Redimensionner(t, n);
            var cR = Lire(rough); var cM = Lire(metal); var cA = Lire(arm);
            var px = new Color[n * n];
            for (int i = 0; i < px.Length; i++)
            {
                float r, m, ao = 1f;
                if (cA != null) { ao = cA[i].r; r = cA[i].g; m = cA[i].b; }
                else { r = cR[i].r; m = cM != null ? cM[i].r : 0f; }
                px[i] = new Color(m, ao, 0f, 1f - r);
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false, true);
            tex.SetPixels(px); tex.Apply();
            File.WriteAllBytes(chemin, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(chemin);
            var ti = (TextureImporter)AssetImporter.GetAtPath(chemin);
            ti.sRGBTexture = false; ti.mipmapEnabled = true; ti.maxTextureSize = taille; ti.textureCompression = TextureImporterCompression.Compressed;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);
        }

        /// <summary>Couleur + transparence fournie à part (map alpha/opacity) réunies dans une seule texture.</summary>
        private static Texture2D CouleurAvecAlpha(string nomSortie, Texture2D diff, Texture2D alpha, int taille)
        {
            string chemin = $"{DossierTexturesGenerees}/{nomSortie}_BaseAlpha.png";
            var existante = AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);
            if (existante != null) return existante;
            int n = Mathf.Min(taille, diff.width);
            var cD = Redimensionner(diff, n); var cA = Redimensionner(alpha, n);
            for (int i = 0; i < cD.Length; i++) cD[i].a = cA[i].r;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false, false);
            tex.SetPixels(cD); tex.Apply();
            File.WriteAllBytes(chemin, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(chemin);
            var ti = (TextureImporter)AssetImporter.GetAtPath(chemin);
            ti.sRGBTexture = true; ti.mipmapEnabled = true; ti.maxTextureSize = taille; ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);
        }

        /// <summary>
        /// Lit le fichier source d'une texture (valeurs brutes, sans conversion de couleur) à la taille n × n, par échantillonnage
        /// bilinéaire. Indépendant des réglages d'import : les textures restent non lisibles dans le build.
        /// </summary>
        private static Color[] Redimensionner(Texture2D t, int n)
        {
            var brute = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            brute.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(t)));
            try
            {
                if (brute.width == n && brute.height == n) return brute.GetPixels();
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                        px[y * n + x] = brute.GetPixelBilinear((x + 0.5f) / n, (y + 0.5f) / n);
                return px;
            }
            finally { Object.DestroyImmediate(brute); }
        }

        // ------------------------------------------------------------------ Matériaux

        private static Material Materiau(string nom)
        {
            string chemin = $"{DossierMateriaux}/M_{nom}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, chemin);
            }
            return mat;
        }

        private static void RemplirLit(Material mat, Texture2D baseMap, Texture2D normal, Texture2D metalSmooth, bool occlusion, bool instancing)
        {
            mat.shader = Shader.Find("Universal Render Pipeline/Lit");
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", baseMap);
            if (normal != null) { mat.SetTexture("_BumpMap", normal); mat.SetFloat("_BumpScale", 1f); mat.EnableKeyword("_NORMALMAP"); }
            if (metalSmooth != null)
            {
                mat.SetTexture("_MetallicGlossMap", metalSmooth);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_Smoothness", 1f);           // multiplicateur de l'alpha de la map
                mat.SetFloat("_Metallic", 1f);
                mat.SetFloat("_SmoothnessTextureChannel", 0f); // alpha de la map métal
                if (occlusion) { mat.SetTexture("_OcclusionMap", metalSmooth); mat.SetFloat("_OcclusionStrength", 1f); mat.EnableKeyword("_OCCLUSIONMAP"); }
            }
            else { mat.SetFloat("_Smoothness", 0.3f); mat.SetFloat("_Metallic", 0f); }
            // Émission activée mais noire : la surbrillance des objets interactifs (InteractableHighlight) passe par elle.
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            mat.enableInstancing = instancing;
            EditorUtility.SetDirty(mat);
        }

        private static void Decoupe(Material mat, float seuil = 0.5f)
        {
            mat.SetFloat("_AlphaClip", 1f); mat.SetFloat("_Cutoff", seuil);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
        }

        private static void Transparent(Material mat)
        {
            mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_SrcBlendAlpha", (int)BlendMode.One); mat.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }

        /// <summary>Matériau d'un emplacement de matériau du FBX : textures dont le nom commence par le nom de l'emplacement.</summary>
        private static Material MateriauModele(string id, string slot)
        {
            string dossier = $"{DossierModeles}/{id}/textures";
            // Le préfixe des textures est le nom de l'emplacement s'il existe des textures à ce nom, sinon l'identifiant du modèle.
            string prefixe = Tex(dossier, slot + "_diff") != null ? slot : id;
            int taille = Petits.Contains(id) ? 1024 : 2048;
            var diff = Tex(dossier, prefixe + "_diff");
            var nor = Tex(dossier, prefixe + "_nor_gl");
            var rough = Tex(dossier, prefixe + "_rough");
            var metal = Tex(dossier, prefixe + "_metal");
            var alpha = Tex(dossier, prefixe + "_alpha") ?? Tex(dossier, prefixe + "_opacity");
            // Étiquettes de bouteilles : pas de normal map propre, on reprend celle du papier si elle existe.
            if (nor == null && prefixe.Contains("label")) nor = Tex(dossier, id + "_paper_nor_gl");

            var mat = Materiau(prefixe);
            var baseMap = alpha != null && diff != null ? CouleurAvecAlpha(prefixe, diff, alpha, taille) : diff;
            RemplirLit(mat, baseMap, nor, MapMetalSmooth(prefixe, rough, metal, null, taille), false, Repetes.Contains(id));
            if (alpha != null)
            {
                // Verre (bouteilles, vitre de l'horloge) : transparent. Franges, étiquettes, lampadaire : découpe.
                bool verre = prefixe == "wine_bottles_01" || prefixe == "vintage_grandfather_clock_01" || prefixe == "wall_clock_glass";
                if (verre) Transparent(mat); else Decoupe(mat);
                // Vitre sans texture couleur (horloge murale) : verre clair presque invisible, les aiguilles restent lisibles.
                if (verre && diff == null)
                {
                    mat.SetColor("_BaseColor", new Color(0.9f, 0.95f, 1f, 0.08f));
                    // Sans reflets du ciel (pièce sombre) : seuls les reflets des lampes restent.
                    mat.SetFloat("_EnvironmentReflections", 0f);
                    mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                }
            }
            if (diff == null && alpha == null) Debug.LogWarning($"[Decor] {id} : pas de texture couleur pour l'emplacement « {slot} ».");
            return mat;
        }

        /// <summary>Matériau de surface (mur, sol, plafond). Variante facultative : teinte et lissage réduits (suffixe dans le nom).</summary>
        public static Material MateriauSurface(string id, Color? teinte = null, float lissage = 1f, string suffixe = "")
        {
            string dossier = $"{DossierSurfaces}/{id}";
            var mat = Materiau(id + suffixe);
            RemplirLit(mat, Tex(dossier, "_diff"), Tex(dossier, "_nor_gl"),
                MapMetalSmooth(id, null, null, Tex(dossier, "_arm_"), 2048), true, true);
            mat.SetColor("_BaseColor", teinte ?? Color.white);
            mat.SetFloat("_Smoothness", lissage);
            return mat;
        }

        /// <summary>Modèles riggés dont le mesh a besoin de son squelette (sinon il est importé à une taille et une pose aberrantes).</summary>
        private static ModelImporterAnimationType AnimationVoulue(string id) =>
            id == "desk_lamp_arm_01" ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;

        // ------------------------------------------------------------------ Modèles

        private static void ReglerModele(string id, string fbx, List<string> rapport)
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
            bool reimport = false;
            if (!mi.bakeAxisConversion || mi.importAnimation || mi.importCameras || mi.importLights || mi.importBlendShapes ||
                mi.animationType != AnimationVoulue(id) || mi.materialImportMode != ModelImporterMaterialImportMode.ImportStandard)
            {
                mi.bakeAxisConversion = true;      // les exports Blender sont « couchés » (−90° en X) : corrigé à l'import
                mi.useFileScale = true;
                mi.importAnimation = false; mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false;
                mi.animationType = AnimationVoulue(id); // modèle riggé : le squelette est nécessaire pour que le mesh garde sa pose
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
                mi.isReadable = false;
                mi.importNormals = ModelImporterNormals.Import;
                reimport = true;
            }
            if (reimport) mi.SaveAndReimport();

            // Matériaux : chaque emplacement du FBX est remappé vers un matériau URP propre (aucun matériau rose).
            // Emplacements intégrés + emplacements déjà remappés (une fois remappés, ils ne sont plus des sous-assets du FBX).
            var existants = mi.GetExternalObjectMap();
            var slots = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Material>().Select(m => m.name)
                .Concat(existants.Keys.Where(k => k.type == typeof(Material)).Select(k => k.name)).Distinct().ToList();
            foreach (var slot in slots)
            {
                var mat = MateriauModele(id, slot);
                var cle = new AssetImporter.SourceAssetIdentifier(typeof(Material), slot);
                if (!existants.TryGetValue(cle, out var actuel) || actuel != mat) { mi.AddRemap(cle, mat); reimport = true; }
            }

            if (reimport) mi.SaveAndReimport();

            // Orientation et échelle : on compare la boîte mesurée aux dimensions réelles (Poly Haven).
            // Certains FBX restent « couchés » (hauteur et profondeur inversées) : on les redresse dans le prefab (−90° en X).
            Vector3 attendu = Dimensions[id];
            if (mi.globalScale != 1f) { mi.globalScale = 1f; mi.SaveAndReimport(); }
            Vector3 brut = Mesurer(fbx);
            Vector3 couche = new Vector3(brut.x, brut.z, brut.y);
            bool redresser = Ecart(couche, attendu) + 0.05f < Ecart(brut, attendu);
            Vector3 m = redresser ? couche : brut;
            float facteur = EchelleForcee.TryGetValue(id, out float force) ? force : Echelle(m, attendu);
            if (Mathf.Abs(facteur - 1f) > 0.08f) { mi.globalScale = facteur; mi.SaveAndReimport(); }
            Redresses[id] = redresser;
            Vector3 taille = m * mi.globalScale;

            int tris = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Mesh>().Sum(m => (int)Enumerable.Range(0, m.subMeshCount).Sum(s => (long)m.GetIndexCount(s)) / 3);
            // Modèles lourds (plus de 10 000 triangles) : niveaux de détail générés à l'import (Mesh LOD d'Unity 6),
            // choisis automatiquement selon la taille à l'écran. Le modèle complet n'est dessiné que de près.
            bool lod = tris > 10000;
            if (mi.generateMeshLods != lod) { mi.generateMeshLods = lod; mi.SaveAndReimport(); }
            rapport.Add($"{id,-30} mesuré {taille.x:0.00} × {taille.y:0.00} × {taille.z:0.00} m | attendu {attendu.x:0.00} × {attendu.y:0.00} × {attendu.z:0.00} | " +
                        $"échelle {mi.globalScale:0.###}{(redresser ? " | redressé" : "")} | {tris} triangles{(lod ? " (LOD)" : "")} | emplacements : {string.Join(", ", slots)}");
        }

        /// <summary>Modèles à redresser (−90° en X) dans leur prefab, déterminés à la préparation.</summary>
        public static readonly Dictionary<string, bool> Redresses = new Dictionary<string, bool>();

        /// <summary>Modèles couchés dans l'autre sens : redressés à +90° en X (vérifié sur Captures/Prefabs).</summary>
        private static readonly HashSet<string> Retournes = new HashSet<string>
        {
            "modern_arm_chair_01", "plastic_bottle_gallon", "plastic_monobloc_chair_01", "sofa_03", "painted_wooden_chair_01",
            "concrete_cat_statue", "horse_statue_01", "marble_bust_01", "Chandelier_03", "dining_chair_02", "modern_coffee_table_01", "street_rat",
        };

        /// <summary>Échelle imposée quand les dimensions Poly Haven ne décrivent pas la pose du modèle (horloge, boîtier, bras articulé).</summary>
        private static readonly Dictionary<string, float> EchelleForcee = new Dictionary<string, float>
        {
            { "vintage_grandfather_clock_01", 1f }, { "power_box_01", 1f }, { "desk_lamp_arm_01", 1f },
        };

        /// <summary>Facteur d'échelle uniforme qui rapproche le mieux la boîte mesurée des dimensions réelles (moyenne géométrique).</summary>
        private static float Echelle(Vector3 mesure, Vector3 attendu)
        {
            float somme = 0; int n = 0;
            for (int i = 0; i < 3; i++)
                if (attendu[i] > 0.01f && mesure[i] > 0.001f) { somme += Mathf.Log(attendu[i] / mesure[i]); n++; }
            return n == 0 ? 1f : Mathf.Exp(somme / n);
        }

        /// <summary>Écart de forme (après mise à l'échelle uniforme) entre la boîte mesurée et les dimensions réelles.</summary>
        private static float Ecart(Vector3 mesure, Vector3 attendu)
        {
            float s = Echelle(mesure, attendu), e = 0;
            for (int i = 0; i < 3; i++)
                if (attendu[i] > 0.01f && mesure[i] > 0.001f) e += Mathf.Abs(Mathf.Log(s * mesure[i] / attendu[i]));
            return e;
        }

        /// <summary>Taille de la boîte englobante du modèle (axes Unity).</summary>
        public static Vector3 Mesurer(string fbx) => Englobante(AssetDatabase.LoadAssetAtPath<GameObject>(fbx)).size;

        public static Bounds Englobante(GameObject modele)
        {
            var go = (GameObject)Object.Instantiate(modele);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var b = BoundsDe(go);
            Object.DestroyImmediate(go);
            return b;
        }

        public static Bounds BoundsDe(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        // ------------------------------------------------------------------ Prefabs

        /// <summary>Prefab P_&lt;id&gt; : racine au sol (pivot centré en X/Z, à la base en Y), modèle en enfant, Box Collider, Static.</summary>
        private static void CreerPrefab(string id, string fbx)
        {
            var modele = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var racine = new GameObject("P_" + id);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(modele);
            inst.name = id;
            inst.transform.SetParent(racine.transform, false);
            if (Redresses.TryGetValue(id, out bool aRedresser) && aRedresser) inst.transform.localRotation = Quaternion.Euler(Retournes.Contains(id) ? 90f : -90f, 0f, 0f);
            var b = BoundsDe(inst);
            inst.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            // Horloge murale : le FBX n'a qu'un emplacement de matériau, la vitre (2e sous-maillage) recevait donc la texture
            // du cadran et le masquait. On lui donne un verre clair presque invisible.
            if (id == "wall_clock")
            {
                var r = inst.GetComponentsInChildren<MeshRenderer>().FirstOrDefault(x => x.name == "wall_clock");
                var mats = r != null ? r.sharedMaterials : new Material[0];
                if (mats.Length > 1)
                {
                    var verre = Materiau("wall_clock_glass");
                    verre.shader = Shader.Find("Universal Render Pipeline/Lit");
                    Transparent(verre);
                    verre.SetColor("_BaseColor", new Color(0.9f, 0.95f, 1f, 0.08f));
                    verre.SetFloat("_Smoothness", 0.9f);
                    verre.SetFloat("_EnvironmentReflections", 0f);
                    verre.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                    EditorUtility.SetDirty(verre);
                    mats[1] = verre;
                    r.sharedMaterials = mats;
                }
            }

            var col = racine.AddComponent<BoxCollider>();
            col.center = new Vector3(0, b.size.y / 2, 0);
            col.size = b.size;

            foreach (var t in racine.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic |
                    StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.ContributeGI);
            foreach (var r in racine.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = b.size.magnitude < 0.3f ? ShadowCastingMode.Off : ShadowCastingMode.On; // petits objets : pas d'ombre

            PrefabUtility.SaveAsPrefabAsset(racine, $"{DossierPrefabs}/P_{id}.prefab");
            Object.DestroyImmediate(racine);
        }

        private static void Dossier(string chemin)
        {
            if (AssetDatabase.IsValidFolder(chemin)) return;
            string parent = Path.GetDirectoryName(chemin).Replace('\\', '/');
            Dossier(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(chemin));
        }
    }
}
