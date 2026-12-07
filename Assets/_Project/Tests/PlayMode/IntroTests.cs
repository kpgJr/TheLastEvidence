using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LastEvidence.Tests
{
    /// <summary>
    /// Introduction cinématique (mode bureau) : parcours complet jusqu'à la scène de crime,
    /// passage de l'introduction, et rediffusion depuis le menu principal.
    /// </summary>
    public class IntroTests
    {
        private const float Speed = 25f;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            PlatformMode.Override(false);
            SaveManager.DeleteSave();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            PlatformMode.Override(null);
            yield return null;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, string what, float realSeconds = 60f)
        {
            float end = Time.realtimeSinceStartup + realSeconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail($"Délai dépassé : {what}");
                // L'ouverture/fermeture des panneaux remet l'échelle de temps à 1 : on accélère en continu.
                if (Time.timeScale > 0f) Time.timeScale = Speed;
                yield return null;
            }
        }

        private static IEnumerator LoadIntro()
        {
            SceneLoader.NewGame();
            yield return WaitUntil(() => IntroDirector.Instance != null && PlayerRig.Current != null, "chargement de l'introduction", 20f);
        }

        [UnityTest]
        public IEnumerator Intro_FullSequence_LeadsToCrimeScene()
        {
            yield return LoadIntro();
            var director = IntroDirector.Instance;
            var rig = PlayerRig.Current;
            Assert.IsTrue(rig.LocomotionLocked, "Le joueur ne doit pas marcher pendant la cinématique.");

            yield return WaitUntil(() => director.PhoneObject.IsActive, "le téléphone sonne");
            director.PhoneObject.Interact(rig);

            yield return WaitUntil(() => director.CarKeysObject.IsActive, "clés de voiture disponibles juste après l'appel");
            Assert.IsTrue(director.CaseFileObject.IsActive && director.RadioObject.IsActive, "Dossier et radio doivent rester consultables (facultatifs).");
            director.CaseFileObject.Interact(rig);
            Assert.IsTrue(UIManager.Instance.AnyPanelOpen, "Le dossier confidentiel doit s'afficher.");
            UIManager.Instance.CloseAll();
            Assert.IsTrue(director.CaseFileObject.WasUsed);
            director.CarKeysObject.Interact(rig);

            yield return WaitUntil(() => director.CurrentPhase == IntroDirector.Phase.Drive, "trajet en voiture");
            yield return WaitUntil(() => director.BuildingDoorObject.IsActive, "porte du bâtiment disponible");
            Assert.IsFalse(rig.LocomotionLocked, "Le joueur doit pouvoir marcher jusqu'à la porte.");
            director.BuildingDoorObject.Interact(rig);

            yield return WaitUntil(() => SceneManager.GetActiveScene().name == SceneLoader.InvestigationScene, "arrivée sur la scène de crime");
            Assert.AreEqual(1f, Time.timeScale, 0.001f);
        }

        /// <summary>
        /// Comme un joueur : viser le téléphone avec la caméra, puis appuyer sur la touche E d'un clavier.
        /// Vérifie aussi que la sonnerie est audible.
        /// </summary>
        [UnityTest]
        public IEnumerator Intro_AimAndPressE_AnswersRingingPhone()
        {
            // En ligne de commande, l'éditeur n'a pas le focus : sans ce réglage, l'Input System ignore le clavier.
            var background = InputSystem.settings.backgroundBehavior;
            var editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return LoadIntro();
                var director = IntroDirector.Instance;
                var rig = PlayerRig.Current;
                yield return WaitUntil(() => director.PhoneObject.IsActive, "le téléphone sonne");
                Time.timeScale = 1f;

                AudioSource ring = null;
                foreach (var src in director.PhoneObject.GetComponentsInChildren<AudioSource>())
                    if (src.clip != null && src.clip.name == "phone_ring") ring = src;
                Assert.IsNotNull(ring, "Pas de source pour la sonnerie.");
                Assert.IsTrue(ring.isPlaying, "La sonnerie doit jouer.");
                Assert.Greater(ring.volume, 0.1f, "La sonnerie est trop faible.");
                Assert.IsFalse(AudioListener.pause, "Le son est en pause.");

                // Orienter la caméra vers le téléphone.
                Vector3 eye = rig.ViewCamera.transform.position;
                Vector3 dir = (director.PhoneObject.transform.position - eye).normalized;
                rig.GetPose(out var pos, out _, out _);
                rig.SetPose(pos, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, Mathf.Asin(-dir.y) * Mathf.Rad2Deg);
                for (int i = 0; i < 3; i++) yield return null;

                var origin = rig.InteractionOrigin;
                string blocker = Physics.Raycast(origin.position, origin.forward, out RaycastHit hit, 2.5f, ~0, QueryTriggerInteraction.Collide)
                    ? $"{hit.collider.name} (parent : {(hit.collider.transform.parent != null ? hit.collider.transform.parent.name : "-")}, " +
                      $"{hit.collider.GetType().Name}, à {hit.distance:0.00} m)"
                    : "rien";
                var interaction = rig.GetComponent<PlayerInteraction>();
                Assert.IsNotNull(interaction, "Le joueur n'a pas de PlayerInteraction.");
                Assert.AreSame(director.PhoneObject, interaction.Current as IntroInteractable,
                    $"Le rayon de visée ne touche pas le téléphone. Objet touché : {blocker}.");

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                for (int i = 0; i < 3; i++) yield return null;
                Assert.IsTrue(director.PhoneObject.WasUsed, "Appuyer sur E en visant le téléphone doit le décrocher.");
                Assert.IsFalse(ring.isPlaying, "La sonnerie doit s'arrêter une fois décroché.");
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.settings.editorInputBehaviorInPlayMode = editorBehavior;
            }
        }

        [UnityTest]
        public IEnumerator Intro_Skip_GoesToCrimeScene()
        {
            yield return LoadIntro();
            IntroDirector.Instance.Skip();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == SceneLoader.InvestigationScene, "saut de l'introduction", 20f);
            Assert.IsFalse(AudioListener.pause);
        }

        [UnityTest]
        public IEnumerator Intro_ReplayFromMenu_ReturnsToMenu()
        {
            SceneLoader.ReplayIntro();
            yield return WaitUntil(() => IntroDirector.Instance != null, "chargement de l'introduction", 20f);
            IntroDirector.Instance.Skip();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == SceneLoader.MainMenuScene, "retour au menu principal", 20f);
        }
    }
}
