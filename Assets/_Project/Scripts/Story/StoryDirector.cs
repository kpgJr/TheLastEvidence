using System;
using System.Collections;
using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Mode histoire, dans la pièce du menu (le bureau du détective) :
    ///  1. le tableau-menu se grise (visible, plus cliquable) ;
    ///  2. le joueur recule du tableau jusqu'au bureau (TitleSequence.Reculer, même mouvement que l'arrivée) ;
    ///  3. le contrôle est activé (déplacement, interactions, saisie d'objets) et l'état des objets est restauré ;
    ///  4. le bureau se joue (StoryOffice : téléphone, dossier, radio, clés…) ;
    ///  5. fondu au noir et trajet en voiture (scène Intro, à partir de la voiture).
    /// Échap / B : proposer de passer l'histoire. La progression est sauvegardée dans story.json (StorySave).
    /// </summary>
    public class StoryDirector : MonoBehaviour
    {
        /// <summary>Place des pieds du joueur devant le bureau quand la scène ne fournit pas de StoryOffice.</summary>
        public static readonly Vector3 PlaceBureauParDefaut = new Vector3(-1.3f, 0f, 1.25f);

        public static StoryDirector Instance { get; private set; }

        public enum Etape { Demarrage, Recul, Bureau, Depart, Termine }

        public Etape EtapeCourante { get; private set; } = Etape.Demarrage;
        public CinematicOverlay Overlay { get; private set; }
        public PlayerRig Rig { get; private set; }
        public StoryOffice Bureau { get; private set; }

        private PostItMenu menu;
        private TitleSequence sequence;
        private bool skipDialogOpen, blockedLastFrame, finishing;

        /// <summary>
        /// Lance le mode histoire depuis le menu. « nouvelle » : efface les sauvegardes et recommence ;
        /// sinon l'histoire en cours reprend là où elle s'était arrêtée.
        /// </summary>
        public static void Demarrer(bool nouvelle)
        {
            if (Instance != null) return;
            if (nouvelle) SceneLoader.DeleteAllSaves();
            if (!nouvelle && StorySave.TryRead(out var data) && data.phase == StoryPhase.Voiture)
            {
                // Le bureau était terminé : on reprend directement au trajet en voiture.
                SceneLoader.ContinueStoryToCar();
                return;
            }
            new GameObject("StoryDirector").AddComponent<StoryDirector>();
        }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            AudioListener.pause = false;
        }

        private IEnumerator Start()
        {
            // Systèmes de jeu absents de la scène du menu.
            if (GameManager.Instance == null) gameObject.AddComponent<GameManager>();
            if (ObjectInspectionManager.Instance == null) gameObject.AddComponent<ObjectInspectionManager>();
            if (DocumentUI.Instance == null && UIRoot.Instance != null) UIRoot.Instance.gameObject.AddComponent<DocumentUI>();
            var saves = gameObject.AddComponent<StorySaveManager>();

            menu = FindAnyObjectByType<PostItMenu>();
            sequence = FindAnyObjectByType<TitleSequence>();
            Bureau = FindAnyObjectByType<StoryOffice>();
            Rig = PlayerRig.Current;
            if (menu != null) menu.Verrouiller(true);
            UIManager.Instance?.CloseAll();

            // Reprise : état des objets (tiroirs, lampes, objets déplacés, verres cassés…).
            if (StorySave.TryRead(out var data) && data.phase == StoryPhase.Bureau) saves.Restore(data);
            saves.Phase = StoryPhase.Bureau;
            saves.SaveNow();

            Overlay = CinematicOverlay.Create(Rig != null ? Rig.ViewCamera : Camera.main);
            Overlay.SetBlack(0f);
            Overlay.SetInteractive(false);
            yield return null;

            // Recul du tableau jusqu'au bureau.
            EtapeCourante = Etape.Recul;
            Vector3 pieds = Bureau != null && Bureau.PlaceJoueur != null ? Bureau.PlaceJoueur.position : PlaceBureauParDefaut;
            float hauteurYeux = Rig != null ? Rig.ViewCamera.transform.position.y - Rig.transform.position.y : 1.6f;
            bool arrive = false;
            if (sequence != null) sequence.Reculer(pieds + Vector3.up * hauteurYeux, () => arrive = true);
            else
            {
                if (Rig != null) Rig.SetPose(pieds, Rig.transform.eulerAngles.y, 0f);
                arrive = true;
            }
            while (!arrive) yield return null;

            // Contrôle activé : déplacement, interactions.
            RigFactory.ActiverGameplay(Rig);
            Overlay.SetInteractive(true);
            EtapeCourante = Etape.Bureau;

            if (Bureau != null) yield return Bureau.Jouer(this);
            else yield return new WaitForSeconds(0.5f);

            // Départ : fondu au noir, puis le trajet en voiture.
            EtapeCourante = Etape.Depart;
            Overlay.SetObjective(null);
            Overlay.SetInteractive(false);
            if (Rig != null) Rig.LocomotionLocked = true;
            yield return Overlay.FadeTo(1f, 1.5f);
            Finish(false);
        }

        /// <summary>Objectif affiché en haut de l'écran, avec le geste adapté au clavier ou aux manettes.</summary>
        public void Objectif(string objectif, string geste = null)
        {
            if (Overlay == null) return;
            Overlay.SetObjective(string.IsNullOrEmpty(geste) ? objectif : $"{objectif}\n<size=75%><color=#9C9384>{geste}</color></size>");
        }

        // ------------------------------------------------------------------ Passer l'histoire

        private void Update()
        {
            if (finishing || EtapeCourante == Etape.Demarrage) return;
            var gm = GameManager.Instance;
            bool uiOpen = UIManager.Instance != null && UIManager.Instance.AnyPanelOpen;
            if (skipDialogOpen)
            {
                if (!uiOpen) ResumeFromSkip();
                return;
            }
            bool blocked = uiOpen || (gm != null && gm.State != GameState.Playing) ||
                           (ObjectInspectionManager.Instance != null && ObjectInspectionManager.Instance.IsInspecting);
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
            ConfirmDialog.Instance.Show("Passer le mode histoire ?\nL'enquête commencera directement sur la scène de crime.",
                "Passer", "Continuer l'histoire", Skip, ResumeFromSkip);
            Time.timeScale = 0f;
            AudioListener.pause = true;
        }

        private void ResumeFromSkip()
        {
            skipDialogOpen = false;
            AudioListener.pause = false;
            Time.timeScale = 1f;
        }

        /// <summary>Passe l'histoire : directement sur la scène de crime (menu « Passer » ou tests).</summary>
        public void Skip() => Finish(true);

        private void Finish(bool skipped)
        {
            if (finishing) return;
            finishing = true;
            EtapeCourante = Etape.Termine;
            AudioListener.pause = false;
            Time.timeScale = 1f;
            StopAllCoroutines();
            if (StorySaveManager.Instance != null)
            {
                StorySaveManager.Instance.Phase = skipped ? StoryPhase.Terminee : StoryPhase.Voiture;
                StorySaveManager.Instance.SaveNow();
            }
            if (skipped) SceneLoader.SkipStory();
            else SceneLoader.ContinueStoryToCar();
        }
    }

    /// <summary>
    /// Contenu du bureau du détective pour le mode histoire (placé par le générateur de la scène MainMenu).
    /// Jouer() déroule l'étape du bureau et se termine quand le joueur part (clés prises).
    /// </summary>
    public abstract class StoryOffice : MonoBehaviour
    {
        [Tooltip("Place des pieds du joueur à la fin du recul, face au bureau.")]
        [SerializeField] protected Transform placeJoueur;

        public Transform PlaceJoueur => placeJoueur;

        public abstract IEnumerator Jouer(StoryDirector director);
    }
}
