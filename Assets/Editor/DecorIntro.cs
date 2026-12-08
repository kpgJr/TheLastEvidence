using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LastEvidence.EditorTools
{
    /// <summary>
    /// Habillage de la scène Intro (trajet en voiture et arrivée devant le siège de Lemaire Capital), utilisée aussi
    /// par le mode histoire après le bureau :
    ///  - habitacle : sièges en cuir (assise, dossier, appui-tête), volant torique, tableau de bord texturé, compteurs
    ///    éclairés, rétroviseur, pare-soleil, console, levier de vitesse, porte-gobelets, plafonnier, vitres ;
    ///  - pare-brise : gouttes de pluie effacées par les essuie-glaces (WindshieldRain) ;
    ///  - rue : immeubles du City Kit Commercial de Kenney (CC0), fenêtres éclairées, ciel HDRI de nuit (Poly Haven, CC0) ;
    ///  - façade : voiture de police du Car Kit de Kenney (CC0) avec vitres transparentes, sièges, « POLICE » sur les
    ///    flancs et le capot, rampe de gyrophares dont les deux lumières alternent et éclairent la façade ;
    ///  - porte : le hall de la scène Investigation (déjà aménagé) est recopié derrière la porte d'entrée, pour que ce
    ///    qu'on aperçoit en l'ouvrant soit exactement la pièce où l'enquête commence.
    /// La scène est d'abord régénérée par SceneFactory.CreateIntro (assembly LastEvidence.Editor) : relançable.
    ///   Unity -batchmode -quit -projectPath . -executeMethod LastEvidence.EditorTools.DecorIntro.Amenager
    /// </summary>
    public static class DecorIntro
    {
        private const string SceneIntro = "Assets/_Project/Scenes/Intro.unity";
        private const string SceneEnquete = "Assets/_Project/Scenes/Investigation.unity";
        private const string DossierMateriaux = DecorAssets.DossierMateriaux + "/Intro";
        private const string DossierMaillages = "Assets/Art/Decor/Maillages";
        private const string DossierKenney = "Assets/Art/Kenney";
        private const string CheminCiel = "Assets/Art/Decor/Ciels/cobblestone_street_night_2k.hdr";

        private static readonly Vector3 C = new Vector3(40, 0, 0); // voiture
        private static readonly Vector3 F = new Vector3(80, 0, 0); // façade
        /// <summary>Le hall de l'enquête (porte principale en z = 0) est posé derrière la façade (épaisse de 1 m, face avant en z = 4,1).</summary>
        private static readonly Vector3 DecalageHall = F + new Vector3(0, 0, 5.0f);

        private static readonly List<string> journal = new List<string>();
        private static Transform setCar, setFacade;

        [MenuItem("The Last Evidence/Décor/4. Habiller l'intro (voiture, rue, police, vestibule)")]
        public static void Amenager()
        {
            journal.Clear();
            bool ok = true;
            try
            {
                RegenererIntro();
                var scene = EditorSceneManager.OpenScene(SceneIntro, OpenSceneMode.Single);
                setCar = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).First(t => t.name == "Set_Car");
                setFacade = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).First(t => t.name == "Set_Facade");
                Dossier(DossierMateriaux);
                ReglerKenney();

                Ciel(scene);
                Habitacle();
                PareBrise();
                Rue();
                VoiturePolice();
                Vestibule(scene);

                foreach (var racine in scene.GetRootGameObjects())
                    journal.Add($"batching statique ({racine.name}) : {OptimisationQuest.MarquerStatique(racine.transform, "Pivot", "WiperPivot")} rendus marqués");
                ok = Verifier(scene);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
            }
            catch (Exception e)
            {
                var inner = e is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : e;
                Debug.LogError("[DecorIntro] " + inner);
                ok = false;
            }
            File.WriteAllLines("Tools/decor_intro.txt", journal);
            Debug.Log("[DecorIntro] " + string.Join("\n", journal));
            Debug.Log(ok ? "[DecorIntro] TERMINÉ SANS ERREUR" : "[DecorIntro] TERMINÉ AVEC DES ERREURS");
            if (Application.isBatchMode && !ok) EditorApplication.Exit(1);
        }

        private static void RegenererIntro()
        {
            var factory = Type.GetType("LastEvidence.EditorTools.SceneFactory, LastEvidence.Editor");
            if (factory == null) throw new Exception("SceneFactory (assembly LastEvidence.Editor) introuvable.");
            factory.GetMethod("CreateIntro", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
            journal.Add("scène Intro régénérée (SceneFactory.CreateIntro)");
        }

        // ================================================================== Outils

        private static void Dossier(string chemin)
        {
            if (AssetDatabase.IsValidFolder(chemin)) return;
            AssetDatabase.CreateFolder(Path.GetDirectoryName(chemin).Replace('\\', '/'), Path.GetFileName(chemin));
        }

        private static Transform Trouver(Transform racine, string nom) =>
            racine.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == nom);

        private static void Retirer(Transform racine, params string[] noms)
        {
            int n = 0;
            foreach (var nom in noms)
                for (var t = Trouver(racine, nom); t != null; t = Trouver(racine, nom)) { Object.DestroyImmediate(t.gameObject); n++; }
            journal.Add($"retiré de {racine.name} ({n}) : {string.Join(", ", noms)}");
        }

        private static Transform Groupe(string nom, Transform parent)
        {
            var go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static Material Materiau(string nom, string shader = "Universal Render Pipeline/Lit")
        {
            string chemin = $"{DossierMateriaux}/M_{nom}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (m == null)
            {
                m = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(m, chemin);
            }
            else if (m.shader.name != shader) m.shader = Shader.Find(shader);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Lit(string nom, Color couleur, float lisse, float metal = 0f, Color? emission = null, Texture tex = null)
        {
            var m = Materiau(nom);
            m.SetColor("_BaseColor", couleur);
            m.SetFloat("_Smoothness", lisse);
            m.SetFloat("_Metallic", metal);
            m.SetTexture("_BaseMap", tex);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
            }
            return m;
        }

        private static void Transparent(Material m, float alpha)
        {
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
            var c = m.GetColor("_BaseColor"); c.a = alpha; m.SetColor("_BaseColor", c);
        }

        private static Material Vitre(string nom, Color teinte, float alpha)
        {
            var m = Lit(nom, teinte, 0.92f);
            Transparent(m, alpha);
            m.SetFloat("_EnvironmentReflections", 1f);
            m.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            return m;
        }

        /// <summary>Boîte sans collider (UV en tuiles si un matériau texturé est donné).</summary>
        private static GameObject Boite(string nom, Transform parent, Vector3 pos, Vector3 taille, Material mat, Vector3? euler = null, float tuile = 0f, bool statique = true)
        {
            var go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler ?? Vector3.zero);
            // BoiteUV : cube unité dont les UV sont calculées pour cette taille (l'échelle donne la taille).
            go.AddComponent<MeshFilter>().sharedMesh = tuile > 0f ? DecorScene.BoiteUV(taille, tuile) : Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            go.transform.localScale = taille;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            if (statique) GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            return go;
        }

        private static GameObject Primitive(PrimitiveType type, string nom, Transform parent, Vector3 pos, Vector3 echelle, Material mat, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = nom;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler ?? Vector3.zero);
            go.transform.localScale = echelle;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject Quad(string nom, Transform parent, Vector3 pos, Vector2 taille, Material mat, Quaternion rot)
        {
            var go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = new Vector3(taille.x, taille.y, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static Light Lumiere(string nom, Transform parent, Vector3 pos, Color couleur, float intensite, float portee)
        {
            var go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = couleur;
            l.intensity = intensite;
            l.range = portee;
            l.shadows = LightShadows.None;
            return l;
        }

        private static TextMeshPro Texte(Transform parent, string texte, Vector3 pos, Quaternion rot, Vector2 taille, float corps, Color couleur)
        {
            var go = new GameObject("Texte_" + texte);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            var t = go.AddComponent<TextMeshPro>();
            t.text = texte;
            t.fontSize = corps;
            t.fontStyle = FontStyles.Bold;
            t.color = couleur;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = taille;
            t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return t;
        }

        /// <summary>Tore (volant) dans le plan XZ local, axe Y.</summary>
        private static Mesh Tore(float R, float r, int seg = 32, int cote = 10)
        {
            string nom = $"Tore_{R:0.###}_{r:0.###}".Replace(',', '.');
            string chemin = $"{DossierMaillages}/{nom}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
            if (mesh != null) return mesh;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (int j = 0; j <= cote; j++)
                {
                    float b = j * Mathf.PI * 2f / cote;
                    var normal = dir * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    v.Add(dir * R + normal * r); n.Add(normal); uv.Add(new Vector2(i / (float)seg * 6f, j / (float)cote));
                }
            }
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < cote; j++)
                {
                    int a = i * (cote + 1) + j, b = a + cote + 1;
                    tri.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
                }
            mesh = new Mesh { name = nom };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            AssetDatabase.CreateAsset(mesh, chemin);
            return mesh;
        }

        private static GameObject Volant(Transform parent, Vector3 pos, Vector3 euler, float R, Material cuir, Material metal)
        {
            var volant = Groupe("Volant", parent);
            volant.localPosition = pos;
            volant.localRotation = Quaternion.Euler(euler);
            var jante = new GameObject("Jante");
            jante.transform.SetParent(volant, false);
            jante.AddComponent<MeshFilter>().sharedMesh = Tore(R, R * 0.09f);
            jante.AddComponent<MeshRenderer>().sharedMaterial = cuir;
            Primitive(PrimitiveType.Cylinder, "Moyeu", volant, Vector3.zero, new Vector3(R * 0.5f, R * 0.12f, R * 0.5f), cuir);
            Primitive(PrimitiveType.Cylinder, "Embleme", volant, new Vector3(0, R * 0.13f, 0), new Vector3(R * 0.22f, R * 0.01f, R * 0.22f), metal);
            // Trois branches : gauche, droite, bas (le bas du volant est vers −Z local, côté conducteur après inclinaison).
            foreach (float a in new[] { 0f, 180f, 270f })
            {
                var dir = Quaternion.Euler(0, -a, 0) * Vector3.right;
                Primitive(PrimitiveType.Cube, "Branche", volant, dir * R * 0.55f, new Vector3(R * 0.85f, R * 0.06f, R * 0.14f), cuir, new Vector3(0, -a, 0));
            }
            return volant.gameObject;
        }

        // ================================================================== Kenney (CC0)

        private static readonly string[] Immeubles = { "a", "b", "c", "d", "e", "f", "g", "h", "i", "j", "k", "l", "m", "n" };

        private static void ReglerKenney()
        {
            foreach (var chemin in Directory.GetFiles(DossierKenney, "*.fbx", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')))
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(chemin);
                if (mi.bakeAxisConversion && !mi.importAnimation && mi.materialImportMode == ModelImporterMaterialImportMode.None &&
                    mi.meshCompression == ModelImporterMeshCompression.Medium) continue;
                mi.bakeAxisConversion = true;
                mi.useFileScale = true;
                mi.importAnimation = false; mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false;
                mi.animationType = ModelImporterAnimationType.None;
                mi.materialImportMode = ModelImporterMaterialImportMode.None; // matériaux URP assignés ici
                mi.meshCompression = ModelImporterMeshCompression.Medium;
                mi.isReadable = false;
                mi.SaveAndReimport();
            }
            foreach (var tex in Directory.GetFiles(DossierKenney, "colormap.png", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')))
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(tex);
                if (ti.filterMode == FilterMode.Point && ti.maxTextureSize == 512) continue;
                ti.filterMode = FilterMode.Point;   // palette de couleurs : pas de mélange entre les cases
                ti.mipmapEnabled = false;
                ti.maxTextureSize = 512;
                ti.SaveAndReimport();
            }
        }

        private static GameObject Kenney(string chemin, Transform parent, string nom)
        {
            var modele = AssetDatabase.LoadAssetAtPath<GameObject>(chemin) ?? throw new Exception("Modèle Kenney absent : " + chemin);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(modele, parent);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = nom;
            return go;
        }

        /// <summary>
        /// Direction horizontale moyenne (repère de la racine) des faces dont les UV tombent dans une case de la palette Kenney
        /// (8 × 4 cases de 64 px) : la façade d'un immeuble (fenêtres), l'avant d'une voiture (phares).
        /// </summary>
        private static Vector3 DirectionCase(GameObject racine, int cu, int cv)
        {
            Vector3 somme = Vector3.zero;
            foreach (var mf in racine.GetComponentsInChildren<MeshFilter>())
            {
                var m = mf.sharedMesh; var v = m.vertices; var uv = m.uv; var t = m.triangles;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector2 c = (uv[t[i]] + uv[t[i + 1]] + uv[t[i + 2]]) / 3f;
                    if ((int)(c.x * 8) != cu || (int)(c.y * 4) != cv) continue;
                    Vector3 a = mf.transform.TransformPoint(v[t[i]]), b = mf.transform.TransformPoint(v[t[i + 1]]), d = mf.transform.TransformPoint(v[t[i + 2]]);
                    somme += Vector3.Cross(b - a, d - a); // pondéré par l'aire
                }
            }
            somme = racine.transform.InverseTransformDirection(somme);
            somme.y = 0f;
            return somme.normalized;
        }

        private static Texture2D LirePng(string chemin)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(chemin));
            return t;
        }

        /// <summary>Carte d'émission des fenêtres du City Kit : la case des vitres (5, 2) devient une lueur chaude, le reste est noir.</summary>
        private static Texture2D FenetresAllumees()
        {
            string chemin = $"{DossierKenney}/CityKit/Textures/colormap_fenetres.png";
            var src = LirePng($"{DossierKenney}/CityKit/Textures/colormap.png");
            var dst = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
            var chaud = new Color(1f, 0.72f, 0.38f);
            for (int y = 0; y < src.height; y++)
                for (int x = 0; x < src.width; x++)
                {
                    float u = (x + 0.5f) / src.width, v = (y + 0.5f) / src.height;
                    bool vitre = (int)(u * 8) == 5 && (int)(v * 4) == 2;
                    dst.SetPixel(x, y, vitre ? chaud * (0.75f + 0.25f * src.GetPixel(x, y).grayscale) : Color.black);
                }
            File.WriteAllBytes(chemin, dst.EncodeToPNG());
            Object.DestroyImmediate(src); Object.DestroyImmediate(dst);
            AssetDatabase.ImportAsset(chemin);
            var ti = (TextureImporter)AssetImporter.GetAtPath(chemin);
            ti.filterMode = FilterMode.Point; ti.mipmapEnabled = false; ti.maxTextureSize = 512;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);
        }

        // ================================================================== Ciel

        private static void Ciel(Scene scene)
        {
            var hdr = AssetDatabase.LoadAssetAtPath<Texture>(CheminCiel) ?? throw new Exception("HDRI absent : " + CheminCiel);
            var ti = (TextureImporter)AssetImporter.GetAtPath(CheminCiel);
            if (ti.maxTextureSize != 2048 || ti.mipmapEnabled || ti.wrapModeU != TextureWrapMode.Repeat)
            {
                ti.maxTextureSize = 2048; ti.mipmapEnabled = false; ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
            }
            var m = Materiau("CielNuit", "Skybox/Panoramic");
            m.SetTexture("_MainTex", hdr);
            m.SetFloat("_Exposure", 0.32f);
            m.SetFloat("_Rotation", 40f);
            m.SetFloat("_Mapping", 1f);       // latitude-longitude
            m.SetFloat("_ImageType", 0f);     // 360°
            RenderSettings.skybox = m;
            RenderSettings.reflectionIntensity = 0.35f;
            var go = new GameObject("CielDeNuit");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<SceneSky>();
            journal.Add("ciel : HDRI cobblestone_street_night (Poly Haven, CC0), exposition 0,32");
        }

        // ================================================================== Habitacle

        private static void Habitacle()
        {
            Retirer(setCar, "SeatBack", "PassengerSeat", "SteeringWheel", "Gauges", "Mirror");
            var h = Groupe("Habitacle", setCar);
            h.localPosition = C;

            var cuir = DecorAssets.MateriauSurface("brown_leather", new Color(0.55f, 0.42f, 0.33f), 0.55f, "_sieges");
            var tableau = DecorAssets.MateriauSurface("brown_leather", new Color(0.16f, 0.14f, 0.13f), 0.35f, "_tableau");
            var plastique = Lit("PlastiqueNoir", new Color(0.035f, 0.035f, 0.04f), 0.35f);
            var chrome = Lit("Chrome", new Color(0.75f, 0.75f, 0.78f), 0.85f, 1f);
            var tissu = Lit("TissuPavillon", new Color(0.32f, 0.3f, 0.27f), 0.1f);
            var moquette = Lit("Moquette", new Color(0.07f, 0.065f, 0.06f), 0.05f);

            // Tableau de bord : même volume, en cuir sombre texturé (le cube d'origine reste pour sa position).
            var dash = Trouver(setCar, "Dashboard");
            if (dash != null)
            {
                dash.GetComponent<MeshFilter>().sharedMesh = DecorScene.BoiteUV(dash.localScale, 0.45f);
                dash.GetComponent<MeshRenderer>().sharedMaterial = tableau;
            }

            // Plancher, tablier, bas de portes, pédales.
            Boite("Plancher", h, new Vector3(0, 0.48f, 0.1f), new Vector3(1.75f, 0.04f, 1.9f), moquette);
            Boite("Tablier", h, new Vector3(0, 0.74f, 0.98f), new Vector3(1.75f, 0.5f, 0.06f), plastique);
            Boite("SousTableau", h, new Vector3(0, 0.93f, 0.76f), new Vector3(1.6f, 0.1f, 0.3f), plastique, new Vector3(-20, 0, 0));
            foreach (float x in new[] { -0.92f, 0.92f })
            {
                Boite("BasDePorte", h, new Vector3(x, 0.56f, 0), new Vector3(0.06f, 0.16f, 1.9f), plastique);
                Boite("Accoudoir", h, new Vector3(x * 0.95f, 1.02f, -0.05f), new Vector3(0.08f, 0.05f, 0.5f), cuir, null, 0.4f);
                Boite("Poignee", h, new Vector3(x * 0.97f, 1.13f, 0.32f), new Vector3(0.02f, 0.03f, 0.12f), chrome);
            }
            foreach (var (x, nom) in new[] { (-0.12f, "Embrayage"), (0.02f, "Frein"), (0.16f, "Accelerateur") })
                Boite("Pedale_" + nom, h, new Vector3(x, 0.6f, 0.78f), new Vector3(0.07f, 0.1f, 0.02f), plastique, new Vector3(-25, 0, 0));

            Siege(h, "Siege_Conducteur", 0f, 0.48f, cuir);
            Siege(h, "Siege_Passager", 0.66f, 0.44f, cuir);

            // Volant torique incliné vers le conducteur (même place que l'ancien cylindre).
            Volant(h, new Vector3(0, 1.22f, 0.47f), new Vector3(70, 0, 0), 0.19f, plastique, chrome);

            // Bloc compteurs : visière, deux cadrans éclairés, aiguilles.
            Boite("Visiere", h, new Vector3(0, 1.34f, 0.66f), new Vector3(0.44f, 0.03f, 0.14f), tableau, new Vector3(-8, 0, 0), 0.45f);
            Boite("FondCompteurs", h, new Vector3(0, 1.27f, 0.635f), new Vector3(0.42f, 0.13f, 0.02f), plastique);
            var cadran = MateriauCadran();
            var aiguille = Lit("Aiguille", new Color(0.9f, 0.15f, 0.05f), 0.5f, 0f, new Color(1.6f, 0.25f, 0.05f));
            foreach (var (x, angle) in new[] { (-0.1f, -40f), (0.1f, 25f) })
            {
                Quad("Cadran", h, new Vector3(x, 1.27f, 0.622f), new Vector2(0.115f, 0.115f), cadran, Quaternion.identity);
                var pivot = Groupe("Aiguille", h);
                pivot.localPosition = new Vector3(x, 1.27f, 0.619f);
                pivot.localRotation = Quaternion.Euler(0, 0, angle);
                Boite("Lame", pivot, new Vector3(0, 0.022f, 0), new Vector3(0.004f, 0.045f, 0.002f), aiguille);
            }

            // Rétroviseur (tige, boîtier, miroir) et pare-soleil.
            var miroir = Lit("Miroir", new Color(0.55f, 0.58f, 0.62f), 0.97f, 1f);
            Boite("Retro_Tige", h, new Vector3(0, 1.9f, 0.52f), new Vector3(0.02f, 0.1f, 0.02f), plastique);
            Boite("Retro_Boitier", h, new Vector3(0, 1.82f, 0.51f), new Vector3(0.27f, 0.08f, 0.04f), plastique);
            Boite("Retro_Miroir", h, new Vector3(0, 1.82f, 0.488f), new Vector3(0.25f, 0.065f, 0.004f), miroir);
            foreach (float x in new[] { -0.4f, 0.42f })
                Boite("PareSoleil", h, new Vector3(x, 1.91f, 0.42f), new Vector3(0.36f, 0.02f, 0.17f), tissu, new Vector3(14, 0, 0));
            Boite("Pavillon", h, new Vector3(0, 1.945f, -0.1f), new Vector3(1.74f, 0.012f, 1.46f), tissu);

            // Console centrale, levier de vitesse, porte-gobelets (un gobelet de café).
            Boite("Console", h, new Vector3(0.34f, 0.71f, 0.05f), new Vector3(0.16f, 0.42f, 0.95f), plastique);
            Primitive(PrimitiveType.Cylinder, "Soufflet", h, new Vector3(0.34f, 0.94f, 0.32f), new Vector3(0.08f, 0.03f, 0.08f), plastique);
            Primitive(PrimitiveType.Cylinder, "Levier", h, new Vector3(0.34f, 1.02f, 0.31f), new Vector3(0.014f, 0.08f, 0.014f), chrome, new Vector3(-12, 0, 0));
            Primitive(PrimitiveType.Sphere, "Pommeau", h, new Vector3(0.34f, 1.1f, 0.295f), Vector3.one * 0.045f, plastique);
            foreach (float z in new[] { -0.08f, -0.2f })
                Primitive(PrimitiveType.Cylinder, "PorteGobelet", h, new Vector3(0.34f, 0.918f, z), new Vector3(0.085f, 0.004f, 0.085f), Lit("Creux", new Color(0.01f, 0.01f, 0.01f), 0.2f));
            Primitive(PrimitiveType.Cylinder, "Gobelet", h, new Vector3(0.34f, 0.98f, -0.08f), new Vector3(0.07f, 0.06f, 0.07f), Lit("Carton", new Color(0.85f, 0.82f, 0.75f), 0.2f));
            Primitive(PrimitiveType.Cylinder, "Couvercle", h, new Vector3(0.34f, 1.043f, -0.08f), new Vector3(0.074f, 0.004f, 0.074f), plastique);

            // Plafonnier : faible lumière chaude (avec la lueur du tableau de bord).
            Boite("Plafonnier", h, new Vector3(0, 1.935f, -0.25f), new Vector3(0.2f, 0.02f, 0.1f),
                Lit("Plafonnier", new Color(0.9f, 0.8f, 0.6f), 0.4f, 0f, new Color(0.6f, 0.45f, 0.25f)));
            Lumiere("LumierePlafonnier", h, new Vector3(0, 1.88f, -0.25f), new Color(1f, 0.78f, 0.5f), 0.35f, 1.7f);

            // Vitres latérales : verre à peine teinté (reflets de la rue).
            var verre = Vitre("VitreVoiture", new Color(0.7f, 0.75f, 0.8f), 0.07f);
            foreach (float x in new[] { -0.9f, 0.9f })
                Quad("VitreLaterale", h, new Vector3(x, 1.6f, 0), new Vector2(1.25f, 0.62f), verre, Quaternion.Euler(0, x < 0 ? -90 : 90, 0));
            journal.Add("habitacle : 2 sièges en cuir (brown_leather), volant torique, compteurs éclairés, rétroviseur, pare-soleil, console, levier, gobelet, plafonnier, vitres");
        }

        private static void Siege(Transform h, string nom, float x, float largeur, Material cuir)
        {
            var s = Groupe(nom, h);
            s.localPosition = new Vector3(x, 0, 0);
            Boite("Assise", s, new Vector3(0, 0.86f, -0.05f), new Vector3(largeur, 0.12f, 0.52f), cuir, new Vector3(-4, 0, 0), 0.35f);
            foreach (float c in new[] { -1f, 1f })
                Boite("BourreletAssise", s, new Vector3(c * (largeur / 2f - 0.035f), 0.95f, -0.05f), new Vector3(0.07f, 0.07f, 0.5f), cuir, null, 0.35f);
            var dossier = Groupe("Dossier", s);
            dossier.localPosition = new Vector3(0, 0.9f, -0.3f);
            dossier.localRotation = Quaternion.Euler(-12, 0, 0);
            Boite("Dos", dossier, new Vector3(0, 0.36f, -0.02f), new Vector3(largeur, 0.72f, 0.12f), cuir, null, 0.35f);
            foreach (float c in new[] { -1f, 1f })
                Boite("BourreletDos", dossier, new Vector3(c * (largeur / 2f - 0.035f), 0.32f, 0.03f), new Vector3(0.07f, 0.58f, 0.1f), cuir, null, 0.35f);
            foreach (float c in new[] { -0.07f, 0.07f })
                Boite("TigeAppuiTete", dossier, new Vector3(c, 0.77f, -0.02f), new Vector3(0.012f, 0.1f, 0.012f), Lit("Chrome", new Color(0.75f, 0.75f, 0.78f), 0.85f, 1f));
            Boite("AppuiTete", dossier, new Vector3(0, 0.9f, -0.03f), new Vector3(0.26f, 0.18f, 0.1f), cuir, null, 0.35f);
        }

        /// <summary>Cadran de compteur généré (graduations orange sur fond noir), aussi utilisé comme carte d'émission.</summary>
        private static Material MateriauCadran()
        {
            string chemin = $"{DecorAssets.DossierMateriaux}/Textures/Cadran_Compteur.png";
            if (!File.Exists(chemin))
            {
                const int N = 128;
                var t = new Texture2D(N, N, TextureFormat.RGBA32, false);
                var orange = new Color(1f, 0.6f, 0.25f);
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg; // 0 = droite, 90 = haut
                        float graduation = Mathf.Repeat(225f - a, 360f);  // 0 à 270° dans le sens horaire depuis le bas gauche
                        Color c = d > 1f ? Color.black : new Color(0.02f, 0.02f, 0.025f);
                        if (d > 0.9f && d < 0.95f) c = orange * 0.35f;
                        if (graduation <= 270f)
                        {
                            float majeur = Mathf.Abs(Mathf.Repeat(graduation + 1.5f, 27f) - 1.5f);
                            float mineur = Mathf.Abs(Mathf.Repeat(graduation + 0.8f, 6.75f) - 0.8f);
                            if (d > 0.68f && d < 0.88f && majeur < 1.5f) c = orange;
                            else if (d > 0.78f && d < 0.88f && mineur < 0.8f) c = orange * 0.7f;
                        }
                        if (d < 0.08f) c = new Color(0.3f, 0.3f, 0.3f);
                        t.SetPixel(x, y, c);
                    }
                File.WriteAllBytes(chemin, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(chemin);
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);
            var m = Lit("Cadran", Color.white, 0.6f, 0f, new Color(1.3f, 1.1f, 0.9f), tex);
            m.SetTexture("_EmissionMap", tex);
            return m;
        }

        // ================================================================== Pare-brise et gouttes

        private static void PareBrise()
        {
            var pivots = setCar.GetComponentsInChildren<Transform>(true).Where(t => t.name == "WiperPivot").ToList();
            var balais = pivots.Select(p => p.Find("Wiper")).Where(t => t != null).ToArray();
            if (pivots.Count != 2 || balais.Length != 2) throw new Exception($"Essuie-glaces : {pivots.Count} pivots, {balais.Length} balais (2 attendus).");

            // Plan des essuie-glaces : celui des pivots (incliné de 30°). Le verre est un quad de 1,62 × 0,66 m, son bord bas sur les pivots.
            var rot = pivots[0].rotation;
            Vector3 bas = new Vector3(C.x, pivots[0].position.y, pivots[0].position.z);
            var m = Materiau("PareBriseGouttes", "Universal Render Pipeline/Unlit");
            m.SetColor("_BaseColor", Color.white);
            Transparent(m, 1f);
            var verre = Quad("PareBrise", setCar, Vector3.zero, new Vector2(1.62f, 0.66f), m, Quaternion.identity);
            verre.transform.SetPositionAndRotation(bas + rot * new Vector3(0, 0.33f, 0.006f), rot);
            var reflet = Quad("PareBrise_Reflet", verre.transform, new Vector3(0, 0, 0.001f), Vector2.one, Vitre("PareBrise", new Color(0.75f, 0.8f, 0.85f), 0.05f), Quaternion.identity);
            reflet.transform.localScale = Vector3.one;
            var pluie = verre.AddComponent<WindshieldRain>();
            pluie.Configure(balais, 0.55f);
            journal.Add("pare-brise : gouttes procédurales effacées par les 2 essuie-glaces (WindshieldRain)");
        }

        // ================================================================== Rue (trajet)

        private static void Rue()
        {
            var defile = Trouver(setCar, "Scrolling") ?? throw new Exception("Scrolling introuvable");
            int anciens = 0;
            foreach (Transform t in defile.Cast<Transform>().ToList())
                if (t.name == "Building") { Object.DestroyImmediate(t.gameObject); anciens++; }
            Retirer(setCar, "Skyline");

            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>($"{DossierKenney}/CityKit/Textures/colormap.png");
            var eteint = Lit("Kenney_Ville", new Color(0.62f, 0.6f, 0.58f), 0.25f, 0f, null, palette);
            var allume = Lit("Kenney_Ville_Fenetres", new Color(0.62f, 0.6f, 0.58f), 0.25f, 0f, new Color(1.1f, 1f, 1f), palette);
            allume.SetTexture("_EmissionMap", FenetresAllumees());

            // Échelle : building-a mesure 0,88 unité de large ; ×11 → environ 10 m de façade et 14 m de haut.
            var etalon = Kenney($"{DossierKenney}/CityKit/building-a.fbx", null, "etalon");
            float unite = 0.8836f / DecorAssets.BoundsDe(etalon).size.x;
            Object.DestroyImmediate(etalon);

            int n = 0;
            for (int k = 0; k < 10; k++)
                foreach (float cote in new[] { -1f, 1f })
                {
                    string id = Immeubles[(k * 5 + (cote > 0 ? 3 : 0)) % Immeubles.Length];
                    var go = Kenney($"{DossierKenney}/CityKit/building-{id}.fbx", defile, "Immeuble_" + id);
                    go.transform.localScale = Vector3.one * 11f * unite;
                    // Façade (fenêtres) tournée vers la route : à gauche vers +X, à droite vers −X.
                    var face = DirectionCase(go, 5, 2);
                    float yaw = Vector3.SignedAngle(face, new Vector3(-cote, 0, 0), Vector3.up);
                    go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                    var b = DecorAssets.BoundsDe(go);
                    // Front de rue : bord des trottoirs (x = −9 à gauche, x = +6 à droite, dans le repère de la voiture).
                    float front = cote < 0 ? -9f : 6f;
                    float cx = front + cote * b.extents.x;
                    var p = go.transform.position;
                    go.transform.position = new Vector3(C.x + cx + (p.x - b.center.x), p.y - b.min.y, C.z + k * 12.5f + (p.z - b.center.z));
                    bool lumiere = (k * 7 + (cote > 0 ? 2 : 0)) % 5 < 3;
                    foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                    {
                        r.sharedMaterial = lumiere ? allume : eteint;
                        r.shadowCastingMode = ShadowCastingMode.Off;
                    }
                    n++;
                }

            // Silhouette de la ville au loin : gratte-ciel (fixes).
            var loin = Groupe("Horizon", setCar);
            string[] tours = { "skyscraper-a", "skyscraper-b", "skyscraper-c" };
            for (int k = 0; k < 6; k++)
            {
                var go = Kenney($"{DossierKenney}/CityKit/building-{tours[k % 3]}.fbx", loin, "Tour_" + k);
                go.transform.localScale = Vector3.one * (13f + (k % 3) * 3f) * unite;
                go.transform.SetPositionAndRotation(C + new Vector3(-30 + k * 12, 0, 150 + (k % 2) * 14), Quaternion.Euler(0, k * 37f, 0));
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) { r.sharedMaterial = allume; r.shadowCastingMode = ShadowCastingMode.Off; }
                foreach (var t in go.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
            }
            journal.Add($"rue : {anciens} immeubles en primitives remplacés par {n} immeubles Kenney City Kit Commercial (CC0), 6 tours à l'horizon");
        }

        // ================================================================== Voiture de police (façade)

        private static void VoiturePolice()
        {
            Retirer(setFacade, "PoliceCar", "Stripe", "Cabin", "Wheel", "LightBar", "LensRed", "LensBlue", "BeaconRotor", "PoliceBeacon");

            var racine = Groupe("VoiturePolice", setFacade);
            racine.SetPositionAndRotation(F + new Vector3(-3.6f, 0, -3.4f), Quaternion.Euler(0, 90, 0));
            var modele = Kenney($"{DossierKenney}/CarKit/police.fbx", racine, "Modele");
            modele.transform.localPosition = Vector3.zero;
            modele.transform.localRotation = Quaternion.identity;

            // L'avant (phares, case 1,0) doit être vers +Z local.
            var avant = DirectionCase(modele, 1, 0);
            if (avant.sqrMagnitude > 0.5f && Vector3.Dot(avant, Vector3.forward) < 0.5f)
                modele.transform.localRotation = Quaternion.Euler(0, Vector3.SignedAngle(avant, Vector3.forward, Vector3.up), 0);

            // Dimensions d'une berline de patrouille : 1,9 × 1,55 × 4,7 m.
            var b0 = BoundsLocal(racine, modele);
            var cible = new Vector3(1.9f, 1.55f, 4.7f);
            modele.transform.localScale = new Vector3(cible.x / b0.size.x, cible.y / b0.size.y, cible.z / b0.size.z);
            var b = BoundsLocal(racine, modele);
            modele.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
            b = BoundsLocal(racine, modele);

            // Matériaux : palette Kenney (deux faces : l'intérieur de la carrosserie se voit par les vitres) et vitres transparentes.
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>($"{DossierKenney}/CarKit/Textures/colormap.png");
            var carrosserie = Lit("Kenney_Police", Color.white, 0.62f, 0.1f, null, palette);
            carrosserie.SetFloat("_Cull", 0f);
            var vitre = Vitre("VitrePolice", new Color(0.25f, 0.3f, 0.36f), 0.3f);
            int vitres = 0;
            foreach (var mf in modele.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<MeshRenderer>();
                if (mf.name.ToLowerInvariant().Contains("body"))
                {
                    mf.sharedMesh = SeparerVitres(mf.sharedMesh, out vitres);
                    r.sharedMaterials = new[] { carrosserie, vitre };
                }
                else r.sharedMaterial = carrosserie;
            }

            // Intérieur visible par les vitres : sièges, tableau de bord, volant.
            var siege = Lit("SiegePolice", new Color(0.09f, 0.09f, 0.1f), 0.25f);
            var plastique = Lit("PlastiqueNoir", new Color(0.035f, 0.035f, 0.04f), 0.35f);
            float L = b.size.z, H = b.size.y;
            var interieur = Groupe("Interieur", racine);
            Boite("Plancher", interieur, new Vector3(0, H * 0.27f, 0), new Vector3(b.size.x * 0.85f, 0.04f, L * 0.55f), plastique);
            foreach (float x in new[] { -0.4f, 0.4f })
            {
                Boite("Assise", interieur, new Vector3(x, H * 0.36f, L * 0.02f), new Vector3(0.5f, 0.14f, 0.5f), siege);
                Boite("Dossier", interieur, new Vector3(x, H * 0.55f, -L * 0.035f), new Vector3(0.5f, 0.62f, 0.12f), siege, new Vector3(-10, 0, 0));
                Boite("AppuiTete", interieur, new Vector3(x, H * 0.77f, -L * 0.045f), new Vector3(0.26f, 0.16f, 0.1f), siege);
            }
            Boite("Banquette", interieur, new Vector3(0, H * 0.36f, -L * 0.17f), new Vector3(1.4f, 0.14f, 0.5f), siege);
            Boite("DossierArriere", interieur, new Vector3(0, H * 0.55f, -L * 0.22f), new Vector3(1.4f, 0.6f, 0.12f), siege, new Vector3(-12, 0, 0));
            Boite("TableauDeBord", interieur, new Vector3(0, H * 0.55f, L * 0.15f), new Vector3(b.size.x * 0.82f, 0.22f, 0.35f), plastique);
            Volant(interieur, new Vector3(-0.4f, H * 0.62f, L * 0.11f), new Vector3(65, 0, 0), 0.17f, plastique, plastique);
            Boite("Grille", interieur, new Vector3(0, H * 0.6f, -L * 0.1f), new Vector3(b.size.x * 0.8f, 0.5f, 0.02f), Lit("GrilleSeparation", new Color(0.1f, 0.1f, 0.1f), 0.5f, 0.8f));

            // « POLICE » sur les flancs et le capot.
            var bleu = new Color(0.06f, 0.12f, 0.42f);
            float flanc = Rayon(modele, racine, new Vector3(3f, H * 0.42f, -L * 0.05f), Vector3.left, 1.9f / 2f).x + 0.008f;
            Texte(racine, "POLICE", new Vector3(flanc, H * 0.42f, -L * 0.05f), Quaternion.Euler(0, -90, 0), new Vector2(1.8f, 0.45f), 1.3f, bleu);
            Texte(racine, "POLICE", new Vector3(-flanc, H * 0.42f, -L * 0.05f), Quaternion.Euler(0, 90, 0), new Vector2(1.8f, 0.45f), 1.3f, bleu);
            float capot = Rayon(modele, racine, new Vector3(0, 4f, L * 0.36f), Vector3.down, H * 0.6f).y + 0.008f;
            Texte(racine, "POLICE", new Vector3(0, capot, L * 0.36f), Quaternion.Euler(90, 180, 0), new Vector2(1.5f, 0.4f), 1.1f, bleu);

            // Rampe de gyrophares : optiques émissives sur la rampe du modèle (rouge côté +X, bleu côté −X) et deux lumières ponctuelles alternées.
            // La rampe du modèle est la partie la plus haute de la carrosserie (au-dessus du toit).
            var rampe = Sommet(modele, racine, 0.09f);
            float yRampe = rampe.max.y - 0.06f, zRampe = rampe.center.z;
            var lentilleRouge = Lit("GyrophareRouge", new Color(0.6f, 0.05f, 0.05f), 0.8f, 0f, new Color(1f, 0.05f, 0.05f));
            var lentilleBleue = Lit("GyrophareBleu", new Color(0.05f, 0.1f, 0.6f), 0.8f, 0f, new Color(0.05f, 0.15f, 1f));
            float demi = Mathf.Max(0.2f, rampe.size.x / 2f);
            var optique = new Vector3(demi + 0.02f, 0.14f, Mathf.Max(0.2f, rampe.size.z + 0.04f));
            var rouge = Boite("OptiqueRouge", racine, new Vector3(rampe.center.x - demi / 2f, yRampe, zRampe), optique, lentilleRouge, null, 0f, false);
            var bleue = Boite("OptiqueBleue", racine, new Vector3(rampe.center.x + demi / 2f, yRampe, zRampe), optique, lentilleBleue, null, 0f, false);
            var lumRouge = Lumiere("GyrophareRouge", racine, new Vector3(-demi / 2f, rampe.max.y + 0.2f, zRampe), new Color(1f, 0.12f, 0.08f), 0f, 18f);
            var lumBleue = Lumiere("GyrophareBleu", racine, new Vector3(demi / 2f, rampe.max.y + 0.2f, zRampe), new Color(0.15f, 0.3f, 1f), 0f, 18f);
            journal.Add($"  mesures police : boîte {b.center} {b.size}, rampe {rampe.center} {rampe.size}, flanc {flanc:0.00}, capot {capot:0.00}, optiques {rouge.transform.position} / {bleue.transform.position}");
            foreach (var mf in modele.GetComponentsInChildren<MeshFilter>()) journal.Add($"  nœud {mf.name} : {BoundsLocal(racine, mf.gameObject).center} {BoundsLocal(racine, mf.gameObject).size}");
            var gyro = racine.gameObject.AddComponent<PoliceBeacon>();
            gyro.Configure(null, rouge.GetComponent<Renderer>(), bleue.GetComponent<Renderer>());
            gyro.ConfigureLights(lumRouge, lumBleue, 30f, 0.9f);

            var col = racine.gameObject.AddComponent<BoxCollider>();
            col.center = b.center; col.size = b.size;
            foreach (var t in racine.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            journal.Add($"voiture de police : Kenney Car Kit police (CC0), {b.size.x:0.00} × {b.size.y:0.00} × {b.size.z:0.00} m, {vitres} triangles de vitres transparentes, intérieur, « POLICE » × 3, 2 gyrophares alternés (portée 18 m)");
        }

        private static Bounds BoundsLocal(Transform racine, GameObject go)
        {
            bool premier = true; var b = new Bounds();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var p = racine.InverseTransformPoint(mf.transform.TransformPoint(v));
                    if (premier) { b = new Bounds(p, Vector3.zero); premier = false; } else b.Encapsulate(p);
                }
            return b;
        }

        /// <summary>Point d'impact d'un rayon (repère de la racine) sur la carrosserie ; valeur par défaut si rien n'est touché.</summary>
        private static Vector3 Rayon(GameObject modele, Transform racine, Vector3 origine, Vector3 direction, float defaut)
        {
            var temp = new List<MeshCollider>();
            foreach (var mf in modele.GetComponentsInChildren<MeshFilter>().Where(f => f.name.ToLowerInvariant().Contains("body")))
            { var c = mf.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = mf.sharedMesh; temp.Add(c); }
            Physics.SyncTransforms();
            Vector3 o = racine.TransformPoint(origine), d = racine.TransformDirection(direction);
            Vector3 res;
            bool touche = false;
            res = origine + direction * 10f;
            foreach (var h in Physics.RaycastAll(o, d, 10f).OrderBy(h => h.distance))
                if (temp.Contains(h.collider as MeshCollider)) { res = racine.InverseTransformPoint(h.point); touche = true; break; }
            foreach (var c in temp) Object.DestroyImmediate(c);
            if (!touche) { journal.Add($"  ⚠ rayon {origine} → {direction} : rien touché, valeur par défaut {defaut:0.00}"); res = new Vector3(defaut, defaut, defaut); }
            return res;
        }

        /// <summary>Boîte englobante (repère de la racine) des sommets de la carrosserie à moins de « marge » du point le plus haut.</summary>
        private static Bounds Sommet(GameObject modele, Transform racine, float marge)
        {
            var pts = modele.GetComponentsInChildren<MeshFilter>().Where(f => f.name.ToLowerInvariant().Contains("body"))
                .SelectMany(mf => mf.sharedMesh.vertices.Select(v => racine.InverseTransformPoint(mf.transform.TransformPoint(v)))).ToList();
            float haut = pts.Max(p => p.y);
            var sel = pts.Where(p => p.y > haut - marge).ToList();
            var b = new Bounds(sel[0], Vector3.zero);
            foreach (var p in sel) b.Encapsulate(p);
            return b;
        }




        /// <summary>Copie du maillage de carrosserie avec deux sous-maillages : carrosserie, et vitres (case 0,0 de la palette).</summary>
        private static Mesh SeparerVitres(Mesh src, out int nbVitres)
        {
            string chemin = $"{DossierMaillages}/Police_Carrosserie.asset";
            var mesh = Object.Instantiate(src);
            mesh.name = "Police_Carrosserie";
            var uv = mesh.uv;
            var tous = Enumerable.Range(0, mesh.subMeshCount).SelectMany(s => mesh.GetTriangles(s)).ToArray();
            var corps = new List<int>(); var vitres = new List<int>();
            for (int i = 0; i < tous.Length; i += 3)
            {
                Vector2 c = (uv[tous[i]] + uv[tous[i + 1]] + uv[tous[i + 2]]) / 3f;
                ((int)(c.x * 8) == 0 && (int)(c.y * 4) == 0 ? vitres : corps).AddRange(new[] { tous[i], tous[i + 1], tous[i + 2] });
            }
            mesh.subMeshCount = 2;
            mesh.SetTriangles(corps, 0);
            mesh.SetTriangles(vitres, 1);
            nbVitres = vitres.Count / 3;
            var ancien = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
            if (ancien != null) AssetDatabase.DeleteAsset(chemin);
            AssetDatabase.CreateAsset(mesh, chemin);
            return mesh;
        }

        // ================================================================== Vestibule (hall de l'enquête derrière la porte)

        private static void Vestibule(Scene intro)
        {
            var interieur = Trouver(setFacade, "Interior");
            if (interieur != null) Object.DestroyImmediate(interieur.gameObject);
            // Le trottoir s'arrête au fond de la façade (sinon il traverserait le sol du hall).
            var trottoir = Trouver(setFacade, "Sidewalk");
            if (trottoir != null)
            {
                trottoir.position = F + new Vector3(0, -0.05f, 1.5f);
                var s = trottoir.localScale; trottoir.localScale = new Vector3(s.x, s.y, 7f);
            }

            var racine = Groupe("Vestibule", setFacade);
            racine.position = DecalageHall;
            var enquete = EditorSceneManager.OpenScene(SceneEnquete, OpenSceneMode.Additive);
            var zone = new Bounds(new Vector3(0, 1.5f, 4f), new Vector3(12.6f, 3.6f, 8.6f));
            int copies = 0, cuits = 0, lumieres = 0; long tris = 0;
            try
            {
                var rendus = enquete.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(false));
                foreach (var r in rendus)
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy || r.GetComponent<TMP_Text>() != null) continue;
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    var bb = r.bounds;
                    if (!zone.Contains(bb.center) || bb.size.x > 12.8f || bb.size.z > 8.8f || Chemin(r.transform).Contains("door_main")) continue;
                    // Vu seulement par la porte : ni petits objets (livres, bibelots, vases, tiroirs), ni modèles lourds.
                    if (Mathf.Max(bb.size.x, bb.size.y, bb.size.z) < 0.6f || mf.sharedMesh.GetIndexCount(0) / 3 > 12000) continue;

                    var go = new GameObject(r.name);
                    go.transform.SetParent(racine, false);
                    var m = Matrix4x4.Translate(DecalageHall) * r.localToWorldMatrix;
                    go.transform.SetPositionAndRotation(m.GetColumn(3), m.rotation);
                    go.transform.localScale = m.lossyScale;
                    Mesh maillage = mf.sharedMesh;
                    // Matrice avec cisaillement (parents tournés et étirés) : le maillage est « cuit » à sa pose exacte.
                    if (!Proche(go.transform.localToWorldMatrix, m))
                    {
                        maillage = Cuire(mf.sharedMesh, Matrix4x4.Translate(DecalageHall) * r.localToWorldMatrix, $"Vestibule_{cuits}");
                        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                        go.transform.localScale = Vector3.one;
                        go.transform.SetParent(racine, true);
                        cuits++;
                    }
                    go.AddComponent<MeshFilter>().sharedMesh = maillage;
                    var nr = go.AddComponent<MeshRenderer>();
                    nr.sharedMaterials = r.sharedMaterials;
                    nr.shadowCastingMode = r.shadowCastingMode;
                    nr.receiveShadows = r.receiveShadows;
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                    tris += maillage.triangles.Length / 3;
                    copies++;
                }
                foreach (var l in enquete.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Light>(false)))
                {
                    if (!l.enabled || l.type == LightType.Directional || !zone.Contains(l.transform.position)) continue;
                    var nl = Lumiere("Vestibule_" + l.name, racine, Vector3.zero, l.color, l.intensity, l.range);
                    nl.transform.position = DecalageHall + l.transform.position;
                    nl.transform.rotation = l.transform.rotation;
                    nl.type = l.type; nl.spotAngle = l.spotAngle;
                    lumieres++;
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(enquete, true);
            }
            SceneManager.SetActiveScene(intro);
            journal.Add($"vestibule : hall de la scène Investigation recopié derrière la porte ({copies} objets dont {cuits} cuits, {tris:N0} triangles, {lumieres} lumières)");
        }

        private static string Chemin(Transform t) => t.parent == null ? t.name : Chemin(t.parent) + "/" + t.name;

        private static bool Proche(Matrix4x4 a, Matrix4x4 b)
        {
            for (int i = 0; i < 16; i++) if (Mathf.Abs(a[i] - b[i]) > 1e-3f * Mathf.Max(1f, Mathf.Abs(b[i]))) return false;
            return true;
        }

        private static Mesh Cuire(Mesh src, Matrix4x4 m, string nom)
        {
            string chemin = $"{DossierMaillages}/{nom}.asset";
            var mesh = new Mesh { name = nom, indexFormat = src.indexFormat };
            mesh.CombineMeshes(Enumerable.Range(0, src.subMeshCount).Select(s => new CombineInstance { mesh = src, subMeshIndex = s, transform = m }).ToArray(), false, true);
            if (AssetDatabase.LoadAssetAtPath<Mesh>(chemin) != null) AssetDatabase.DeleteAsset(chemin);
            AssetDatabase.CreateAsset(mesh, chemin);
            return mesh;
        }

        // ================================================================== Vérification

        private static bool Verifier(Scene scene)
        {
            bool ok = true;
            void Test(bool condition, string message)
            {
                journal.Add($"{(condition ? "✓" : "✗")} {message}");
                ok &= condition;
            }
            var objets = scene.GetRootGameObjects();
            T[] Tous<T>() where T : Component => objets.SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();
            Test(Tous<IntroDirector>().Length == 1, "IntroDirector présent");
            Test(Tous<WindshieldRain>().Length == 1, "gouttes sur le pare-brise");
            Test(Tous<SceneSky>().Length == 1 && RenderSettings.skybox != null, "ciel HDRI");
            Test(Tous<Transform>().Count(t => t.name.StartsWith("Immeuble_")) == 20, "20 immeubles Kenney le long de la route");
            var gyro = Tous<PoliceBeacon>();
            Test(gyro.Length == 1, "un gyrophare (voiture de police)");
            Test(Tous<TextMeshPro>().Count(t => t.text == "POLICE") == 3, "« POLICE » sur les flancs et le capot");
            Test(Tous<Transform>().Any(t => t.name == "Vestibule" && t.childCount > 20), "vestibule derrière la porte");
            Test(Tous<Transform>().All(t => t.name != "Interior"), "fond noir de la porte retiré");
            Test(Tous<IntroInteractable>().Any(i => i.name == "Panel"), "porte d'entrée conservée");
            int roses = Tous<Renderer>().SelectMany(r => r.sharedMaterials).Count(m => m == null || m.shader == null || !m.shader.isSupported || m.shader.name == "Hidden/InternalErrorShader");
            Test(roses == 0, $"matériaux manquants ou roses : {roses}");
            return ok;
        }
    }
}
