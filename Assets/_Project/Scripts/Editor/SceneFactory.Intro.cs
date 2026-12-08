using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static LastEvidence.EditorTools.LevelBuilder;
using M = LastEvidence.EditorTools.MaterialLibrary;

namespace LastEvidence.EditorTools
{
    /// <summary>
    /// Scène « Intro » : introduction cinématique jouée avant l'enquête (voir IntroDirector).
    /// Trois décors éloignés les uns des autres, activés tour à tour :
    ///  - le bureau de l'inspecteur au commissariat (x = 0) ;
    ///  - l'intérieur de sa voiture, de nuit sous la pluie (x = 40) ;
    ///  - la façade du siège de Lemaire Capital (x = 80), qui mène au hall de la scène d'enquête.
    /// </summary>
    public static partial class SceneFactory
    {
        private static readonly Color StreetOrange = new Color(1f, 0.72f, 0.42f);

        public static void CreateIntro()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupLighting();

            var systems = Systems(false);
            // La musique de tension est lancée par le metteur en scène.
            SetSerialized(systems.GetComponent<SceneAudioStarter>(), "playMusic", false);
            systems.AddComponent<GameManager>();
            systems.AddComponent<ObjectInspectionManager>();

            CreateGlobalVolume();
            CreateUIRoot(false).AddComponent<DocumentUI>();
            PlayerSpawn(new Vector3(0, 0, 0.05f), 0, true);

            var setup = new IntroDirector.Setup();
            BuildIntroOffice(Group("Set_Office").transform, setup);
            BuildIntroCar(Group("Set_Car").transform, new Vector3(40, 0, 0), setup);
            BuildIntroFacade(Group("Set_Facade").transform, new Vector3(80, 0, 0), setup);
            // L'orage est au cœur de l'intro : sa pluie échappe à l'atténuation du reste du jeu (FacteurPluie).
            foreach (var ambient in Object.FindObjectsByType<AmbientSoundSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                ambient.PluiePleinVolume();

            foreach (var line in IntroScript.AllLines())
            {
                var clip = LoadVoice(line.Id);
                if (clip != null) setup.voices.Add(new IntroDirector.VoiceClip { id = line.Id, clip = clip });
            }
            Debug.Log($"[Intro] Voix associées : {setup.voices.Count} fichier(s) trouvé(s) dans {IntroScript.VoiceFolder}.");

            var director = new GameObject("IntroDirector").AddComponent<IntroDirector>();
            director.Configure(setup);
            SaveScene(scene, "Intro");
        }

        private static AudioClip LoadVoice(string id)
        {
            foreach (var ext in new[] { ".wav", ".ogg", ".mp3" })
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{IntroScript.VoiceFolder}/{id}{ext}");
                if (clip != null) return clip;
            }
            return null;
        }

        // ------------------------------------------------------------------ Outils

        private static Transform Spot(Transform parent, string name, Vector3 position, float yaw)
        {
            var t = Group(name, parent).transform;
            t.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            return t;
        }

        private static Transform Point(Transform parent, string name, Vector3 position)
        {
            var t = Group(name, parent).transform;
            t.position = position;
            return t;
        }

        private static void InvisibleGround(Transform parent, Vector3 center, Vector3 size)
        {
            var g = Box("Ground", parent, center, size, M.Black);
            Object.DestroyImmediate(g.GetComponent<Renderer>());
            Object.DestroyImmediate(g.GetComponent<MeshFilter>());
        }

        private static void Rain(Transform parent, Vector3 center, Vector2 area, int rate)
        {
            var go = Group("Rain", parent);
            go.transform.position = center;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = 1.15f;
            main.startSpeed = 9f;
            main.startSize = 0.012f;
            main.startColor = new Color(0.72f, 0.78f, 0.9f, 0.32f);
            main.maxParticles = rate * 2;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.rotation = new Vector3(90, 0, 0); // émission vers le bas
            shape.scale = new Vector3(area.x, area.y, 0.2f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.035f;
            renderer.lengthScale = 1f;
            renderer.sharedMaterial = M.Pointer;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static LightningFlash Lightning(GameObject go, float peak, float min, float max)
        {
            var flash = go.AddComponent<LightningFlash>();
            flash.Configure(peak, min, max, true);
            return flash;
        }

        private static GameObject Note(Transform parent, Vector3 pos, Vector2 size, string text, Material mat, float yaw = 0)
        {
            var note = Box("Note", parent, pos, new Vector3(size.x, size.y, 0.004f), mat, false, yaw);
            Text(note.transform, text, new Vector3(0, 0, -0.7f), 0, size * 0.85f, null, 0.25f);
            return note;
        }

        // ------------------------------------------------------------------ 1. Bureau de l'inspecteur

        private static void BuildIntroOffice(Transform root, IntroDirector.Setup setup)
        {
            setup.officeSet = root.gameObject;
            Floor("Office_Floor", root, -3, 3, -3, 3, M.FloorWood, SurfaceType.Wood);
            WallX(root, 3, -3, 3, M.WallDark);
            WallX(root, -3, -3, 3, M.WallDark);
            WallZ(root, -3, -3, 3, M.Wall);
            WallZ(root, 3, -3, 3, M.Wall);

            // Fenêtre sur la ville sous la pluie, stores entrouverts, lumière bleutée de la rue.
            Window(root, new Vector3(-2.89f, 1.6f, 0.6f), 90);
            for (int i = 0; i < 9; i++)
                Box("Blind", root, new Vector3(-2.85f, 1.12f + i * 0.12f, 0.6f), new Vector3(0.012f, 0.022f, 1.42f), M.MetalDark, false);
            PointLight("StreetGlow", root, new Vector3(-3.6f, 2.2f, 0.6f), Cold, 1.6f, 6f);
            var flash = PointLight("Lightning", root, new Vector3(-2.6f, 2.2f, 0.6f), Cold, 0f, 7f);
            setup.officeLightning = Lightning(flash.gameObject, 8f, 11f, 22f);
            Rain(root, new Vector3(-4.6f, 5f, 0.6f), new Vector2(2f, 5f), 260);
            Ambient(root, "Rain_Window", new Vector3(-2.9f, 1.6f, 0.6f), AmbienceType.Rain, 0.55f, 9f);
            Ambient(root, "Hum", new Vector3(0, 2.9f, 0), AmbienceType.Hum, 0.04f, 5f);

            // Bureau.
            // Bois mat : un plateau brillant reflète la lampe en plein champ de vision, et les objets posés dessus paraissent noirs.
            Box("Desk", root, new Vector3(0, 0.38f, 1.0f), new Vector3(1.6f, 0.76f, 0.8f), M.Get("DeskWoodMatte", new Color(0.24f, 0.15f, 0.09f), 0.08f));
            Box("DeskPlate", root, new Vector3(0.05f, 0.8f, 1.37f), new Vector3(0.34f, 0.07f, 0.02f), M.Brass, false);
            Text(root, "BRIGADE DES HOMICIDES", Vector3.zero, 0, new Vector2(0.3f, 0.05f), new Color(0.15f, 0.1f, 0.05f), 0.2f)
                .transform.position = new Vector3(0.05f, 0.8f, 1.358f);

            // Lampe de banquier (seule source chaude, vacillante).
            Cylinder("LampBase", root, new Vector3(-0.6f, 0.775f, 1.2f), new Vector3(0.14f, 0.01f, 0.14f), M.Brass, false);
            Box("LampArm", root, new Vector3(-0.6f, 0.97f, 1.2f), new Vector3(0.022f, 0.38f, 0.022f), M.Brass, false);
            Cylinder("LampShade", root, new Vector3(-0.56f, 1.17f, 1.12f), new Vector3(0.24f, 0.06f, 0.16f),
                M.Get("BankerShade", new Color(0.08f, 0.25f, 0.12f), 0.6f, 0f, new Color(0.02f, 0.08f, 0.03f)), false);
            PointLight("DeskLamp", root, new Vector3(-0.5f, 1.14f, 1.05f), Warm, 0.9f, 4.2f).gameObject.AddComponent<FlickeringLight>();
            PointLight("Fill", root, new Vector3(0, 2.6f, -1.5f), Cold, 0.9f, 7f);
            PointLight("DeskSpill", root, new Vector3(0.1f, 1.9f, 0.6f), Warm, 1.4f, 3.5f);
            PointLight("BoardLight", root, new Vector3(0, 2.6f, 2.2f), Warm, 0.7f, 3f);
            Box("CeilingFixture", root, new Vector3(0, 2.96f, 0.3f), new Vector3(1.2f, 0.06f, 0.25f), M.MetalDark, false);

            // Téléphone (décrocher).
            var phone = Box("Phone", root, new Vector3(0.48f, 0.795f, 0.9f), new Vector3(0.22f, 0.07f, 0.18f), M.Black);
            var handset = Box("Handset", root, new Vector3(0.48f, 0.845f, 0.9f), new Vector3(0.22f, 0.035f, 0.06f), M.Black, false);
            handset.transform.SetParent(phone.transform, true);
            Cylinder("Dial", root, new Vector3(0.48f, 0.832f, 0.95f), new Vector3(0.09f, 0.003f, 0.09f), M.MetalDark, false)
                .transform.SetParent(phone.transform, true);
            ((BoxCollider)phone.GetComponent<Collider>()).size = new Vector3(1.3f, 2.5f, 1.3f);
            setup.phone = Interactive<IntroInteractable>(phone);
            setup.phone.Configure("Décrocher le téléphone", true, SfxType.PhonePickup, false);

            // Dossier confidentiel (document à lire).
            var folder = Box("CaseFile", root, new Vector3(0.02f, 0.768f, 0.86f), new Vector3(0.24f, 0.016f, 0.32f),
                M.Get("Folder", new Color(0.55f, 0.42f, 0.25f), 0.15f), true, -6);
            Text(folder.transform, "<b>CONFIDENTIEL</b>\nDossier n° 1014-LC\nV. LEMAIRE", new Vector3(0, 0.6f, 0), new Vector3(90, 0, 0),
                new Vector2(0.2f, 0.13f), UIStyle.DarkRed, 0.3f);
            ((BoxCollider)folder.GetComponent<Collider>()).size = new Vector3(1, 5, 1);
            setup.caseFile = Interactive<IntroInteractable>(folder);
            setup.caseFile.Configure("Consulter le dossier confidentiel", false, SfxType.Paper, true,
                IntroScript.CaseFileTitle, IntroScript.CaseFileBody);

            // Photo de la victime (objet à manipuler : rotation, zoom).
            var photo = Photo(root, "victim", new Vector3(-0.27f, 0.775f, 0.84f), -12, "Victor Lemaire\nPDG - Lemaire Capital",
                "Pièce jointe\ndossier 1014-LC", IntroScript.VictimPhotoName, IntroScript.VictimPhotoDescription, null, false);
            photo.Configure(IntroScript.VictimPhotoName, IntroScript.VictimPhotoDescription, null, null, Vector3.forward, null, 0.24f);

            // Scanner de police (écouter les communications).
            var scanner = Box("PoliceScanner", root, new Vector3(0.62f, 0.83f, 1.22f), new Vector3(0.3f, 0.13f, 0.18f), M.Black, true, -15);
            Box("Display", scanner.transform, new Vector3(0, 0.12f, -0.51f), new Vector3(0.75f, 0.4f, 0.02f),
                M.Get("ScannerDisplay", new Color(0.05f, 0.15f, 0.08f), 0.8f, 0f, new Color(0.2f, 0.9f, 0.4f)), false, 0, true);
            Text(scanner.transform, "154.320 MHz", new Vector3(0, 0.12f, -0.56f), 0, new Vector2(0.2f, 0.04f), new Color(0.05f, 0.2f, 0.08f), 0.3f);
            Text(scanner.transform, "SCANNER POLICE", new Vector3(0, -0.28f, -0.56f), 0, new Vector2(0.26f, 0.03f), UIStyle.OldBeige, 0.2f);
            Cylinder("Antenna", root, new Vector3(0.72f, 1.0f, 1.27f), new Vector3(0.012f, 0.16f, 0.012f), M.MetalDark, false);
            ((BoxCollider)scanner.GetComponent<Collider>()).size = new Vector3(1.2f, 1.8f, 1.4f);
            setup.radio = Interactive<IntroInteractable>(scanner);
            setup.radio.Configure("Écouter la radio de police", false, SfxType.Switch);
            setup.officeRadioPoint = Point(root, "RadioSpeaker", new Vector3(0.62f, 0.9f, 1.22f));

            // Clés de voiture (départ) : un trousseau lisible de loin (clé, anneau, télécommande noire, porte-clés rouge),
            // à gauche de la photo, sous la lampe. Métal peu réfléchissant : un laiton 100 % métallique paraît noir ici.
            var keyMetal = M.Get("CarKeyMetal", new Color(0.86f, 0.78f, 0.58f), 0.55f, 0.35f, new Color(0.07f, 0.06f, 0.04f));
            var keyTag = M.Get("KeyTag", new Color(0.62f, 0.09f, 0.06f), 0.35f, 0f, new Color(0.08f, 0.01f, 0f));
            var keys = Group("CarKeys", root);
            keys.transform.SetPositionAndRotation(new Vector3(-0.5f, 0.76f, 0.7f), Quaternion.Euler(0, 30, 0));
            Box("Blade", keys.transform, new Vector3(0.055f, 0.006f, 0), new Vector3(0.085f, 0.008f, 0.022f), keyMetal, false, 0, true);
            Cylinder("Ring", keys.transform, new Vector3(0, 0.005f, 0), new Vector3(0.045f, 0.003f, 0.045f), keyMetal, false, null, true);
            Box("Fob", keys.transform, new Vector3(-0.045f, 0.013f, 0.012f), new Vector3(0.05f, 0.024f, 0.075f), M.Black, false, -20, true);
            Box("Tag", keys.transform, new Vector3(0.005f, 0.004f, -0.05f), new Vector3(0.035f, 0.006f, 0.06f), keyTag, false, 15, true);
            var keysCollider = keys.AddComponent<BoxCollider>();
            keysCollider.center = new Vector3(0, 0.03f, 0);
            keysCollider.size = new Vector3(0.24f, 0.08f, 0.2f);
            setup.carKeys = Interactive<IntroInteractable>(keys);
            setup.carKeys.Configure("Prendre les clés de voiture", true, SfxType.Keys, false);

            // Détails : café froid, piles de dossiers, chaise repoussée, tableau des affaires en cours.
            Cylinder("Mug", root, new Vector3(0.28f, 0.82f, 1.28f), new Vector3(0.08f, 0.05f, 0.08f), M.Get("Mug", new Color(0.75f, 0.73f, 0.7f), 0.6f), false);
            Cylinder("Coffee", root, new Vector3(0.28f, 0.862f, 1.28f), new Vector3(0.07f, 0.003f, 0.07f), M.WoodDark, false);
            Box("Papers", root, new Vector3(-0.2f, 0.8f, 1.27f), new Vector3(0.24f, 0.06f, 0.3f), M.Paper, false, 8);
            Box("Papers2", root, new Vector3(-0.18f, 0.845f, 1.25f), new Vector3(0.23f, 0.03f, 0.31f), M.Get("Folder", new Color(0.55f, 0.42f, 0.25f), 0.15f), false, -4);
            Chair(root, new Vector3(1.05f, 0, 0.25f), 210, M.Leather);

            Box("CaseBoard", root, new Vector3(0, 1.75f, 2.87f), new Vector3(2.2f, 1.1f, 0.04f), M.Cork);
            Note(root, new Vector3(-0.75f, 1.95f, 2.845f), new Vector2(0.26f, 0.2f), "Affaire Morin\n<b>CLASSÉE</b>", M.Paper, 0);
            Note(root, new Vector3(-0.2f, 1.6f, 2.845f), new Vector2(0.2f, 0.15f), "Disparition\nquai n° 7", M.Paper, 0);
            Note(root, new Vector3(0.45f, 1.95f, 2.845f), new Vector2(0.18f, 0.14f), "", M.Photo, 0);
            Note(root, new Vector3(0.8f, 1.5f, 2.845f), new Vector2(0.24f, 0.18f), "Témoin ?\nrappeler lundi", M.Paper, 0);
            Box("String", root, new Vector3(-0.47f, 1.78f, 2.842f), new Vector3(0.62f, 0.006f, 0.004f), M.RedString, false)
                .transform.rotation = Quaternion.Euler(0, 0, 32);
            Box("String", root, new Vector3(0.12f, 1.78f, 2.842f), new Vector3(0.72f, 0.006f, 0.004f), M.RedString, false)
                .transform.rotation = Quaternion.Euler(0, 0, 28);

            Box("FilingCabinet", root, new Vector3(2.55f, 0.65f, 2.4f), new Vector3(0.6f, 1.3f, 0.6f), M.Metal);
            Box("CoatRack", root, new Vector3(2.6f, 0.9f, -2.4f), new Vector3(0.06f, 1.8f, 0.06f), M.WoodDark);
            Cylinder("TrenchCoat", root, new Vector3(2.6f, 1.3f, -2.36f), new Vector3(0.36f, 0.42f, 0.24f),
                M.Get("Trench", new Color(0.42f, 0.34f, 0.22f), 0.2f), false);

            setup.officeSpot = Spot(root, "Spot_Office", new Vector3(0, 0, 0.05f), 0);
        }

        // ------------------------------------------------------------------ 2. La voiture

        private static void BuildIntroCar(Transform root, Vector3 c, IntroDirector.Setup setup)
        {
            setup.carSet = root.gameObject;
            InvisibleGround(root, c + new Vector3(0, -0.05f, 0), new Vector3(6, 0.1f, 6));
            var body = M.Get("CarBody", new Color(0.06f, 0.07f, 0.08f), 0.85f, 0.6f);
            var dash = M.Get("Dashboard", new Color(0.04f, 0.04f, 0.045f), 0.3f);

            // Habitacle (le joueur est au volant ; l'œil est vers 1,6 m).
            Box("Hood", root, c + new Vector3(0, 1.0f, 1.95f), new Vector3(1.75f, 0.14f, 2.1f), body, false);
            Box("Dashboard", root, c + new Vector3(0, 1.12f, 0.8f), new Vector3(1.75f, 0.26f, 0.42f), dash, false);
            Box("Gauges", root, c + new Vector3(0, 1.27f, 0.62f), new Vector3(0.36f, 0.1f, 0.02f),
                M.Get("Gauges", new Color(0.2f, 0.12f, 0.05f), 0.5f, 0f, new Color(0.9f, 0.5f, 0.15f)), false);
            Cylinder("SteeringWheel", root, c + new Vector3(0, 1.22f, 0.47f), new Vector3(0.36f, 0.015f, 0.36f), M.Black, false, new Vector3(70, 0, 0));
            Box("SteeringColumn", root, c + new Vector3(0, 1.15f, 0.62f), new Vector3(0.06f, 0.06f, 0.3f), M.Black, false);
            var radio = Box("CarRadio", root, c + new Vector3(0.4f, 1.13f, 0.585f), new Vector3(0.22f, 0.07f, 0.02f),
                M.Get("ScannerDisplay", new Color(0.05f, 0.15f, 0.08f), 0.8f, 0f, new Color(0.2f, 0.9f, 0.4f)), false);
            Text(radio.transform, "CANAL 4 - CENTRAL", new Vector3(0, 0, -0.7f), 0, new Vector2(0.2f, 0.05f), new Color(0.05f, 0.2f, 0.08f), 0.2f);
            setup.carRadioPoint = Point(root, "CarRadioSpeaker", c + new Vector3(0.4f, 1.13f, 0.6f));
            Box("Mirror", root, c + new Vector3(0, 1.8f, 0.5f), new Vector3(0.25f, 0.07f, 0.02f), M.Black, false);

            foreach (float x in new[] { -0.84f, 0.84f })
            {
                Box("APillar", root, c + new Vector3(x, 1.54f, 0.62f), new Vector3(0.07f, 0.68f, 0.07f), body, false)
                    .transform.rotation = Quaternion.Euler(-30, 0, 0);
                Box("BPillar", root, c + new Vector3(x, 1.5f, -0.65f), new Vector3(0.07f, 0.8f, 0.07f), body, false);
                Box("Door", root, c + new Vector3(x * 1.05f, 0.95f, 0), new Vector3(0.06f, 0.62f, 1.9f), body, false);
            }
            Box("Roof", root, c + new Vector3(0, 1.98f, -0.1f), new Vector3(1.8f, 0.06f, 1.5f), body, false);
            Box("Rear", root, c + new Vector3(0, 1.2f, -0.95f), new Vector3(1.75f, 1.5f, 0.06f), dash, false);
            Box("SeatBack", root, c + new Vector3(0, 1.15f, -0.45f), new Vector3(0.55f, 0.8f, 0.12f), M.Leather, false);
            Box("PassengerSeat", root, c + new Vector3(0.6f, 1.15f, -0.45f), new Vector3(0.55f, 0.8f, 0.12f), M.Leather, false);

            // Essuie-glaces synchronisés avec leur bruit.
            var wiperSound = Group("WiperSound", root);
            wiperSound.transform.position = c + new Vector3(0, 1.3f, 0.9f);
            var wiperAudio = wiperSound.AddComponent<AmbientSoundSource>();
            wiperAudio.Configure(AmbienceType.Wipers, 0.28f, 4f);
            foreach (float x in new[] { -0.38f, 0.22f })
            {
                var pivot = Group("WiperPivot", root).transform;
                pivot.SetPositionAndRotation(c + new Vector3(x, 1.27f, 0.79f), Quaternion.Euler(-30, 0, 0));
                var swing = Group("Wiper", pivot).transform;
                swing.gameObject.AddComponent<WiperSwing>().Configure(-80f, 95f, 1.6f, wiperAudio);
                Box("Blade", swing, new Vector3(0, 0.27f, -0.012f), new Vector3(0.012f, 0.55f, 0.012f), M.Black, false, 0, true);
            }

            // Route et décor qui défile.
            Box("Road", root, c + new Vector3(-1.5f, -0.02f, 60), new Vector3(9, 0.04f, 160), M.Get("Asphalt", new Color(0.07f, 0.07f, 0.08f), 0.75f), false);
            Box("SidewalkR", root, c + new Vector3(4.5f, 0.05f, 60), new Vector3(3, 0.15f, 160), M.Concrete, false);
            Box("SidewalkL", root, c + new Vector3(-7.5f, 0.05f, 60), new Vector3(3, 0.15f, 160), M.Concrete, false);
            var scroll = Group("Scrolling", root);
            scroll.transform.position = c;
            scroll.AddComponent<ScrollingProps>().Configure(14f, -15f, 125f);
            var lane = M.Get("LaneMark", new Color(0.6f, 0.6f, 0.55f), 0.3f, 0f, new Color(0.08f, 0.08f, 0.07f));
            for (float z = -12; z < 113; z += 6)
                Box("Dash", scroll.transform, new Vector3(-1.5f, 0.005f, z), new Vector3(0.12f, 0.01f, 2.2f), lane, false, 0, true);
            var lampHead = M.Get("StreetLampHead", new Color(1f, 0.8f, 0.5f), 0.5f, 0f, new Color(2f, 1.3f, 0.6f));
            for (int k = 0; k < 5; k++)
            {
                var lamp = Group("StreetLamp", scroll.transform).transform;
                lamp.localPosition = new Vector3(3.6f, 0, 5 + k * 25);
                Box("Pole", lamp, new Vector3(0, 3, 0), new Vector3(0.12f, 6, 0.12f), M.MetalDark, false, 0, true);
                Box("Arm", lamp, new Vector3(-0.6f, 5.9f, 0), new Vector3(1.3f, 0.08f, 0.08f), M.MetalDark, false, 0, true);
                Box("Head", lamp, new Vector3(-1.2f, 5.82f, 0), new Vector3(0.45f, 0.12f, 0.25f), lampHead, false, 0, true);
                PointLight("Light", lamp, lamp.position + new Vector3(-1.2f, 5.5f, 0), StreetOrange, 1.6f, 11f);
            }
            var facadeDark = M.Get("Facade", new Color(0.33f, 0.31f, 0.29f), 0.2f);
            var lit = M.Get("WindowLit", new Color(0.3f, 0.25f, 0.15f), 0.5f, 0f, new Color(0.9f, 0.65f, 0.3f));
            for (int k = 0; k < 10; k++)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    float h = 6 + (k * 7 + (side > 0 ? 3 : 0)) % 9;
                    float x = side < 0 ? -12.5f : 9.5f;
                    var building = Box("Building", scroll.transform, new Vector3(x, h / 2, k * 12.5f), new Vector3(7, h, 10), facadeDark, false, 0, true);
                    float faceX = side < 0 ? 0.505f : -0.505f;
                    for (int w = 0; w < 4; w++)
                        if ((k + w) % 3 != 0)
                            Box("Window", building.transform, new Vector3(faceX, -0.3f + (w % 2) * 0.35f, -0.25f + (w / 2) * 0.5f),
                                new Vector3(0.01f, 0.1f, 0.12f), (k + w) % 4 == 0 ? lit : M.Window, false, 0, true);
                }
            }
            for (int k = 0; k < 6; k++)
                Box("Skyline", root, c + new Vector3(-30 + k * 12, 12 + (k % 3) * 6, 150), new Vector3(9, 24 + (k % 3) * 12, 8), facadeDark, false);

            PointLight("DashGlow", root, c + new Vector3(0, 1.35f, 0.55f), new Color(1f, 0.6f, 0.25f), 0.18f, 1.2f);
            PointLight("SkyFill", root, c + new Vector3(0, 8, 20), Cold, 0.6f, 30f);
            // Pluie autour de l'habitacle (et devant le pare-brise), jamais dedans : trois zones au lieu d'une.
            Rain(root, c + new Vector3(-4f, 9, 10), new Vector2(6, 24), 280);
            Rain(root, c + new Vector3(4f, 9, 10), new Vector2(6, 24), 280);
            Rain(root, c + new Vector3(0, 9, 11.45f), new Vector2(2, 21.1f), 90);
            Ambient(root, "Engine", c + new Vector3(0, 0.8f, 1.2f), AmbienceType.Engine, 0.45f, 6f);
            Ambient(root, "Rain_Roof", c + new Vector3(0, 2.1f, 0), AmbienceType.Rain, 0.4f, 5f);

            setup.carSpot = Spot(root, "Spot_Car", c, 0);
        }

        // ------------------------------------------------------------------ 3. Le siège de Lemaire Capital

        /// <summary>Agent stylisé (capsule) si le personnage Mixamo n'a pas été téléchargé.</summary>
        private static void BuildCapsuleOfficer(Transform officer)
        {
            var uniform = M.Get("Uniform", new Color(0.07f, 0.08f, 0.13f), 0.3f);
            var torso = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            torso.name = "Body";
            Object.DestroyImmediate(torso.GetComponent<Collider>());
            torso.transform.SetParent(officer, false);
            torso.transform.localPosition = new Vector3(0, 0.78f, 0);
            torso.transform.localScale = new Vector3(0.48f, 0.78f, 0.34f);
            torso.GetComponent<Renderer>().sharedMaterial = uniform;
            Sphere("Head", officer, officer.TransformPoint(new Vector3(0, 1.66f, 0)), 0.22f, M.Get("Skin", new Color(0.78f, 0.6f, 0.5f), 0.3f));
            Cylinder("Cap", officer, new Vector3(0, 1.77f, 0), new Vector3(0.25f, 0.04f, 0.25f), uniform, false, null, true);
            Box("CapPeak", officer, new Vector3(0, 1.75f, 0.13f), new Vector3(0.2f, 0.015f, 0.1f), M.Black, false, 0, true);
            Box("Badge", officer, new Vector3(0.1f, 1.3f, 0.17f), new Vector3(0.05f, 0.06f, 0.01f), M.Brass, false, 0, true);
        }

        private static void BuildIntroFacade(Transform root, Vector3 f, IntroDirector.Setup setup)
        {
            setup.facadeSet = root.gameObject;
            var facade = M.Get("Facade", new Color(0.33f, 0.31f, 0.29f), 0.2f);

            var sidewalk = Box("Sidewalk", root, f + new Vector3(0, -0.05f, 2), new Vector3(20, 0.1f, 8), M.Concrete);
            sidewalk.AddComponent<SurfaceMaterial>().surface = SurfaceType.Concrete;
            Box("Street", root, f + new Vector3(0, -0.12f, -6), new Vector3(30, 0.1f, 8), M.Get("AsphaltWet", new Color(0.05f, 0.05f, 0.06f), 0.92f));
            Box("Curb", root, f + new Vector3(0, 0f, -2f), new Vector3(20, 0.14f, 0.2f), M.Concrete, false);
            var puddle = M.Get("Puddle", new Color(0.03f, 0.035f, 0.045f), 0.98f);
            Box("Puddle", root, f + new Vector3(-1.6f, 0.002f, 0.6f), new Vector3(1.4f, 0.004f, 0.9f), puddle, false, 20);
            Box("Puddle", root, f + new Vector3(2.4f, 0.002f, -0.6f), new Vector3(1.0f, 0.004f, 0.7f), puddle, false, -10);
            Box("Puddle", root, f + new Vector3(-3.5f, -0.065f, -4.5f), new Vector3(2.0f, 0.004f, 1.2f), puddle, false, 5);

            // Façade percée d'une porte (x = -0,6 à 0,6), fenêtres sombres, quelques-unes encore éclairées.
            Box("Facade_L", root, f + new Vector3(-4.8f, 4, 4.6f), new Vector3(8.4f, 8, 1), facade);
            Box("Facade_R", root, f + new Vector3(4.8f, 4, 4.6f), new Vector3(8.4f, 8, 1), facade);
            Box("Facade_Top", root, f + new Vector3(0, 5.15f, 4.6f), new Vector3(1.2f, 5.7f, 1), facade);
            Box("Interior", root, f + new Vector3(0, 1.15f, 5.05f), new Vector3(1.2f, 2.3f, 0.1f), M.Black);
            Box("Frame_L", root, f + new Vector3(-0.65f, 1.17f, 4.05f), new Vector3(0.1f, 2.35f, 0.12f), M.WoodDark, false);
            Box("Frame_R", root, f + new Vector3(0.65f, 1.17f, 4.05f), new Vector3(0.1f, 2.35f, 0.12f), M.WoodDark, false);
            Box("Frame_T", root, f + new Vector3(0, 2.33f, 4.05f), new Vector3(1.4f, 0.1f, 0.12f), M.WoodDark, false);
            var lit = M.Get("WindowLit", new Color(0.3f, 0.25f, 0.15f), 0.5f, 0f, new Color(0.9f, 0.65f, 0.3f));
            float[] xs = { -7, -5, -3, 3, 5, 7 };
            foreach (float y in new[] { 1.6f, 4.4f, 6.6f })
                foreach (float x in xs)
                    Box("Window", root, f + new Vector3(x, y, 4.085f), new Vector3(1.2f, 1.3f, 0.03f),
                        (y > 4 && (x == 5 || x == -7)) ? lit : M.Window, false);
            foreach (float y in new[] { 4.4f, 6.6f })
                Box("Window", root, f + new Vector3(0, y, 4.085f), new Vector3(1.2f, 1.3f, 0.03f), M.Window, false);

            // Enseigne, auvent, plaque.
            var sign = Box("Sign", root, f + new Vector3(0, 3.45f, 4.06f), new Vector3(3.4f, 0.55f, 0.06f),
                M.Get("SignPlate", new Color(0.08f, 0.08f, 0.09f), 0.6f), false);
            Text(sign.transform, "LEMAIRE CAPITAL", new Vector3(0, 0, -0.6f), 0, new Vector2(3.2f, 0.42f), new Color(0.85f, 0.65f, 0.35f), 1.2f);
            Box("Canopy", root, f + new Vector3(0, 2.75f, 3.55f), new Vector3(2.6f, 0.1f, 1.1f), M.MetalDark, false);
            Box("EntranceLamp", root, f + new Vector3(0, 2.68f, 3.4f), new Vector3(0.3f, 0.04f, 0.3f),
                M.Get("StreetLampHead", new Color(1f, 0.8f, 0.5f), 0.5f, 0f, new Color(2f, 1.3f, 0.6f)), false);
            PointLight("EntranceLight", root, f + new Vector3(0, 2.5f, 3.4f), Warm, 1.0f, 4.5f);
            var plaque = Box("Plaque", root, f + new Vector3(1.0f, 1.5f, 4.07f), new Vector3(0.32f, 0.24f, 0.02f), M.Brass, false);
            Text(plaque.transform, "LEMAIRE CAPITAL\nInvestissements\ndepuis 1998", new Vector3(0, 0, -0.7f), 0, new Vector2(0.28f, 0.2f),
                new Color(0.15f, 0.1f, 0.05f), 0.25f);

            // Porte d'entrée : l'interaction finale de l'introduction.
            var hinge = Group("BuildingDoor", root).transform;
            hinge.position = f + new Vector3(-0.55f, 0, 4.08f);
            var pivot = Group("Pivot", hinge).transform;
            var panel = Box("Panel", pivot, new Vector3(0.55f, 1.1f, 0), new Vector3(1.1f, 2.2f, 0.06f), M.Door, true, 0, true);
            Box("Knob", panel.transform, new Vector3(0.4f, 0f, -0.9f), new Vector3(0.05f, 0.03f, 1.5f), M.Brass, false, 0, true);
            setup.buildingDoor = Interactive<IntroInteractable>(panel);
            setup.buildingDoor.Configure("Entrer dans le bâtiment", true, SfxType.DoorOpen, false);
            setup.buildingDoorPivot = pivot;

            // Périmètre de police.
            var tape = M.Get("PoliceTape", new Color(0.85f, 0.7f, 0.05f), 0.3f, 0f, new Color(0.15f, 0.12f, 0f));
            void Tape(Vector3 a, Vector3 b)
            {
                Vector3 d = b - a;
                Box("PoliceTape", root, f + (a + b) / 2, new Vector3(0.01f, 0.07f, d.magnitude), tape, false,
                    Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
                foreach (var p in new[] { a, b })
                    Cylinder("Post", root, f + new Vector3(p.x, 0.5f, p.z), new Vector3(0.05f, 0.5f, 0.05f), M.MetalDark, false);
            }
            Tape(new Vector3(-3.2f, 1f, 1.4f), new Vector3(-0.9f, 1f, 3.95f));
            Tape(new Vector3(0.95f, 1f, 3.95f), new Vector3(3.2f, 1f, 1.4f));

            // Voiture de patrouille, gyrophare allumé.
            var policeWhite = M.Get("PoliceWhite", new Color(0.82f, 0.83f, 0.85f), 0.6f, 0.2f);
            var policeBlue = M.Get("PoliceBlue", new Color(0.05f, 0.1f, 0.35f), 0.6f);
            var carBody = Box("PoliceCar", root, f + new Vector3(-3.6f, 0.62f, -3.4f), new Vector3(4.6f, 0.75f, 1.85f), policeWhite);
            Box("Stripe", root, f + new Vector3(-3.6f, 0.55f, -3.4f), new Vector3(4.62f, 0.22f, 1.87f), policeBlue, false);
            Text(carBody.transform, "POLICE", new Vector3(0, 0.15f, 0.51f), 180, new Vector2(1.6f, 0.3f), policeBlue.color, 1f);
            Box("Cabin", root, f + new Vector3(-3.8f, 1.25f, -3.4f), new Vector3(2.3f, 0.55f, 1.65f), M.Window, false);
            foreach (float wx in new[] { -1.5f, 1.5f })
                foreach (float wz in new[] { -0.93f, 0.93f })
                    Cylinder("Wheel", root, f + new Vector3(-3.6f + wx, 0.33f, -3.4f + wz), new Vector3(0.66f, 0.12f, 0.66f), M.Black, false, new Vector3(90, 0, 0));
            Box("LightBar", root, f + new Vector3(-3.8f, 1.58f, -3.4f), new Vector3(1.2f, 0.1f, 0.28f), M.MetalDark, false);
            var redLens = Box("LensRed", root, f + new Vector3(-4.2f, 1.66f, -3.4f), new Vector3(0.36f, 0.1f, 0.22f),
                M.Get("LensRed", new Color(0.6f, 0.05f, 0.05f), 0.8f, 0f, new Color(1f, 0.05f, 0.05f)), false);
            var blueLens = Box("LensBlue", root, f + new Vector3(-3.4f, 1.66f, -3.4f), new Vector3(0.36f, 0.1f, 0.22f),
                M.Get("LensBlue", new Color(0.05f, 0.1f, 0.6f), 0.8f, 0f, new Color(0.05f, 0.15f, 1f)), false);
            var rotor = Group("BeaconRotor", root).transform;
            rotor.position = f + new Vector3(-3.8f, 1.75f, -3.4f);
            foreach (var (name, color, yaw) in new[] { ("Red", new Color(1f, 0.1f, 0.08f), 0f), ("Blue", new Color(0.15f, 0.3f, 1f), 180f) })
            {
                var lgo = Group("Beacon" + name, rotor);
                lgo.transform.localRotation = Quaternion.Euler(10, yaw, 0);
                var spot = lgo.AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.color = color;
                spot.intensity = 9f;
                spot.range = 20f;
                spot.spotAngle = 55f;
                spot.shadows = LightShadows.None;
            }
            var beacon = Group("PoliceBeacon", root).AddComponent<PoliceBeacon>();
            beacon.Configure(rotor, redLens.GetComponent<Renderer>(), blueLens.GetComponent<Renderer>());
            Ambient(root, "PoliceRadio", f + new Vector3(-3f, 1f, -3f), AmbienceType.RadioStatic, 0.12f, 6f);

            // L'agent de la patrouille 22, qui attend l'inspecteur devant la porte.
            var officer = Group("Officer", root).transform;
            officer.SetPositionAndRotation(f + new Vector3(1.25f, 0, 3.0f), Quaternion.Euler(0, -124f, 0));
            setup.officerAnimator = OfficerCharacter.Place(officer);
            if (setup.officerAnimator == null) BuildCapsuleOfficer(officer);
            var torch = Group("Flashlight", officer);
            torch.transform.localPosition = new Vector3(0.25f, 1.0f, 0.2f);
            torch.transform.localRotation = Quaternion.Euler(35, 10, 0);
            var torchLight = torch.AddComponent<Light>();
            torchLight.type = LightType.Spot;
            torchLight.color = new Color(1f, 0.93f, 0.8f);
            torchLight.intensity = 3f;
            torchLight.range = 7f;
            torchLight.spotAngle = 40f;
            torchLight.shadows = LightShadows.None;
            setup.officerPoint = Point(officer, "Voice", officer.TransformPoint(new Vector3(0, 1.6f, 0)));

            // Lampadaire, borne d'incendie, orage.
            Box("LampPole", root, f + new Vector3(5f, 2.5f, -1.2f), new Vector3(0.14f, 5, 0.14f), M.MetalDark);
            Box("LampArm", root, f + new Vector3(4.6f, 4.95f, -1.2f), new Vector3(0.9f, 0.08f, 0.08f), M.MetalDark, false);
            Box("LampHead", root, f + new Vector3(4.2f, 4.88f, -1.2f), new Vector3(0.45f, 0.12f, 0.25f),
                M.Get("StreetLampHead", new Color(1f, 0.8f, 0.5f), 0.5f, 0f, new Color(2f, 1.3f, 0.6f)), false);
            PointLight("StreetLight", root, f + new Vector3(4.2f, 4.6f, -1.0f), StreetOrange, 1.6f, 10f);
            Cylinder("Hydrant", root, f + new Vector3(3.5f, 0.35f, -1.6f), new Vector3(0.22f, 0.35f, 0.22f),
                M.Get("Hydrant", new Color(0.55f, 0.08f, 0.06f), 0.5f), true);
            PointLight("MoonFill", root, f + new Vector3(0, 10, -8), Cold, 0.8f, 25f);

            var lightningGo = Group("Lightning", root);
            lightningGo.transform.rotation = Quaternion.Euler(50, -30, 0);
            var sky = lightningGo.AddComponent<Light>();
            sky.type = LightType.Directional;
            sky.color = new Color(0.75f, 0.82f, 1f);
            sky.intensity = 0f;
            sky.shadows = LightShadows.None;
            setup.facadeLightning = Lightning(lightningGo, 3.2f, 9f, 18f);

            // Pluie sur la rue et le trottoir seulement (z < 4) : le hall recopié derrière la porte reste sec (DecorIntro).
            Rain(root, f + new Vector3(0, 9, -0.6f), new Vector2(16, 9.2f), 900);
            Ambient(root, "Rain_Street", f + new Vector3(0, 2, 1), AmbienceType.Rain, 0.65f, 14f);
            Ambient(root, "Wind_Street", f + new Vector3(-5, 3, 0), AmbienceType.Wind, 0.3f, 12f);

            setup.facadeSpot = Spot(root, "Spot_Facade", f + new Vector3(0, 0, 0.2f), 0);
        }
    }
}
