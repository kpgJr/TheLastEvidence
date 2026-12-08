using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LastEvidence.Tests
{
    /// <summary>
    /// Mode histoire, étape 5 (scène Intro à partir de la voiture) : habitacle, gouttes sur le pare-brise effacées par les
    /// essuie-glaces, ciel de nuit, voiture de police (gyrophares alternés) et hall de l'enquête derrière la porte.
    /// </summary>
    public class StoryCarTests
    {
        [UnitySetUp]
        public IEnumerator Setup()
        {
            PlatformMode.Override(false);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale = 1f;
            PlatformMode.Override(null);
            yield return null;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, string what, float realSeconds = 60f, float speed = 6f)
        {
            float end = Time.realtimeSinceStartup + realSeconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail($"Délai dépassé : {what}");
                if (Time.timeScale > 0f) Time.timeScale = speed;
                yield return null;
            }
            Time.timeScale = 1f;
        }

        private static IEnumerator StartAtCar()
        {
            SceneLoader.ContinueStoryToCar();
            yield return WaitUntil(() => IntroDirector.Instance != null && PlayerRig.Current != null, "chargement de la voiture", 20f);
            yield return WaitUntil(() => IntroDirector.Instance.CurrentPhase == IntroDirector.Phase.Drive, "trajet en voiture");
        }

        private static GameObject Named(string name) =>
            UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == name)?.gameObject;

        [UnityTest]
        public IEnumerator Car_Interior_Sky_AndWipersClearTheDrops()
        {
            yield return StartAtCar();
            var cam = PlayerRig.Current.ViewCamera;
            Assert.IsNotNull(Named("Siege_Conducteur"), "siège du conducteur");
            Assert.IsNotNull(Named("Siege_Passager"), "siège du passager");
            Assert.IsNotNull(Named("Volant"), "volant");
            Assert.IsNotNull(Named("Retro_Miroir"), "rétroviseur");
            Assert.IsNotNull(RenderSettings.skybox, "ciel HDRI de la scène");

            // Pendant quelques balayages (période 1,6 s), le pare-brise se mouille hors de la portée des balais
            // et reste nettement plus sec dans la zone balayée.
            float end = Time.time + 6f;
            yield return WaitUntil(() => Time.time > end, "balayages", 30f, 3f);
            yield return null;
            Assert.AreEqual(CameraClearFlags.Skybox, cam.clearFlags, "La caméra doit afficher le ciel de nuit.");
            var rain = UnityEngine.Object.FindAnyObjectByType<WindshieldRain>();
            Assert.IsNotNull(rain, "gouttes sur le pare-brise");
            float swept = rain.WetFraction(true), outside = rain.WetFraction(false);
            Debug.Log($"[StoryCar] pare-brise mouillé : {swept:P0} dans la zone balayée, {outside:P0} hors de portée ({rain.DropCount} pixels mouillés)");
            Assert.Greater(outside, 0.04f, "Il pleut : le pare-brise doit se couvrir de gouttes.");
            Assert.Less(swept, outside * 0.6f, "Les essuie-glaces doivent effacer les gouttes de la zone qu'ils balaient.");
        }

        [UnityTest]
        public IEnumerator Facade_PoliceCar_BeaconsAlternate_AndHallBehindTheDoor()
        {
            yield return StartAtCar();
            var director = IntroDirector.Instance;
            yield return WaitUntil(() => director.BuildingDoorObject != null && director.BuildingDoorObject.IsActive, "devant la porte", 90f);

            var police = Named("VoiturePolice");
            Assert.IsNotNull(police, "voiture de police");
            Assert.AreEqual(3, police.GetComponentsInChildren<Transform>(true).Count(t => t.name == "Texte_POLICE"), "« POLICE » sur les flancs et le capot");
            Assert.IsNotNull(police.transform.Find("Interieur"), "sièges visibles à travers les vitres");
            var red = Named("GyrophareRouge").GetComponent<Light>();
            var blue = Named("GyrophareBleu").GetComponent<Light>();
            Assert.AreEqual(LightShadows.None, red.shadows, "gyrophares sans ombre (budget Quest)");

            // Sur une seconde, chaque couleur s'allume à son tour, jamais les deux ensemble.
            float maxRed = 0f, maxBlue = 0f, together = 0f;
            for (float t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                maxRed = Mathf.Max(maxRed, red.intensity);
                maxBlue = Mathf.Max(maxBlue, blue.intensity);
                together = Mathf.Max(together, Mathf.Min(red.intensity, blue.intensity));
                yield return null;
            }
            Assert.Greater(maxRed, 10f, "le rouge s'allume");
            Assert.Greater(maxBlue, 10f, "le bleu s'allume");
            Assert.Less(together, 3f, "rouge et bleu alternent");

            // La lumière rouge atteint la façade d'en face (à environ 7,5 m).
            float facadeZ = 4.1f; // face avant de la façade (décor décalé en x seulement)
            Assert.Greater(red.range, Mathf.Abs(facadeZ - red.transform.position.z), "la portée des gyrophares atteint la façade");

            // Derrière la porte : le hall de l'enquête (même plancher, même mobilier), au sec.
            var hall = Named("Vestibule");
            Assert.IsNotNull(hall, "vestibule");
            Assert.Greater(hall.GetComponentsInChildren<MeshRenderer>().Length, 20, "mobilier du hall recopié");
            Assert.IsNull(Named("Interior"), "plus de fond noir derrière la porte");
            foreach (var ps in Named("Set_Facade").GetComponentsInChildren<ParticleSystem>())
            {
                float back = ps.transform.position.z + ps.shape.scale.y / 2f;
                Assert.Less(back, 4.6f, "la pluie ne tombe pas dans le hall");
            }
        }
    }
}
