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
    /// Bureau de Victor : tous les tiroirs du bureau s'ouvrent, la note du coffre est rangée dans l'un d'eux (et sort avec lui),
    /// les photos ont une vraie image (famille au mur, Victor et Rex sur le bureau, indice au verso), objets saisissables.
    /// </summary>
    public class VictorOfficeTests
    {
        private PlayerRig rig;

        [UnitySetUp]
        public IEnumerator Load()
        {
            PlatformMode.Override(false);
            SaveManager.DeleteSave();
            SceneLoader.ContinueRequested = false;
            SceneManager.LoadScene(SceneLoader.InvestigationScene);
            for (int i = 0; i < 10; i++) yield return null;
            rig = PlayerRig.Current;
            Assert.IsNotNull(rig);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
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

        private static IEnumerator Seconds(float s)
        {
            float end = Time.time + s;
            while (Time.time < end) yield return null;
        }

        [UnityTest]
        public IEnumerator DeskDrawers_AllOpen_SafeNoteInsideRealDrawer()
        {
            var drawers = Object.FindObjectsByType<DrawerController>(FindObjectsInactive.Exclude)
                .Where(d => Id(d).StartsWith("bureau_victor_tiroir") || Id(d) == "drawer.office_desk").ToList();
            Assert.AreEqual(6, drawers.Count, "Les 6 tiroirs du bureau s'ouvrent (dont celui de la note).");

            var hint = Find<DrawerController>(d => Id(d) == "drawer.office_desk");
            var root = hint.transform.parent;
            var real = root.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.StartsWith("metal_office_desk_drawer_"));
            Assert.IsNotNull(real, "Le vrai tiroir du bureau s'ouvre avec le tiroir de l'indice.");
            var note = Find<DocumentObject>(d => d.name == "Doc_safe_hint");
            Assert.IsNotNull(note);
            foreach (var r in root.GetComponentsInChildren<Renderer>())
                if (!r.transform.IsChildOf(real) && !r.transform.IsChildOf(note.transform))
                    Assert.IsFalse(r.enabled, $"Primitive {r.name} masquée (plus de tiroir superposé).");

            Bounds rb = real.GetComponent<Renderer>().bounds, nb = note.GetComponent<Renderer>().bounds;
            Assert.IsTrue(nb.center.x > rb.min.x && nb.center.x < rb.max.x && nb.center.z > rb.min.z && nb.center.z < rb.max.z,
                $"Note dans l'emprise du tiroir ({nb.center} / {rb}).");
            Assert.IsTrue(nb.min.y >= rb.min.y && nb.max.y < rb.max.y, "Note au fond du tiroir, sous son bord.");

            foreach (var d in drawers)
            {
                Vector3 closed = d.transform.position;
                Vector3 noteClosed = note.transform.position;
                d.Interact(rig);
                yield return Seconds(1f);
                Assert.IsTrue(d.IsOpen, $"{Id(d)} ouvert.");
                float travel = Vector3.Distance(closed, d.transform.position);
                if (d == hint)
                {
                    travel = Vector3.Distance(rb.center, real.GetComponent<Renderer>().bounds.center);
                    Assert.Greater(Vector3.Distance(noteClosed, note.transform.position), 0.1f, "La note sort avec le tiroir.");
                }
                Assert.Greater(travel, 0.1f, $"{Id(d)} sort.");
                d.Interact(rig);
                yield return Seconds(1f);
                Assert.IsFalse(d.IsOpen);
            }
            Assert.GreaterOrEqual(drawers.Select(d => d.SoundPitch).Distinct().Count(), 5, "Chaque tiroir a son son.");
        }

        private static void AssertImage(InspectableObject photo)
        {
            var img = photo.transform.Find("Image");
            Assert.IsNotNull(img, $"{photo.name} : image.");
            var r = img.GetComponent<Renderer>();
            Assert.IsTrue(r.enabled && r.sharedMaterial != null && r.sharedMaterial.GetTexture("_BaseMap") != null, $"{photo.name} : texture.");
            Assert.Greater(Vector3.Dot(img.forward, photo.transform.forward), 0.9f);
        }

        [UnityTest]
        public IEnumerator Photos_HaveImages_FamilyOnWall_DogClueOnBack()
        {
            yield return null;
            var famille = Find<InspectableObject>(i => i.name == "Photo_family");
            var chien = Find<InspectableObject>(i => i.name == "Photo_dog");
            Assert.IsNotNull(famille); Assert.IsNotNull(chien);
            AssertImage(famille); AssertImage(chien);

            Assert.Less(famille.transform.position.x, -5.85f, "Accrochée au mur ouest.");
            Assert.Greater(famille.transform.position.y, 1.3f);
            Assert.Greater(Vector3.Dot(-famille.transform.forward, Vector3.right), 0.99f, "Face vers la pièce.");
            Assert.IsTrue(famille.CanInteract(), "Elle s'examine.");
            StringAssert.Contains("Marc", famille.HiddenClueText);

            Assert.Less(Mathf.Abs(chien.transform.position.y - 0.86f), 0.05f, "Posée sur le bureau.");
            StringAssert.Contains("Rex", chien.HiddenClueText);
            StringAssert.Contains("2009", chien.HiddenClueText);
            Assert.AreEqual(Vector3.forward, chien.HiddenFaceLocalNormal, "L'indice est au verso : il faut la retourner.");
        }

        [UnityTest]
        public IEnumerator OfficeObjects_GrabbableAndChairsMovable()
        {
            yield return null;
            var grabs = Object.FindObjectsByType<GrabbableObject>(FindObjectsInactive.Exclude);
            var objets = grabs.Where(g => Id(g).StartsWith("bureau_objet_")).ToList();
            Assert.GreaterOrEqual(objets.Count, 3, "Étui à cigarettes, bouteilles, encyclopédies.");
            foreach (var g in objets)
            {
                Assert.IsNotNull(g.GetComponent<Rigidbody>());
                Assert.IsNotNull(g.GetComponent<Collider>());
                Assert.IsNotNull(g.GetComponent<ImpactSound>());
            }
            var fauteuils = grabs.Where(g => Id(g).StartsWith("bureau_meuble_")).ToList();
            Assert.AreEqual(2, fauteuils.Count);
            foreach (var f in fauteuils) Assert.IsNotNull(f.GetComponent<ScrapeSound>(), $"{f.name} frotte au sol.");
        }
    }
}
