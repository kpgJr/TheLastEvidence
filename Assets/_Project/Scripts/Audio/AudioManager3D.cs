using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace LastEvidence
{
    /// <summary>
    /// Gère les deux musiques ajoutées au jeu :
    ///  - « Menu_and_pause » : lancement, menu principal, pause et écran de fin (groupe Interface) ;
    ///  - « Loop_jeux2 » : pendant la lecture ou l'examen d'un indice (groupe Musique).
    /// Les deux jouent en boucle, avec un fondu d'entrée et de sortie.
    /// Les clips et le mixer sont chargés depuis Resources/Audio : aucune scène n'a besoin d'être modifiée.
    /// Pendant que l'une de ces musiques joue, la nappe musicale d'origine (AudioManager) est suspendue
    /// pour que deux musiques ne se superposent jamais.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public class AudioManager3D : MonoBehaviour
    {
        public static AudioManager3D Instance { get; private set; }

        public const string CheminClipMenu = "Audio/Menu_and_pause";
        public const string CheminClipIndice = "Audio/Loop_jeux2";
        public const string CheminMixer = "Audio/LastEvidence_Mixer";

        [Header("Volumes (0 à 1, multipliés par les curseurs Général et Musique du joueur)")]
        [Tooltip("Volume de Menu_and_pause. 0,5 ≈ −6 dB.")]
        [SerializeField, Range(0f, 1f)] private float volumeMenu = 1f;
        [Tooltip("Volume de Loop_jeux2. 0,5 ≈ −6 dB.")]
        [SerializeField, Range(0f, 1f)] private float volumeIndice = 1f;

        [Header("Fondus")]
        [Tooltip("Durée du fondu d'entrée et de sortie, en secondes (temps réel : fonctionne aussi en pause).")]
        [SerializeField] private float dureeFondu = 0.4f;

        [Header("Spatialisation")]
        [Tooltip("0 = son 2D (choix retenu : même niveau dans les deux oreilles). 1 = son 3D venant du panneau ou de l'indice.")]
        [SerializeField, Range(0f, 1f)] private float spatialBlend = 0f;
        [Tooltip("La boucle d'indice s'arrête si la tête du joueur s'éloigne de l'indice de plus de cette distance (m).")]
        [SerializeField] private float distanceArretIndice = 4f;

        private Piste menu;
        private Piste indice;

        /// <summary>Crée le gestionnaire persistant s'il n'existe pas encore.</summary>
        public static AudioManager3D EnsureExists()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("AudioManager3D");
            return go.AddComponent<AudioManager3D>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            var mixer = Resources.Load<AudioMixer>(CheminMixer);
            // Principe 6 : chaque musique passe par son groupe du mixer, réglé en dB.
            menu = new Piste(CreerSource("Source_Menu", Resources.Load<AudioClip>(CheminClipMenu), TrouverGroupe(mixer, "Interface")));
            indice = new Piste(CreerSource("Source_Indice", Resources.Load<AudioClip>(CheminClipIndice), TrouverGroupe(mixer, "Musique")));
            if (menu.Source.clip == null) Debug.LogWarning($"[AudioManager3D] Clip introuvable : Resources/{CheminClipMenu}");
            if (indice.Source.clip == null) Debug.LogWarning($"[AudioManager3D] Clip introuvable : Resources/{CheminClipIndice}");

            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (Instance == this) Instance = null;
        }

        private AudioSource CreerSource(string nom, AudioClip clip, AudioMixerGroup groupe)
        {
            var go = new GameObject(nom);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;                 // Les deux musiques jouent en boucle.
            src.playOnAwake = false;
            src.volume = 0f;
            src.outputAudioMixerGroup = groupe;
            // La pause du jeu met Time.timeScale à 0 : la source doit continuer à jouer
            // même si un jour l'AudioListener est mis en pause.
            src.ignoreListenerPause = true;
            src.spatialBlend = spatialBlend;
            // Principe 3 (utile seulement si spatialBlend > 0) : loi en 1/r, −6 dB par doublement de distance.
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 1f;
            src.maxDistance = 15f;
            src.dopplerLevel = 0f;
            return src;
        }

        private static AudioMixerGroup TrouverGroupe(AudioMixer mixer, string nom)
        {
            if (mixer == null) return null;
            var groupes = mixer.FindMatchingGroups(nom);
            return groupes != null && groupes.Length > 0 ? groupes[0] : null;
        }

        // ================================================================== API publique

        /// <summary>
        /// Lance Menu_and_pause en boucle (lancement, menu principal, pause, fin).
        /// Si elle joue déjà (ex. passage du menu à l'écran de fin), elle continue sans redémarrer.
        /// </summary>
        /// <param name="spatial">Vrai : son 3D venant de l'émetteur (ex. le tableau d'enquête du menu).</param>
        public void JouerMenu(Transform emetteur, bool spatial = false)
        {
            menu.Emetteur = emetteur;
            menu.Spatial = spatial;
            menu.Demarrer();
            MettreAJourMusiqueOrigine();
        }

        /// <summary>Arrête Menu_and_pause avec un fondu de sortie (ex. reprise après la pause).</summary>
        public void ArreterMenu()
        {
            menu.Arreter();
            MettreAJourMusiqueOrigine();
        }

        /// <summary>Lance Loop_jeux2 en boucle quand le joueur lit ou examine un indice.</summary>
        public void DemarrerLoopIndice(Transform objetIndice)
        {
            indice.Emetteur = objetIndice;
            indice.Demarrer();
            MettreAJourMusiqueOrigine();
        }

        /// <summary>Arrête Loop_jeux2 avec un fondu de sortie (indice refermé ou reposé).</summary>
        public void ArreterLoopIndice()
        {
            indice.Arreter();
            MettreAJourMusiqueOrigine();
        }

        // ================================================================== Fonctionnement interne

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Changement de scène : l'indice éventuel n'existe plus.
            indice.Arreter();
            // Le menu démarre un fondu de sortie ; si la nouvelle scène est le menu ou la fin,
            // son script rappelle JouerMenu dans Start et la musique continue sans coupure.
            menu.Arreter();
            MettreAJourMusiqueOrigine();
        }

        /// <summary>Suspend la nappe musicale d'origine tant qu'une des nouvelles musiques est active.</summary>
        private void MettreAJourMusiqueOrigine()
        {
            AudioManager.Instance?.SuspendreMusique(menu.Active || indice.Active);
        }

        private void Update()
        {
            // Temps réel (non affecté par Time.timeScale = 0 pendant la pause).
            float dt = Time.unscaledDeltaTime;
            float vitesse = dureeFondu > 0.01f ? 1f / dureeFondu : 1000f;
            float facteurJoueur = GameSettings.MasterVolume * GameSettings.MusicVolume;

            // Sécurité : si le joueur s'éloigne de l'indice, la boucle s'arrête.
            if (indice.Active && indice.Emetteur != null && Camera.main != null &&
                Vector3.Distance(Camera.main.transform.position, indice.Emetteur.position) > distanceArretIndice)
                ArreterLoopIndice();

            menu.MettreAJour(dt, vitesse, volumeMenu * facteurJoueur, spatialBlend);
            indice.MettreAJour(dt, vitesse, volumeIndice * facteurJoueur, spatialBlend);
        }

        /// <summary>Une musique avec son état de fondu (gain de 0 à 1).</summary>
        private class Piste
        {
            public readonly AudioSource Source;
            public Transform Emetteur;
            /// <summary>Force le son 3D (spatialBlend = 1) pour cette piste, quel que soit le réglage global.</summary>
            public bool Spatial;
            private float gain;
            private bool demandee;

            public Piste(AudioSource source) { Source = source; }

            /// <summary>Vraie tant que la musique est demandée ou en train de s'éteindre.</summary>
            public bool Active => demandee;

            public void Demarrer()
            {
                if (Source.clip == null) return;
                demandee = true;
                // Si elle s'éteignait encore, on repart du gain actuel (pas de coupure) ; sinon on démarre au début.
                if (!Source.isPlaying) { gain = 0f; Source.volume = 0f; Source.Play(); }
            }

            public void Arreter() => demandee = false;

            public void MettreAJour(float dt, float vitesse, float volumeCible, float blend)
            {
                if (!Source.isPlaying) return;
                // Fondu linéaire du gain : évite les démarrages et arrêts brusques (clics).
                gain = Mathf.MoveTowards(gain, demandee ? 1f : 0f, dt * vitesse);
                Source.volume = gain * volumeCible;
                if (!demandee && gain <= 0f) { Source.Stop(); return; }

                if (Spatial) blend = 1f; // Principe 1 : la source est sur l'objet qui émet le son.
                Source.spatialBlend = blend;
                if (blend > 0f) Source.transform.position = PositionEmetteur(Emetteur);
            }

            /// <summary>
            /// Principe 1 (si le son est 3D) : la source se place sur l'objet qui émet le son.
            /// Un canvas affiché « à l'écran » (mode bureau) n'a pas de position dans le monde :
            /// la source est alors placée 1,5 m devant la caméra.
            /// </summary>
            private static Vector3 PositionEmetteur(Transform emetteur)
            {
                var cam = Camera.main;
                if (emetteur != null)
                {
                    var canvas = emetteur.GetComponentInParent<Canvas>();
                    bool aLEcran = canvas != null && canvas.rootCanvas.renderMode != RenderMode.WorldSpace;
                    if (!aLEcran) return emetteur.position;
                }
                return cam != null ? cam.transform.position + cam.transform.forward * 1.5f : Vector3.zero;
            }
        }
    }
}
