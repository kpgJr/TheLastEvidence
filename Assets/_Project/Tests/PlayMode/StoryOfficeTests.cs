using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.XR;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using InputDevice = UnityEngine.InputSystem.InputDevice;

namespace LastEvidence.Tests
{
    /// <summary>
    /// Bureau du détective (mode histoire) : téléphone mural, objets saisissables, verres, tiroirs, lampes,
    /// ordinateur, radio, horloge, papiers, chaises, sauvegarde et reprise ; en mode bureau et en VR (manettes simulées).
    /// </summary>
    public class StoryOfficeTests
    {
        private const float Speed = 20f;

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
        private Vector3 headPos = new Vector3(0, 1.65f, 0);
        private Vector3 rightPos = new Vector3(0.2f, 1.3f, 0.3f);
        private Quaternion rightRot = Quaternion.identity;
        private float rightGrip;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            SceneLoader.DeleteAllSaves();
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
            Time.captureDeltaTime = 0f;
            AudioListener.pause = false;
            foreach (var d in new InputDevice[] { hmd, left, right })
                if (d != null && d.added) InputSystem.RemoveDevice(d);
            hmd = null; left = right = null;
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorBehavior;
            PlatformMode.Override(null);
            SceneLoader.DeleteAllSaves();
            yield return null;
        }

        // ------------------------------------------------------------------ Outils

        private static IEnumerator WaitUntil(Func<bool> condition, string what, float realSeconds = 60f, bool accelerate = true, Action each = null)
        {
            float end = Time.realtimeSinceStartup + realSeconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail($"Délai dépassé : {what}");
                if (accelerate && Time.timeScale > 0f) Time.timeScale = Speed;
                each?.Invoke();
                yield return null;
            }
            if (accelerate) Time.timeScale = 1f;
        }

        private static IEnumerator Seconds(float s)
        {
            float end = Time.time + s;
            while (Time.time < end) yield return null;
        }

        /// <summary>Menu devant le tableau, mode histoire lancé, joueur arrivé au bureau (contrôle actif).</summary>
        private IEnumerator StartAtDesk(bool vr, bool nouvelle = true)
        {
            PlatformMode.Override(vr);
            if (vr) AddQuest();
            typeof(TitleSequence).GetProperty("DejaJoue", BindingFlags.Public | BindingFlags.Static)
                .GetSetMethod(true).Invoke(null, new object[] { true });
            SceneLoader.LoadMainMenu();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == SceneLoader.MainMenuScene &&
                                         UnityEngine.Object.FindAnyObjectByType<TitleSequence>() != null &&
                                         UnityEngine.Object.FindAnyObjectByType<TitleSequence>().AuTableau, "menu devant le tableau", 20f, false, Send);
            StoryDirector.Demarrer(nouvelle);
            yield return WaitUntil(() => StoryDirector.Instance != null && StoryDirector.Instance.EtapeCourante == StoryDirector.Etape.Bureau,
                "arrivée au bureau", 30f, true, Send);
            Assert.IsNotNull(StoryDirector.Instance.Bureau, "La pièce du menu doit fournir le bureau du mode histoire.");
            Assert.IsNotNull(GrabController.Current, "La prise d'objets doit être active.");
        }

        /// <summary>Déplace le joueur (bureau) par petits pas, comme s'il marchait : un objet tenu le suit.</summary>
        private static IEnumerator WalkTo(Vector3 target, float yaw, float pitch = 10f)
        {
            Vector3 p = Rig.transform.position;
            int steps = Mathf.CeilToInt(Vector3.Distance(p, target) / 0.08f);
            for (int i = 1; i <= steps; i++)
            {
                Rig.SetPose(Vector3.Lerp(p, target, i / (float)steps), yaw, pitch);
                yield return Seconds(0.05f);
            }
            yield return Seconds(0.5f);
        }

        private static DetectiveOffice Office => (DetectiveOffice)StoryDirector.Instance.Bureau;
        private static PlayerRig Rig => PlayerRig.Current;

        private static T Named<T>(string name) where T : Component
        {
            var all = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include);
            var c = all.FirstOrDefault(x => x.name == name);
            Assert.IsNotNull(c, $"{typeof(T).Name} « {name} » introuvable.");
            return c;
        }

        private static StorySaveData ReadSave()
        {
            Assert.IsTrue(StorySave.TryRead(out var d), "story.json illisible.");
            return d;
        }

        private static string State(StorySaveData d, string id, string type) =>
            d.objectStates.FirstOrDefault(e => e.key == id + ":" + type)?.value;

        // ------------------------------------------------------------------ Manettes simulées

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
            if (hmd == null) return;
            using (StateEvent.From(hmd, out var ev))
            {
                hmd.centerEyePosition.WriteValueIntoEvent(headPos, ev);
                hmd.centerEyeRotation.WriteValueIntoEvent(Quaternion.identity, ev);
                hmd.trackingState.WriteValueIntoEvent(3, ev);
                hmd.isTracked.WriteValueIntoEvent(1f, ev);
                InputSystem.QueueEvent(ev);
            }
            using (StateEvent.From(right, out var ev))
            {
                ((Vector3Control)right["pointerPosition"]).WriteValueIntoEvent(rightPos, ev);
                ((QuaternionControl)right["pointerRotation"]).WriteValueIntoEvent(rightRot, ev);
                ((AxisControl)right["grip"]).WriteValueIntoEvent(rightGrip, ev);
                ((ButtonControl)right["gripPressed"]).WriteValueIntoEvent(rightGrip > 0.5f ? 1f : 0f, ev);
                InputSystem.QueueEvent(ev);
            }
        }

        private IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) { Send(); yield return null; }
        }

        /// <summary>Place la main droite (pose de visée) à une position du monde.</summary>
        private IEnumerator MoveRightHandTo(Vector3 world, int frames = 6)
        {
            var offset = Rig.InteractionOrigin.parent; // CameraOffset (espace de suivi)
            for (int i = 0; i < frames; i++)
            {
                // La pose de visée est un peu en avant de la main : on vise le point lui-même.
                rightPos = offset.InverseTransformPoint(world - Rig.InteractionOrigin.forward * 0.03f);
                yield return Frames(1);
            }
        }

        /// <summary>Déplace la main droite en continu (≈ 1 m/s, comme un vrai geste) jusqu'à un point du monde.</summary>
        private IEnumerator SweepRightHandTo(Vector3 world)
        {
            Vector3 from = Rig.InteractionOrigin.position + Rig.InteractionOrigin.forward * 0.03f;
            int steps = Mathf.Max(6, Mathf.CeilToInt(Vector3.Distance(from, world) / 0.014f)); // 1 m/s à 72 Hz
            for (int i = 1; i <= steps; i++) yield return MoveRightHandTo(Vector3.Lerp(from, world, i / (float)steps), 1);
            yield return MoveRightHandTo(world, 30);
        }

        // ------------------------------------------------------------------ Téléphone, appel, clés (bureau)

        [UnityTest]
        public IEnumerator Office_Desktop_PhoneCall_HangUp_Keys_ThenCar()
        {
            yield return StartAtDesk(false);
            var phone = Office.Phone;
            yield return WaitUntil(() => Office.CurrentStep == DetectiveOffice.Step.Ringing, "le téléphone sonne", 20f);
            Assert.IsTrue(phone.IsRinging);
            Assert.IsTrue(phone.GetComponent<AudioSource>().isPlaying, "La sonnerie doit être audible (source 3D).");

            // Message de proximité.
            string message = null;
            Action<string> listener = m => message = m;
            GameEvents.Notification += listener;
            try
            {
                Vector3 front = phone.transform.position + phone.transform.forward * 1.0f;
                Rig.SetPose(new Vector3(front.x, 0f, front.z), Quaternion.LookRotation(-phone.transform.forward).eulerAngles.y, 0f);
                yield return WaitUntil(() => message != null, "message près du téléphone", 5f, false);
            }
            finally { GameEvents.Notification -= listener; }
            StringAssert.Contains("téléphone", message);

            // Décrocher : le combiné quitte réellement son support et va à l'oreille.
            Vector3 cradle = phone.Handset.transform.position;
            Assert.AreEqual("Décrocher le téléphone", phone.GetPrompt());
            phone.Interact(Rig);
            yield return WaitUntil(() => phone.Current == WallPhone.State.AtEar, "combiné à l'oreille", 10f, false);
            Assert.IsNull(phone.Handset.transform.parent, "Le combiné doit être détaché du téléphone.");
            Assert.Greater(Vector3.Distance(phone.Handset.transform.position, cradle), 0.3f);
            Assert.IsFalse(phone.IsRinging, "La sonnerie s'arrête au décroché.");

            yield return WaitUntil(() => Office.CallDone, "fin de la conversation", 30f);
            Assert.AreEqual("Raccrocher le téléphone", phone.GetPrompt());
            phone.Interact(Rig);
            yield return WaitUntil(() => !phone.IsOffHook, "combiné raccroché", 10f, false);
            Assert.AreEqual(phone.transform, phone.Handset.transform.parent, "Le combiné doit être de retour sur son support.");
            Assert.Less(Vector3.Distance(phone.Handset.transform.position, cradle), 0.01f);

            // Les clés : départ en voiture.
            yield return WaitUntil(() => Office.CurrentStep == DetectiveOffice.Step.Keys, "objectif des clés", 10f);
            GrabController.Current.GrabWithPointer(Office.CarKeys);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == SceneLoader.IntroScene, "départ vers la voiture", 30f);
            yield return WaitUntil(() => IntroDirector.Instance != null && IntroDirector.Instance.CurrentPhase == IntroDirector.Phase.Drive, "trajet", 20f);
            Assert.AreEqual(StoryPhase.Voiture, ReadSave().phase);
        }

        // ------------------------------------------------------------------ Téléphone en VR : poignée, oreille, support

        [UnityTest]
        public IEnumerator Office_VR_GripHandset_ToEar_ThenHangOnCradle()
        {
            yield return StartAtDesk(true);
            var phone = Office.Phone;
            yield return WaitUntil(() => Office.CurrentStep == DetectiveOffice.Step.Ringing, "le téléphone sonne", 20f, true, Send);
            // Le joueur se place face au téléphone.
            Vector3 front = phone.transform.position + phone.transform.forward * 0.6f;
            Rig.SetPose(new Vector3(front.x, 0f, front.z), Quaternion.LookRotation(-phone.transform.forward).eulerAngles.y, 0f);
            yield return Frames(3);

            Vector3 cradle = phone.Handset.transform.position;
            yield return MoveRightHandTo(cradle);
            rightGrip = 1f;
            yield return Frames(3);
            Assert.IsTrue(phone.Handset.IsHeld, "Le combiné doit être pris avec la poignée.");
            Assert.IsTrue(phone.IsOffHook);

            // À l'oreille : la conversation commence.
            Time.captureDeltaTime = 1f / 72f;
            Vector3 ear = Rig.ViewCamera.transform.position + Rig.ViewCamera.transform.right * 0.1f;
            yield return SweepRightHandTo(ear);
            Assert.AreEqual(WallPhone.State.AtEar, phone.Current, "Le combiné porté à l'oreille doit lancer l'appel.");
            yield return WaitUntil(() => Office.CurrentStep == DetectiveOffice.Step.Call, "appel", 5f, false, Send);

            // Lâché loin du support : il pend au cordon (limite de longueur).
            rightGrip = 0f;
            yield return Frames(3);
            Assert.IsFalse(phone.Handset.IsHeld);
            for (int i = 0; i < 144; i++) yield return Frames(1);
            Assert.IsTrue(phone.IsOffHook, "Lâché loin du support, le combiné ne doit pas se raccrocher seul.");
            Assert.Less(Vector3.Distance(phone.Handset.transform.position, phone.transform.position), 1.4f, "Le cordon doit retenir le combiné.");

            // Repris puis reposé sur le support.
            yield return MoveRightHandTo(phone.Handset.transform.position);
            rightGrip = 1f;
            yield return Frames(3);
            Assert.IsTrue(phone.Handset.IsHeld, "Le combiné pendu doit pouvoir être repris.");
            yield return SweepRightHandTo(cradle);
            string diag = $"combiné à {Vector3.Distance(phone.Handset.transform.position, cradle):0.00} m du support, main à " +
                          $"{Vector3.Distance(Rig.InteractionOrigin.position, cradle):0.00} m, tenu={phone.Handset.IsHeld}";
            rightGrip = 0f;
            yield return Frames(3);
            Time.captureDeltaTime = 0f;
            yield return WaitUntil(() => !phone.IsOffHook, "raccroché sur le support (" + diag + ")", 5f, false, Send);
            Assert.Less(Vector3.Distance(phone.Handset.transform.position, cradle), 0.01f);
        }

        // ------------------------------------------------------------------ Objets : prendre, tourner, poser, sauvegarde

        [UnityTest]
        public IEnumerator Grab_Desktop_HoldRotatePut_PositionSaved_AndRestored()
        {
            yield return StartAtDesk(false);
            var grab = GrabController.Current;
            var loupe = Named<GrabbableObject>("Loupe");
            Vector3 start = loupe.transform.position;
            Assert.AreEqual("Prendre : la loupe", loupe.GetPrompt());
            loupe.Interact(Rig);
            yield return Seconds(0.6f);
            Assert.IsTrue(loupe.IsHeld);
            var cam = Rig.ViewCamera.transform;
            Assert.Less(Vector3.Distance(loupe.transform.position, cam.position + cam.forward * loupe.HoldDistance), 0.1f,
                "L'objet tenu doit flotter devant la caméra.");
            Quaternion before = loupe.transform.rotation;
            loupe.Examine(Rig); // retourner
            yield return Seconds(0.5f);
            Assert.Greater(Quaternion.Angle(before, loupe.transform.rotation), 45f, "La touche d'examen doit retourner l'objet tenu.");

            // Poser loin du bureau (hors du trajet du recul) : il tombe et s'immobilise, la position est sauvegardée.
            yield return WalkTo(new Vector3(0f, 0f, -0.5f), 90f, 0f);
            Assert.IsTrue(loupe.IsHeld, "L'objet suit le joueur.");
            loupe.Interact(Rig);
            Assert.IsFalse(loupe.IsHeld);
            yield return WaitUntil(() => loupe.Body.IsSleeping() || loupe.Body.linearVelocity.magnitude < 0.01f, "objet immobile", 10f);
            yield return Seconds(1.5f);
            Vector3 moved = loupe.transform.position;
            Assert.Greater(Vector3.Distance(moved, start), 0.2f);
            Assert.IsFalse(string.IsNullOrEmpty(State(ReadSave(), "story_loupe", nameof(GrabbableObject))), "La position doit être sauvegardée.");

            // Reprise : l'objet est là où il a été posé.
            Time.timeScale = 1f;
            yield return StartAtDesk(false, false);
            var again = Named<GrabbableObject>("Loupe");
            Assert.Less(Vector3.Distance(again.transform.position, moved), 0.05f, "La reprise doit replacer l'objet déplacé.");
        }

        [UnityTest]
        public IEnumerator Glass_BreaksIntoShards_WhenDropped_AndStaysBroken()
        {
            yield return StartAtDesk(false);
            var glass = Named<BreakableGlass>("Verre_Bureau");
            var g = glass.GetComponent<GrabbableObject>();
            g.Interact(Rig);
            yield return Seconds(0.3f);
            // Lâché de haut au-dessus du sol libre.
            g.Interact(Rig);
            g.Body.position = new Vector3(0.3f, 1.8f, 0.6f);
            g.Body.linearVelocity = Vector3.zero;
            yield return WaitUntil(() => glass.IsBroken, "verre brisé", 10f);
            Assert.IsFalse(glass.gameObject.activeSelf, "Le verre intact disparaît.");
            var shards = GameObject.Find("Verre_Bureau_Eclats");
            Assert.IsNotNull(shards);
            Assert.GreaterOrEqual(shards.transform.childCount, 10, "Le verre doit se briser en fragments.");
            Assert.IsNotNull(shards.GetComponentInChildren<Rigidbody>(), "Les fragments sont physiques.");
            yield return Seconds(1.5f);
            StringAssert.StartsWith("broken", State(ReadSave(), "story_verre_3", nameof(BreakableGlass)));

            // Un verre posé doucement ne se brise pas.
            var other = Named<BreakableGlass>("Verre_Buffet_1");
            yield return Seconds(1f);
            Assert.IsFalse(other.IsBroken);

            Time.timeScale = 1f;
            yield return StartAtDesk(false, false);
            Assert.IsTrue(Named<BreakableGlass>("Verre_Bureau").IsBroken, "Le verre doit rester brisé à la reprise.");
        }

        // ------------------------------------------------------------------ Tiroirs, lampe, ordinateur, radio, sauvegarde

        [UnityTest]
        public IEnumerator Drawers_Lamp_Pc_Radio_Toggle_AreSaved_AndRestored()
        {
            yield return StartAtDesk(false);
            var drawers = UnityEngine.Object.FindObjectsByType<DrawerController>(FindObjectsInactive.Exclude);
            Assert.AreEqual(10, drawers.Length, "6 tiroirs au bureau + 4 au meuble.");
            var deskDrawer = drawers.First(d => d.GetComponent<PersistentObject>().PersistentId == "story_bureau_tiroir_1");
            var cabinetDrawer = drawers.First(d => d.GetComponent<PersistentObject>().PersistentId == "story_meuble_tiroir_2");
            Vector3 closed = deskDrawer.transform.position;
            deskDrawer.Interact(Rig);
            cabinetDrawer.Interact(Rig);
            yield return Seconds(0.8f);
            Assert.IsTrue(deskDrawer.IsOpen && cabinetDrawer.IsOpen);
            Assert.Greater(Vector3.Distance(deskDrawer.transform.position, closed), 0.25f, "Le tiroir doit sortir.");
            // Ouvert puis refermé deux fois de suite : pas de blocage.
            cabinetDrawer.Interact(Rig); cabinetDrawer.Interact(Rig);
            yield return Seconds(0.8f);
            Assert.IsTrue(cabinetDrawer.IsOpen);

            var lamp = Named<SwitchController>("LampeBureau");
            var lights = lamp.GetComponentsInChildren<Light>(true);
            Assert.IsTrue(lamp.IsOn && lights.All(l => l.enabled), "La lampe est allumée au départ (vraie source de lumière).");
            lamp.Interact(Rig);
            Assert.IsFalse(lights.Any(l => l.enabled), "Éteinte : plus de lumière.");

            var pc = Named<ToggleDevice>("Ordinateur");
            var screen = pc.transform.Find("EcranAllume").gameObject;
            Assert.IsFalse(screen.activeSelf);
            pc.Interact(Rig);
            Assert.IsTrue(pc.IsOn && screen.activeSelf, "L'ordinateur allumé affiche son écran.");

            var radio = Named<ToggleDevice>("RadioPolice");
            radio.Interact(Rig);
            yield return null;
            Assert.IsTrue(radio.GetComponent<AudioSource>().isPlaying, "La radio allumée grésille.");
            radio.Interact(Rig);
            Assert.IsFalse(radio.GetComponent<AudioSource>().isPlaying);
            radio.Interact(Rig);

            yield return Seconds(1.6f); // sauvegarde différée
            var d = ReadSave();
            Assert.AreEqual("1", State(d, "story_bureau_tiroir_1", nameof(DrawerController)));
            Assert.AreEqual("0", State(d, "story_lampe_bureau", nameof(SwitchController)));
            Assert.AreEqual("1", State(d, "story_ordinateur", nameof(ToggleDevice)));

            Time.timeScale = 1f;
            yield return StartAtDesk(false, false);
            Assert.IsTrue(UnityEngine.Object.FindObjectsByType<DrawerController>(FindObjectsInactive.Exclude)
                .First(x => x.GetComponent<PersistentObject>().PersistentId == "story_bureau_tiroir_1").IsOpen, "Tiroir ouvert à la reprise.");
            Assert.IsFalse(Named<SwitchController>("LampeBureau").IsOn, "Lampe éteinte à la reprise.");
            Assert.IsTrue(Named<ToggleDevice>("Ordinateur").IsOn, "Ordinateur allumé à la reprise.");
            Assert.IsTrue(Named<ToggleDevice>("RadioPolice").IsOn, "Radio allumée à la reprise.");
        }

        // ------------------------------------------------------------------ Papiers, chaises, horloge, portraits

        [UnityTest]
        public IEnumerator Paper_CanBeRead_HeldOrOnDesk()
        {
            yield return StartAtDesk(false);
            var dossier = Named<ReadablePaper>("DossierConfidentiel");
            dossier.GetComponent<GrabbableObject>().Examine(Rig);
            yield return null;
            Assert.IsTrue(UIManager.Instance.AnyPanelOpen, "Le dossier doit s'afficher en grand.");
            UIManager.Instance.CloseAll();
            yield return null;
            Assert.IsTrue(dossier.WasRead);

            // La note rangée dans un tiroir : visible et saisissable une fois le tiroir ouvert.
            var note = Named<GrabbableObject>("Note_Tiroir");
            var drawer = note.GetComponentInParent<DrawerController>();
            Assert.IsNotNull(drawer, "La note est rangée dans un tiroir.");
            drawer.Interact(Rig);
            yield return Seconds(0.8f);
            // Œil du joueur debout à 70 cm devant le meuble (tourné vers +Z).
            Vector3 eye = new Vector3(note.transform.position.x, 1.6f, note.transform.position.z + 0.7f);
            Assert.IsTrue(Physics.Raycast(eye, (note.transform.position - eye).normalized, out var hit, 2f));
            Assert.IsTrue(hit.collider.transform.IsChildOf(note.transform), $"Le rayon doit atteindre la note dans le tiroir ouvert (touché : {hit.collider.name}).");
            // Le joueur se place devant le meuble (portée du rayon : 2,5 m) et prend la note.
            Rig.SetPose(new Vector3(note.transform.position.x, 0f, note.transform.position.z + 0.7f), 180f, 35f);
            yield return null;
            note.Interact(Rig);
            yield return Seconds(0.4f);
            Assert.IsTrue(note.IsHeld);
            Assert.IsNull(note.transform.parent, "La note prise quitte le tiroir.");
        }

        [UnityTest]
        public IEnumerator Chair_CanBeDragged_StaysUpright_AndCollides()
        {
            yield return StartAtDesk(false);
            var chair = Named<GrabbableObject>("Chaise_1");
            Assert.IsTrue(chair.IsFurniture);
            Vector3 start = chair.transform.position;
            Rig.SetPose(start + new Vector3(-1.2f, 0f, 0f) - Vector3.up * start.y, 90f, 10f);
            yield return null;
            chair.Interact(Rig);
            yield return Seconds(1f);
            Assert.IsTrue(chair.IsHeld);
            // Le joueur recule : la chaise suit, au sol et debout.
            yield return WalkTo(Rig.transform.position + new Vector3(-0.8f, 0f, 0f), 90f);
            Vector3 up = chair.transform.up;
            Assert.Greater(Vector3.Distance(chair.transform.position, start), 0.5f, "La chaise doit suivre le joueur.");
            Assert.Greater(Vector3.Dot(up, Vector3.up), 0.98f, "La chaise reste debout.");
            Assert.Less(Mathf.Abs(chair.transform.position.y - start.y), 0.05f, "La chaise reste au sol.");
            // Tirée vers le mur : elle bute contre lui au lieu de le traverser.
            yield return WalkTo(new Vector3(2.6f, 0f, -0.9f), 90f);
            var b = chair.GetComponent<Collider>().bounds;
            Assert.Less(b.max.x, 3.95f, "La chaise ne doit pas traverser le mur.");
            chair.Interact(Rig);
            Assert.IsFalse(chair.IsHeld);
        }

        [UnityTest]
        public IEnumerator Clock_ShowsRealTime()
        {
            yield return StartAtDesk(false);
            var clock = UnityEngine.Object.FindAnyObjectByType<ClockHands>();
            Assert.IsNotNull(clock);
            yield return null;
            Transform hand(string n) => clock.GetComponentsInChildren<Transform>().First(t => t.name == n);
            var minute = hand("wall_clock_minute_hand");
            Vector3 pivot = minute.position;
            Vector3 dir = minute.GetComponent<Renderer>().bounds.center - pivot;
            // Vu de face (depuis la pièce) : 12 h en haut, 3 h à droite du spectateur.
            Vector3 viewerRight = clock.transform.right; // cadran face à −Z : spectateur regardant vers +Z
            float angle = Mathf.Repeat(Mathf.Atan2(Vector3.Dot(dir, viewerRight), dir.y) * Mathf.Rad2Deg, 360f);
            var now = DateTime.Now;
            float expected = (now.Minute + now.Second / 60f) * 6f;
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(angle, expected)), 8f, $"Aiguille des minutes à {angle:0}° au lieu de {expected:0}°.");
        }

        [UnityTest]
        public IEnumerator DetectivePortraits_AreShownThreeTimes()
        {
            yield return StartAtDesk(false);
            int count = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude)
                .Count(r => r.sharedMaterials.Any(m => m != null && m.name.StartsWith("M_PhotoDetective")));
            Assert.AreEqual(3, count, "La photo du détective doit apparaître trois fois.");
        }
    }
}
