using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LastEvidence.EditorTools
{
    /// <summary>
    /// Captures de contrôle (batchmode SANS -nographics) :
    ///   -executeMethod LastEvidence.EditorTools.DecorCaptures.Prefabs   → Captures/Prefabs/*.png (chaque prefab, vu de face et de dos)
    ///   -executeMethod LastEvidence.EditorTools.DecorCaptures.Pieces    → Captures/&lt;Avant|Apres&gt;/*.png (à 1,60 m dans chaque pièce)
    /// </summary>
    public static class DecorCaptures
    {
        private const int L = 960, H = 720;

        public static void Prefabs()
        {
            Directory.CreateDirectory("Captures/Prefabs");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.45f);
            var soleil = new GameObject("Soleil").AddComponent<Light>();
            soleil.type = LightType.Directional; soleil.intensity = 1.6f;
            soleil.transform.rotation = Quaternion.Euler(40, 150, 0);
            var sol = GameObject.CreatePrimitive(PrimitiveType.Plane); sol.transform.localScale = Vector3.one * 2;
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.2f, 0.22f, 0.25f);
            cam.fieldOfView = 40;

            foreach (var chemin in Directory.GetFiles(DecorAssets.DossierPrefabs, "*.prefab"))
            {
                var p = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(chemin.Replace('\\', '/')));
                var b = DecorAssets.BoundsDe(p);
                float d = b.extents.magnitude / Mathf.Tan(20 * Mathf.Deg2Rad) * 1.15f;
                var face = Rendu(cam, b.center, new Vector3(0.35f, 0.3f, -1f).normalized, d);
                var dos = Rendu(cam, b.center, new Vector3(-0.35f, 0.3f, 1f).normalized, d);
                var img = new Texture2D(L * 2, H, TextureFormat.RGB24, false);
                img.SetPixels(0, 0, L, H, face.GetPixels()); img.SetPixels(L, 0, L, H, dos.GetPixels()); img.Apply();
                File.WriteAllBytes($"Captures/Prefabs/{Path.GetFileNameWithoutExtension(chemin)}.png", img.EncodeToPNG());
                Object.DestroyImmediate(face); Object.DestroyImmediate(dos); Object.DestroyImmediate(img);
                Object.DestroyImmediate(p);
            }
            Debug.Log("[DecorCaptures] Prefabs capturés.");
        }

        /// <summary>Vue « de face » = depuis −Z (la face avant du prefab doit pointer vers −Z) ; à droite, la vue de dos.</summary>
        private static Texture2D Rendu(Camera cam, Vector3 cible, Vector3 direction, float distance)
        {
            cam.transform.position = cible + direction * distance;
            cam.transform.LookAt(cible);
            cam.nearClipPlane = 0.01f;
            return Photo(cam);
        }

        public static Texture2D Photo(Camera cam)
        {
            var rt = RenderTexture.GetTemporary(L, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(L, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, L, H), 0, 0); tex.Apply();
            RenderTexture.active = null; cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            return tex;
        }

        // ------------------------------------------------------------------ Pièces

        /// <summary>Points de vue à hauteur d'yeux (1,60 m) : position, direction regardée (cible).</summary>
        public static readonly (string nom, Vector3 pos, Vector3 cible)[] Vues =
        {
            ("Porche", new Vector3(-1.0f, 1.6f, -2.2f), new Vector3(1.2f, 1.4f, 0f)),
            ("Hall_1", new Vector3(0, 1.6f, 0.8f), new Vector3(-2f, 1.0f, 7f)),
            ("Hall_2", new Vector3(-1f, 1.6f, 4f), new Vector3(6f, 1.0f, 3f)),
            ("Hall_3", new Vector3(3f, 1.6f, 1.5f), new Vector3(-6f, 1.2f, 5f)),
            ("Bureau_1", new Vector3(-3f, 1.6f, 9.0f), new Vector3(-3f, 0.9f, 15f)),
            ("Bureau_2", new Vector3(-1f, 1.6f, 12.5f), new Vector3(-6f, 1.0f, 11f)),
            ("Bureau_3", new Vector3(-5f, 1.6f, 9.0f), new Vector3(-1f, 0.8f, 15f)),
            ("Archives_1", new Vector3(0.8f, 1.6f, 12f), new Vector3(4f, 1.0f, 16f)),
            ("Archives_2", new Vector3(3f, 1.6f, 14.5f), new Vector3(3f, 0.9f, 8f)),
            ("Archives_3", new Vector3(1f, 1.6f, 9.0f), new Vector3(6f, 0.8f, 13f)),
            ("Surveillance_1", new Vector3(7f, 1.6f, 12f), new Vector3(12f, 1.1f, 12f)),
            ("Surveillance_2", new Vector3(10.5f, 1.6f, 14f), new Vector3(7f, 1.0f, 8.5f)),
            ("Secrete_1", new Vector3(9f, 1.6f, 16.8f), new Vector3(9f, 1.2f, 22f)),
            ("Secrete_2", new Vector3(10.5f, 1.6f, 20.5f), new Vector3(6.5f, 0.8f, 17.5f)),
            // Vues rapprochées : meubles qui portent des indices, objets interactifs habillés.
            ("Zoom_Bureau", new Vector3(-3f, 1.45f, 12.2f), new Vector3(-3f, 0.8f, 13.7f)),
            ("Zoom_Lampe", new Vector3(-1.4f, 1.4f, 12.8f), new Vector3(-2.2f, 1.0f, 13.9f)),
            ("Zoom_Bibliotheque", new Vector3(-4.2f, 1.5f, 11.2f), new Vector3(-5.6f, 1.2f, 10.6f)),
            ("Zoom_Accueil", new Vector3(-3f, 1.45f, 3.5f), new Vector3(-3f, 0.8f, 5.2f)),
            ("Zoom_Teles", new Vector3(10.0f, 1.45f, 12f), new Vector3(11.6f, 1.2f, 12f)),
            ("Zoom_Fusibles", new Vector3(7f, 1.5f, 9.3f), new Vector3(7f, 1.4f, 8.1f)),
            ("Zoom_Rayonnage", new Vector3(1.8f, 1.5f, 10.2f), new Vector3(0.3f, 1.0f, 9.15f)),
            ("Zoom_Classeurs", new Vector3(3f, 1.5f, 13.2f), new Vector3(3f, 0.8f, 15.5f)),
            ("Zoom_ChaisesSurveillance", new Vector3(9.2f, 2.4f, 10.6f), new Vector3(10.5f, 0.3f, 11.8f)),
            ("Zoom_ChaiseVictor", new Vector3(-1.6f, 1.7f, 15.6f), new Vector3(-3f, 0.5f, 14.3f)),
        };

        /// <summary>Vues du salon (scène 1) : entrée, salon, salle à manger, mur nord, plafond.</summary>
        public static readonly (string nom, Vector3 pos, Vector3 cible)[] VuesSalon =
        {
            ("Salon_Entree", new Vector3(0, 1.6f, 0.6f), new Vector3(0f, 1.3f, 7f)),
            ("Salon_Est", new Vector3(-1.5f, 1.6f, 4.5f), new Vector3(5.9f, 1.2f, 2.5f)),
            ("Salon_Ouest", new Vector3(2f, 1.6f, 4f), new Vector3(-5.9f, 1.2f, 2f)),
            ("Salon_Nord", new Vector3(1f, 1.6f, 1.2f), new Vector3(1f, 1.4f, 7.9f)),
            ("Salon_Sud", new Vector3(0f, 1.6f, 6.5f), new Vector3(-1f, 1.3f, 0f)),
            ("Salon_Lustre", new Vector3(-2.2f, 1.5f, 2.2f), new Vector3(0f, 2.4f, 3.8f)),
            ("Zoom_TableauSud", new Vector3(-3f, 1.6f, 1.3f), new Vector3(-3f, 1.6f, 0.1f)),
            ("Zoom_Tele", new Vector3(3.9f, 1.2f, 2.4f), new Vector3(3.9f, 0.6f, 0.3f)),
            ("Zoom_Horloge", new Vector3(2.8f, 1.8f, 7.35f), new Vector3(2.8f, 1.8f, 7.9f)),
            ("Zoom_Commode", new Vector3(-3f, 1.3f, 3.4f), new Vector3(-3f, 0.7f, 5.2f)),
            ("Zoom_FenetreEst", new Vector3(4.2f, 1.65f, 4.6f), new Vector3(6.2f, 1.55f, 5.6f)),
            ("Zoom_FenetreOuest", new Vector3(-4.3f, 1.65f, 5.6f), new Vector3(-6.2f, 1.55f, 6.4f)),
            ("Zoom_Camera", new Vector3(3.6f, 1.9f, 5.2f), new Vector3(5.6f, 2.55f, 7.45f)),
            ("Zoom_Bibliotheque", new Vector3(-0.3f, 1.5f, 5.9f), new Vector3(-0.3f, 1.0f, 7.9f)),
            ("Zoom_SalleAManger", new Vector3(-1.0f, 1.7f, 4.0f), new Vector3(-2.8f, 0.6f, 2.2f)),
        };

        public static void Salon()
        {
            Directory.CreateDirectory("Captures/Salon");
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Investigation.unity", OpenSceneMode.Single);
            var cam = new GameObject("CamCapture").AddComponent<Camera>();
            cam.fieldOfView = 80; cam.nearClipPlane = 0.05f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            foreach (var v in VuesSalon)
            {
                cam.transform.position = v.pos;
                cam.transform.LookAt(v.cible);
                var t = Photo(cam);
                File.WriteAllBytes($"Captures/Salon/{v.nom}.png", t.EncodeToPNG());
                Object.DestroyImmediate(t);
            }
            Object.DestroyImmediate(cam.gameObject);
        }

        /// <summary>Bureau de Victor : photos (mur, bureau), tiroirs ; une vue avec le tiroir de la note ouvert (scène non enregistrée).</summary>
        public static void BureauVictor()
        {
            Directory.CreateDirectory("Captures/BureauVictor");
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Investigation.unity", OpenSceneMode.Single);
            var cam = new GameObject("CamCapture").AddComponent<Camera>();
            cam.fieldOfView = 70; cam.nearClipPlane = 0.02f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            void Vue(string nom, Vector3 pos, Vector3 cible)
            {
                cam.transform.position = pos; cam.transform.LookAt(cible);
                var t = Photo(cam);
                File.WriteAllBytes($"Captures/BureauVictor/{nom}.png", t.EncodeToPNG());
                Object.DestroyImmediate(t);
            }
            Vue("Mur_Ouest", new Vector3(-2.2f, 1.6f, 12.0f), new Vector3(-5.9f, 1.3f, 11.6f));
            Vue("Photo_Famille", new Vector3(-5.0f, 1.55f, 12.0f), new Vector3(-5.9f, 1.55f, 11.99f));
            Vue("Photo_Chien", new Vector3(-3.75f, 1.05f, 13.25f), new Vector3(-3.75f, 0.86f, 13.8f));
            Vue("Bureau_Face", new Vector3(-3f, 1.45f, 11.9f), new Vector3(-3f, 0.6f, 13.6f));
            var tiroir = GameObject.Find("Drawer_office_desk");
            if (tiroir != null)
            {
                tiroir.transform.position += new Vector3(0, 0, -0.3f);
                Vue("Tiroir_Note_Ouvert", new Vector3(-2.3f, 1.35f, 12.45f), new Vector3(-2.4f, 0.6f, 12.95f));
            }
            Object.DestroyImmediate(cam.gameObject);
        }

        public static void PiecesAvant() => Pieces("Avant");
        public static void PiecesApres() => Pieces("Apres");

        /// <summary>Chaîne complète : préparation des assets, aménagement de la scène, captures des prefabs et des pièces (après).</summary>
        public static void Tout()
        {
            DecorAssets.Preparer();
            Prefabs();
            DecorScene.Amenager();
            Pieces("Apres");
        }

        public static void Pieces(string dossier)
        {
            Directory.CreateDirectory($"Captures/{dossier}");
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Investigation.unity", OpenSceneMode.Single);
            // Les écrans et lumières pilotés par le jeu restent dans leur état initial (courant coupé en surveillance).
            var cam = new GameObject("CamCapture").AddComponent<Camera>();
            cam.fieldOfView = 80; cam.nearClipPlane = 0.05f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            foreach (var v in Vues)
            {
                cam.transform.position = v.pos;
                cam.transform.LookAt(v.cible);
                var t = Photo(cam);
                File.WriteAllBytes($"Captures/{dossier}/{v.nom}.png", t.EncodeToPNG());
                Object.DestroyImmediate(t);
            }
            Object.DestroyImmediate(cam.gameObject);
            Debug.Log($"[DecorCaptures] {Vues.Length} vues dans Captures/{dossier}.");
        }
    }
}
