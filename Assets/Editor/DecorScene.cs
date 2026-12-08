using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LastEvidence.EditorTools
{
    /// <summary>
    /// Aménagement de la scène Investigation avec les prefabs du décor (après DecorAssets.Preparer) :
    ///   Unity.exe -batchmode -quit -projectPath . -executeMethod LastEvidence.EditorTools.DecorScene.Amenager
    /// Règles :
    ///  - les objets provisoires purement décoratifs sont désactivés et rangés dans « _Ancien_Decor » (rien n'est supprimé) ;
    ///  - les objets interactifs (tiroirs, portes, terminaux, lampes, moniteurs…) gardent leurs scripts, colliders et références :
    ///    seul leur visuel est masqué, et le vrai modèle est ajouté en ENFANT (la surbrillance et la visée continuent de marcher) ;
    ///  - les indices ne bougent pas ; les meubles qui les portent gardent la même hauteur de plateau ;
    ///  - murs, sols et plafonds reçoivent les textures avec des UV en mètres (aucun étirement).
    /// Relançable : le nouveau décor (« Decor_Nouveau ») est reconstruit à chaque fois.
    /// La scène MainMenu (intro, menu) et la scène Ending ne sont pas touchées.
    /// </summary>
    public static partial class DecorScene
    {
        private const string Scene = "Assets/_Project/Scenes/Investigation.unity";
        private const string DossierMaillages = "Assets/Art/Decor/Maillages";
        private static readonly Color Chaud = new Color(1f, 0.78f, 0.52f);
        /// <summary>Même facteur que LevelBuilder.IntensityScale (assembly LastEvidence.Editor, non référencée ici).</summary>
        private const float EchelleIntensite = 3.2f;

        private static Transform env, ancien, neuf;
        private static readonly List<string> journal = new List<string>();
        private static System.Random alea;

        [MenuItem("The Last Evidence/Décor/2. Aménager la scène Investigation")]
        public static void Amenager()
        {
            journal.Clear();
            salonOk = true;
            alea = new System.Random(42);
            var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            env = scene.GetRootGameObjects().First(g => g.name == "Environment").transform;

            var a = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "_Ancien_Decor");
            if (a == null) a = new GameObject("_Ancien_Decor");
            a.SetActive(false);
            ancien = a.transform;

            var n = env.Find("Decor_Nouveau");
            if (n != null) Object.DestroyImmediate(n.gameObject);
            neuf = new GameObject("Decor_Nouveau").transform;
            neuf.SetParent(env, false);

            // Positions de référence de tous les objets du jeu (indices, tiroirs, portes, terminaux…) avant aménagement.
            var reference = ObjetsDuJeu(scene).ToDictionary(m => m, m => (m.transform.position, m.gameObject.activeInHierarchy));
            Surfaces();
            Porche();
            Hall();
            Bureau();
            Archives();
            Surveillance();
            PieceSecrete();

            bool ok = Verifier(scene, reference) & salonOk;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            File.WriteAllLines("Tools/decor_scene.txt", journal);
            Debug.Log("[DecorScene] Scène Investigation aménagée.\n" + string.Join("\n", journal));
            Debug.Log(ok ? "[DecorScene] VÉRIFICATION OK" : "[DecorScene] VÉRIFICATION EN ÉCHEC (voir ✗ ci-dessus)");
            if (Application.isBatchMode && !ok) EditorApplication.Exit(1);
        }


        // ================================================================== Vérification

        private static IEnumerable<MonoBehaviour> ObjetsDuJeu(UnityEngine.SceneManagement.Scene scene) =>
            scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MonoBehaviour>(true))
                .Where(m => m != null && m.GetType().Namespace == "LastEvidence" && m.GetType().GetInterfaces().Any(i => i.Name == "IInteractable"));

        /// <summary>Indices et objets interactifs inchangés, aucun matériau manquant, budget de triangles.</summary>
        private static bool Verifier(UnityEngine.SceneManagement.Scene scene, Dictionary<MonoBehaviour, (Vector3 pos, bool actif)> reference)
        {
            bool ok = true;
            int deplaces = 0;
            foreach (var kv in reference)
            {
                var m = kv.Key;
                if (m == null) { journal.Add("✗ objet du jeu supprimé"); ok = false; continue; }
                if ((m.transform.position - kv.Value.pos).sqrMagnitude > 1e-6f)
                {
                    if (DeplacementsAutorises.TryGetValue(m.name, out var raison) && (m.transform.position - kv.Value.pos).magnitude < 0.15f)
                        journal.Add($"• objet du jeu déplacé volontairement : {m.name} ({raison})");
                    else { journal.Add($"✗ objet du jeu déplacé : {m.name}"); deplaces++; ok = false; }
                }
                if (m.gameObject.activeInHierarchy != kv.Value.actif) { journal.Add($"✗ objet du jeu activé/désactivé : {m.name}"); ok = false; }
                if (m.transform.IsChildOf(ancien)) { journal.Add($"✗ objet du jeu rangé par erreur : {m.name}"); ok = false; }
            }
            journal.Add($"{(deplaces == 0 ? "✓" : "✗")} {reference.Count} objets interactifs (indices, tiroirs, portes, terminaux) : aucun déplacé ni désactivé");

            int manquants = 0;
            foreach (var r in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(false)))
                foreach (var mat in r.sharedMaterials)
                    if (mat == null || mat.shader == null || mat.shader.name == "Hidden/InternalErrorShader" || !mat.shader.isSupported)
                    { manquants++; journal.Add($"✗ matériau manquant ou rose : {r.name}"); }
            journal.Add($"{(manquants == 0 ? "✓" : "✗")} matériaux manquants ou roses : {manquants}");
            ok &= manquants == 0;

            long tris = neuf.GetComponentsInChildren<MeshFilter>(true).Concat(env.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name.StartsWith("Modele_") || f.transform.parent != null && f.transform.parent.name.StartsWith("Modele_")))
                .Where(f => f.sharedMesh != null).Sum(f => (long)f.sharedMesh.triangles.Length / 3);
            journal.Add($"triangles ajoutés par le décor (toute la maison) : {tris:N0}");
            return ok;
        }

        // ================================================================== Outils

        private static Transform Zone(string nom) => env.Find(nom) ?? throw new System.Exception("Zone introuvable : " + nom);

        /// <summary>Objet d'une zone (ou déjà rangé dans _Ancien_Decor), choisi par nom et, si besoin, le plus proche d'une position.</summary>
        private static GameObject Trouver(Transform zone, string nom, Vector3? pres = null)
        {
            var candidats = zone.GetComponentsInChildren<Transform>(true).Concat(ancien.GetComponentsInChildren<Transform>(true))
                .Where(t => t.name == nom).ToList();
            if (candidats.Count == 0) { journal.Add($"⚠ introuvable : {zone.name}/{nom}"); return null; }
            if (pres == null) return candidats[0].gameObject;
            return candidats.OrderBy(t => (Centre(t.gameObject) - pres.Value).sqrMagnitude).First().gameObject;
        }

        private static Vector3 Centre(GameObject go)
        {
            var r = go.GetComponentsInChildren<Renderer>(true);
            return r.Length > 0 ? r.Aggregate(r[0].bounds, (b, x) => { b.Encapsulate(x.bounds); return b; }).center : go.transform.position;
        }

        /// <summary>Désactive un objet provisoire décoratif et le range dans _Ancien_Decor (sans le supprimer).</summary>
        private static void Ranger(GameObject go)
        {
            if (go == null || go.transform.IsChildOf(ancien)) return;
            if (go.GetComponentsInChildren<MonoBehaviour>(true).Any(m => m != null && m.GetType().Namespace == "LastEvidence"))
            { journal.Add($"⚠ {go.name} porte un script de jeu : laissé en place"); return; }
            go.transform.SetParent(ancien, true);
            go.SetActive(false);
            journal.Add($"rangé : {go.name}");
        }

        internal static GameObject Prefab(string id)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>($"{DecorAssets.DossierPrefabs}/P_{id}.prefab");
            if (p == null) throw new System.Exception($"Prefab absent : P_{id} (lancer DecorAssets.Preparer)");
            return p;
        }

        /// <summary>Pose un prefab : position au sol (pivot en bas, centré), orientation en degrés autour de Y (0 = face avant vers −Z).</summary>
        internal static GameObject Poser(string id, Transform parent, Vector3 pos, float yaw, float echelle = 1f, string nom = null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Prefab(id), parent);
            go.name = nom ?? id;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            go.transform.localScale = Vector3.one * echelle;
            return go;
        }

        /// <summary>
        /// Remplace le visuel d'un objet interactif : son rendu est masqué (le GameObject, ses scripts et son collider restent),
        /// et le modèle est ajouté en enfant, à une position et une orientation données dans le monde.
        /// Le collider est agrandi pour couvrir le modèle (visée plus naturelle).
        /// </summary>
        private static GameObject Habiller(GameObject interactif, string id, Vector3 pos, float yaw, bool agrandirCollider = true)
        {
            if (interactif == null) return null;
            var ancienModele = interactif.transform.Find("Modele_" + id);
            if (ancienModele != null) Object.DestroyImmediate(ancienModele.gameObject);
            var r = interactif.GetComponent<MeshRenderer>();
            if (r != null) r.enabled = false;

            var m = (GameObject)PrefabUtility.InstantiatePrefab(Prefab(id));
            m.name = "Modele_" + id;
            m.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            m.transform.SetParent(interactif.transform, true);  // l'échelle du parent est compensée (parent non tourné)
            foreach (var c in m.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c); // la visée touche le collider du jeu
            foreach (var t in m.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0); // jamais Static

            if (agrandirCollider && interactif.GetComponent<BoxCollider>() is BoxCollider bc)
            {
                var b = DecorAssets.BoundsDe(m);
                if (r != null) b.Encapsulate(r.bounds);
                var tr = interactif.transform;
                bc.center = tr.InverseTransformPoint(b.center);
                var s = tr.lossyScale;
                bc.size = new Vector3(b.size.x / Mathf.Abs(s.x), b.size.y / Mathf.Abs(s.y), b.size.z / Mathf.Abs(s.z));
                // Rotation éventuelle du parent : on reste sur une boîte englobante alignée sur le monde (objets du jeu non tournés).
            }
            journal.Add($"habillé : {interactif.name} → {id}");
            return m;
        }

        /// <summary>Hauteurs des plateaux d'un meuble sous un point (x, z) : rayons verticaux sur des colliders temporaires.</summary>
        internal static List<float> Plateaux(GameObject meuble, float x, float z)
        {
            var temp = new List<MeshCollider>();
            foreach (var mf in meuble.GetComponentsInChildren<MeshFilter>()) { var c = mf.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = mf.sharedMesh; temp.Add(c); }
            Physics.SyncTransforms();
            var hauteurs = new List<float>();
            float y = DecorAssets.BoundsDe(meuble).max.y + 0.05f;
            for (int i = 0; i < 12; i++)
            {
                bool touche = false; RaycastHit meilleur = default; float dmin = float.MaxValue;
                foreach (var c in temp)
                    if (c.Raycast(new Ray(new Vector3(x, y, z), Vector3.down), out var h, 5f) && h.distance < dmin) { dmin = h.distance; meilleur = h; touche = true; }
                if (!touche) break;
                if (meilleur.normal.y > 0.7f) hauteurs.Add(meilleur.point.y);
                y = meilleur.point.y - 0.03f;
            }
            foreach (var c in temp) Object.DestroyImmediate(c);
            return hauteurs;
        }

        private static float Hasard(float min, float max) => (float)(min + alea.NextDouble() * (max - min));

        // ================================================================== Murs, sols, plafonds

        private static readonly Dictionary<string, float> Tuile = new Dictionary<string, float>
        {
            { "plank_flooring_02", 1.98f }, { "stone_block_wall", 2.1f }, { "beige_wall_001", 2f },
            { "ceiling_interior", 2f }, { "dirty_carpet", 1.5f }, { "floor_tiles_06", 1.6f }, { "concrete_floor_worn_001", 2f },
        };

        private static void Surfaces()
        {
            var structure = Zone("Structure");
            var sols = new Dictionary<string, string>
            {
                { "Floor_Hall", "plank_flooring_02" }, { "Floor_Office", "dirty_carpet" }, { "Floor_Archives", "floor_tiles_06" },
                { "Floor_Surveillance", "concrete_floor_worn_001" }, { "Floor_Secret", "plank_flooring_02" }, { "Floor_Porch", "concrete_floor_worn_001" },
            };
            foreach (Transform t in structure)
            {
                var r = t.GetComponent<MeshRenderer>();
                if (r == null) continue;
                string tex = null;
                Material mat = null;
                if (sols.TryGetValue(t.name, out var s))
                {
                    tex = s;
                    // Parquet : lissage réduit pour éviter un sol « miroir » sous les plafonniers.
                    mat = s == "plank_flooring_02" ? DecorAssets.MateriauSurface(s, null, 0.6f, "_sol") : DecorAssets.MateriauSurface(s);
                }
                else if (t.name.EndsWith("_Ceiling")) { tex = "ceiling_interior"; mat = DecorAssets.MateriauSurface(tex, new Color(0.8f, 0.8f, 0.8f), 0.5f, "_doux"); }
                else if (t.name == "Wall")
                {

                    bool porche = t.position.z < 0f && Mathf.Abs(t.position.x) <= 1.6f;
                    // Murs « sombres » d'origine (archives côté est, surveillance, pièce secrète) : même plâtre, teinté gris-bleu.
                    // Position plutôt que matériau : le script peut être relancé après un premier passage.
                    Vector3 p = t.position;
                    bool sombre = p.x > 5.9f && (p.z > 8.05f || p.x > 6.05f);
                    tex = porche ? "stone_block_wall" : "beige_wall_001";
                    mat = porche ? DecorAssets.MateriauSurface(tex)
                        : sombre ? DecorAssets.MateriauSurface(tex, new Color(0.52f, 0.56f, 0.64f), 1f, "_sombre")
                        : DecorAssets.MateriauSurface(tex);
                }
                if (tex == null) continue;
                r.sharedMaterial = mat;
                t.GetComponent<MeshFilter>().sharedMesh = BoiteUV(t.localScale, Tuile[tex]);
            }
            journal.Add("surfaces : parquet (hall, pièce secrète), moquette (bureau), carrelage (archives), béton (surveillance, porche), plâtre beige (murs, teinté gris-bleu dans les pièces sombres), pierre (porche), plafond");
        }

        /// <summary>Cube unité dont les UV sont exprimées en mètres réels (taille / tuile) : la texture garde sa taille sur chaque face.</summary>
        internal static Mesh BoiteUV(Vector3 taille, float tuile)
        {
            if (!AssetDatabase.IsValidFolder(DossierMaillages)) AssetDatabase.CreateFolder("Assets/Art/Decor", "Maillages");
            string nom = $"Boite_{taille.x:0.###}x{taille.y:0.###}x{taille.z:0.###}_t{tuile:0.##}".Replace(',', '.');
            string chemin = $"{DossierMaillages}/{nom}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
            if (mesh != null) return mesh;

            var src = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            mesh = Object.Instantiate(src);
            mesh.name = nom;
            var v = mesh.vertices; var nrm = mesh.normals; var uv = new Vector2[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 p = Vector3.Scale(v[i] + Vector3.one * 0.5f, taille) / tuile; // coordonnées en tuiles
                Vector3 a = new Vector3(Mathf.Abs(nrm[i].x), Mathf.Abs(nrm[i].y), Mathf.Abs(nrm[i].z));
                uv[i] = a.x > 0.5f ? new Vector2(p.z, p.y) : a.y > 0.5f ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y);
            }
            mesh.uv = uv;
            mesh.RecalculateTangents();
            AssetDatabase.CreateAsset(mesh, chemin);
            return mesh;
        }

        // ================================================================== Porche

        private static void Porche()
        {
            var z = new GameObject("Porche").transform; z.SetParent(neuf, false);
            // Lanterne murale à droite de la porte principale, accrochée à la façade (face avant vers l'extérieur, −Z).
            var lanterne = Poser("street_lamp_02", z, new Vector3(1.0f, 1.05f, -0.1f - 0.81f / 2f), 0f);
            var b = DecorAssets.BoundsDe(lanterne);
            var lum = new GameObject("LumiereLanterne").AddComponent<Light>();
            lum.transform.SetParent(z, false);
            lum.transform.position = new Vector3(b.center.x, b.min.y + 0.35f, b.min.z + 0.2f);
            lum.type = LightType.Point; lum.color = Chaud; lum.intensity = 1.2f * EchelleIntensite; lum.range = 4f;
            lum.shadows = LightShadows.None;
            journal.Add("porche : lanterne murale + lumière chaude, murets en pierre");
        }

        // ================================================================== Hall

        private static void Hall()
        {
            var zone = Zone("Zone1_Hall");
            var z = new GameObject("Hall").transform; z.SetParent(neuf, false);

            // Banc → canapé contre le mur est (face vers l'ouest). Fenêtre est à z = 5,5 : le canapé reste entre z = 1,6 et 4,4.
            Ranger(Trouver(zone, "Bench"));
            // Salon : le canapé fait face à la télévision (mur sud), voir DecorScene.Salon.cs.
            mobilierSalon.Clear();
            mobilierSalon.Add(Poser("sofa_03", z, new Vector3(3.9f, 0f, 2.85f + 0.925f / 2f), 0f));

            // Comptoir d'accueil → commode ancienne. Sa façade (z = 4,90) est juste derrière la façade du tiroir interactif (z = 4,88),
            // qui reste en place avec la carte de visite : il s'ouvre toujours de 0,4 m vers le joueur.
            Ranger(Trouver(zone, "ReceptionDesk"));
            var commode = Poser("vintage_wooden_drawer_01", z, new Vector3(-3f, 0f, 4.905f + 1.007f / 2f), 0f);
            mobilierSalon.Add(commode);
            float dessus = DecorAssets.BoundsDe(commode).max.y;
            Poser("potted_plant_04", z, new Vector3(-3.55f, dessus, 5.45f), 20f);
            Poser("ceramic_vase_02", z, new Vector3(-2.35f, dessus, 5.5f), 0f);

            // Plante provisoire (cylindre + sphère) : rangée ; le vase et la plante sont sur la commode.
            Ranger(Trouver(zone, "PlantPot"));
            Ranger(Trouver(zone, "Plant"));

            // Tableau au mur ouest, entre l'entrée et le tableau d'affichage.
            // Centre à 1,6 m, devant le papier peint du salon (8 mm).
            Poser("fancy_picture_frame_01", z, new Vector3(-5.9f + 0.008f + 0.011f + 0.005f, 1.6f - 0.464f / 2f, 1.55f), -90f);
            journal.Add("hall : canapé, commode d'accueil (tiroir conservé), plante, vase, tableau");
            Salon(zone, z);
        }

        // ================================================================== Bureau

        private static void Bureau()
        {
            var zone = Zone("Zone2_Office");
            var z = new GameObject("Bureau").transform; z.SetParent(neuf, false);

            // Bureau : même gabarit (2,0 × 0,95 m), plateau à 0,78 m comme avant (agenda, verre, téléphone, photo, écran posés dessus).
            // Façade avant à z = 13,157, juste derrière la façade du tiroir interactif (13,14) qui reste en place avec la note du coffre.
            Ranger(Trouver(zone, "Desk"));
            Poser("metal_office_desk", z, new Vector3(-3f, 0.78f - 0.788f, 13.63f), 0f);

            // Chaises : fauteuil de bureau pour Victor (face au sud), fauteuil années 50 pour le visiteur (face au nord).
            var chaises = zone.GetComponentsInChildren<Transform>(true).Concat(ancien.GetComponentsInChildren<Transform>(true))
                .Where(t => t.name == "Chair" && t.position.z > 8f && t.position.z < 16f && t.position.x < 0f).ToList();
            foreach (var c in chaises) Ranger(c.gameObject);
            Poser("modern_arm_chair_01", z, new Vector3(-3f, 0f, 14.45f), 180f); // assise vers le bureau (−Z)
            Poser("mid_century_lounge_chair", z, new Vector3(-3.4f, 0f, 12.25f), 180f);

            // Lampe de bureau : la lampe articulée remplace le visuel ; l'interrupteur (SwitchController) pilote
            // une Spot Light chaude à l'ampoule et une ampoule émissive.
            var socle = Trouver(zone, "DeskLamp");
            var abat = Trouver(zone, "DeskLampShade");
            var lumiere = Trouver(zone, "DeskLampLight")?.GetComponent<Light>();
            if (socle != null)
            {
                var lampe = Habiller(socle, "desk_lamp_arm_01", new Vector3(-2.15f, 0.78f, 13.95f), 200f);
                var b = DecorAssets.BoundsDe(lampe);
                Vector3 ampoule = TeteDeLampe(lampe);
                if (abat != null) abat.GetComponent<MeshRenderer>().enabled = false;
                var bulbe = zone.Find("Ampoule")?.gameObject; // créée au premier passage
                if (bulbe == null)
                {
                    bulbe = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    bulbe.name = "Ampoule";
                    Object.DestroyImmediate(bulbe.GetComponent<Collider>());
                    bulbe.transform.SetParent(socle.transform.parent, true);
                }
                bulbe.transform.position = ampoule;
                bulbe.transform.localScale = Vector3.one * 0.045f;
                bulbe.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/M_LampShade.mat");
                bulbe.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                if (lumiere != null)
                {
                    lumiere.type = LightType.Spot;
                    lumiere.transform.position = ampoule + Vector3.down * 0.03f;
                    lumiere.transform.rotation = Quaternion.LookRotation(Vector3.down + new Vector3(-0.35f, 0, -0.45f));
                    lumiere.spotAngle = 95f; lumiere.innerSpotAngle = 60f; lumiere.range = 3.5f;
                    lumiere.intensity = 2.4f * EchelleIntensite;
                }
                var sw = socle.GetComponent<SwitchController>();
                if (sw != null)
                {
                    var so = new SerializedObject(sw);
                    var p = so.FindProperty("emissiveRenderers");
                    p.arraySize = 1; p.GetArrayElementAtIndex(0).objectReferenceValue = bulbe.GetComponent<MeshRenderer>();
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                journal.Add($"bureau : lampe articulée (hauteur {b.size.y:0.00} m), Spot chaude à l'ampoule ({ampoule.x:0.00}; {ampoule.y:0.00}; {ampoule.z:0.00})");
            }

            // Bibliothèque : le vrai meuble remplace le bloc ; la photo de famille (indice, y = 1,245 en bas du cadre) doit reposer
            // sur une étagère : on cale la hauteur du meuble pour qu'un plateau tombe exactement sous la photo.
            Ranger(Trouver(zone, "Bookshelf"));
            foreach (var t in zone.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Books").ToList()) Ranger(t.gameObject);
            var biblio = Poser("wooden_bookshelf_worn", z, new Vector3(-5.9f + 0.581f / 2f, 0f, 10.55f), -90f);
            var photo = Trouver(zone, "Photo_family");
            if (photo != null)
            {
                Vector3 pp = photo.transform.position;
                float basPhoto = pp.y - 0.15f / 2f;
                var plateaux = Plateaux(biblio, pp.x, pp.z);
                if (plateaux.Count > 0)
                {
                    float proche = plateaux.OrderBy(h => Mathf.Abs(h - basPhoto)).First();
                    float decalage = basPhoto - proche;
                    if (Mathf.Abs(decalage) < 0.25f) biblio.transform.position += Vector3.up * decalage;
                    journal.Add($"bureau : bibliothèque décalée de {decalage * 100:0} cm pour que la photo de famille repose sur une étagère");
                }
                else journal.Add("⚠ bureau : aucune étagère trouvée sous la photo de famille");
                // Livres sur les autres étagères (en évitant celle de la photo).
                var hs = Plateaux(biblio, biblio.transform.position.x, biblio.transform.position.z - 0.3f);
                int k = 0;
                foreach (var h in hs.Where(h => Mathf.Abs(h - basPhoto) > 0.1f && h > 0.3f && h < 1.9f))
                {
                    if (k++ >= 1) break; // une seule rangée : le lot fait 67 000 triangles
                    Poser("book_encyclopedia_set_01", z, new Vector3(biblio.transform.position.x - 0.03f, h, 10.55f + (k % 2 == 0 ? 0.25f : -0.3f)), -90f + Hasard(-3, 3));
                }
            }

            // Horloge comtoise dans le coin nord-ouest (ne masque ni la plaque ni la fenêtre).
            Poser("vintage_grandfather_clock_01", z, new Vector3(-5.5f, 0f, 15.9f - 0.45f / 2f - 0.02f), 0f);

            // Meuble peint contre le mur sud (à l'écart de la porte), bouteilles de whisky et de vin dessus.
            var meuble = Poser("painted_wooden_cabinet", z, new Vector3(-5.0f, 0f, 8.1f + 0.617f / 2f), 180f);
            Poser("wine_bottles_01", z, new Vector3(-5.0f, DecorAssets.BoundsDe(meuble).max.y, 8.42f), 180f);

            // Étui à cigarettes sur le bureau, loin des indices.
            Poser("cigarette_case", z, new Vector3(-2.85f, 0.78f, 13.32f), 8f);
            journal.Add("bureau : bureau métallique, fauteuils, bibliothèque + livres, horloge comtoise, meuble à bouteilles, étui à cigarettes");
        }

        /// <summary>Position de l'ampoule de la lampe articulée : centre du matériau « light » si présent, sinon le haut du modèle.</summary>
        private static Vector3 TeteDeLampe(GameObject lampe)
        {
            foreach (var r in lampe.GetComponentsInChildren<Renderer>())
                for (int i = 0; i < r.sharedMaterials.Length; i++)
                    if (r.sharedMaterials[i] != null && r.sharedMaterials[i].name.Contains("_light"))
                        return r.bounds.center;
            var b = DecorAssets.BoundsDe(lampe);
            return new Vector3(b.center.x, b.max.y - 0.08f, b.center.z);
        }

        // ================================================================== Archives

        private static void Archives()
        {
            var zone = Zone("Zone3_Archives");
            var z = new GameObject("Archives").transform; z.SetParent(neuf, false);

            foreach (var t in zone.GetComponentsInChildren<Transform>(true).Where(t => t.name == "ArchiveBox").ToList()) Ranger(t.gameObject);

            // Quatre rayonnages métalliques dans les coins (portes en z = 12 dégagées, classeurs et affiches du mur sud libres).
            var rayons = new[]
            {
                Poser("steel_frame_shelves_01", z, new Vector3(0.1f + 0.26f, 0, 9.15f), -90f, 1f, "Rayonnage_O1"),
                Poser("steel_frame_shelves_01", z, new Vector3(0.1f + 0.26f, 0, 14.55f), -90f, 1f, "Rayonnage_O2"),
                Poser("steel_frame_shelves_01", z, new Vector3(5.9f - 0.26f, 0, 9.15f), 90f, 1f, "Rayonnage_E1"),
                Poser("steel_frame_shelves_01", z, new Vector3(5.9f - 0.26f, 0, 14.55f), 90f, 1f, "Rayonnage_E2"),
            };
            int cartons = 0;
            foreach (var r in rayons)
            {
                var p = r.transform.position;
                var hs = Plateaux(r, p.x, p.z);
                foreach (var h in hs.Where(h => h < 1.95f))
                {
                    // Budget Quest : un carton fait ≈ 17 000 triangles → environ une étagère sur deux garnie, parfois deux cartons.
                    // Tailles et rotations légèrement variées.
                    double tirage = alea.NextDouble();
                    int nb = tirage < 0.5 ? 0 : tirage < 0.88 ? 1 : 2;
                    for (int i = 0; i < nb; i++)
                    {
                        float dz = nb == 1 ? Hasard(-0.2f, 0.2f) : (i == 0 ? -0.27f : 0.27f) + Hasard(-0.04f, 0.04f);
                        float ech = Hasard(0.82f, 0.95f);
                        Poser("cardboard_box_01", r.transform, new Vector3(p.x, h, p.z + dz), 90f + Hasard(-7, 7), ech, "Carton");
                        cartons++;
                    }
                }
            }

            // Piles de cartons au sol, contre le mur est (hors du débattement de la porte de la surveillance).
            void Pile(Vector3 pos, int hauteur)
            {
                float y = 0;
                for (int i = 0; i < hauteur; i++)
                {
                    float ech = Hasard(0.9f, 1.08f);
                    var c = Poser("cardboard_box_01", z, new Vector3(pos.x + Hasard(-0.04f, 0.04f), y, pos.z + Hasard(-0.04f, 0.04f)),
                        Hasard(-10, 10) + (i % 2) * 90f, ech, "Carton");
                    y = DecorAssets.BoundsDe(c).max.y;
                    cartons++;
                }
            }
            Pile(new Vector3(5.55f, 0, 10.35f), 3);
            Pile(new Vector3(5.5f, 0, 13.45f), 2);
            // (troisième pile retirée pour le budget de triangles)

            // Caisses sous la table de travail (les indices sont posés dessus, pas dessous), escabeau, cartes postales.
            Poser("plastic_crate_03", z, new Vector3(2.55f, 0, 11.45f), 4f);
            Poser("plastic_crate_03", z, new Vector3(3.45f, 0, 11.2f), -9f);
            Poser("wooden_ladder", z, new Vector3(0.1f + 0.26f, 0, 13.4f), -90f);
            Poser("postcard_set_01", z, new Vector3(5.9f - 0.006f, 1.05f, 10.35f), 90f, 0.75f);
            journal.Add($"archives : 4 rayonnages, {cartons} cartons, 2 caisses, escabeau, cartes postales (classeurs à tiroirs conservés)");
        }

        // ================================================================== Surveillance

        private static void Surveillance()
        {
            var zone = Zone("Zone4_Surveillance");
            var z = new GameObject("Surveillance").transform; z.SetParent(neuf, false);

            // Six moniteurs → six télés cathodiques sur le pupitre (2 rangées de 3). Chaque cube de moniteur garde
            // ses scripts (DocumentObject / terminal) ; ses écrans ScreenOn / ScreenOff (pilotés par FlagReactor) sont replacés
            // devant l'écran de la télé.
            const float plateau = 0.78f, hTele = 0.457f, pTele = 0.471f;
            float xTele = 11.9f - pTele / 2f;
            foreach (var nom in new[] { "Monitor_Cameras", "Monitor_Feed2", "Monitor_Registry", "Monitor_Feed3", "Monitor_Security", "Monitor_Feed4" })
            {
                var mon = Trouver(zone, nom);
                if (mon == null) continue;
                bool haut = mon.transform.position.y > 1.3f;
                var tele = Habiller(mon, "Television_01", new Vector3(xTele, plateau + (haut ? hTele + 0.002f : 0f), mon.transform.position.z), -90f);
                var b = DecorAssets.BoundsDe(tele);
                // Écran du modèle : partie gauche de la face avant (vue du joueur), environ 0,36 × 0,29 m.
                Vector3 centreEcran = new Vector3(b.min.x - 0.004f, b.min.y + 0.245f, b.center.z + 0.075f);
                foreach (var ecran in new[] { "ScreenOn", "ScreenOff" })
                {
                    var e = mon.transform.Find(ecran);
                    if (e == null) continue;
                    e.position = centreEcran;
                    var s = mon.transform.lossyScale;
                    e.localScale = new Vector3(0.004f / s.x, 0.29f / s.y, 0.36f / s.z);
                }
            }

            // Boîte à fusibles → coffret électrique mural (terminal de l'énigme 4 conservé, étiquette « DANGER » conservée).
            var fusibles = Trouver(zone, "FuseBox");
            if (fusibles != null) Habiller(fusibles, "power_box_01", new Vector3(7.0f, 1.5f - 0.25f, 8.1f + 0.06f), 180f);

            // Chaises plastiques, bidon d'eau, servante d'atelier.
            var chaise = zone.GetComponentsInChildren<Transform>(true).Concat(ancien.GetComponentsInChildren<Transform>(true))
                .FirstOrDefault(t => t.name == "Chair" && t.position.x > 6f && t.position.z < 16f);
            if (chaise != null) Ranger(chaise.gameObject);
            Poser("plastic_monobloc_chair_01", z, new Vector3(10.55f, 0, 12f), 90f); // assise vers le pupitre (+X) : face avant du modèle retourné = +Z
            Poser("plastic_monobloc_chair_01", z, new Vector3(8.15f, 0, 9.55f), 12f); // assise vers la table du gardien
            Poser("plastic_bottle_gallon", z, new Vector3(8.95f, 0, 10.45f), 30f);
            Poser("metal_tool_chest", z, new Vector3(11.9f - 0.41f / 2f, 0, 9.0f), 90f);
            journal.Add("surveillance : 6 télés cathodiques (écrans du jeu replacés), coffret électrique, chaises, bidon, servante");
        }

        // ================================================================== Pièce secrète

        private static void PieceSecrete()
        {
            var z = new GameObject("PieceSecrete").transform; z.SetParent(neuf, false);
            Poser("old_bed_frame", z, new Vector3(11.9f - 0.905f / 2f - 0.02f, 0, 19.0f), 0f);
            Poser("fancy_picture_frame_01", z, new Vector3(6.1f + 0.011f, 1.3f, 20.6f), -90f);
            Poser("ceramic_vase_02", z, new Vector3(11.55f, 0, 21.55f), 0f);
            journal.Add("pièce secrète : vieux lit, tableau, vase");
        }
    }
}
