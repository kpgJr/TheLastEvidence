using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace LastEvidence
{
    /// <summary>Étapes du mode histoire, dans l'ordre. Seule l'étape atteinte est sauvegardée.</summary>
    public static class StoryPhase
    {
        public const string Bureau = "bureau";     // bureau du détective (scène MainMenu)
        public const string Voiture = "voiture";   // trajet et façade (scène Intro, à partir de la voiture)
        public const string Terminee = "terminee"; // arrivé sur la scène de crime
    }

    /// <summary>Contenu de la sauvegarde du mode histoire (story.json), indépendant de savegame.json.</summary>
    [Serializable]
    public class StorySaveData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public string savedAt;
        public string phase = StoryPhase.Bureau;
        public List<KeyValueEntry> objectStates = new List<KeyValueEntry>();

        public bool IsValid() => version > 0 && version <= CurrentVersion && !string.IsNullOrEmpty(phase) && objectStates != null;
    }

    /// <summary>Lecture et écriture du fichier story.json (écriture atomique, fichier absent ou corrompu géré).</summary>
    public static class StorySave
    {
        public const string FileName = "story.json";

        public static string SavePath => Path.Combine(Application.persistentDataPath, FileName);

        public static bool HasSave() => TryRead(out _);

        /// <summary>Vrai s'il existe une histoire commencée et non terminée.</summary>
        public static bool HasStoryInProgress() => TryRead(out var d) && d.phase != StoryPhase.Terminee;

        public static bool TryRead(out StorySaveData data)
        {
            data = null;
            try
            {
                if (!File.Exists(SavePath)) return false;
                data = Deserialize(File.ReadAllText(SavePath));
                return data != null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Sauvegarde du mode histoire illisible ({e.Message}).");
                return false;
            }
        }

        public static StorySaveData Deserialize(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                var data = JsonUtility.FromJson<StorySaveData>(json);
                return data != null && data.IsValid() ? data : null;
            }
            catch (Exception) { return null; }
        }

        public static bool Write(StorySaveData data)
        {
            try
            {
                data.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                string tmp = SavePath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
                if (File.Exists(SavePath)) File.Delete(SavePath);
                File.Move(tmp, SavePath);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"Échec de la sauvegarde du mode histoire : {e.Message}");
                return false;
            }
        }

        /// <summary>Met à jour uniquement l'étape atteinte (en gardant l'état des objets).</summary>
        public static void SetPhase(string phase)
        {
            if (!TryRead(out var data)) data = new StorySaveData();
            data.phase = phase;
            Write(data);
        }

        public static void Delete()
        {
            try
            {
                if (File.Exists(SavePath)) File.Delete(SavePath);
            }
            catch (Exception e) { Debug.LogWarning($"Impossible de supprimer la sauvegarde du mode histoire : {e.Message}"); }
        }
    }
}
