using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LastEvidence.EditorTools
{
    /// <summary>
    /// Optimisation pour le Meta Quest 3, en ligne de commande :
    ///   Unity -batchmode -quit -projectPath . -executeMethod LastEvidence.EditorTools.OptimisationQuest.Auditer -etiquette avant
    ///   Unity -batchmode -quit -projectPath . -executeMethod LastEvidence.EditorTools.OptimisationQuest.Appliquer
    ///   Unity -batchmode -quit -projectPath . -executeMethod LastEvidence.EditorTools.OptimisationQuest.ConstruireApk -etiquette apres
    /// Auditer : textures, maillages, colliders, lumières et batching statique des scènes du build (Tools/optimisation_audit_*.txt).
    /// Appliquer : réglages d'import Android (ASTC, 2048 px au plus, 1024 pour les petits objets, sans copie CPU) et des modèles
    /// (compression de maillage). Les colliders et lumières sont réglés par les générateurs de scènes (DecorMenu, DecorIntro).
    /// ConstruireApk : APK de développement et répartition de sa taille par type d'asset (Tools/optimisation_build_*.txt).
    /// </summary>
    public static class OptimisationQuest
    {
        private const string DossierBuild = "Builds/Android";

        private static string Etiquette()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-etiquette");
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : "courant";
        }

        private static string[] ScenesDuBuild() => EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();

        // ================================================================== Audit

        [MenuItem("The Last Evidence/Optimisation/Auditer")]
        public static void Auditer()
        {
            var l = new List<string> { $"# Audit Quest ({Etiquette()}), {DateTime.Now:yyyy-MM-dd HH:mm}", "" };
            foreach (var chemin in ScenesDuBuild()) AuditerScene(chemin, l);
            AuditerTextures(l);
            AuditerModeles(l);
            var urp = GraphicsSettings.defaultRenderPipeline;
            l.Add("");
            l.Add($"Pipeline : {(urp != null ? urp.name : "aucun")} ; batching statique Android : {BatchingStatique()}");
            Directory.CreateDirectory("Tools");
            File.WriteAllLines($"Tools/optimisation_audit_{Etiquette()}.txt", l);
            Debug.Log("[Optimisation] " + string.Join("\n", l.Take(80)));
        }

        private static string BatchingStatique()
        {
            var m = typeof(PlayerSettings).GetMethod("GetBatchingForPlatform", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            if (m == null) return "inconnu";
            var p = new object[] { BuildTarget.Android, 0, 0 };
            m.Invoke(null, p);
            return $"statique {((int)p[1] == 1 ? "oui" : "non")}, dynamique {((int)p[2] == 1 ? "oui" : "non")}";
        }

        private static void AuditerScene(string chemin, List<string> l)
        {
            var scene = EditorSceneManager.OpenScene(chemin, OpenSceneMode.Single);
            var racines = scene.GetRootGameObjects();
            var rendus = racines.SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)).Where(r => r.gameObject.activeInHierarchy && r.enabled).ToList();
            long tris = rendus.Select(r => r.GetComponent<MeshFilter>()).Where(f => f != null && f.sharedMesh != null)
                .Sum(f => (long)f.sharedMesh.triangles.Length / 3);
            int statiques = rendus.Count(r => GameObjectUtility.AreStaticEditorFlagsSet(r.gameObject, StaticEditorFlags.BatchingStatic));
            var colliders = racines.SelectMany(g => g.GetComponentsInChildren<Collider>(true)).ToList();
            var maillages = colliders.OfType<MeshCollider>().ToList();
            var lumieres = racines.SelectMany(g => g.GetComponentsInChildren<Light>(true)).Where(x => x.enabled && x.gameObject.activeInHierarchy && x.lightmapBakeType != LightmapBakeType.Baked).ToList();
            var toutes = racines.SelectMany(g => g.GetComponentsInChildren<Light>(true)).Where(x => x.enabled).ToList();
            int materiaux = rendus.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().Count();
            l.Add($"## {Path.GetFileNameWithoutExtension(chemin)}");
            l.Add($"- rendus actifs : {rendus.Count} ({statiques} en batching statique), triangles : {tris:N0}, matériaux distincts : {materiaux}");
            l.Add($"- colliders : {colliders.Count} dont {maillages.Count} MeshCollider ({maillages.Count(m => !m.convex)} non convexes)" +
                  (maillages.Count > 0 ? " : " + string.Join(", ", maillages.Select(m => m.name).Distinct().Take(12)) : ""));
            l.Add($"- lumières temps réel actives au chargement : {lumieres.Count} (avec ombres : {lumieres.Count(x => x.shadows != LightShadows.None)}" +
                  $"{(lumieres.Any(x => x.shadows != LightShadows.None) ? " : " + string.Join(", ", lumieres.Where(x => x.shadows != LightShadows.None).Select(x => x.name)) : "")}) ; " +
                  $"dans la scène, décors inactifs compris : {toutes.Count}");
            l.Add("");
        }

        private static void AuditerTextures(List<string> l)
        {
            var textures = AssetDatabase.GetDependencies(ScenesDuBuild(), true)
                .Where(p => AssetImporter.GetAtPath(p) is TextureImporter).ToList();
            long source = 0, estime = 0; int lisibles = 0, sansCompression = 0, plus2048 = 0;
            var lignes = new List<(long, string)>();
            foreach (var p in textures)
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                long octets = new FileInfo(p).Length;
                source += octets;
                var android = ti.GetPlatformTextureSettings("Android");
                int max = android.overridden ? android.maxTextureSize : ti.maxTextureSize;
                ti.GetSourceTextureWidthAndHeight(out int w, out int h);
                float k = Mathf.Min(1f, max / (float)Mathf.Max(w, h));
                int lw = Mathf.Max(1, Mathf.RoundToInt(w * k)), lh = Mathf.Max(1, Mathf.RoundToInt(h * k));
                var format = android.overridden ? android.format : TextureImporterFormat.Automatic;
                float bpp = Bpp(format, ti);
                long memoire = (long)(lw * (long)lh * bpp / 8f * (ti.mipmapEnabled ? 4f / 3f : 1f));
                if (ti.isReadable) { memoire *= 2; lisibles++; }
                estime += memoire;
                if (ti.textureCompression == TextureImporterCompression.Uncompressed && !android.overridden) sansCompression++;
                if (Mathf.Max(lw, lh) > 2048) plus2048++;
                lignes.Add((memoire, $"  {memoire / 1048576f,7:0.00} Mo  {lw}×{lh}  {(android.overridden ? android.format.ToString() : "auto")}{(ti.isReadable ? " lisible" : "")}  {p}"));
            }
            l.Add($"## Textures utilisées par les scènes du build : {textures.Count}");
            l.Add($"- fichiers sources : {source / 1048576f:0.0} Mo ; mémoire GPU estimée sur Quest : {estime / 1048576f:0.0} Mo");
            l.Add($"- lisibles par le CPU (copie en mémoire) : {lisibles} ; non compressées : {sansCompression} ; au-delà de 2048 px : {plus2048}");
            l.Add("- les 25 plus lourdes en mémoire :");
            l.AddRange(lignes.OrderByDescending(x => x.Item1).Take(25).Select(x => x.Item2));
            l.Add("");
        }

        /// <summary>Bits par pixel estimés sur Android (format automatique = ASTC 6×6 par défaut sur Quest).</summary>
        private static float Bpp(TextureImporterFormat f, TextureImporter ti)
        {
            switch (f)
            {
                case TextureImporterFormat.ASTC_4x4: return 8f;
                case TextureImporterFormat.ASTC_5x5: return 5.12f;
                case TextureImporterFormat.ASTC_6x6: return 3.56f;
                case TextureImporterFormat.ASTC_8x8: return 2f;
                case TextureImporterFormat.ASTC_HDR_6x6: return 3.56f;
                case TextureImporterFormat.ETC2_RGB4: return 4f;
                case TextureImporterFormat.ETC2_RGBA8: return 8f;
                case TextureImporterFormat.RGBA32: return 32f;
                case TextureImporterFormat.RGBAHalf: return 64f;
                case TextureImporterFormat.Automatic:
                    if (ti.textureCompression == TextureImporterCompression.Uncompressed) return ti.assetPath.EndsWith(".hdr") || ti.assetPath.EndsWith(".exr") ? 64f : 32f;
                    return ti.assetPath.EndsWith(".hdr") || ti.assetPath.EndsWith(".exr") ? 64f : 3.56f;
                default: return 8f;
            }
        }

        private static void AuditerModeles(List<string> l)
        {
            var modeles = AssetDatabase.GetDependencies(ScenesDuBuild(), true).Where(p => AssetImporter.GetAtPath(p) is ModelImporter).ToList();
            int compresses = modeles.Count(p => ((ModelImporter)AssetImporter.GetAtPath(p)).meshCompression != ModelImporterMeshCompression.Off);
            int lisibles = modeles.Count(p => ((ModelImporter)AssetImporter.GetAtPath(p)).isReadable);
            long octets = modeles.Sum(p => new FileInfo(p).Length);
            l.Add($"## Modèles (FBX) utilisés : {modeles.Count}, fichiers {octets / 1048576f:0.0} Mo ; compression de maillage : {compresses} ; lisibles (Read/Write) : {lisibles}");
        }

        // ================================================================== Réglages

        /// <summary>Petits objets (moins de 60 cm) : textures limitées à 1024 px.</summary>
        private static bool Petit(string chemin)
        {
            foreach (var kv in DecorAssets.Dimensions)
                if (kv.Value.x < 0.6f && kv.Value.y < 0.6f && kv.Value.z < 0.6f &&
                    (chemin.Contains($"/Modeles/{kv.Key}/") || Path.GetFileName(chemin).StartsWith(kv.Key + "_")))
                    return true;
            return false;
        }

        [MenuItem("The Last Evidence/Optimisation/Appliquer les réglages Quest")]
        public static void Appliquer()
        {
            var l = new List<string>();
            var deps = AssetDatabase.GetDependencies(ScenesDuBuild(), true);
            int textures = 0, modeles = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var p in deps)
                {
                    if (AssetImporter.GetAtPath(p) is TextureImporter ti)
                    {
                        bool hdr = p.EndsWith(".hdr") || p.EndsWith(".exr");
                        bool palette = p.Contains("/Kenney/");
                        bool interfaceUtilisateur = ti.textureType == TextureImporterType.Sprite || ti.textureType == TextureImporterType.GUI;
                        int max = palette ? 512 : Petit(p) ? 1024 : 2048;
                        var android = ti.GetPlatformTextureSettings("Android");
                        var format = hdr ? TextureImporterFormat.ASTC_HDR_6x6 : palette ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
                        bool change = !android.overridden || android.maxTextureSize != max || android.format != format || ti.isReadable ||
                                      ti.maxTextureSize > 2048 || (!interfaceUtilisateur && !palette && !ti.mipmapEnabled && !hdr);
                        if (!change) continue;
                        android.overridden = true;
                        android.maxTextureSize = max;
                        android.format = format;
                        android.compressionQuality = 50;
                        ti.SetPlatformTextureSettings(android);
                        ti.isReadable = false;                                 // pas de copie CPU dans le build
                        if (ti.maxTextureSize > 2048) ti.maxTextureSize = 2048;
                        if (!interfaceUtilisateur && !palette && !hdr) ti.mipmapEnabled = true;
                        ti.SaveAndReimport();
                        textures++;
                    }
                    else if (AssetImporter.GetAtPath(p) is ModelImporter mi && p.StartsWith("Assets/Art/"))
                    {
                        if (mi.meshCompression == ModelImporterMeshCompression.Medium && !mi.isReadable) continue;
                        mi.meshCompression = ModelImporterMeshCompression.Medium; // l'équivalent Unity de Draco
                        mi.isReadable = false;
                        mi.SaveAndReimport();
                        modeles++;
                    }
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            l.Add($"textures réglées (ASTC, 2048 px au plus, 1024 pour les petits objets, 512 pour les palettes Kenney, non lisibles, mipmaps) : {textures}");
            l.Add($"modèles réglés (compression de maillage moyenne, non lisibles) : {modeles}");
            File.WriteAllLines("Tools/optimisation_reglages.txt", l);
            Debug.Log("[Optimisation] " + string.Join("\n", l));
        }

        /// <summary>Composants qui déplacent leur objet (ou ses enfants) pendant le jeu : jamais en batching statique.</summary>
        private static readonly Type[] Mobiles =
        {
            typeof(Rigidbody), typeof(Animator), typeof(ParticleSystem), typeof(Canvas), typeof(InteractableBase),
            typeof(DrawerController), typeof(DoorController), typeof(ClockHands), typeof(ScrollingProps), typeof(WiperSwing),
            typeof(Vibrator), typeof(LookAtPlayer), typeof(PostItMenu), typeof(PostItButton), typeof(TitleSequence),
            typeof(PoliceBeacon), typeof(WindshieldRain), typeof(BreakableGlass),
        };

        /// <summary>
        /// Marque en batching statique tous les rendus fixes sous une racine (décor), en excluant les objets déplacés pendant
        /// le jeu (et leurs enfants) et les textes TextMeshPro (maillage régénéré). Renvoie le nombre de rendus marqués.
        /// </summary>
        public static int MarquerStatique(Transform racine, params string[] sousArbresMobiles)
        {
            var mobiles = new HashSet<Transform>();
            foreach (var type in Mobiles)
                foreach (var c in racine.GetComponentsInChildren(type, true)) mobiles.Add(c.transform);
            foreach (var t in racine.GetComponentsInChildren<Transform>(true))
                if (sousArbresMobiles.Contains(t.name)) mobiles.Add(t);
            int n = 0;
            foreach (var r in racine.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetComponent<TMPro.TMP_Text>() != null) continue;
                bool mobile = false;
                for (var t = r.transform; t != null && !mobile; t = t.parent) mobile = mobiles.Contains(t);
                if (mobile) continue;
                var f = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                if ((f & StaticEditorFlags.BatchingStatic) == 0)
                {
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, f | StaticEditorFlags.BatchingStatic);
                    n++;
                }
            }
            return n;
        }

        // ================================================================== Construction de l'APK

        [MenuItem("The Last Evidence/Optimisation/Construire l'APK (Quest)")]
        public static void ConstruireApk()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            Directory.CreateDirectory(DossierBuild);
            string apk = $"{DossierBuild}/TheLastEvidence_{Etiquette()}.apk";
            var options = new BuildPlayerOptions
            {
                scenes = ScenesDuBuild(),
                locationPathName = apk,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None, // LZ4HC essayé : APK plus gros (284 Mo contre 274), la compression de l'APK suffit
            };
            var rapport = BuildPipeline.BuildPlayer(options);
            var l = new List<string> { $"# Build Android ({Etiquette()}), {DateTime.Now:yyyy-MM-dd HH:mm}", "" };
            l.Add($"- résultat : {rapport.summary.result}, durée {rapport.summary.totalTime.TotalMinutes:0.0} min, erreurs {rapport.summary.totalErrors}");
            long taille = File.Exists(apk) ? new FileInfo(apk).Length : 0;
            l.Add($"- APK : {taille / 1048576f:0.0} Mo ({apk})");
            var parType = new Dictionary<string, long>();
            var parAsset = new Dictionary<string, long>();
            foreach (var pa in rapport.packedAssets)
                foreach (var c in pa.contents)
                {
                    string type = c.type != null ? c.type.Name : "?";
                    parType[type] = parType.TryGetValue(type, out var v) ? v + (long)c.packedSize : (long)c.packedSize;
                    string src = string.IsNullOrEmpty(c.sourceAssetPath) ? "(intégré)" : c.sourceAssetPath;
                    parAsset[src] = parAsset.TryGetValue(src, out var w) ? w + (long)c.packedSize : (long)c.packedSize;
                }
            l.Add($"- données des scènes et assets (non compressées dans l'APK) : {parType.Values.Sum() / 1048576f:0.0} Mo");
            l.Add("- par type :");
            l.AddRange(parType.OrderByDescending(x => x.Value).Take(12).Select(x => $"  {x.Value / 1048576f,8:0.0} Mo  {x.Key}"));
            l.Add("- les 20 assets les plus lourds :");
            l.AddRange(parAsset.OrderByDescending(x => x.Value).Take(20).Select(x => $"  {x.Value / 1048576f,8:0.00} Mo  {x.Key}"));
            File.WriteAllLines($"Tools/optimisation_build_{Etiquette()}.txt", l);
            Debug.Log("[Optimisation] " + string.Join("\n", l));
            if (Application.isBatchMode && rapport.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
