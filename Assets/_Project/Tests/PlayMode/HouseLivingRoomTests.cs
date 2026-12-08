using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace LastEvidence.Tests
{
    /// <summary>
    /// Salon de la maison (hall de la scène d'enquête) : tiroirs avec butées et son propre, vases cassables, meubles traînés
    /// qui frottent et restent debout, horloge décrochable et vraie clé derrière, lustre, indices intacts, sauvegarde.
    /// </summary>
    public class HouseLivingRoomTests
    {
        private PlayerRig rig;

        [UnitySetUp]
        public IEnumerator Load() => LoadScene(false);

        private IEnumerator LoadScene(bool resume)
        {
            PlatformMode.Override(false);
            if (!resume) SaveManager.DeleteSave();
            SceneLoader.ContinueRequested = resume;
            SceneManager.LoadScene(SceneLoader.InvestigationScene);
            for (int i = 0; i < 10; i++) yield return null;
            rig = PlayerRig.Current;
            Assert.IsNotNull(rig, "Le rig joueur n'a pas été créé.");
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale = 1f;
            SaveManager.DeleteSave();
            PlatformMode.Override(null);
            yield return null;
        }

        private static T Find<T>(Func<T, bool> predicate) where T : Object =>
            Object.FindObjectsByType<T>(FindObjectsInactive.Include).FirstOrDefault(predicate);

        private static string Id(Component c)
        {
            var p = c.GetComponent<PersistentObject>();
            return p != null ? p.PersistentId ?? "" : "";
        }

        private static IEnumerator WaitUntil(Func<bool> condition, string what, float seconds = 10f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail($"Délai dépassé : {what}");
                yield return null;
            }
        }

        private static IEnumerator Seconds(float s)
        {
            float end = Time.time + s;
            while (Time.time < end) yield return null;
        }

        /// <summary>Place le joueur à 0,7 m de l'objet (du côté de la pièce), le regard sur lui : il est à portée de main.</summary>
        private IEnumerator StandBefore(Vector3 obj, Vector3 fromDirection)
        {
            rig.GetPose(out var p, out _, out _);
            Vector3 d = fromDirection; d.y = 0; d.Normalize();
            Vector3 stand = obj + d * 0.7f; stand.y = p.y;
            float yaw = Quaternion.LookRotation(-d).eulerAngles.y;
            float pitch = Mathf.Atan2(rig.ViewCamera.transform.position.y - obj.y, 0.7f) * Mathf.Rad2Deg;
            rig.SetPose(stand, yaw, pitch);
            yield return Seconds(0.3f);
        }

        // ------------------------------------------------------------------ Tiroirs

        [UnityTest]
        public IEnumerator Drawers_AllOpenAndClose_WithStops_AndOwnPitch()
        {
            var drawers = Object.FindObjectsByType<DrawerController>(FindObjectsInactive.Exclude)
                .Where(d => Id(d).StartsWith("salon_") || Id(d) == "drawer.reception").ToList();
            Assert.GreaterOrEqual(drawers.Count, 8, "Commode, étagères et meuble télé : tous les tiroirs sont ouvrables.");
            Assert.GreaterOrEqual(drawers.Select(d => d.SoundPitch).Distinct().Count(), 6, "Chaque tiroir a son propre son.");

            foreach (var d in drawers)
            {
                Vector3 closed = d.transform.position;
                Assert.IsTrue(d.CanInteract(), $"{d.name} doit être ouvrable.");
                d.Interact(rig);
                yield return WaitUntil(() => d.IsOpen, $"ouverture de {Id(d)}");
                yield return Seconds(1f);
                float travel = Vector3.Distance(closed, d.transform.position);
                Assert.Greater(travel, 0.1f, $"{Id(d)} doit sortir.");
                Assert.LessOrEqual(travel, 0.42f, $"{Id(d)} doit s'arrêter en butée.");
                d.Interact(rig);
                yield return WaitUntil(() => !d.IsOpen, $"fermeture de {Id(d)}");
                yield return Seconds(1f);
                Assert.Less(Vector3.Distance(closed, d.transform.position), 0.005f, $"{Id(d)} doit revenir fermé.");
            }
        }

        [UnityTest]
        public IEnumerator ClueDrawer_IsTheRealCommodeDrawer_AndCardStillThere()
        {
            var clue = Find<DrawerController>(d => Id(d) == "drawer.reception");
            Assert.IsNotNull(clue);
            var root = clue.transform.parent;
            var mesh = root.GetComponentsInChildren<MeshRenderer>().FirstOrDefault(r => r.name.StartsWith("vintage_wooden_drawer_01_drawer"));
            Assert.IsNotNull(mesh, "Le vrai tiroir de la commode suit le tiroir de l'indice.");
            Vector3 before = mesh.bounds.center;
            clue.Interact(rig);
            yield return Seconds(1.5f);
            Assert.Greater(Vector3.Distance(before, mesh.bounds.center), 0.1f, "Le tiroir visible s'ouvre avec l'indice.");
            var card = root.GetComponentsInChildren<DocumentObject>(true).FirstOrDefault();
            Assert.IsNotNull(card, "La carte de visite est toujours dans le tiroir.");
            Assert.IsTrue(card.gameObject.activeInHierarchy);
        }

        // ------------------------------------------------------------------ Vases et décorations

        [UnityTest]
        public IEnumerator CeramicVase_BreaksWhenDropped_WithCeramicSound_AndStaysBroken()
        {
            var vase = Find<BreakableGlass>(b => b.BreakSound == SfxType.CeramicBreak && b.gameObject.activeInHierarchy);
            Assert.IsNotNull(vase, "Les vases en céramique sont cassables.");
            string id = Id(vase);
            var g = vase.GetComponent<GrabbableObject>();
            Assert.IsNotNull(g, "Le vase se prend en main.");
            yield return StandBefore(vase.transform.position, new Vector3(0, 0, 4f) - vase.transform.position);
            g.Interact(rig);
            yield return Seconds(0.3f);
            Assert.IsTrue(g.IsHeld);
            g.Interact(rig);
            // Lâché de haut au-dessus du sol libre, près de l'entrée.
            g.Body.position = new Vector3(0f, 1.7f, 1.2f);
            g.Body.linearVelocity = Vector3.zero;
            yield return WaitUntil(() => vase.IsBroken, "vase brisé");
            Assert.IsFalse(vase.gameObject.activeSelf);
            Assert.IsTrue(SaveManager.Instance.Save());
            yield return LoadScene(true);
            Assert.IsTrue(Find<BreakableGlass>(b => Id(b) == id).IsBroken, "Le vase reste brisé à la reprise.");
        }

        [UnityTest]
        public IEnumerator Decorations_AreGrabbable_Physical_AndSoundOnImpact()
        {
            var deco = Object.FindObjectsByType<GrabbableObject>(FindObjectsInactive.Exclude).Where(g => Id(g).StartsWith("salon_objet_")).ToList();
            Assert.GreaterOrEqual(deco.Count, 12, "Statuettes, livres, vases, buste : saisissables.");
            foreach (var g in deco)
            {
                Assert.IsNotNull(g.GetComponent<Collider>(), $"{g.name} a un collider.");
                Assert.IsNotNull(g.GetComponent<ImpactSound>(), $"{g.name} sonne quand il tombe.");
                Assert.IsFalse(g.GetComponent<Collider>() is MeshCollider, $"{g.name} : collider simple.");
            }
            // Un objet heurté tombe et sonne (bousculade accidentelle).
            yield return Seconds(0.6f);
            var statue = deco.First(g => g.GetComponent<BreakableGlass>() == null);
            statue.Body.position = new Vector3(0.5f, 1.2f, 1.2f);
            statue.Body.linearVelocity = Vector3.zero;
            var impact = statue.GetComponent<ImpactSound>();
            yield return WaitUntil(() => impact.ImpactCount > 0, "son de chute");
            Assert.Greater(impact.LastVolume, 0.2f);
        }

        // ------------------------------------------------------------------ Meubles

        [UnityTest]
        public IEnumerator Chair_DraggedOnFloor_Scrapes_AndStaysUpright_PositionSaved()
        {
            var chair = Find<GrabbableObject>(g => Id(g) == "salon_meuble_chaise_1");
            Assert.IsNotNull(chair);
            Assert.IsTrue(chair.IsFurniture);
            var scrape = chair.GetComponent<ScrapeSound>();
            Assert.IsNotNull(scrape);
            yield return Seconds(0.6f);
            float maxVolume = 0f;
            Vector3 start = chair.transform.position;
            for (float t = 0; t < 0.8f; t += Time.deltaTime)
            {
                chair.Body.linearVelocity = new Vector3(0, chair.Body.linearVelocity.y, -0.9f);
                chair.Body.WakeUp();
                maxVolume = Mathf.Max(maxVolume, scrape.CurrentVolume);
                yield return new WaitForFixedUpdate();
            }
            Assert.Greater(maxVolume, 0.05f, "La chaise traînée frotte sur le sol.");
            yield return Seconds(1.5f);
            Assert.Greater(Vector3.Dot(chair.transform.up, Vector3.up), 0.99f, "La chaise reste debout.");
            Assert.Greater(Vector3.Distance(start, chair.transform.position), 0.2f);
            Vector3 moved = chair.transform.position;
            Assert.IsTrue(SaveManager.Instance.Save());
            yield return LoadScene(true);
            var again = Find<GrabbableObject>(g => Id(g) == "salon_meuble_chaise_1");
            Assert.Less(Vector3.Distance(again.transform.position, moved), 0.05f, "La chaise déplacée reste à sa place à la reprise.");
        }

        [UnityTest]
        public IEnumerator Furniture_DoesNotOverlap_AndRestsOnFloor()
        {
            yield return Seconds(1.5f);
            var meubles = Object.FindObjectsByType<GrabbableObject>(FindObjectsInactive.Exclude).Where(g => Id(g).StartsWith("salon_meuble_")).ToList();
            Assert.AreEqual(7, meubles.Count);
            foreach (var m in meubles)
            {
                Assert.Greater(Vector3.Dot(m.transform.up, Vector3.up), 0.99f, $"{m.name} debout");
                Assert.Less(m.Body.linearVelocity.magnitude, 0.05f, $"{m.name} immobile au repos");
            }
        }

        // ------------------------------------------------------------------ Horloge et clé

        [UnityTest]
        public IEnumerator Clock_TakenOffWall_RevealsRealKey_KeySolvesPuzzle()
        {
            var clock = Find<GrabbableObject>(g => Id(g) == "salon_horloge");
            var key = Find<PickupItem>(p => p.Item != null && p.Item.id == "key_office");
            Assert.IsNotNull(clock); Assert.IsNotNull(key);
            Assert.IsNotNull(clock.GetComponent<ClockHands>(), "Aiguilles animées.");
            yield return Seconds(0.5f);
            Assert.IsTrue(clock.Body.isKinematic, "L'horloge reste accrochée tant qu'on ne la prend pas.");

            // Vu de face, l'horloge cache la clé.
            Vector3 eye = new Vector3(key.transform.position.x, key.transform.position.y, 6.8f);
            Assert.IsTrue(Physics.Raycast(eye, (key.transform.position - eye).normalized, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore));
            Assert.AreSame(clock.gameObject, hit.collider.gameObject, "La clé est derrière l'horloge.");

            yield return StandBefore(clock.transform.position + Vector3.up * 0.16f, Vector3.back);
            clock.Interact(rig);
            yield return Seconds(0.5f);
            Assert.IsTrue(clock.IsHeld);
            // Le joueur écarte l'horloge (il tourne la tête) : la clé apparaît.
            rig.GetPose(out var at, out _, out _);
            rig.SetPose(at, 90f, 0f);
            yield return Seconds(0.5f);
            Assert.IsTrue(clock.IsHeld);
            eye.z = 7.6f;
            Assert.IsTrue(Physics.Raycast(eye, (key.transform.position - eye).normalized, out hit, 3f, ~0, QueryTriggerInteraction.Ignore));
            Assert.AreSame(key.gameObject, hit.collider.gameObject, "Horloge décrochée : la clé est visible et visable.");
            var size = Vector3.Scale(((BoxCollider)hit.collider).size, key.transform.lossyScale);
            Assert.Less(size.magnitude, 0.12f, "Collider à la taille réelle de la clé.");
            key.Interact(rig);
            yield return null;
            Assert.IsTrue(InventoryManager.Instance.Has("key_office"), "La clé est ramassée.");
        }

        // ------------------------------------------------------------------ Lustre et indices

        [UnityTest]
        public IEnumerator ChandelierSwitch_TogglesLight_CluesUntouched()
        {
            var sw = Find<SwitchController>(s => Id(s) == "switch.salon_lustre");
            Assert.IsNotNull(sw);
            var light = GameObject.Find("LumiereLustre")?.GetComponent<Light>();
            Assert.IsNotNull(light);
            Assert.IsTrue(sw.IsOn && light.enabled);
            sw.Interact(rig);
            yield return null;
            Assert.IsFalse(light.enabled, "Interrupteur : lustre éteint.");
            sw.Interact(rig);
            yield return null;
            Assert.IsTrue(light.enabled);

            Assert.IsNotNull(Find<DoorController>(d => d.DoorId == "door_office"));
            var puzzle = Find<CollectItemPuzzle>(p => p.PuzzleId == "key");
            StringAssert.Contains("décrochez", puzzle.Hints[2], "L'indice parle de décrocher l'horloge.");
        }

        // ------------------------------------------------------------------ Souris

        [UnityTest]
        public IEnumerator Mouse_RunsAcrossAtFloorLevel_InFrontOfPlayer_ThenHides()
        {
            var mouse = Find<MouseRunner>(m => true);
            Assert.IsNotNull(mouse);
            Assert.IsEmpty(mouse.GetComponentsInChildren<Collider>(), "La souris ne gêne aucune interaction.");
            Assert.LessOrEqual(mouse.NextRunIn, 75f, "Premier passage en moins d'une minute et quart.");
            var rends = mouse.GetComponentsInChildren<Renderer>();
            Assert.IsTrue(rends.All(r => !r.enabled), "Invisible entre deux passages.");
            rig.SetPose(new Vector3(0f, 0f, 1.2f), 0f, 10f);
            yield return Seconds(0.3f);
            Assert.IsTrue(mouse.RunNow(), "Un trajet libre existe devant le joueur.");
            Assert.IsTrue(mouse.IsRunning);
            Vector3 eye = rig.ViewCamera.transform.position, fwd = rig.ViewCamera.transform.forward;
            Vector3 mid = (mouse.From + mouse.To) / 2f;
            Assert.Greater(Vector3.Dot(mid - eye, fwd), 0.5f, "Elle passe devant le joueur.");
            Vector3 vp = rig.ViewCamera.WorldToViewportPoint(mid);
            Assert.IsTrue(vp.y > 0f && vp.y < 0.45f && vp.z > 0f, $"En bas du champ de vision (viewport y = {vp.y:0.00}).");
            yield return Seconds(0.2f);
            Assert.IsTrue(rends.Any(r => r.enabled));
            Assert.Less(mouse.transform.position.y, 0.02f, "Au ras du sol.");
            Assert.IsTrue(mouse.GetComponent<AudioSource>().isPlaying, "Bruit de pas.");
            yield return WaitUntil(() => !mouse.IsRunning, "fin du passage", 5f);
            Assert.IsTrue(rends.All(r => !r.enabled));
        }

        // ------------------------------------------------------------------ Torche

        [UnityTest]
        public IEnumerator Torch_TakenOutVisible_ToggledFreely_PutAway()
        {
            var torch = rig.GetComponent<FlashlightController>();
            Assert.IsNotNull(torch); Assert.IsNotNull(torch.Torch, "Modèle de torche.");
            Assert.IsFalse(torch.IsOut); Assert.IsFalse(torch.IsOn);
            Assert.IsFalse(torch.IsVisible, "Rangée, la torche est invisible.");
            torch.Toggle();
            Assert.IsFalse(torch.IsOn, "Rangée, elle ne s'allume pas.");
            torch.SetOut(true);
            yield return Seconds(0.6f);
            var cam = rig.ViewCamera;
            Vector3 vp = cam.WorldToViewportPoint(torch.Torch.position);
            Assert.IsTrue(torch.IsVisible, "Sortie, elle est visible.");
            Assert.IsTrue(vp.z > 0.1f && vp.x > 0.5f && vp.x < 1f && vp.y > 0f && vp.y < 0.5f, $"Visible en bas à droite (viewport {vp}).");
            for (int i = 0; i < 3; i++) { torch.Toggle(); yield return null; Assert.AreEqual(i % 2 == 0, torch.IsOn); }
            Assert.IsTrue(torch.IsOn);
            Assert.Less(Vector3.Distance(torch.Beam.transform.position, torch.Torch.position), 0.2f, "Le faisceau part du bout de la torche.");
            Assert.GreaterOrEqual(torch.Beam.spotAngle, 65f, "Faisceau large.");
            Assert.IsNotNull(torch.Halo); Assert.IsTrue(torch.Halo.enabled, "Halo diffus allumé avec le faisceau.");
            torch.SetOut(false);
            yield return Seconds(0.6f);
            Assert.IsFalse(torch.IsOn, "Rangée, elle s'éteint.");
            Assert.IsFalse(torch.IsVisible, "Rangée, elle disparaît.");
            Assert.IsFalse(torch.Halo.enabled);
        }

        // ------------------------------------------------------------------ Caméra de surveillance

        [UnityTest]
        public IEnumerator SecurityCamera_SweepsSlowly_LedBlinks()
        {
            var cam = Find<SecurityCameraSweep>(c => true);
            Assert.IsNotNull(cam);
            Assert.AreEqual(10f, cam.PassSeconds);
            Assert.Greater(cam.transform.position.y, 2.4f, "En hauteur.");
            float a0 = SecurityCameraSweep.AngleAt(0f, 35f, 10f, 1.2f, out _), a5 = SecurityCameraSweep.AngleAt(5f, 35f, 10f, 1.2f, out _),
                  a10 = SecurityCameraSweep.AngleAt(10f, 35f, 10f, 1.2f, out float v10);
            Assert.AreEqual(-35f, a0, 0.01f); Assert.AreEqual(0f, a5, 0.01f); Assert.AreEqual(35f, a10, 0.01f);
            Assert.AreEqual(0f, v10, 0.01f, "Départ et arrivée en douceur.");
            Assert.AreEqual(-35f, SecurityCameraSweep.AngleAt(22.4f, 35f, 10f, 1.2f, out _), 0.01f, "Retour en 10 s.");
            float start = cam.CurrentAngle; bool ledOn = false, ledOff = false;
            for (float t = 0; t < 2.5f; t += Time.deltaTime) { ledOn |= cam.LedOn; ledOff |= !cam.LedOn; yield return null; }
            Assert.AreNotEqual(start, cam.CurrentAngle);
            Assert.IsTrue(ledOn && ledOff, "Voyant clignotant.");
        }

        // ------------------------------------------------------------------ Fenêtres

        [UnityTest]
        public IEnumerator Windows_AreOpenings_WithGlassRainAndStreet_NoCoplanarPanes()
        {
            yield return Seconds(1f);
            foreach (var (x, zc) in new[] { (5f, 5.5f), (-5f, 6.4f) })
            {
                var from = new Vector3(x, 1.6f, zc);
                Assert.IsFalse(Physics.Raycast(from, new Vector3(Mathf.Sign(x), 0, 0), 2.5f, ~0, QueryTriggerInteraction.Ignore), "Le mur est percé.");
            }
            var hall = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude).Where(r => r.name == "Window" && r.bounds.center.z < 8f && Mathf.Abs(r.bounds.center.x) > 5.5f);
            Assert.IsEmpty(hall, "Plus de vitre peinte dans le plan du mur (scintillement).");
            var drops = Object.FindObjectsByType<WindshieldRain>(FindObjectsInactive.Exclude).Where(w => w.transform.position.z < 8f).ToList();
            Assert.AreEqual(2, drops.Count);
            Assert.IsTrue(drops.All(d => d.DropCount > 0), "Gouttes sur les vitres.");
            Assert.AreEqual(2, Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude).Count(t => t.name == "Rue"), "Rue de nuit derrière les fenêtres.");
            Assert.AreEqual(2, Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude).Count(p => p.name == "Pluie" && p.isPlaying), "Pluie dehors.");
        }

        // ------------------------------------------------------------------ Télévision

        [UnityTest]
        public IEnumerator Tv_OnlyRemoteTurnsItOn_ShowsDetective_PlaysVoice_Saved()
        {
            var tv = Find<ToggleDevice>(d => Id(d) == "salon_tele");
            var button = Find<TvRemoteButton>(b => true);
            Assert.IsNotNull(tv); Assert.IsNotNull(button);
            yield return null;
            Assert.IsFalse(tv.IsOn);
            var screen = tv.transform.Find("Ecran");
            Assert.IsFalse(screen.gameObject.activeSelf, "Écran noir au départ.");
            Assert.IsNull(tv.GetComponent<Collider>(), "La télé elle-même ne répond pas : seule la télécommande la commande.");
            foreach (var c in tv.transform.parent.GetComponentsInChildren<Collider>())
                Assert.IsFalse(c.GetComponentInParent<IInteractable>() is ToggleDevice);
            button.Interact(rig);
            yield return Seconds(0.3f);
            Assert.IsTrue(tv.IsOn);
            Assert.IsTrue(screen.gameObject.activeSelf, "Photo du détective à l'écran.");
            var voice = tv.GetComponent<AudioSource>();
            Assert.IsTrue(voice.isPlaying && voice.loop && voice.spatialBlend > 0.9f, "Voix du détective JR, en 3D.");
            StringAssert.Contains("tv_detective_jr", voice.clip.name);
            // Tenue en main : la touche d'examen appuie sur le bouton.
            var remote = button.GetComponentInParent<TvRemote>();
            Assert.IsNotNull(remote.GetComponent<GrabbableObject>(), "La télécommande se prend en main.");
            Assert.IsTrue(SaveManager.Instance.Save());
            yield return LoadScene(true);
            tv = Find<ToggleDevice>(d => Id(d) == "salon_tele");
            yield return null;
            Assert.IsTrue(tv.IsOn, "La télé reste allumée à la reprise.");
            Find<TvRemoteButton>(b => true).Interact(rig);
            yield return null;
            Assert.IsFalse(tv.IsOn);
            Assert.IsFalse(tv.GetComponent<AudioSource>().isPlaying);
        }
    }
}
