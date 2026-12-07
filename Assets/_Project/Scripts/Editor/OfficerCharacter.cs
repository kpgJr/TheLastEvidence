using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LastEvidence.EditorTools
{
    /// <summary>
    /// Policier de l'introduction, issu de Mixamo (mixamo.com), s'il a été téléchargé dans
    /// Assets/_Project/Characters/Officer :
    ///  - Officer.fbx            le personnage (rig humanoïde, avec sa peau) ;
    ///  - Officer@Idle.fbx       attente debout, en boucle (animation par défaut) ;
    ///  - Officer@Waving.fbx     signe de la main, joué une fois à l'arrivée de l'inspecteur (déclencheur « Wave »).
    /// Le « @ » est la convention Unity : animation du modèle Officer. Sans ces fichiers, la scène garde l'agent en capsule.
    /// </summary>
    public static class OfficerCharacter
    {
        public const string Folder = "Assets/_Project/Characters/Officer";
        public const string ModelPath = Folder + "/Officer.fbx";
        public const string ControllerPath = Folder + "/Officer.controller";
        public const string IdleClip = "Idle";
        public const string WaveClip = "Waving";
        public const string WaveTrigger = "Wave";
        private const float Height = 1.82f;

        /// <summary>Place le personnage sous <paramref name="parent"/> ; renvoie son Animator, ou null s'il n'est pas téléchargé.</summary>
        public static Animator Place(Transform parent)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null) return null;
            var controller = Prepare(out Avatar avatar);
            model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);

            var go = (GameObject)Object.Instantiate(model, parent, false);
            go.name = "Character";
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;

            // Mixamo exporte parfois en centimètres : on ramène le personnage à une taille d'adulte.
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                var bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                if (bounds.size.y > 0.01f && Mathf.Abs(bounds.size.y - Height) > 0.25f)
                    go.transform.localScale *= Height / bounds.size.y;
            }

            var animator = go.GetComponent<Animator>();
            if (animator == null) animator = go.AddComponent<Animator>();
            animator.avatar = avatar;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;           // il reste à sa place
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            go.AddComponent<LookAtPlayer>();            // il tourne la tête vers l'inspecteur
            return animator;
        }

        /// <summary>Réglages d'import (humanoïde, boucles, textures Quest) et Animator Controller.</summary>
        private static AnimatorController Prepare(out Avatar avatar)
        {
            var modelImporter = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            if (modelImporter.animationType != ModelImporterAnimationType.Human ||
                modelImporter.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            {
                modelImporter.animationType = ModelImporterAnimationType.Human;
                modelImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                modelImporter.importAnimation = false;
                modelImporter.SaveAndReimport();
            }
            // Les textures Mixamo sont intégrées au FBX : on les extrait pour que les matériaux les retrouvent.
            string textures = Folder + "/Textures";
            if (!AssetDatabase.IsValidFolder(textures))
            {
                AssetDatabase.CreateFolder(Folder, "Textures");
                modelImporter.ExtractTextures(textures);
                AssetDatabase.Refresh();
                modelImporter.SaveAndReimport();
            }
            avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault();

            // Les animations utilisent l'avatar du personnage (« Copy From Other Avatar »).
            var clips = new Dictionary<string, AnimationClip>();
            foreach (string path in Directory.GetFiles(Folder, "Officer@*.fbx"))
            {
                string assetPath = path.Replace('\\', '/');
                string name = Path.GetFileNameWithoutExtension(assetPath).Substring("Officer@".Length);
                var importer = (ModelImporter)AssetImporter.GetAtPath(assetPath);
                if (importer == null) continue;
                bool loop = name != WaveClip;
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = avatar;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                var takes = importer.defaultClipAnimations;
                foreach (var take in takes)
                {
                    take.name = name;
                    take.loopTime = loop;
                    take.loopPose = loop;
                    // Animation « sur place » : pas de dérive du personnage.
                    take.lockRootRotation = true;
                    take.lockRootHeightY = true;
                    take.lockRootPositionXZ = true;
                    take.keepOriginalOrientation = true;
                    take.keepOriginalPositionY = true;
                    take.keepOriginalPositionXZ = true;
                }
                importer.clipAnimations = takes;
                importer.SaveAndReimport();
                var clip = AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<AnimationClip>()
                    .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                if (clip != null) clips[name] = clip;
            }

            LimitTexturesForQuest();
            return BuildController(clips);
        }

        private static AnimatorController BuildController(Dictionary<string, AnimationClip> clips)
        {
            AssetDatabase.DeleteAsset(ControllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            if (clips.Count == 0) return controller;
            var machine = controller.layers[0].stateMachine;

            clips.TryGetValue(IdleClip, out var idleClip);
            if (idleClip == null) idleClip = clips.Values.First(c => c.isLooping);
            var idle = machine.AddState(IdleClip);
            idle.motion = idleClip;
            machine.defaultState = idle;

            if (clips.TryGetValue(WaveClip, out var waveClip))
            {
                controller.AddParameter(WaveTrigger, AnimatorControllerParameterType.Trigger);
                var wave = machine.AddState(WaveClip);
                wave.motion = waveClip;

                var toWave = idle.AddTransition(wave);
                toWave.AddCondition(AnimatorConditionMode.If, 0, WaveTrigger);
                toWave.hasExitTime = false;
                toWave.duration = 0.25f;

                var back = wave.AddTransition(idle);
                back.hasExitTime = true;
                back.exitTime = 0.9f;
                back.duration = 0.3f;
            }
            // « IK Pass » : nécessaire pour que LookAtPlayer puisse orienter la tête (OnAnimatorIK).
            var layers = controller.layers;
            layers[0].iKPass = true;
            controller.layers = layers;
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        /// <summary>Textures Mixamo en 2048 : 1024 suffit sur le Quest (mémoire graphique limitée).</summary>
        private static void LimitTexturesForQuest()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;
                var android = importer.GetPlatformTextureSettings("Android");
                if (android.overridden && android.maxTextureSize <= 1024) continue;
                android.overridden = true;
                android.maxTextureSize = 1024;
                importer.SetPlatformTextureSettings(android);
                importer.SaveAndReimport();
            }
        }
    }
}
