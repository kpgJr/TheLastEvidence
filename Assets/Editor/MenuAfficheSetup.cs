using System;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using Object = UnityEngine.Object;

namespace LastEvidence.EditorTools
{
    /// <summary>
    /// Mission « menu affiche », exécutable en ligne de commande :
    ///   Unity.exe -batchmode -nographics -quit -projectPath . -executeMethod LastEvidence.EditorTools.MenuAfficheSetup.AppliquerTout
    /// ou par le menu « The Last Evidence ▸ Menu ▸ Appliquer le menu affiche ».
    ///  1. réglages audio (AudioSetup3D) et import des pas (mono, 3D) ;
    ///  2. import de l'affiche et de son matériau ;
    ///  3. Font Assets TextMeshPro des polices Caveat et Playfair Display (licence OFL) ;
    ///  4. décor de la scène MainMenu reconstruit par l'API (EditorSceneManager), jamais à la main.
    /// Peut être relancé sans risque.
    /// </summary>
    public static class MenuAfficheSetup
    {
        private const string CheminPas = "Assets/_Project/Resources/Audio/footsteps.wav";
        private const string CheminAffiche = "Assets/UI/Affiche/Affiche.png";
        private const string CheminMateriauAffiche = "Assets/UI/Affiche/M_Affiche.mat";
        private const string DossierPolices = "Assets/_Project/UI/Fonts";
        private const string DossierFontAssets = "Assets/_Project/Resources/Fonts";
        private const string SceneMenu = "Assets/_Project/Scenes/MainMenu.unity";

        private const string Caracteres =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
            "àâäçéèêëîïôöùûüÿœæÀÂÄÇÉÈÊËÎÏÔÖÙÛÜŸŒÆ«»’‘“”…–—°€ ";

        [MenuItem("The Last Evidence/Menu/Appliquer le menu affiche")]
        public static void AppliquerTout()
        {
            bool ok = true;
            AudioSetup3D.AppliquerTout();
            ok &= ReglerPas();
            ok &= ReglerAffiche();
            ok &= CreerPolice("Caveat", "Caveat SDF");
            ok &= CreerPolice("PlayfairDisplay", "PlayfairDisplay SDF");
            AssetDatabase.SaveAssets();
            ok &= ReconstruireMenu();
            ok &= Verifier();
            Debug.Log(ok ? "[MenuAfficheSetup] TERMINÉ SANS ERREUR" : "[MenuAfficheSetup] TERMINÉ AVEC DES ERREURS (voir ci-dessus)");
            if (Application.isBatchMode && !ok) EditorApplication.Exit(1);
        }

        // ------------------------------------------------------------------ Pas

        private static bool ReglerPas()
        {
            if (!(AssetImporter.GetAtPath(CheminPas) is AudioImporter imp)) { Debug.LogError($"[MenuAfficheSetup] Introuvable : {CheminPas}"); return false; }
            // Principe 7 : source 3D = point unique → mono. Clip court, joué souvent → décompressé au chargement.
            imp.forceToMono = true;
            var s = imp.defaultSampleSettings;
            s.loadType = AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.7f;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            imp.defaultSampleSettings = s;
            imp.SaveAndReimport();
            Debug.Log($"[MenuAfficheSetup] Import réglé : {CheminPas} (mono, décompressé au chargement)");
            return true;
        }

        // ------------------------------------------------------------------ Affiche

        private static bool ReglerAffiche()
        {
            if (!(AssetImporter.GetAtPath(CheminAffiche) is TextureImporter ti)) { Debug.LogError($"[MenuAfficheSetup] Introuvable : {CheminAffiche}"); return false; }
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.mipmapEnabled = true;
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(CheminAffiche);

            var mat = AssetDatabase.LoadAssetAtPath<Material>(CheminMateriauAffiche);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, CheminMateriauAffiche);
            }
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.15f);
            // Légère émission : l'affiche reste lisible dans la pièce très sombre.
            mat.EnableKeyword("_EMISSION");
            mat.SetTexture("_EmissionMap", tex);
            mat.SetColor("_EmissionColor", new Color(0.35f, 0.35f, 0.35f));
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(mat);
            Debug.Log($"[MenuAfficheSetup] Affiche importée et matériau prêt : {CheminMateriauAffiche}");
            return true;
        }

        // ------------------------------------------------------------------ Polices

        private static bool CreerPolice(string fichier, string nomAsset)
        {
            string chemin = $"{DossierFontAssets}/{nomAsset}.asset";
            var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(chemin);
            if (fa == null)
            {
                var font = AssetDatabase.LoadAssetAtPath<Font>($"{DossierPolices}/{fichier}.ttf");
                if (font == null) { Debug.LogError($"[MenuAfficheSetup] Police introuvable : {DossierPolices}/{fichier}.ttf"); return false; }
                fa = TMP_FontAsset.CreateFontAsset(font, 64, 8, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, false);
                if (fa == null) { Debug.LogError($"[MenuAfficheSetup] Création du Font Asset impossible : {fichier}"); return false; }
                fa.name = nomAsset;
                AssetDatabase.CreateAsset(fa, chemin);
                fa.material.name = nomAsset + " Material";
                AssetDatabase.AddObjectToAsset(fa.material, fa);
                foreach (var tex in fa.atlasTextures)
                {
                    tex.name = nomAsset + " Atlas";
                    AssetDatabase.AddObjectToAsset(tex, fa);
                }
                Debug.Log($"[MenuAfficheSetup] Font Asset créé : {chemin}");
            }
            else Debug.Log($"[MenuAfficheSetup] Font Asset existant réutilisé : {chemin}");

            fa.TryAddCharacters(Caracteres, out string manquants);
            if (!string.IsNullOrEmpty(manquants)) Debug.Log($"[MenuAfficheSetup] {nomAsset} : caractères absents de la police : {manquants}");
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            return true;
        }

        // ------------------------------------------------------------------ Scène MainMenu

        private static bool ReconstruireMenu()
        {
            try
            {
                var factory = Type.GetType("LastEvidence.EditorTools.SceneFactory, LastEvidence.Editor");
                if (factory == null) throw new Exception("SceneFactory (assembly LastEvidence.Editor) introuvable.");
                var construire = factory.GetMethod("BuildMenuAffiche", BindingFlags.Public | BindingFlags.Static);
                var spawn = (Vector3)factory.GetField("MenuSpawn", BindingFlags.Public | BindingFlags.Static).GetValue(null);

                var scene = EditorSceneManager.OpenScene(SceneMenu, OpenSceneMode.Single);
                // Seul le décor est remplacé : Systems, UI, Global Volume et PlayerSpawn sont conservés.
                foreach (var racine in scene.GetRootGameObjects().Where(g => g.name == "Environment"))
                    Object.DestroyImmediate(racine);
                var env = new GameObject("Environment");
                construire.Invoke(null, new object[] { env.transform });
                // Bureau du détective du mode histoire (modèles, objets interactifs) : DecorAssets.Preparer doit avoir été lancé.
                DecorMenu.Amenager(env.transform);

                var joueur = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "PlayerSpawn");
                if (joueur == null) throw new Exception("PlayerSpawn introuvable dans MainMenu.");
                joueur.transform.SetPositionAndRotation(spawn, Quaternion.identity);

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Échec de la sauvegarde de MainMenu.");
                Debug.Log("[MenuAfficheSetup] Scène MainMenu : décor de l'affiche, tableau d'enquête et séquence titre en place.");
                return true;
            }
            catch (Exception e)
            {
                var inner = e is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : e;
                Debug.LogError($"[MenuAfficheSetup] Reconstruction du menu impossible : {inner}");
                return false;
            }
        }

        // ------------------------------------------------------------------ Vérification

        private static bool Verifier()
        {
            bool ok = true;
            void Test(bool condition, string message)
            {
                Debug.Log($"[MenuAfficheSetup] {(condition ? "OK" : "ÉCHEC")} {message}");
                ok &= condition;
            }

            var pas = Resources.Load<AudioClip>("Audio/footsteps");
            Test(pas != null && pas.channels == 1, pas != null ? $"pas : {pas.length:0.0} s, {pas.channels} canal, {pas.frequency} Hz" : "pas introuvables");
            var menu = Resources.Load<AudioClip>("Audio/Menu_and_pause");
            Test(menu != null && menu.channels == 1, "Menu_and_pause en mono (3D depuis le tableau)");
            Test(Resources.Load<TMP_FontAsset>("Fonts/Caveat SDF") != null, "police Caveat SDF");
            Test(Resources.Load<TMP_FontAsset>("Fonts/PlayfairDisplay SDF") != null, "police PlayfairDisplay SDF");

            var scene = EditorSceneManager.OpenScene(SceneMenu, OpenSceneMode.Single);
            var objets = scene.GetRootGameObjects();
            Test(objets.SelectMany(g => g.GetComponentsInChildren<PostItMenu>(true)).Count() == 1, "un tableau PostItMenu dans MainMenu");
            var seq = objets.SelectMany(g => g.GetComponentsInChildren<TitleSequence>(true)).FirstOrDefault();
            Test(seq != null && new SerializedObject(seq).FindProperty("tableau").objectReferenceValue != null, "TitleSequence relié au tableau");
            Test(objets.Any(g => g.GetComponentInChildren<MainMenuUI>(true) != null), "MainMenuUI conservé");
            Test(objets.Any(g => g.GetComponentInChildren<PlayerRigBootstrap>(true) != null), "PlayerSpawn conservé");
            Test(objets.SelectMany(g => g.GetComponentsInChildren<DetectiveOffice>(true)).Count() == 1, "bureau du mode histoire (DetectiveOffice)");
            Test(objets.SelectMany(g => g.GetComponentsInChildren<WallPhone>(true)).Count() == 1, "téléphone mural");
            Test(objets.SelectMany(g => g.GetComponentsInChildren<GrabbableObject>(true)).Count() >= 10, "objets saisissables");
            Test(EditorBuildSettings.scenes.Select(s => s.path).SequenceEqual(new[]
            {
                "Assets/_Project/Scenes/MainMenu.unity", "Assets/_Project/Scenes/Intro.unity",
                "Assets/_Project/Scenes/Investigation.unity", "Assets/_Project/Scenes/Ending.unity"
            }), "Build Settings inchangés");
            return ok;
        }
    }
}
