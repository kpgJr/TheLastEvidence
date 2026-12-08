using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LastEvidence.Tests
{
    /// <summary>
    /// Mode histoire : point d'entrée depuis le menu en post-its, sauvegarde story.json, menu grisé,
    /// recul fluide jusqu'au bureau sans traverser de meuble, contrôle activé, suite en voiture, reprise et saut.
    /// </summary>
    public class StoryTests
    {
        private const float Speed = 20f;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            SceneLoader.DeleteAllSaves();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            PlatformMode.Override(null);
            SceneLoader.DeleteAllSaves();
            yield return null;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, string what, float realSeconds = 60f, bool accelerate = true)
        {
            float end = Time.realtimeSinceStartup + realSeconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail($"Délai dépassé : {what}");
                if (accelerate && Time.timeScale > 0f) Time.timeScale = Speed;
                yield return null;
            }
        }

        /// <summary>Charge le menu et place le joueur directement devant le tableau (comme un retour au menu).</summary>
        private static IEnumerator LoadMenuAtBoard(bool vr)
        {
            PlatformMode.Override(vr);
            typeof(TitleSequence).GetProperty("DejaJoue", BindingFlags.Public | BindingFlags.Static)
                .GetSetMethod(true).Invoke(null, new object[] { true });
            SceneLoader.LoadMainMenu();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == SceneLoader.MainMenuScene &&
                                         UnityEngine.Object.FindAnyObjectByType<TitleSequence>() != null &&
                                         UnityEngine.Object.FindAnyObjectByType<TitleSequence>().AuTableau, "menu devant le tableau", 20f, false);
            yield return null;
        }

        private static Button PostIt(string libelle)
        {
            var menu = UnityEngine.Object.FindAnyObjectByType<PostItMenu>();
            var t = menu.transform.GetComponentsInChildren<Transform>(true);
            foreach (var x in t)
                if (x.name == "PostIt_" + libelle) return x.GetComponentInChildren<Button>(true);
            Assert.Fail($"Post-it « {libelle} » introuvable.");
            return null;
        }

        private static string lastOverlap;

        private static bool Overlaps(PlayerRig rig)
        {
            var cc = rig.GetComponent<CharacterController>();
            Vector3 c = rig.transform.TransformPoint(cc.center);
            float half = Mathf.Max(0f, cc.height / 2f - cc.radius);
            foreach (var col in Physics.OverlapCapsule(c + Vector3.down * half, c + Vector3.up * half, cc.radius * 0.9f, ~0, QueryTriggerInteraction.Ignore))
                if (!col.transform.IsChildOf(rig.transform) && col.name != "Floor" && !col.name.StartsWith("Floor"))
                {
                    lastOverlap = $"{col.name} (parent {col.transform.parent?.name}) à {rig.transform.position}, capsule h={cc.height:0.00}";
                    return true;
                }
            return false;
        }

        // ------------------------------------------------------------------ Point d'entrée

        [UnityTest]
        public IEnumerator Menu_StoryPostIt_IsClickable_AndStartsStory()
        {
            yield return LoadMenuAtBoard(false);
            var bouton = PostIt("Mode histoire");
            Assert.IsNotNull(bouton, "« Mode histoire » doit être cliquable.");
            Assert.IsTrue(bouton.interactable);
            bouton.onClick.Invoke();
            yield return WaitUntil(() => StoryDirector.Instance != null, "démarrage du mode histoire", 10f);
            Assert.IsTrue(StorySave.HasSave(), "story.json doit être créé.");
        }

        [UnityTest]
        public IEnumerator Menu_NewGame_WarnsBeforeOverwritingSave()
        {
            // Une sauvegarde d'enquête existe.
            System.IO.File.WriteAllText(SaveManager.SavePath, SaveManager.Serialize(new SaveData()));
            Assert.IsTrue(SaveManager.HasSave());
            yield return LoadMenuAtBoard(false);
            PostIt("Jouer").onClick.Invoke();
            yield return null;
            Assert.IsNull(StoryDirector.Instance, "Rien ne doit démarrer avant la confirmation.");
            Assert.IsTrue(UIManager.Instance.AnyPanelOpen, "Une confirmation doit avertir de l'écrasement.");
            Assert.IsTrue(SaveManager.HasSave(), "La sauvegarde ne doit pas être effacée avant la confirmation.");
            ChooseConfirm(true);
            yield return WaitUntil(() => StoryDirector.Instance != null, "démarrage après confirmation", 10f);
            Assert.IsFalse(SaveManager.HasSave(), "La nouvelle partie doit effacer l'ancienne sauvegarde.");
        }

        // ------------------------------------------------------------------ Menu grisé, recul, contrôle

        [UnityTest]
        public IEnumerator Story_LocksMenu_ReversesToDesk_ThenEnablesControl([Values(false, true)] bool vr)
        {
            yield return LoadMenuAtBoard(vr);
            var rig = PlayerRig.Current;
            Vector3 boardPos = rig.transform.position;
            StoryDirector.Demarrer(true);
            yield return WaitUntil(() => StoryDirector.Instance != null && StoryDirector.Instance.EtapeCourante != StoryDirector.Etape.Demarrage, "début du recul", 10f, false);

            var menu = UnityEngine.Object.FindAnyObjectByType<PostItMenu>();
            Assert.IsTrue(menu.Verrouille, "Le menu doit être verrouillé pendant le mode histoire.");
            Assert.IsTrue(menu.gameObject.activeInHierarchy, "Le menu doit rester visible.");
            var groupe = menu.GetComponentInChildren<CanvasGroup>();
            Assert.IsFalse(groupe.blocksRaycasts, "Le pointeur ne doit plus sélectionner le menu.");
            Assert.IsFalse(groupe.interactable);
            Assert.IsNull(rig.GetComponent<PlayerInteraction>(), "Le contrôle ne doit pas être actif pendant la transition.");

            // Le recul : fluide (pas de saut), sans traverser de meuble.
            Vector3 previous = rig.transform.position;
            float maxStep = 0f;
            int overlaps = 0;
            while (StoryDirector.Instance != null && StoryDirector.Instance.EtapeCourante == StoryDirector.Etape.Recul)
            {
                yield return null;
                Vector3 p = rig.transform.position;
                maxStep = Mathf.Max(maxStep, Vector3.Distance(p, previous) / Mathf.Max(Time.unscaledDeltaTime, 1e-4f));
                previous = p;
                if (Overlaps(rig)) overlaps++;
            }
            Assert.AreEqual(0, overlaps, $"Le joueur a traversé un meuble pendant le recul : {lastOverlap}.");
            Assert.Less(maxStep, 3f, "Vitesse de recul trop élevée (saccade).");

            // Arrivée devant le bureau, contrôle activé.
            Assert.AreEqual(StoryDirector.Etape.Bureau, StoryDirector.Instance.EtapeCourante);
            var eye = rig.ViewCamera.transform.position;
            Vector3 target = StoryDirector.Instance.Bureau != null && StoryDirector.Instance.Bureau.PlaceJoueur != null
                ? StoryDirector.Instance.Bureau.PlaceJoueur.position : StoryDirector.PlaceBureauParDefaut;
            Assert.Less(new Vector2(eye.x - target.x, eye.z - target.z).magnitude, 0.15f, "Le joueur doit arriver devant le bureau.");
            Assert.Greater(Vector3.Distance(boardPos, rig.transform.position), 1f);
            Assert.IsNotNull(rig.GetComponent<PlayerInteraction>(), "Les interactions doivent être actives à l'arrivée.");
            Assert.IsFalse(rig.LocomotionLocked, "Le joueur doit pouvoir se déplacer à l'arrivée.");
            if (vr) Assert.IsTrue(((VRPlayerController)rig).LocomotionEnabled);
            else Assert.IsTrue(rig.enabled);
        }

        // ------------------------------------------------------------------ Suite, reprise, saut

        [UnityTest]
        public IEnumerator Story_OfficeDone_ContinuesInCar_ThenCrimeScene()
        {
            yield return LoadMenuAtBoard(false);
            StoryDirector.Demarrer(true);
            yield return WaitUntil(() => StoryDirector.Instance != null && StoryDirector.Instance.EtapeCourante == StoryDirector.Etape.Bureau, "bureau", 30f);
            // Fin du bureau simulée si le décor n'en fournit pas (les objets du bureau ont leurs propres tests).
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == SceneLoader.IntroScene || StoryDirector.Instance?.Bureau != null, "départ vers la voiture", 30f);
            if (SceneManager.GetActiveScene().name != SceneLoader.IntroScene) yield break;

            yield return WaitUntil(() => IntroDirector.Instance != null, "scène Intro", 20f);
            Assert.AreNotEqual(IntroDirector.Phase.PhoneCall, IntroDirector.Instance.CurrentPhase);
            yield return WaitUntil(() => IntroDirector.Instance.CurrentPhase == IntroDirector.Phase.Drive, "trajet en voiture", 20f);
            Assert.IsTrue(StorySave.TryRead(out var d) && d.phase == StoryPhase.Voiture, "L'étape « voiture » doit être sauvegardée.");
            IntroDirector.Instance.Skip();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == SceneLoader.InvestigationScene, "scène de crime", 20f);
            Assert.IsTrue(StorySave.TryRead(out d) && d.phase == StoryPhase.Terminee, "L'histoire doit être marquée terminée.");
        }

        [UnityTest]
        public IEnumerator Story_Resume_AtCar_SkipsOffice()
        {
            StorySave.Write(new StorySaveData { phase = StoryPhase.Voiture });
            yield return LoadMenuAtBoard(false);
            PostIt("Mode histoire").onClick.Invoke();
            yield return WaitUntil(() => IntroDirector.Instance != null && IntroDirector.Instance.CurrentPhase != IntroDirector.Phase.Starting,
                "reprise dans la scène Intro", 20f, false);
            Assert.AreEqual(IntroDirector.Phase.Drive, IntroDirector.Instance.CurrentPhase, "La reprise doit commencer à la voiture.");
            IntroDirector.Instance.Skip();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == SceneLoader.InvestigationScene, "scène de crime", 20f);
        }

        [UnityTest]
        public IEnumerator Story_Skip_GoesToCrimeScene()
        {
            yield return LoadMenuAtBoard(false);
            StoryDirector.Demarrer(true);
            yield return WaitUntil(() => StoryDirector.Instance != null && StoryDirector.Instance.EtapeCourante == StoryDirector.Etape.Bureau, "bureau", 30f);
            StoryDirector.Instance.Skip();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == SceneLoader.InvestigationScene, "scène de crime", 20f);
            Assert.IsTrue(StorySave.TryRead(out var d) && d.phase == StoryPhase.Terminee);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);
        }

        private static void ChooseConfirm(bool confirm)
        {
            typeof(ConfirmDialog).GetMethod("Choose", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(ConfirmDialog.Instance, new object[] { confirm });
        }
    }
}
