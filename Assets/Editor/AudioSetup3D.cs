using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

namespace LastEvidence.EditorTools
{
    /// <summary>
    /// Configuration audio du projet, exécutable en ligne de commande :
    ///   Unity.exe -batchmode -nographics -quit -projectPath . -executeMethod LastEvidence.EditorTools.AudioSetup3D.AppliquerTout
    /// ou depuis le menu « The Last Evidence ▸ Audio ▸ Appliquer la configuration audio ».
    /// Aucune scène ni prefab n'est modifié : les sons sont chargés au lancement depuis Resources/Audio.
    /// Le script peut être relancé sans risque (il réutilise ce qui existe déjà).
    /// </summary>
    public static class AudioSetup3D
    {
        private const string DossierAudio = "Assets/_Project/Resources/Audio";
        private const string CheminMixer = DossierAudio + "/LastEvidence_Mixer.mixer";
        private static readonly string[] Clips =
        {
            DossierAudio + "/Menu_and_pause.mp3",   // menu, pause, fin
            DossierAudio + "/Loop_jeux2.mp3",       // lecture / examen d'un indice
            DossierAudio + "/Loop_jeux.mp3",        // musique du jeu principal
        };

        // Principe 6 : gains en dB (0 dB = amplitude conservée, −6 dB ≈ amplitude ÷ 2, −12 dB ≈ ÷ 4).
        // Le Master à −3 dB garde une marge pour que la somme des sons ne dépasse pas 0 dBFS.
        private static readonly (string nom, float dB)[] Groupes =
        {
            ("Musique", 0f),
            ("Effets", 0f),
            ("Interface", 0f),
        };
        private const float VolumeMasterDb = -3f;

        [MenuItem("The Last Evidence/Audio/Appliquer la configuration audio")]
        public static void AppliquerTout()
        {
            bool ok = true;
            ok &= ReglerFrequence();
            ok &= ReglerImportClips();
            ok &= CreerMixer();
            AssetDatabase.SaveAssets();
            ok &= Verifier();
            Debug.Log(ok ? "[AudioSetup3D] TERMINÉ SANS ERREUR" : "[AudioSetup3D] TERMINÉ AVEC DES ERREURS (voir ci-dessus)");
            if (Application.isBatchMode && !ok) EditorApplication.Exit(1);
        }

        // ------------------------------------------------------------------ Principe 7 : 48 000 Hz

        private static bool ReglerFrequence()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset");
            if (assets == null || assets.Length == 0) { Debug.LogError("[AudioSetup3D] AudioManager.asset introuvable."); return false; }
            var so = new SerializedObject(assets[0]);
            foreach (var nom in new[] { "m_SampleRate", "m_OutputSamplingRate" })
            {
                var p = so.FindProperty(nom);
                if (p == null) continue;
                p.intValue = 48000;
                Debug.Log($"[AudioSetup3D] Principe 7 : {nom} = 48000 Hz");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        // ------------------------------------------------------------------ Réglages d'import des clips

        private static bool ReglerImportClips()
        {
            bool ok = true;
            foreach (var chemin in Clips)
            {
                if (!(AssetImporter.GetAtPath(chemin) is AudioImporter importer))
                {
                    Debug.LogError($"[AudioSetup3D] Clip introuvable : {chemin}");
                    ok = false;
                    continue;
                }
                // Principe 7 : Menu_and_pause vient du tableau d'enquête en 3D dans le menu → mono (source ponctuelle).
                // Les autres musiques restent en 2D : on garde la stéréo d'origine.
                importer.forceToMono = chemin.EndsWith("Menu_and_pause.mp3");
                importer.loadInBackground = true;
                var s = importer.defaultSampleSettings;
                s.loadType = AudioClipLoadType.Streaming;          // Musiques longues : lues en flux (mémoire du Quest).
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.7f;
                s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                importer.defaultSampleSettings = s;
                importer.SaveAndReimport();
                Debug.Log($"[AudioSetup3D] Import réglé : {chemin} (Streaming, Vorbis 70 %, {(importer.forceToMono ? "mono" : "stéréo conservée")})");
            }
            return ok;
        }

        // ------------------------------------------------------------------ Principe 6 : Audio Mixer

        private static bool CreerMixer()
        {
            try
            {
                var asm = typeof(UnityEditor.Editor).Assembly;
                var tCtrl = asm.GetType("UnityEditor.Audio.AudioMixerController");
                var tGroup = asm.GetType("UnityEditor.Audio.AudioMixerGroupController");
                if (tCtrl == null || tGroup == null) throw new Exception("Types internes du mixer introuvables.");
                const BindingFlags F = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

                object ctrl = AssetDatabase.LoadAssetAtPath(CheminMixer, tCtrl);
                if (ctrl == null)
                {
                    ctrl = tCtrl.GetMethod("CreateMixerControllerAtPath", F).Invoke(null, new object[] { CheminMixer });
                    Debug.Log($"[AudioSetup3D] Mixer créé : {CheminMixer}");
                }
                else Debug.Log($"[AudioSetup3D] Mixer existant réutilisé : {CheminMixer}");

                var master = tCtrl.GetProperty("masterGroup", F).GetValue(ctrl);
                var snapshot = tCtrl.GetProperty("TargetSnapshot", F)?.GetValue(ctrl)
                               ?? tCtrl.GetProperty("startSnapshot", F)?.GetValue(ctrl);
                var setVolume = tGroup.GetMethod("SetValueForVolume", F);
                var getChildren = tGroup.GetProperty("children", F);
                var createGroup = tCtrl.GetMethod("CreateNewGroup", F);
                var addChild = tCtrl.GetMethod("AddChildToParent", F);

                setVolume.Invoke(master, new[] { ctrl, snapshot, (object)VolumeMasterDb });
                Debug.Log($"[AudioSetup3D] Groupe Master : {VolumeMasterDb} dB");

                foreach (var (nom, dB) in Groupes)
                {
                    var enfants = ((Array)getChildren.GetValue(master)).Cast<Object>();
                    object groupe = enfants.FirstOrDefault(g => g.name == nom);
                    if (groupe == null)
                    {
                        groupe = createGroup.Invoke(ctrl, new object[] { nom, false });
                        addChild.Invoke(ctrl, new[] { groupe, master });
                    }
                    setVolume.Invoke(groupe, new[] { ctrl, snapshot, (object)dB });
                    Debug.Log($"[AudioSetup3D] Groupe {nom} : {dB} dB");
                }

                EditorUtility.SetDirty((Object)ctrl);
                AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(CheminMixer, ImportAssetOptions.ForceUpdate);
                return true;
            }
            catch (Exception e)
            {
                var inner = e is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : e;
                Debug.LogError($"[AudioSetup3D] Création du mixer impossible : {inner}. " +
                               "Les sons fonctionnent quand même, sans mixer.");
                return false;
            }
        }

        // ------------------------------------------------------------------ Vérification

        private static bool Verifier()
        {
            bool ok = true;
            foreach (var res in new[] { "Audio/Menu_and_pause", "Audio/Loop_jeux2", "Audio/Loop_jeux" })
            {
                var clip = Resources.Load<AudioClip>(res);
                if (clip == null) { Debug.LogError($"[AudioSetup3D] Resources.Load échoue : {res}"); ok = false; continue; }
                Debug.Log($"[AudioSetup3D] OK clip {res} : {clip.length:0.0} s, {clip.channels} canal(aux), {clip.frequency} Hz");
            }
            var mixer = Resources.Load<AudioMixer>("Audio/LastEvidence_Mixer");
            if (mixer == null) { Debug.LogError("[AudioSetup3D] Resources.Load échoue : Audio/LastEvidence_Mixer"); return false; }
            foreach (var nom in new[] { "Master", "Musique", "Effets", "Interface" })
            {
                bool trouve = mixer.FindMatchingGroups(nom).Any(g => g.name == nom);
                Debug.Log($"[AudioSetup3D] {(trouve ? "OK" : "MANQUANT")} groupe {nom}");
                ok &= trouve;
            }
            return ok;
        }
    }
}
