using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Metteur en scène de l'introduction cinématique (scène « Intro »). Le joueur, inspecteur de police,
    /// reçoit l'affaire Lemaire :
    ///  1. écran noir, pluie et tonnerre, voix off ;
    ///  2. son bureau de nuit : il décroche le téléphone (dialogue avec la commissaire), consulte le dossier
    ///     confidentiel et écoute les communications de police, puis prend ses clés ;
    ///  3. trajet en voiture sous la pluie ;
    ///  4. devant le siège de Lemaire Capital : l'agent de garde, puis l'entrée dans le bâtiment ;
    ///  5. la porte se verrouille derrière lui : la scène d'enquête commence.
    /// Les changements de lieu se font par fondu au noir, sans déplacer la caméra de force (confort VR).
    /// L'introduction peut être passée à tout moment (Échap / bouton B).
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class IntroDirector : MonoBehaviour
    {
        public enum Phase { Starting, Opening, PhoneCall, Briefing, Departure, Drive, Facade, Ending, Done }

        [Serializable]
        public class VoiceClip
        {
            public string id;
            public AudioClip clip;
        }

        [Serializable]
        public class Setup
        {
            [Header("Décors (un seul actif à la fois)")]
            public GameObject officeSet;
            public GameObject carSet;
            public GameObject facadeSet;
            [Header("Position du joueur dans chaque décor")]
            public Transform officeSpot;
            public Transform carSpot;
            public Transform facadeSpot;
            [Header("Objets interactifs")]
            public IntroInteractable phone;
            public IntroInteractable caseFile;
            public IntroInteractable radio;
            public IntroInteractable carKeys;
            public IntroInteractable buildingDoor;
            public Transform buildingDoorPivot;
            [Header("Sources sonores (positions)")]
            public Transform officeRadioPoint;
            public Transform carRadioPoint;
            public Transform officerPoint;
            public Animator officerAnimator;   // policier Mixamo (null : agent en capsule)
            [Header("Éclairs (déclenchés aux moments forts)")]
            public LightningFlash officeLightning;
            public LightningFlash facadeLightning;
            [Header("Voix enregistrées (Audio/Voice/<id>.wav)")]
            public List<VoiceClip> voices = new List<VoiceClip>();
        }

        public static IntroDirector Instance { get; private set; }

        [SerializeField] private Setup setup = new Setup();

        private readonly Dictionary<string, AudioClip> voiceById = new Dictionary<string, AudioClip>();
        private CinematicOverlay overlay;
        private PlayerRig rig;
        private AudioSource voice2D, officeRadioVoice, carRadioVoice, officerVoice, phoneRing, radioStatic;
        private bool radioPlaying, radioHeard;
        private bool finishing, skipDialogOpen, blockedLastFrame, startAtDrive;

        public Phase CurrentPhase { get; private set; } = Phase.Starting;
        public IntroInteractable PhoneObject => setup.phone;
        public IntroInteractable CaseFileObject => setup.caseFile;
        public IntroInteractable RadioObject => setup.radio;
        public IntroInteractable CarKeysObject => setup.carKeys;
        public IntroInteractable BuildingDoorObject => setup.buildingDoor;
        public bool RadioHeard => radioHeard;

        public void Configure(Setup s) => setup = s;

        private void Awake()
        {
            Instance = this;
            foreach (var v in setup.voices)
                if (v != null && v.clip != null && !string.IsNullOrEmpty(v.id)) voiceById[v.id] = v.clip;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            AudioListener.pause = false;
            if (setup.phone != null) setup.phone.Used -= OnPhoneAnswered;
            if (setup.radio != null) setup.radio.Used -= OnRadioUsed;
        }

        private void Start()
        {
            rig = PlayerRig.Current;
            if (rig != null) rig.LocomotionLocked = true;
            var audio = AudioManager.EnsureExists();
            audio.PlayMusic(AmbienceType.Tension);

            overlay = CinematicOverlay.Create(rig != null ? rig.ViewCamera : Camera.main);
            overlay.SetBlack(1f);
            overlay.SetInteractive(false);

            voice2D = CreateSource(transform, false);
            officeRadioVoice = CreateSource(setup.officeRadioPoint, true);
            carRadioVoice = CreateSource(setup.carRadioPoint, true);
            officerVoice = CreateSource(setup.officerPoint, true);
            phoneRing = CreateSource(setup.phone != null ? setup.phone.transform : transform, true);
            phoneRing.clip = audio.GetClip(SfxType.PhoneRing);
            phoneRing.loop = true;
            radioStatic = CreateSource(setup.officeRadioPoint, true);
            radioStatic.clip = audio.GetAmbience(AmbienceType.RadioStatic);
            radioStatic.loop = true;

            if (setup.phone != null) setup.phone.Used += OnPhoneAnswered;
            if (setup.radio != null) setup.radio.Used += OnRadioUsed;

            // Mode histoire : le bureau a été joué dans la pièce du menu, on commence au trajet en voiture.
            startAtDrive = SceneLoader.IntroStartAtDrive;
            if (startAtDrive)
            {
                ShowSet(setup.carSet);
                PlaceRig(setup.carSpot, 0f);
            }
            else
            {
                ShowSet(setup.officeSet);
                PlaceRig(setup.officeSpot, 30f);
            }
            StartCoroutine(Run());
        }

        private static AudioSource CreateSource(Transform parent, bool spatial)
        {
            var go = new GameObject(spatial ? "VoiceSource3D" : "VoiceSource2D");
            if (parent != null) go.transform.SetParent(parent, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = spatial ? 1f : 0f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1.5f;
            src.maxDistance = 12f;
            if (AudioManager.Instance != null) src.outputAudioMixerGroup = AudioManager.Instance.SfxGroup;
            return src;
        }

        // ------------------------------------------------------------------ Déroulé

        private IEnumerator Run()
        {
            if (!startAtDrive) yield return RunOffice();
            yield return RunFromDrive();
        }

        /// <summary>Étapes 1 et 2 : écran noir, voix off, puis le bureau (téléphone, dossier, radio, clés).</summary>
        private IEnumerator RunOffice()
        {
            // 1. Noir : la pluie, l'orage, la voix off.
            CurrentPhase = Phase.Opening;
            yield return new WaitForSeconds(0.6f);
            overlay.ShowTitle(IntroScript.OpeningTitle, IntroScript.OpeningSubtitle, 1.2f);
            yield return new WaitForSeconds(2.6f);
            if (setup.officeLightning != null) setup.officeLightning.Strike(0.5f);
            overlay.HideTitle(1f);
            // Le bureau apparaît pendant la voix off (l'écran noir ne dure que quelques secondes).
            StartCoroutine(overlay.FadeTo(0f, 4f));
            yield return new WaitForSeconds(0.5f);
            yield return PlayLines(IntroScript.Opening, voice2D);

            // 2. Le bureau : le téléphone sonne.
            CurrentPhase = Phase.PhoneCall;
            yield return new WaitForSeconds(0.5f);
            PlayLoop(phoneRing, 0.8f);
            setup.phone?.SetActive(true);
            overlay.SetInteractive(true);
            overlay.SetObjective(Howto("Décrocher le téléphone", "le téléphone (à droite sur le bureau)"));
            Beckon(setup.phone);
            Vibrate(setup.phone, 1f, 0.4f, 0.6f);          // sonnerie : salves franches
            while (setup.phone != null && !setup.phone.WasUsed) yield return null;

            overlay.SetObjective(null);
            overlay.SetInteractive(false);
            yield return new WaitForSeconds(0.6f);
            yield return PlayLines(IntroScript.PhoneCall, voice2D);
            AudioManager.Instance?.PlaySfx(SfxType.PhonePickup);
            if (setup.officeLightning != null) setup.officeLightning.Strike(1.2f);
            yield return new WaitForSeconds(0.4f);

            // Départ : les clés sont disponibles tout de suite. Le dossier et la radio restent facultatifs,
            // pour le joueur qui veut du contexte avant de partir.
            CurrentPhase = Phase.Departure;
            setup.caseFile?.SetActive(true);
            setup.radio?.SetActive(true);
            setup.carKeys?.SetActive(true);
            overlay.SetInteractive(true);
            Beckon(setup.carKeys);
            Vibrate(setup.carKeys, 0.6f, 0.25f, 1.5f);      // petit sursaut régulier
            // Facultatifs : un frémissement discret, jusqu'au départ.
            Vibrate(setup.caseFile, 0.3f, 0.2f, 2.5f, () => CurrentPhase != Phase.Departure);
            Vibrate(setup.radio, 0.3f, 0.2f, 2.5f, () => radioHeard || radioPlaying || CurrentPhase != Phase.Departure);
            while (!KeysTaken())
            {
                overlay.SetObjective(Howto("Prendre les clés de voiture", "les clés (à gauche sur le bureau)") +
                    "\n<size=70%><color=#9C9384>Facultatif : le dossier confidentiel (au centre) et la radio de police (à droite)</color></size>");
                yield return null;
            }
            overlay.SetObjective(null);
            overlay.SetInteractive(false);
            AudioManager.Instance?.PlaySfx(SfxType.Keys);
            StopRadio();
            // Une dernière pensée pendant le fondu vers la voiture.
            StartCoroutine(overlay.FadeTo(1f, 2.5f));
            yield return PlayLines(IntroScript.AfterBriefing, voice2D);
        }

        /// <summary>Étapes 3 à 5 : le trajet, la façade, la porte, puis la scène de crime.</summary>
        private IEnumerator RunFromDrive()
        {
            // 3. Le trajet.
            CurrentPhase = Phase.Drive;
            StopRadio();
            ShowSet(setup.carSet);
            PlaceRig(setup.carSpot, 0f);
            yield return new WaitForSeconds(0.5f);
            overlay.ShowTitle(null, IntroScript.CarSubtitle, 1f);
            yield return overlay.FadeTo(0f, 2f);
            overlay.HideTitle(1.2f);
            yield return new WaitForSeconds(0.8f);
            yield return PlayLines(IntroScript.Drive, voice2D);
            yield return new WaitForSeconds(0.8f);
            yield return overlay.FadeTo(1f, 1.8f);

            // 4. Devant le siège de Lemaire Capital.
            CurrentPhase = Phase.Facade;
            ShowSet(setup.facadeSet);
            PlaceRig(setup.facadeSpot, 0f);
            yield return new WaitForSeconds(0.8f);
            yield return overlay.FadeTo(0f, 2.5f);
            if (setup.facadeLightning != null) setup.facadeLightning.Strike(0.8f);
            // L'agent fait signe à l'inspecteur qui arrive.
            if (setup.officerAnimator != null && setup.officerAnimator.runtimeAnimatorController != null)
                setup.officerAnimator.SetTrigger("Wave");
            yield return new WaitForSeconds(1.5f);
            yield return PlayLines(IntroScript.Facade, voice2D);
            // Le joueur marche lui-même jusqu'à la porte : transition naturelle vers le hall de l'enquête.
            setup.buildingDoor?.SetActive(true);
            if (rig != null) rig.LocomotionLocked = false;
            overlay.SetInteractive(true);
            overlay.SetObjective(PlatformMode.IsVR
                ? "Entrer dans le bâtiment\n<size=75%><color=#9C9384>Avancez jusqu'à la porte (joystick gauche), pointez-la et appuyez sur la gâchette</color></size>"
                : $"Entrer dans le bâtiment\n<size=75%><color=#9C9384>Avancez jusqu'à la porte (ZQSD / WASD), visez-la et appuyez sur {InteractKey()}</color></size>");
            Beckon(setup.buildingDoor);
            while (setup.buildingDoor != null && !setup.buildingDoor.WasUsed) yield return null;
            if (rig != null) rig.LocomotionLocked = true;
            overlay.SetObjective(null);
            overlay.SetInteractive(false);
            if (setup.buildingDoorPivot != null) StartCoroutine(OpenDoor(setup.buildingDoorPivot));
            yield return new WaitForSeconds(0.7f);
            yield return overlay.FadeTo(1f, 1.6f);

            // 5. La porte se verrouille derrière l'inspecteur : l'enquête commence.
            CurrentPhase = Phase.Ending;
            ShowSet(null);
            AudioManager.Instance?.PlaySfx(SfxType.DoorSlam);
            yield return new WaitForSeconds(0.9f);
            AudioManager.Instance?.PlaySfx(SfxType.LockClick);
            yield return new WaitForSeconds(1.2f);
            yield return PlayLines(IntroScript.Ending, voice2D);
            overlay.ShowTitle(IntroScript.FinalTitle, IntroScript.FinalSubtitle, 2f);
            yield return new WaitForSeconds(4.5f);
            overlay.HideTitle(1.2f);
            yield return new WaitForSeconds(1.4f);
            Finish();
        }

        private bool KeysTaken() =>
            (setup.carKeys == null || setup.carKeys.WasUsed) &&
            (UIManager.Instance == null || !UIManager.Instance.AnyPanelOpen) &&
            (GameManager.Instance == null || GameManager.Instance.State == GameState.Playing);

        private void OnPhoneAnswered()
        {
            if (phoneRing != null) phoneRing.Stop();
            AudioManager.Instance?.PlaySfx(SfxType.PhonePickup);
        }

        private void OnRadioUsed()
        {
            if (!radioPlaying) StartCoroutine(PlayRadio());
        }

        private IEnumerator PlayRadio()
        {
            radioPlaying = true;
            PlayLoop(radioStatic, 0.35f);
            yield return new WaitForSeconds(0.6f);
            yield return PlayLines(IntroScript.PoliceRadio, officeRadioVoice);
            radioHeard = true;
            radioPlaying = false;
        }

        private void StopRadio()
        {
            if (radioStatic != null) radioStatic.Stop();
        }

        private IEnumerator PlayLines(IntroLine[] lines, AudioSource defaultSource)
        {
            foreach (var line in lines) yield return PlayLine(line, defaultSource);
        }

        private IEnumerator PlayLine(IntroLine line, AudioSource defaultSource)
        {
            AudioSource src = defaultSource;
            if (line.Speaker == IntroSpeaker.Officer && officerVoice != null) src = officerVoice;
            else if (line.IsRadio && CurrentPhase == Phase.Drive && carRadioVoice != null) src = carRadioVoice;

            if (line.IsRadio)
            {
                if (src != null && src.spatialBlend > 0f) AudioManager.Instance?.PlaySfxAt(SfxType.RadioSquelch, src.transform.position, 0.8f);
                else AudioManager.Instance?.PlaySfx(SfxType.RadioSquelch, 0.6f);
                yield return new WaitForSeconds(0.35f);
            }

            overlay.ShowSubtitle(line);
            float duration = EstimateDuration(line.Text);
            if (voiceById.TryGetValue(line.Id, out var clip) && src != null)
            {
                src.Stop();
                src.clip = clip;
                src.volume = AudioManager.Instance != null ? AudioManager.Instance.SfxVolumeFactor : 1f;
                src.Play();
                duration = clip.length + 0.15f;
            }
            yield return new WaitForSeconds(duration);
            overlay.HideSubtitle();
            yield return new WaitForSeconds(0.35f);
        }

        /// <summary>Durée d'affichage d'une réplique sans enregistrement (vitesse de lecture confortable).</summary>
        public static float EstimateDuration(string text) => Mathf.Max(2.4f, (text?.Length ?? 0) * 0.062f);

        private static void PlayLoop(AudioSource src, float volume)
        {
            if (src == null || src.clip == null) return;
            src.volume = volume * (AudioManager.Instance != null ? AudioManager.Instance.SfxVolumeFactor : 1f);
            src.Play();
        }

        private static IEnumerator OpenDoor(Transform pivot)
        {
            AudioManager.Instance?.PlaySfxAt(SfxType.DoorOpen, pivot.position);
            Quaternion from = pivot.localRotation;
            Quaternion to = from * Quaternion.Euler(0, -100f, 0);
            for (float t = 0; t < 1f; t += Time.deltaTime / 1.6f)
            {
                pivot.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0, 1, t));
                yield return null;
            }
            pivot.localRotation = to;
        }

        private void ShowSet(GameObject set)
        {
            foreach (var s in new[] { setup.officeSet, setup.carSet, setup.facadeSet })
                if (s != null) s.SetActive(s == set);
        }

        private void PlaceRig(Transform spot, float pitch)
        {
            if (rig == null || spot == null) return;
            rig.SetPose(spot.position, spot.eulerAngles.y, pitch);
        }

        // ------------------------------------------------------------------ Aide au joueur

        private static string InteractKey() => GameInput.GetKeyboardDisplay(GameInput.Interact);

        /// <summary>Objectif accompagné du geste à faire, adapté au clavier/souris ou à la manette VR.</summary>
        private static string Howto(string objective, string target)
        {
            string how = PlatformMode.IsVR
                ? $"Pointez {target} avec la manette droite et appuyez sur la gâchette"
                : $"Visez {target} et appuyez sur {InteractKey()}";
            return $"{objective}\n<size=75%><color=#9C9384>{how}</color></size>";
        }

        /// <summary>Fait clignoter doucement l'objet attendu tant qu'il n'a pas été utilisé.</summary>
        private void Beckon(IntroInteractable target, Func<bool> doneWhen = null)
        {
            if (target != null) StartCoroutine(BeckonRoutine(target, doneWhen));
        }

        /// <summary>Fait vibrer l'objet (composant Vibrator) jusqu'à ce qu'il soit utilisé.</summary>
        private void Vibrate(IntroInteractable target, float strength, float burstOn, float burstOff, Func<bool> doneWhen = null)
        {
            if (target != null) StartCoroutine(VibrateRoutine(target, strength, burstOn, burstOff, doneWhen));
        }

        private IEnumerator VibrateRoutine(IntroInteractable target, float strength, float burstOn, float burstOff, Func<bool> doneWhen)
        {
            var vibrator = target.GetComponent<Vibrator>();
            if (vibrator == null) vibrator = target.gameObject.AddComponent<Vibrator>();
            vibrator.StartVibrating(strength, burstOn, burstOff);
            // En VR, les manettes vibrent au même rythme que l'objet (une impulsion par salve).
            float cycle = burstOn + burstOff;
            int lastBurst = -1;
            while (vibrator != null && target.IsActive && !target.WasUsed && (doneWhen == null || !doneWhen()))
            {
                int burst = cycle > 0f ? Mathf.FloorToInt(Time.time / cycle) : 0;
                if (burst != lastBurst && strength >= 0.5f)
                {
                    lastBurst = burst;
                    Haptics.Pulse(0.6f * strength, burstOn, bothHands: strength >= 1f);
                }
                yield return null;
            }
            if (vibrator != null) vibrator.Stop();
            if (target.WasUsed) Haptics.Pulse(0.7f, 0.06f);   // petit « clic » dans la main
        }

        private IEnumerator BeckonRoutine(IntroInteractable target, Func<bool> doneWhen)
        {
            var highlight = target.GetComponent<InteractableHighlight>();
            var interaction = rig != null ? rig.GetComponent<PlayerInteraction>() : null;
            if (highlight == null) yield break;
            bool on = false;
            while (target.IsActive && !target.WasUsed && (doneWhen == null || !doneWhen()))
            {
                // Pas de clignotement quand le joueur vise déjà l'objet (PlayerInteraction le surligne).
                bool aimed = interaction != null && ReferenceEquals(interaction.Current, target);
                if (!aimed)
                {
                    on = !on;
                    highlight.SetHighlighted(on);
                }
                yield return new WaitForSeconds(on ? 0.45f : 0.75f);
            }
            if (interaction == null || !ReferenceEquals(interaction.Current, target)) highlight.SetHighlighted(false);
        }

        // ------------------------------------------------------------------ Passer l'introduction

        private void Update()
        {
            if (finishing) return;
            var gm = GameManager.Instance;
            bool uiOpen = UIManager.Instance != null && UIManager.Instance.AnyPanelOpen;

            if (skipDialogOpen)
            {
                // Boîte fermée sans choix (Échap / B) : on reprend.
                if (!uiOpen) ResumeFromSkip();
                return;
            }

            bool blocked = uiOpen || (gm != null && gm.State != GameState.Playing);
            // blockedLastFrame évite qu'Échap, utilisé pour fermer un document ou reposer un objet, ouvre aussi cette boîte.
            if (!blocked && !blockedLastFrame &&
                (GameInput.Pause.WasPressedThisFrame() || GameInput.Cancel.WasPressedThisFrame()))
                AskSkip();
        }

        private void LateUpdate()
        {
            var gm = GameManager.Instance;
            blockedLastFrame = (UIManager.Instance != null && UIManager.Instance.AnyPanelOpen) ||
                               (gm != null && gm.State != GameState.Playing);
        }

        private void AskSkip()
        {
            if (ConfirmDialog.Instance == null) { Skip(); return; }
            skipDialogOpen = true;
            ConfirmDialog.Instance.Show(SceneLoader.IntroReplay
                    ? "Passer l'introduction ?\nVous reviendrez au menu principal."
                    : "Passer l'introduction ?\nL'enquête commencera directement sur la scène de crime.",
                "Passer", "Continuer l'introduction", Skip, ResumeFromSkip);
            // Le panneau de confirmation remet l'échelle de temps à 1 : on fige l'introduction après son ouverture.
            Time.timeScale = 0f;
            AudioListener.pause = true;
        }

        private void ResumeFromSkip()
        {
            skipDialogOpen = false;
            AudioListener.pause = false;
            Time.timeScale = 1f;
        }

        /// <summary>Termine l'introduction immédiatement (menu « Passer » ou tests).</summary>
        public void Skip() => Finish();

        private void Finish()
        {
            if (finishing) return;
            finishing = true;
            skipDialogOpen = false;
            CurrentPhase = Phase.Done;
            AudioListener.pause = false;
            Time.timeScale = 1f;
            StopAllCoroutines();
            SceneLoader.CompleteIntro();
        }
    }
}
