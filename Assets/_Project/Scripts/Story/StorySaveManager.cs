using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastEvidence
{
    /// <summary>
    /// Sauvegarde automatique du mode histoire : état de chaque objet de la scène (PersistentObject + ISaveable :
    /// tiroirs, lampes, objets déplacés, verres cassés, téléphone…). Une sauvegarde est demandée par
    /// RequestSave() à chaque changement d'état, puis écrite après un court délai (plusieurs changements = une écriture).
    /// </summary>
    public class StorySaveManager : MonoBehaviour
    {
        public static StorySaveManager Instance { get; private set; }

        /// <summary>Vrai pendant la restauration : les objets ne doivent ni jouer de son ni redemander une sauvegarde.</summary>
        public static bool IsRestoring { get; private set; }

        [SerializeField] private float delay = 1f;

        public string Phase { get; set; } = StoryPhase.Bureau;
        private Coroutine pending;

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Demande une sauvegarde (regroupée avec les suivantes pendant « delay » secondes).</summary>
        public static void RequestSave()
        {
            if (Instance == null || IsRestoring) return;
            if (Instance.pending != null) Instance.StopCoroutine(Instance.pending);
            Instance.pending = Instance.StartCoroutine(Instance.SaveLater());
        }

        private IEnumerator SaveLater()
        {
            yield return new WaitForSecondsRealtime(delay);
            pending = null;
            SaveNow();
        }

        public bool SaveNow()
        {
            if (pending != null) { StopCoroutine(pending); pending = null; }
            return StorySave.Write(Capture());
        }

        public StorySaveData Capture()
        {
            var data = new StorySaveData { phase = Phase };
            foreach (var persistent in SceneObjects())
                foreach (var saveable in persistent.GetComponents<ISaveable>())
                    data.objectStates.Add(new KeyValueEntry(Key(persistent, saveable), saveable.CaptureState()));
            return data;
        }

        public void Restore(StorySaveData data)
        {
            if (data == null) return;
            Phase = data.phase;
            var states = new Dictionary<string, string>();
            foreach (var e in data.objectStates) states[e.key] = e.value;
            IsRestoring = true;
            try
            {
                foreach (var persistent in SceneObjects())
                    foreach (var saveable in persistent.GetComponents<ISaveable>())
                        if (states.TryGetValue(Key(persistent, saveable), out string state)) saveable.RestoreState(state);
            }
            finally { IsRestoring = false; }
        }

        private static string Key(PersistentObject p, ISaveable s) => p.PersistentId + ":" + s.GetType().Name;

        /// <summary>Objets persistants de la scène de ce gestionnaire uniquement.</summary>
        private IEnumerable<PersistentObject> SceneObjects()
        {
            Scene scene = gameObject.scene;
            foreach (var p in FindObjectsByType<PersistentObject>(FindObjectsInactive.Include))
                if (p.gameObject.scene == scene && !string.IsNullOrEmpty(p.PersistentId)) yield return p;
        }
    }
}
