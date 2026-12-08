using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace LastEvidence
{
    public enum SfxType
    {
        Click, KeypadBeep, Success, Error, Locked, Pickup, Evidence, DoorOpen, DoorClose,
        Drawer, Switch, Footstep, Paper, Computer, Electric,
        // Introduction cinématique (ajoutés en fin d'énumération : l'ordre sert aux clips de remplacement).
        Thunder, PhoneRing, PhonePickup, RadioSquelch, DoorSlam, LockClick, Keys,
        // Mode histoire.
        GlassBreak,
        // Salon (scène 1) : bris de céramique, impacts selon la matière, clic de télécommande.
        CeramicBreak, ImpactWood, ImpactMetal, ImpactSoft, ImpactCeramic, RemoteClick
    }

    public enum AmbienceType { Rain, Wind, Clock, Hum, Music, Engine, RadioStatic, Tension, Wipers, Scrape, MouseSteps, Servo }

    /// <summary>
    /// Gestion centralisée du son : effets 2D, musique, et volumes par catégorie
    /// (général, musique, effets). Si un AudioMixer est assigné (paramètres exposés
    /// « MasterVolume », « MusicVolume », « SfxVolume »), il est utilisé ; sinon les volumes
    /// sont appliqués directement aux AudioSources.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        /// <summary>Musique d'ambiance du jeu principal (Resources/Audio/Loop_jeux.mp3).</summary>
        public const string CheminMusiqueJeu = "Audio/Loop_jeux";

        [SerializeField] private AudioMixer mixer;
        [SerializeField] private AudioMixerGroup musicGroup;
        [SerializeField] private AudioMixerGroup sfxGroup;
        [Tooltip("Clips optionnels remplaçant les sons synthétisés (même ordre que SfxType).")]
        [SerializeField] private List<AudioClip> overrideClips = new List<AudioClip>();

        private readonly Dictionary<SfxType, AudioClip> sfxCache = new Dictionary<SfxType, AudioClip>();
        private readonly Dictionary<AmbienceType, AudioClip> ambienceCache = new Dictionary<AmbienceType, AudioClip>();
        private AudioSource sfxSource;
        private AudioSource musicSource;

        public AudioMixerGroup SfxGroup => sfxGroup;
        public float SfxVolumeFactor => mixer != null ? 1f : GameSettings.MasterVolume * GameSettings.SfxVolume;
        public float MusicVolumeFactor => mixer != null ? 1f : GameSettings.MasterVolume * GameSettings.MusicVolume;

        /// <summary>Crée l'AudioManager persistant s'il n'existe pas encore.</summary>
        public static AudioManager EnsureExists()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("AudioManager");
            return go.AddComponent<AudioManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            // Principe 6 : si le mixer du projet existe, les sons existants passent par ses groupes
            // « Effets » et « Musique » (réglés en dB). Le champ « mixer » reste vide : les curseurs
            // de volume continuent d'agir directement sur les sources, comme avant.
            var mixerProjet = Resources.Load<AudioMixer>(AudioManager3D.CheminMixer);
            if (mixerProjet != null)
            {
                if (sfxGroup == null) sfxGroup = PremierGroupe(mixerProjet, "Effets");
                if (musicGroup == null) musicGroup = PremierGroupe(mixerProjet, "Musique");
            }
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.outputAudioMixerGroup = sfxGroup;
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.loop = true;
            musicSource.playOnAwake = false;
            musicSource.outputAudioMixerGroup = musicGroup;
            GameSettings.Changed += ApplyVolumes;
            ApplyVolumes();
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= ApplyVolumes;
            if (Instance == this) Instance = null;
        }

        public AudioClip GetClip(SfxType type)
        {
            int index = (int)type;
            if (index < overrideClips.Count && overrideClips[index] != null) return overrideClips[index];
            if (!sfxCache.TryGetValue(type, out var clip))
            {
                clip = ProceduralAudio.Create(type);
                sfxCache[type] = clip;
            }
            return clip;
        }

        public AudioClip GetAmbience(AmbienceType type)
        {
            if (!ambienceCache.TryGetValue(type, out var clip))
            {
                // La musique du jeu principal est désormais Loop_jeux (en boucle) ;
                // la nappe synthétique ne sert plus que si le fichier est absent.
                if (type == AmbienceType.Music) clip = Resources.Load<AudioClip>(CheminMusiqueJeu);
                if (clip == null) clip = ProceduralAudio.CreateAmbience(type);
                ambienceCache[type] = clip;
            }
            return clip;
        }

        public void PlaySfx(SfxType type, float volume = 1f)
        {
            if (SaveManager.IsRestoring) return;
            sfxSource.PlayOneShot(GetClip(type), volume * SfxVolumeFactor);
        }

        /// <summary>Joue un effet spatialisé (3D) à une position du monde.</summary>
        public void PlaySfxAt(SfxType type, Vector3 position, float volume = 1f) => PlaySfxAt(type, position, volume, 1f);

        /// <summary>Effet 3D avec hauteur (pitch) : chaque tiroir, chaque matière garde un son qui lui est propre.</summary>
        public void PlaySfxAt(SfxType type, Vector3 position, float volume, float pitch)
        {
            if (SaveManager.IsRestoring) return;
            var go = new GameObject("Sfx3D_" + type);
            go.transform.position = position;
            var src = go.AddComponent<AudioSource>();
            src.clip = GetClip(type);
            src.spatialBlend = 1f;
            src.minDistance = 1f;
            src.maxDistance = 15f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.volume = volume * SfxVolumeFactor;
            src.outputAudioMixerGroup = sfxGroup;
            src.pitch = pitch;
            src.Play();
            Destroy(go, src.clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
        }

        public void PlayMusic(AmbienceType type = AmbienceType.Music)
        {
            var clip = GetAmbience(type);
            if (musicSource.clip == clip && (musicSource.isPlaying || musiqueSuspendue)) return;
            musicSource.clip = clip;
            // Pendant Menu_and_pause ou Loop_jeux2, la nappe reste en attente (pas deux musiques à la fois).
            if (!musiqueSuspendue) musicSource.Play();
            ApplyVolumes();
        }

        public void StopMusic() => musicSource.Stop();

        private bool musiqueSuspendue;

        /// <summary>
        /// Met la nappe musicale en attente (true) ou la relance là où elle s'était arrêtée (false).
        /// Appelé par AudioManager3D quand Menu_and_pause ou Loop_jeux2 démarre ou s'arrête.
        /// </summary>
        public void SuspendreMusique(bool suspendre)
        {
            if (musiqueSuspendue == suspendre) return;
            musiqueSuspendue = suspendre;
            if (musicSource == null || musicSource.clip == null) return;
            if (suspendre) musicSource.Pause();
            else
            {
                musicSource.UnPause();
                if (!musicSource.isPlaying) musicSource.Play();
            }
        }

        private static AudioMixerGroup PremierGroupe(AudioMixer mixer, string nom)
        {
            var groupes = mixer.FindMatchingGroups(nom);
            return groupes != null && groupes.Length > 0 ? groupes[0] : null;
        }

        private void ApplyVolumes()
        {
            if (mixer != null)
            {
                mixer.SetFloat("MasterVolume", ToDecibel(GameSettings.MasterVolume));
                mixer.SetFloat("MusicVolume", ToDecibel(GameSettings.MusicVolume));
                mixer.SetFloat("SfxVolume", ToDecibel(GameSettings.SfxVolume));
            }
            // Musique du jeu (Loop_jeux) : 0,9 pour rester audible par-dessus la pluie et le vent.
            if (musicSource != null) musicSource.volume = 0.9f * MusicVolumeFactor;
        }

        private static float ToDecibel(float linear) => linear <= 0.0001f ? -80f : Mathf.Log10(linear) * 20f;
    }
}
