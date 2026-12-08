using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.XR;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LastEvidence.Tests
{
    /// <summary>
    /// Introduction cinématique en mode VR, jouée comme sur un Meta Quest : un casque et deux manettes
    /// simulés dans l'Input System (mêmes usages que les manettes Touch OpenXR), visée avec la manette
    /// droite, gâchette pour interagir, B pour fermer un document ou passer l'introduction.
    /// Complète aussi les tests PC avec la touche Échap.
    /// </summary>
    public class IntroVRTests
    {
        private const float Speed = 25f;

        /// <summary>Manette Touch simulée : uniquement les contrôles utilisés par le jeu, avec les usages OpenXR.</summary>
        private const string ControllerLayout = @"{
            ""name"": ""TestQuestTouchController"",
            ""extend"": ""XRController"",
            ""controls"": [
                { ""name"": ""pointerPosition"", ""layout"": ""Vector3"" },
                { ""name"": ""pointerRotation"", ""layout"": ""Quaternion"" },
                { ""name"": ""trigger"", ""layout"": ""Axis"", ""usages"": [ ""Trigger"" ] },
                { ""name"": ""triggerPressed"", ""layout"": ""Button"", ""usages"": [ ""TriggerButton"" ] },
                { ""name"": ""grip"", ""layout"": ""Axis"", ""usages"": [ ""Grip"" ] },
                { ""name"": ""gripPressed"", ""layout"": ""Button"", ""usages"": [ ""GripButton"" ] },
                { ""name"": ""primaryButton"", ""layout"": ""Button"", ""usages"": [ ""PrimaryButton"" ] },
                { ""name"": ""secondaryButton"", ""layout"": ""Button"", ""usages"": [ ""SecondaryButton"" ] },
                { ""name"": ""menu"", ""layout"": ""Button"", ""usages"": [ ""MenuButton"" ] },
                { ""name"": ""thumbstick"", ""layout"": ""Stick"", ""usages"": [ ""Primary2DAxis"" ] },
                { ""name"": ""thumbstickClicked"", ""layout"": ""Button"", ""usages"": [ ""Primary2DAxisClick"" ] }
            ]
        }";

        private XRHMD hmd;
        private XRController left, right;
        private InputSettings.BackgroundBehavior background;
        private InputSettings.EditorInputBehaviorInPlayMode editorBehavior;

        // État voulu de chaque appareil (réécrit en entier à chaque envoi).
        private Vector3 headPos = new Vector3(0, 1.65f, 0);
        private Quaternion headRot = Quaternion.identity;
        private Vector3 rightPos = new Vector3(0.2f, 1.3f, 0.3f);
        private Quaternion rightRot = Quaternion.identity;
        private bool rightTrigger, rightB;
        private Vector2 leftStick;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            SaveManager.DeleteSave();
            // En ligne de commande, l'éditeur n'a pas le focus : sans ce réglage, l'Input System ignore les appareils.
            background = InputSystem.settings.backgroundBehavior;
            editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            foreach (var d in new InputDevice[] { hmd, left, right })
                if (d != null && d.added) InputSystem.RemoveDevice(d);
            hmd = null; left = right = null;
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorBehavior;
            PlatformMode.Override(null);
            yield return null;
        }

        // ------------------------------------------------------------------ Casque et manettes simulés

        private void AddQuest()
        {
            InputSystem.RegisterLayout(ControllerLayout);
            hmd = InputSystem.AddDevice<XRHMD>();
            left = (XRController)InputSystem.AddDevice("TestQuestTouchController");
            right = (XRController)InputSystem.AddDevice("TestQuestTouchController");
            InputSystem.SetDeviceUsage(left, UnityEngine.InputSystem.CommonUsages.LeftHand);
            InputSystem.SetDeviceUsage(right, UnityEngine.InputSystem.CommonUsages.RightHand);
            Send();
        }

        private void Send()
        {
            using (StateEvent.From(hmd, out var ev))
            {
                hmd.centerEyePosition.WriteValueIntoEvent(headPos, ev);
                hmd.centerEyeRotation.WriteValueIntoEvent(headRot, ev);
                hmd.trackingState.WriteValueIntoEvent(3, ev);   // position + rotation valides
                hmd.isTracked.WriteValueIntoEvent(1f, ev);
                InputSystem.QueueEvent(ev);
            }
            using (StateEvent.From(right, out var ev))
            {
                ((Vector3Control)right["pointerPosition"]).WriteValueIntoEvent(rightPos, ev);
                ((QuaternionControl)right["pointerRotation"]).WriteValueIntoEvent(rightRot, ev);
                ((AxisControl)right["trigger"]).WriteValueIntoEvent(rightTrigger ? 1f : 0f, ev);
                ((ButtonControl)right["triggerPressed"]).WriteValueIntoEvent(rightTrigger ? 1f : 0f, ev);
                ((ButtonControl)right["secondaryButton"]).WriteValueIntoEvent(rightB ? 1f : 0f, ev);
                InputSystem.QueueEvent(ev);
            }
            using (StateEvent.From(left, out var ev))
            {
                ((StickControl)left["thumbstick"]).WriteValueIntoEvent(leftStick, ev);
                InputSystem.QueueEvent(ev);
            }
        }

        private IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) { Send(); yield return null; }
        }

        /// <summary>
        /// Pousse le joystick gauche pendant une durée de jeu donnée, au rythme d'un Quest (72 Hz) : en batchmode
        /// l'éditeur tourne à plusieurs milliers d'images/s et chaque pas serait sous le minMoveDistance du CharacterController.
        /// </summary>
        private IEnumerator HoldLeftStick(Vector2 value, float seconds)
        {
            leftStick = value;
            Time.captureDeltaTime = 1f / 72f;
            try
            {
                for (int i = 0; i < Mathf.CeilToInt(seconds * 72f); i++) { Send(); yield return null; }
            }
            finally { Time.captureDeltaTime = 0f; }
            leftStick = Vector2.zero;
            yield return Frames(2);
        }

        /// <summary>Appui bref sur un bouton (une image enfoncé, puis relâché).</summary>
        private IEnumerator Tap(Action<bool> button)
        {
            button(true);
            yield return Frames(2);
            button(false);
            yield return Frames(3);
        }

        private IEnumerator PullTrigger() => Tap(v => rightTrigger = v);
        private IEnumerator PressB() => Tap(v => rightB = v);

        /// <summary>Pointe la manette droite (tenue sous la tête) vers une cible, comme le ferait le joueur.</summary>
        private IEnumerator AimRightController(VRPlayerController rig, Transform target)
        {
            Transform offset = rig.InteractionOrigin.parent;   // CameraOffset (espace de suivi)
            for (int i = 0; i < 4; i++)
            {
                Vector3 hand = rig.ViewCamera.transform.position + Vector3.down * 0.35f;
                Vector3 bounds = TargetCenter(target);
                rightPos = offset.InverseTransformPoint(hand);
                rightRot = Quaternion.Inverse(offset.rotation) * Quaternion.LookRotation(bounds - hand);
                yield return Frames(2);
            }
        }

        private static Vector3 TargetCenter(Transform target)
        {
            var col = target.GetComponentInChildren<Collider>();
            return col != null ? col.bounds.center : target.position;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, string what, float realSeconds = 60f, Action each = null)
        {
            float end = Time.realtimeSinceStartup + realSeconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail($"Délai dépassé : {what}");
                if (Time.timeScale > 0f) Time.timeScale = Speed;
                each?.Invoke();
                yield return null;
            }
        }

        private IEnumerator LoadIntroVR()
        {
            PlatformMode.Override(true);
            AddQuest();
            SceneLoader.NewGame();
            yield return WaitUntil(() => IntroDirector.Instance != null && PlayerRig.Current != null, "chargement de l'introduction", 20f, Send);
        }

        private static string Describe(VRPlayerController rig)
        {
            var o = rig.InteractionOrigin;
            return Physics.Raycast(o.position, o.forward, out RaycastHit hit, 2.5f, ~0, QueryTriggerInteraction.Collide)
                ? $"{hit.collider.name} à {hit.distance:0.00} m"
                : "rien (à moins de 2,5 m)";
        }

        private IEnumerator AimAndUse(VRPlayerController rig, IntroInteractable target, string what)
        {
            Time.timeScale = 1f;
            yield return AimRightController(rig, target.transform);
            var interaction = rig.GetComponent<PlayerInteraction>();
            Assert.IsNotNull(interaction, "Le rig VR n'a pas de PlayerInteraction.");
            Assert.AreSame(target, interaction.Current as IntroInteractable,
                $"La manette droite ne vise pas {what}. Rayon : {Describe(rig)}.");
            yield return PullTrigger();
            Assert.IsTrue(target.WasUsed || !target.IsActive, $"La gâchette doit utiliser {what}.");
        }

        // ------------------------------------------------------------------ Tests VR

        [UnityTest]
        public IEnumerator Intro_VR_RigOverlayAndTracking()
        {
            yield return LoadIntroVR();
            var rig = PlayerRig.Current as VRPlayerController;
            Assert.IsNotNull(rig, "En VR, l'introduction doit créer le rig VR (XR Origin).");
            Assert.IsTrue(rig.LocomotionLocked, "Pas de déplacement au joystick pendant la cinématique.");

            var fade = GameObject.Find("FadeCanvas");
            Assert.IsNotNull(fade, "Pas de fondu au noir.");
            Assert.AreEqual(RenderMode.WorldSpace, fade.GetComponent<Canvas>().renderMode, "En VR le fondu doit être une plaque en espace monde.");
            Assert.IsTrue(fade.transform.IsChildOf(rig.ViewCamera.transform), "Le fondu doit suivre la tête.");
            Assert.IsNull(GameObject.Find("LetterboxTop"), "Pas de bandes noires en VR.");

            // Le suivi de la tête est appliqué à la caméra (hauteur des yeux).
            yield return Frames(5);
            float eyeHeight = rig.ViewCamera.transform.position.y - rig.transform.position.y;
            Assert.AreEqual(headPos.y, eyeHeight, 0.1f, "La caméra ne suit pas le casque.");

            // Joystick gauche : aucun déplacement tant que l'introduction verrouille la marche.
            Time.timeScale = 1f;
            Vector3 before = rig.transform.position;
            yield return HoldLeftStick(new Vector2(0, 1), 1f);
            Vector3 delta = rig.transform.position - before; delta.y = 0;
            Assert.Less(delta.magnitude, 0.05f, "Le joueur a marché alors que la cinématique le bloque.");
        }

        [UnityTest]
        public IEnumerator Intro_VR_PlayWithControllers_LeadsToCrimeScene()
        {
            yield return LoadIntroVR();
            var director = IntroDirector.Instance;
            var rig = (VRPlayerController)PlayerRig.Current;

            yield return WaitUntil(() => director.PhoneObject.IsActive, "le téléphone sonne", 60f, Send);
            yield return AimAndUse(rig, director.PhoneObject, "le téléphone");
            Assert.IsTrue(director.PhoneObject.WasUsed);

            yield return WaitUntil(() => director.CarKeysObject.IsActive, "clés disponibles", 60f, Send);
            Time.timeScale = 1f;
            // Le dossier : s'ouvre à la gâchette, se ferme avec B... sans ouvrir la boîte « Passer l'introduction ».
            yield return AimRightController(rig, director.CaseFileObject.transform);
            yield return PullTrigger();
            Assert.IsTrue(UIManager.Instance.AnyPanelOpen, $"Le dossier confidentiel doit s'afficher. Rayon : {Describe(rig)}.");
            yield return PressB();
            yield return Frames(3);
            Assert.IsFalse(UIManager.Instance.AnyPanelOpen, "B doit fermer le dossier (et ne pas proposer de passer l'introduction).");
            Assert.AreEqual(1f, Time.timeScale, 0.001f, "Fermer le dossier ne doit pas figer l'introduction.");
            Assert.IsTrue(director.CaseFileObject.WasUsed);

            yield return AimAndUse(rig, director.CarKeysObject, "les clés");

            yield return WaitUntil(() => director.CurrentPhase == IntroDirector.Phase.Drive, "trajet en voiture", 60f, Send);
            Time.timeScale = 1f;
            Vector3 seat = rig.transform.position;
            yield return HoldLeftStick(new Vector2(0, 1), 1f);   // joystick poussé : la marche reste bloquée
            Assert.Less(Vector3.Distance(seat, rig.transform.position), 0.1f, "Le joueur VR doit rester assis dans la voiture.");

            yield return WaitUntil(() => director.BuildingDoorObject.IsActive, "porte du bâtiment", 90f, Send);
            Time.timeScale = 1f;
            Assert.IsFalse(rig.LocomotionLocked, "Le joueur doit pouvoir marcher jusqu'à la porte.");
            // Joystick gauche : on avance.
            Vector3 start = rig.transform.position;
            yield return HoldLeftStick(new Vector2(0, 1), 1f);
            Vector3 walked = rig.transform.position - start; walked.y = 0;
            Assert.Greater(walked.magnitude, 1f, "Le joystick gauche doit faire avancer le joueur devant le bâtiment (1,8 m/s).");

            // Se placer devant la porte (comme après quelques pas) puis la pointer.
            Transform door = director.BuildingDoorObject.transform;
            Vector3 doorCenter = TargetCenter(door);
            Vector3 away = rig.transform.position - doorCenter; away.y = 0;
            Vector3 spot = new Vector3(doorCenter.x, rig.transform.position.y, doorCenter.z) + away.normalized * 1.4f;
            rig.SetPose(spot, Quaternion.LookRotation(-away).eulerAngles.y, 0f);
            yield return Frames(3);
            yield return AimAndUse(rig, director.BuildingDoorObject, "la porte du bâtiment");

            yield return WaitUntil(() => SceneManager.GetActiveScene().name == SceneLoader.InvestigationScene, "arrivée sur la scène de crime", 60f, Send);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);
            yield return WaitUntil(() => PlayerRig.Current != null, "rig de l'enquête", 10f, Send);
            Assert.IsInstanceOf<VRPlayerController>(PlayerRig.Current, "L'enquête doit continuer en VR.");
            Assert.IsFalse(PlayerRig.Current.LocomotionLocked, "Le joueur doit pouvoir se déplacer dans l'enquête.");
            Time.timeScale = 1f;
            yield return Frames(10);
            Vector3 inv0 = PlayerRig.Current.transform.position;
            yield return HoldLeftStick(new Vector2(0, 1), 1f);
            Vector3 invWalked = PlayerRig.Current.transform.position - inv0; invWalked.y = 0;
            Assert.Greater(invWalked.magnitude, 0.3f, "Le joystick gauche doit déplacer le joueur VR dans l'enquête.");
        }

        [UnityTest]
        public IEnumerator Intro_VR_ButtonB_AsksToSkip_ThenSkips()
        {
            yield return LoadIntroVR();
            yield return WaitUntil(() => IntroDirector.Instance.CurrentPhase == IntroDirector.Phase.PhoneCall, "le bureau", 60f, Send);
            Time.timeScale = 1f;

            // B : la boîte s'ouvre et l'introduction se fige.
            yield return PressB();
            Assert.IsTrue(UIManager.Instance.AnyPanelOpen, "B doit proposer de passer l'introduction.");
            Assert.AreEqual(0f, Time.timeScale, "L'introduction doit être figée pendant la question.");
            Assert.IsTrue(AudioListener.pause);

            // B de nouveau : on referme sans choisir, l'introduction reprend.
            yield return PressB();
            Assert.IsFalse(UIManager.Instance.AnyPanelOpen, "B doit refermer la boîte.");
            Assert.AreEqual(1f, Time.timeScale, 0.001f, "L'introduction doit reprendre.");
            Assert.IsFalse(AudioListener.pause);
            Assert.AreNotEqual(IntroDirector.Phase.Done, IntroDirector.Instance.CurrentPhase);

            // B puis « Passer ».
            yield return PressB();
            Assert.IsTrue(UIManager.Instance.AnyPanelOpen);
            Choose(true);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == SceneLoader.InvestigationScene, "saut de l'introduction", 20f, Send);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);
            Assert.IsFalse(AudioListener.pause);
        }

        // ------------------------------------------------------------------ Test PC (touche Échap)

        [UnityTest]
        public IEnumerator Intro_Desktop_Escape_AsksToSkip_ThenResumes()
        {
            PlatformMode.Override(false);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                SceneLoader.NewGame();
                yield return WaitUntil(() => IntroDirector.Instance != null && PlayerRig.Current != null, "chargement de l'introduction", 20f);
                Assert.IsInstanceOf<PlayerController>(PlayerRig.Current, "Sur PC, l'introduction doit créer le rig clavier/souris.");
                Assert.IsNotNull(GameObject.Find("LetterboxTop"), "Bandes noires de cinéma attendues sur PC.");
                yield return WaitUntil(() => IntroDirector.Instance.PhoneObject.IsActive, "le téléphone sonne", 60f);
                Time.timeScale = 1f;

                IEnumerator Escape()
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    for (int i = 0; i < 3; i++) yield return null;
                }

                yield return Escape();
                Assert.IsTrue(UIManager.Instance.AnyPanelOpen, "Échap doit proposer de passer l'introduction.");
                Assert.AreEqual(0f, Time.timeScale);
                yield return Escape();
                Assert.IsFalse(UIManager.Instance.AnyPanelOpen, "Échap doit refermer la boîte.");
                Assert.AreEqual(1f, Time.timeScale, 0.001f);
                Assert.IsFalse(AudioListener.pause);

                // Pendant la lecture du dossier, Échap le ferme sans ouvrir la boîte.
                var director = IntroDirector.Instance;
                director.PhoneObject.Interact(PlayerRig.Current);
                yield return WaitUntil(() => director.CaseFileObject.IsActive, "dossier disponible", 60f);
                Time.timeScale = 1f;
                director.CaseFileObject.Interact(PlayerRig.Current);
                Assert.IsTrue(UIManager.Instance.AnyPanelOpen);
                yield return Escape();
                Assert.IsFalse(UIManager.Instance.AnyPanelOpen, "Échap doit fermer le dossier sans ouvrir une autre boîte.");
                Assert.AreEqual(1f, Time.timeScale, 0.001f);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
            }
        }

        private static void Choose(bool confirm)
        {
            var dialog = ConfirmDialog.Instance;
            Assert.IsNotNull(dialog, "Pas de boîte de confirmation.");
            typeof(ConfirmDialog).GetMethod("Choose", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(dialog, new object[] { confirm });
        }
    }
}
