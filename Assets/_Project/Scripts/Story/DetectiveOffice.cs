using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Bureau du détective en mode histoire (la pièce du menu) :
    ///  1. le téléphone mural sonne ; le joueur décroche et porte le combiné à l'oreille : appel de la commissaire ;
    ///  2. il raccroche ;
    ///  3. il prend ses clés de voiture (sur le bureau) : départ vers la voiture.
    /// Facultatif : lire le dossier confidentiel, allumer la radio de police (communications), l'ordinateur, les lampes,
    /// ouvrir les tiroirs, déplacer chaises et bibelots. L'étape atteinte est sauvegardée (appel déjà reçu à la reprise).
    /// </summary>
    public class DetectiveOffice : StoryOffice, ISaveable
    {
        [SerializeField] private WallPhone phone;
        [SerializeField] private GrabbableObject carKeys;
        [SerializeField] private ToggleDevice radio;
        [SerializeField] private AudioSource radioVoice;
        [SerializeField] private List<IntroDirector.VoiceClip> voices = new List<IntroDirector.VoiceClip>();
        [Tooltip("Délai après lequel le combiné laissé pendu au cordon retourne seul sur son support.")]
        [SerializeField] private float autoHangUpDelay = 25f;

        public enum Step { Waiting, Ringing, Call, HangUp, Keys, Leaving }

        public Step CurrentStep { get; private set; } = Step.Waiting;
        public bool CallDone { get; private set; }
        public WallPhone Phone => phone;
        public GrabbableObject CarKeys => carKeys;
        public ToggleDevice Radio => radio;

        private readonly Dictionary<string, AudioClip> voiceById = new Dictionary<string, AudioClip>();
        private AudioSource voice2D;
        private StoryDirector director;
        private bool radioLinesPlayed, speaking;

        public void Configure(Transform playerSpot, WallPhone wallPhone, GrabbableObject keys, ToggleDevice policeRadio, AudioSource radioSource,
            List<IntroDirector.VoiceClip> voiceClips)
        {
            placeJoueur = playerSpot; phone = wallPhone; carKeys = keys; radio = policeRadio; radioVoice = radioSource; voices = voiceClips;
        }

        private void Awake()
        {
            foreach (var v in voices)
                if (v != null && v.clip != null && !string.IsNullOrEmpty(v.id)) voiceById[v.id] = v.clip;
            voice2D = gameObject.AddComponent<AudioSource>();
            voice2D.playOnAwake = false;
            voice2D.spatialBlend = 0f;
            if (radio != null) radio.Toggled += OnRadioToggled;
        }

        private void OnDestroy()
        {
            if (radio != null) radio.Toggled -= OnRadioToggled;
        }

        public override IEnumerator Jouer(StoryDirector storyDirector)
        {
            director = storyDirector;
            if (!CallDone)
            {
                yield return new WaitForSeconds(1f);
                // 1. Le téléphone sonne.
                CurrentStep = Step.Ringing;
                phone.Ring(true);
                director.Objectif("Le téléphone sonne : décrochez",
                    PlatformMode.IsVR
                        ? "Téléphone mural (à droite) : prenez le combiné avec la poignée et portez-le à l'oreille"
                        : $"Téléphone mural (à droite) : visez-le et appuyez sur {InteractKey()}");
                while (phone.Current != WallPhone.State.AtEar) yield return null;

                // 2. La conversation (le joueur garde le combiné ; s'il le lâche, l'appel continue).
                CurrentStep = Step.Call;
                director.Objectif(null);
                phone.Ring(false);
                yield return new WaitForSeconds(0.4f);
                yield return PlayLines(IntroScript.PhoneCall, voice2D);
                CallDone = true;
                StorySaveManager.Instance?.SaveNow();

                CurrentStep = Step.HangUp;
                if (phone.IsOffHook)
                {
                    director.Objectif("Raccrochez le téléphone",
                        PlatformMode.IsVR ? "Reposez le combiné sur son support" : $"Visez le téléphone et appuyez sur {InteractKey()}");
                    float waited = 0f;
                    while (phone.IsOffHook)
                    {
                        // Combiné laissé pendu au cordon : il est raccroché automatiquement au bout d'un moment.
                        waited = phone.Handset.IsHeld ? 0f : waited + Time.deltaTime;
                        if (waited > autoHangUpDelay) phone.HangUp();
                        yield return null;
                    }
                }
            }

            // 3. Les clés : départ.
            CurrentStep = Step.Keys;
            director.Objectif("Prenez vos clés de voiture",
                (PlatformMode.IsVR ? "Sur le bureau : prenez-les avec la poignée ou la gâchette" : $"Sur le bureau : visez-les et appuyez sur {InteractKey()}") +
                "\nFacultatif : le dossier confidentiel (bureau), la radio de police (meuble à tiroirs)");
            while (carKeys != null && !carKeys.WasGrabbed) yield return null;

            CurrentStep = Step.Leaving;
            director.Objectif(null);
            AudioManager.Instance?.PlaySfx(SfxType.Keys);
            yield return new WaitForSeconds(0.5f);
            if (carKeys != null)
            {
                carKeys.Drop();
                carKeys.gameObject.SetActive(false); // dans la poche
            }
            if (radio != null && radio.IsOn) radio.SetOn(false);
            while (speaking) yield return null;
            yield return PlayLines(IntroScript.AfterBriefing, voice2D);
        }

        // ------------------------------------------------------------------ Radio de police (facultatif)

        private void OnRadioToggled(ToggleDevice device)
        {
            if (!device.IsOn || radioLinesPlayed || CurrentStep == Step.Call || CurrentStep == Step.Leaving || director == null) return;
            radioLinesPlayed = true;
            StartCoroutine(PlayLines(IntroScript.PoliceRadio, radioVoice != null ? radioVoice : voice2D));
        }

        // ------------------------------------------------------------------ Répliques (sous-titres + voix enregistrées)

        private IEnumerator PlayLines(IntroLine[] lines, AudioSource source)
        {
            while (speaking) yield return null;
            speaking = true;
            foreach (var line in lines)
            {
                if (line.IsRadio) AudioManager.Instance?.PlaySfxAt(SfxType.RadioSquelch, source.transform.position, 0.7f);
                var overlay = director != null ? director.Overlay : null;
                overlay?.ShowSubtitle(line);
                float duration = IntroDirector.EstimateDuration(line.Text);
                if (voiceById.TryGetValue(line.Id, out var clip) && source != null)
                {
                    source.Stop();
                    source.clip = clip;
                    source.volume = AudioManager.Instance != null ? AudioManager.Instance.SfxVolumeFactor : 1f;
                    source.Play();
                    duration = clip.length + 0.15f;
                }
                yield return new WaitForSeconds(duration);
                overlay?.HideSubtitle();
                yield return new WaitForSeconds(0.3f);
            }
            speaking = false;
        }

        private static string InteractKey() => GameInput.GetKeyboardDisplay(GameInput.Interact);

        // ------------------------------------------------------------------ Sauvegarde

        public string CaptureState() => CallDone ? "call" : string.Empty;

        public void RestoreState(string state) => CallDone = state == "call";
    }
}
