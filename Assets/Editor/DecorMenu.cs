using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LastEvidence.EditorTools
{
    /// <summary>
    /// Bureau du détective du mode histoire, dans la pièce du menu (MainMenu) : même pièce, même disposition,
    /// habillée avec les modèles Poly Haven (DecorAssets.Preparer) et rendue interactive :
    ///  - murs : papier peint au-dessus d'un lambris en bois sombre, parquet, plafond ;
    ///  - bureau métallique à 6 tiroirs, lampe articulée (vraie lumière, interrupteur), ordinateur portable allumable,
    ///    dossier confidentiel lisible, clés de voiture, verres qui se brisent, papiers, loupe, portrait encadré ;
    ///  - téléphone mural à combiné détachable (cordon), horloge à l'heure réelle, radio de police allumable sur un buffet,
    ///    meuble à tiroirs, chaises et bibelots déplaçables, interrupteur du plafonnier ;
    ///  - le portrait du détective apparaît trois fois (cadre au mur, cadre sur le bureau, cadre sur l'étagère).
    /// Appelé par MenuAfficheSetup.ReconstruireMenu après SceneFactory.BuildMenuAffiche : relançable.
    /// Les meubles laissent libre le couloir du recul (tableau → bureau) vérifié par StoryTests.
    /// </summary>
    public static class DecorMenu
    {
        private const string DossierMaillages = "Assets/Art/Decor/Maillages";
        private const string Materiaux = "Assets/_Project/Materials";
        private static readonly Color Chaud = new Color(1f, 0.78f, 0.52f);
        private const float EchelleIntensite = 3.2f; // = LevelBuilder.IntensityScale
        private const float MurInterieur = 3.9f;      // faces intérieures des murs (x, z = ±3,9)

        private static Transform env, neuf;
        private static readonly List<string> journal = new List<string>();

        public static void Amenager(Transform environment)
        {
            env = environment;
            journal.Clear();
            var ancien = env.Find("Decor_Histoire");
            if (ancien != null) Object.DestroyImmediate(ancien.gameObject);
            neuf = new GameObject("Decor_Histoire").transform;
            neuf.SetParent(env, false);

            // Pièce sombre : reflets du ciel par défaut atténués (sinon le bureau métallique et les vitres brillent comme des miroirs).
            RenderSettings.reflectionIntensity = 0.2f;
            Surfaces();
            var bureau = Bureau();
            Lampe();
            Horloge();
            var telephone = Telephone();
            var radio = Buffet();
            MeubleTiroirs();
            Ordinateur();
            Portraits();
            var cles = ObjetsDuBureau();
            Etageres();
            Chaises();
            Plafonnier();
            ClairDeLune();
            Office(telephone, cles, radio);
            journal.Add($"batching statique : {OptimisationQuest.MarquerStatique(env)} rendus marqués");

            File.WriteAllLines("Tools/decor_menu.txt", journal);
            Debug.Log("[DecorMenu] Bureau du détective aménagé.\n" + string.Join("\n", journal));
        }

        // ================================================================== Outils

        private static Transform Trouver(string nom) =>
            env.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == nom);

        private static void Retirer(params string[] noms)
        {
            foreach (var n in noms)
            {
                var t = Trouver(n);
                while (t != null)
                {
                    Object.DestroyImmediate(t.gameObject);
                    t = Trouver(n);
                }
            }
            journal.Add("retiré (remplacé) : " + string.Join(", ", noms));
        }

        private static Material Mat(string nom) => AssetDatabase.LoadAssetAtPath<Material>($"{Materiaux}/{nom}.mat");

        private static void NonStatique(GameObject go)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
        }

        /// <summary>Pose un prefab à l'origine sans rotation (pour préparer ses colliders dans son propre repère), puis le place.</summary>
        private static GameObject PoserAOrigine(string id, string nom = null) => DecorScene.Poser(id, neuf, Vector3.zero, 0f, 1f, nom);

        private static void Placer(GameObject go, Vector3 pos, float yaw) => go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));

        private static T Interactif<T>(GameObject go, string id) where T : Component
        {
            if (!string.IsNullOrEmpty(id))
            {
                var p = go.GetComponent<PersistentObject>();
                if (p == null) p = go.AddComponent<PersistentObject>();
                p.SetId(id);
            }
            if (go.GetComponent<InteractableHighlight>() == null) go.AddComponent<InteractableHighlight>();
            var existant = go.GetComponent<T>();
            return existant != null ? existant : go.AddComponent<T>();
        }

        /// <summary>Rend un objet saisissable (corps physique, collider simple, sauvegarde de sa position).</summary>
        private static GrabbableObject Saisissable(GameObject go, string nom, string id, float masse, bool meuble = false, float distance = 0.55f)
        {
            NonStatique(go);
            if (go.GetComponentInChildren<Collider>() == null)
            {
                var b = DecorAssets.BoundsDe(go);
                var c = go.AddComponent<BoxCollider>();
                c.center = go.transform.InverseTransformPoint(b.center);
                c.size = go.transform.InverseTransformVector(b.size);
                c.size = new Vector3(Mathf.Abs(c.size.x), Mathf.Abs(c.size.y), Mathf.Abs(c.size.z));
            }
            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.mass = masse;
            rb.linearDamping = meuble ? 4f : 0.05f;
            rb.angularDamping = meuble ? 6f : 0.1f;
            var g = Interactif<GrabbableObject>(go, id);
            g.Configure(nom, meuble, false, distance);
            journal.Add($"saisissable : {nom} ({masse:0.##} kg{(meuble ? ", meuble" : "")})");
            return g;
        }

        /// <summary>
        /// Collider enfant d'un nœud du FBX (tourné, à l'échelle 100), aligné sur le prefab : centre et taille donnés
        /// dans le repère du prefab (racine posée à l'origine, sans rotation).
        /// </summary>
        private static BoxCollider ColliderLocal(Transform noeud, Transform racine, Vector3 centre, Vector3 taille)
        {
            var go = new GameObject("Collider");
            go.transform.SetParent(noeud, false);
            go.transform.position = centre;
            go.transform.rotation = racine.rotation;
            var s = noeud.lossyScale;
            go.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
            var c = go.AddComponent<BoxCollider>();
            c.size = taille;
            return c;
        }

        /// <summary>Meuble à tiroirs : MeshCollider sur le corps, un collider et un DrawerController par tiroir (façade vers −Z du prefab).</summary>
        internal static void Tiroirs(GameObject meuble, string corps, string prefixeTiroir, float course, string idBase)
        {
            Object.DestroyImmediate(meuble.GetComponent<BoxCollider>());
            var noeudCorps = meuble.GetComponentsInChildren<MeshFilter>().First(m => m.name == corps);
            var tiroirs = meuble.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith(prefixeTiroir)).OrderBy(t => t.name).ToList();
            CollidersSimples(meuble, noeudCorps.GetComponent<Renderer>().bounds, tiroirs.Select(t => t.GetComponent<Renderer>().bounds).ToList());
            int i = 0;
            foreach (var t in tiroirs)
            {
                i++;
                NonStatique(t.gameObject);
                // Façade (3 cm) et fond seulement : un objet rangé dans le tiroir ouvert reste visable et saisissable.
                var b = t.GetComponent<Renderer>().bounds;
                ColliderLocal(t, meuble.transform, new Vector3(b.center.x, b.center.y, b.min.z + 0.015f), new Vector3(b.size.x, b.size.y, 0.03f));
                ColliderLocal(t, meuble.transform, new Vector3(b.center.x, b.min.y + 0.005f, b.center.z), new Vector3(b.size.x * 0.95f, 0.01f, b.size.z * 0.95f));
                var d = Interactif<DrawerController>(t.gameObject, $"{idBase}_{i}");
                d.Configure(t, new Vector3(0, 0, -course), Vector3.zero, "Ouvrir le tiroir", "Fermer le tiroir", true, false, true, SfxType.Drawer);
            }
            journal.Add($"{meuble.name} : {i} tiroirs (course {course:0.00} m)");
        }

        /// <summary>
        /// Colliders simples (boîtes) d'un meuble posé à l'origine, sans rotation (façades des tiroirs vers −Z) :
        ///  - une boîte par colonne de tiroirs, derrière les façades (le rayon de visée touche toujours la façade du tiroir) ;
        ///  - une dalle par plateau mesuré au-dessus des tiroirs (dessus du bureau, étagères), pour poser les objets ;
        ///  - s'il y a des étagères ouvertes, un fond et deux côtés.
        /// Remplace le MeshCollider non convexe du corps (coûteux, déconseillé sur Quest).
        /// </summary>
        internal static void CollidersSimples(GameObject meuble, Bounds corps, List<Bounds> tiroirs)
        {
            var racine = new GameObject("Colliders").transform;
            racine.SetParent(meuble.transform, false);
            int n = 0;
            void Boite(string nom, Vector3 min, Vector3 max)
            {
                var go = new GameObject(nom);
                go.transform.SetParent(racine, false);
                var c = go.AddComponent<BoxCollider>();
                c.center = meuble.transform.InverseTransformPoint((min + max) / 2f);
                c.size = max - min;
                n++;
            }

            // Colonnes : tiroirs qui se recouvrent en X.
            var colonnes = new List<List<Bounds>>();
            foreach (var t in tiroirs.OrderBy(t => t.min.x))
            {
                var col = colonnes.FirstOrDefault(c => c.Any(o => o.min.x < t.max.x - 0.01f && t.min.x < o.max.x - 0.01f));
                if (col == null) colonnes.Add(col = new List<Bounds>());
                col.Add(t);
            }
            float hautTiroirs = corps.min.y;
            foreach (var col in colonnes)
            {
                float x0 = Mathf.Max(corps.min.x, col.Min(t => t.min.x) - 0.015f), x1 = Mathf.Min(corps.max.x, col.Max(t => t.max.x) + 0.015f);
                float y0 = col.Min(t => t.min.y), y1 = col.Max(t => t.max.y);
                if (y0 - corps.min.y < 0.15f) y0 = corps.min.y; // caisson posé au sol
                float z0 = col.Min(t => t.min.z) + 0.035f;         // derrière les façades
                // Coque creuse (dessus, dessous, fond, côtés) : comme le vrai meuble, la cavité des tiroirs reste libre,
                // donc un objet rangé dans un tiroir ouvert reste visible et saisissable.
                const float e = 0.02f;
                Boite("Caisson_Dessus", new Vector3(x0, y1 - e, z0), new Vector3(x1, y1, corps.max.z));
                Boite("Caisson_Dessous", new Vector3(x0, y0, z0), new Vector3(x1, y0 + e, corps.max.z));
                Boite("Caisson_Fond", new Vector3(x0, y0, corps.max.z - e), new Vector3(x1, y1, corps.max.z));
                Boite("Caisson_Cote", new Vector3(x0, y0, z0), new Vector3(x0 + e, y1, corps.max.z));
                Boite("Caisson_Cote", new Vector3(x1 - e, y0, z0), new Vector3(x1, y1, corps.max.z));
                hautTiroirs = Mathf.Max(hautTiroirs, y1);
            }

            // Plateaux (dessus, étagères) mesurés par des rayons verticaux sur le modèle.
            var c0 = corps.center;
            var plateaux = DecorScene.Plateaux(meuble, c0.x, c0.z).Concat(DecorScene.Plateaux(meuble, c0.x - corps.extents.x * 0.6f, c0.z))
                .Where(h => h > hautTiroirs + 0.02f).Select(h => Mathf.Round(h * 100f) / 100f).Distinct().OrderBy(h => h).ToList();
            if (plateaux.Count == 0) plateaux.Add(corps.max.y);
            foreach (var h in plateaux)
                Boite("Plateau", new Vector3(corps.min.x, h - 0.025f, corps.min.z), new Vector3(corps.max.x, h, corps.max.z));
            if (plateaux.Count > 1)
            {
                float y0 = hautTiroirs, y1 = corps.max.y;
                Boite("Fond", new Vector3(corps.min.x, y0, corps.max.z - 0.02f), new Vector3(corps.max.x, y1, corps.max.z));
                Boite("Cote", new Vector3(corps.min.x, y0, corps.min.z), new Vector3(corps.min.x + 0.02f, y1, corps.max.z));
                Boite("Cote", new Vector3(corps.max.x - 0.02f, y0, corps.min.z), new Vector3(corps.max.x, y1, corps.max.z));
            }
            journal.Add($"{meuble.name} : {n} colliders en boîtes ({colonnes.Count} caissons, plateaux à {string.Join(", ", plateaux.Select(h => h.ToString("0.00")))} m)");
        }

        private static TextMeshPro Texte(Transform parent, string texte, Vector3 localPos, Quaternion localRot, Vector2 taille, float corps, Color couleur, TMP_FontAsset police = null)
        {
            var go = new GameObject("Texte");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var t = go.AddComponent<TextMeshPro>();
            if (police != null) t.font = police;
            t.text = texte;
            t.fontSize = corps;
            t.color = couleur;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.alignment = TextAlignmentOptions.TopLeft;
            t.rectTransform.sizeDelta = taille;
            t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return t;
        }

        // ================================================================== Murs, sol, plafond

        private static void Surfaces()
        {
            var papier = DecorAssets.MateriauSurface("decrepit_wallpaper", new Color(0.85f, 0.8f, 0.72f), 0.6f, "_bureau");
            var lambris = DecorAssets.MateriauSurface("dark_paneled_wood", null, 0.7f, "_lambris");
            var parquet = DecorAssets.MateriauSurface("plank_flooring_02", null, 0.6f, "_sol");
            var plafond = DecorAssets.MateriauSurface("ceiling_interior", new Color(0.55f, 0.52f, 0.5f), 0.5f, "_sombre");
            foreach (Transform t in env)
            {
                var r = t.GetComponent<MeshRenderer>();
                if (r == null) continue;
                if (t.name == "Wall") { r.sharedMaterial = papier; t.GetComponent<MeshFilter>().sharedMesh = DecorScene.BoiteUV(t.localScale, 1.5f); }
                else if (t.name == "Floor") { r.sharedMaterial = parquet; t.GetComponent<MeshFilter>().sharedMesh = DecorScene.BoiteUV(t.localScale, 1.98f); }
                else if (t.name == "Floor_Ceiling") { r.sharedMaterial = plafond; t.GetComponent<MeshFilter>().sharedMesh = DecorScene.BoiteUV(t.localScale, 2f); }
            }
            // Lambris (1,10 m) et cimaise sur les quatre murs, 3 cm devant le papier peint.
            var bois = Mat("M_WoodDark");
            var murs = new[]
            {
                (new Vector3(0, 0, MurInterieur - 0.015f), new Vector3(7.8f, 1.1f, 0.03f)),
                (new Vector3(0, 0, -MurInterieur + 0.015f), new Vector3(7.8f, 1.1f, 0.03f)),
                (new Vector3(MurInterieur - 0.015f, 0, 0), new Vector3(0.03f, 1.1f, 7.8f)),
                (new Vector3(-MurInterieur + 0.015f, 0, 0), new Vector3(0.03f, 1.1f, 7.8f)),
            };
            foreach (var (c, s) in murs)
            {
                var l = GameObject.CreatePrimitive(PrimitiveType.Cube);
                l.name = "Lambris";
                l.transform.SetParent(neuf, false);
                l.transform.position = c + Vector3.up * 0.55f;
                l.transform.localScale = s;
                l.GetComponent<MeshFilter>().sharedMesh = DecorScene.BoiteUV(s, 1.1f);
                l.GetComponent<Renderer>().sharedMaterial = lambris;
                l.isStatic = true;
                var cim = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cim.name = "Cimaise";
                cim.transform.SetParent(neuf, false);
                Vector3 epais = new Vector3(s.x < 1f ? 0.05f : s.x, 0.04f, s.z < 1f ? 0.05f : s.z);
                cim.transform.position = c + Vector3.up * 1.12f;
                cim.transform.localScale = epais;
                cim.GetComponent<Renderer>().sharedMaterial = bois;
                Object.DestroyImmediate(cim.GetComponent<Collider>());
                cim.isStatic = true;
            }
            journal.Add("surfaces : papier peint (decrepit_wallpaper) au-dessus d'un lambris (dark_paneled_wood) + cimaise, parquet, plafond");
        }

        // ================================================================== Bureau

        private static GameObject Bureau()
        {
            Retirer("Bureau_Plateau", "Bureau_Corps");
            // Même gabarit que l'ancien bloc (1,9 × 0,9 m, plateau à 0,79 m), tiroirs côté fauteuil (+Z).
            var bureau = PoserAOrigine("metal_office_desk", "Bureau");
            Tiroirs(bureau, "metal_office_desk", "metal_office_desk_drawer_", 0.3f, "story_bureau_tiroir");
            Placer(bureau, new Vector3(-1.3f, 0f, 2.3f), 180f);
            return bureau;
        }

        private static void Lampe()
        {
            Retirer("Lampe_Pied", "Lampe_Bras", "Lampe_Abat-jour");
            var ancienne = Trouver("Lampe");
            if (ancienne != null) Object.DestroyImmediate(ancienne.gameObject);
            // Lampe articulée au bout gauche du bureau, tête tournée vers le centre du bureau (+X).
            var lampe = DecorScene.Poser("desk_lamp_arm_01", neuf, new Vector3(-2.05f, 0.788f, 2.25f), 180f, 1f, "LampeBureau");
            // Courbes de contrôle du rig (« cur_* ») : non destinées au rendu.
            foreach (var r in lampe.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith("cur_") || r.name.EndsWith("_wire"))) r.enabled = false;
            Vector3 ampoule = TeteDeLampe(lampe);
            var bulbe = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bulbe.name = "Ampoule";
            Object.DestroyImmediate(bulbe.GetComponent<Collider>());
            bulbe.transform.SetParent(lampe.transform, true);
            bulbe.transform.position = ampoule;
            bulbe.transform.localScale = Vector3.one * 0.045f;
            bulbe.GetComponent<MeshRenderer>().sharedMaterial = Mat("M_LampShade");
            bulbe.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            var go = new GameObject("LumiereLampe");
            go.transform.SetParent(lampe.transform, false);
            go.transform.position = ampoule + Vector3.down * 0.03f;
            go.transform.rotation = Quaternion.LookRotation(Vector3.down + new Vector3(0.45f, 0f, -0.2f));
            var spot = go.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = Chaud;
            spot.spotAngle = 110f; spot.innerSpotAngle = 70f; spot.range = 4.5f;
            spot.intensity = 1.1f * EchelleIntensite;
            spot.shadows = LightShadows.None;
            // Halo d'appoint de la lampe (l'ancienne lumière ponctuelle) : éclaire la pièce comme sur l'affiche.
            var halo = new GameObject("HaloLampe").AddComponent<Light>();
            halo.transform.SetParent(lampe.transform, false);
            halo.transform.position = ampoule + Vector3.up * 0.05f;
            halo.type = LightType.Point; halo.color = Chaud; halo.intensity = 0.8f * EchelleIntensite; halo.range = 4.5f * 1.25f;
            halo.shadows = LightShadows.None;

            NonStatique(lampe);
            var sw = Interactif<SwitchController>(lampe, "story_lampe_bureau");
            sw.Configure(new[] { spot, halo }, new Renderer[] { bulbe.GetComponent<MeshRenderer>() }, true);
            journal.Add($"lampe articulée : Spot + halo chauds à l'ampoule ({ampoule.x:0.00}; {ampoule.y:0.00}; {ampoule.z:0.00}), interrupteur sauvegardé");
        }

        private static Vector3 TeteDeLampe(GameObject lampe)
        {
            var tete = lampe.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name == "geo_lamp-head");
            if (tete != null) return tete.bounds.center + Vector3.down * 0.06f;
            var b = DecorAssets.BoundsDe(lampe);
            return new Vector3(b.center.x, b.max.y - 0.08f, b.center.z);
        }

        // ================================================================== Horloge

        private static void Horloge()
        {
            Retirer("Horloge_Cadran", "Horloge_Cerclage", "Aiguille_Heures", "Aiguille_Minutes");
            var h = PoserAOrigine("wall_clock", "HorlogeMurale");
            var cadran = h.GetComponentsInChildren<Transform>().First(t => t.name == "wall_clock" && t.GetComponent<Renderer>() != null);
            Transform A(string n) => h.GetComponentsInChildren<Transform>().First(t => t.name == n);
            var heures = A("wall_clock_hours_hand"); var minutes = A("wall_clock_minute_hand"); var secondes = A("wall_clock_second_hand");
            Vector3 centre = heures.position; // pivot des aiguilles = centre du cadran
            float Angle(Transform t)
            {
                Vector3 d = t.GetComponent<Renderer>().bounds.center - centre;
                return Mathf.Repeat(Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, 360f); // sens horaire depuis midi, vu de face (−Z)
            }
            var rest = new Vector3(Angle(heures), Angle(minutes), Angle(secondes));
            foreach (var t in new[] { heures, minutes, secondes }) NonStatique(t.gameObject);
            // Face vers −Z (vers la pièce) : rotation horaire vue de face = rotation autour de −Z.
            h.AddComponent<ClockHands>().Configure(heures, minutes, secondes, Vector3.back, rest);
            Placer(h, new Vector3(2.8f, 2.35f - 0.16f, MurInterieur - 0.026f), 0f);
            journal.Add($"horloge murale (aiguilles à l'heure réelle), angles de repos h/m/s = {rest.x:0}° / {rest.y:0}° / {rest.z:0}°");
        }

        // ================================================================== Téléphone mural

        private static WallPhone Telephone()
        {
            var tel = PoserAOrigine("korean_public_payphone_01", "TelephoneMural");
            NonStatique(tel);
            var mf = tel.GetComponentInChildren<MeshFilter>();
            var (corps, combine, centre, cordonHaut, cordonBas) = DecouperTelephone(mf);
            mf.sharedMesh = corps;

            // Combiné : objet séparé, placé exactement où il était dans le modèle.
            var go = new GameObject("Combine");
            go.transform.SetParent(tel.transform, false);
            go.transform.position = mf.transform.TransformPoint(centre);
            go.transform.rotation = mf.transform.rotation;
            go.AddComponent<MeshFilter>().sharedMesh = combine;
            go.AddComponent<MeshRenderer>().sharedMaterials = mf.GetComponent<MeshRenderer>().sharedMaterials;
            var cb = go.AddComponent<BoxCollider>();
            cb.center = combine.bounds.center; cb.size = combine.bounds.size;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.3f; rb.isKinematic = true;
            go.AddComponent<InteractableHighlight>();
            var combineG = go.AddComponent<GrabbableObject>();
            combineG.Configure("le combiné", false, true, 0.4f);

            // Boîtier : collider réduit au boîtier (le combiné a le sien).
            var box = tel.GetComponent<BoxCollider>();
            var bc = corps.bounds;
            Vector3 c0 = tel.transform.InverseTransformPoint(mf.transform.TransformPoint(bc.center));
            Vector3 s0 = tel.transform.InverseTransformVector(mf.transform.TransformVector(bc.size));
            box.center = c0; box.size = new Vector3(Mathf.Abs(s0.x), Mathf.Abs(s0.y), Mathf.Abs(s0.z));

            // Cordon : ligne qui pend entre le boîtier et le combiné.
            var cordon = new GameObject("Cordon").AddComponent<LineRenderer>();
            cordon.transform.SetParent(tel.transform, false);
            cordon.widthMultiplier = 0.008f;
            cordon.sharedMaterial = Mat("M_Black");
            cordon.shadowCastingMode = ShadowCastingMode.Off;
            cordon.numCapVertices = 2;

            var sonnerie = tel.AddComponent<AudioSource>();
            sonnerie.playOnAwake = false; sonnerie.loop = true; sonnerie.spatialBlend = 1f;
            sonnerie.rolloffMode = AudioRolloffMode.Linear; sonnerie.minDistance = 1.5f; sonnerie.maxDistance = 14f;

            var rbTel = tel.AddComponent<Rigidbody>();
            rbTel.isKinematic = true;
            var phone = Interactif<WallPhone>(tel, null);
            phone.Configure(combineG,
                tel.transform.InverseTransformPoint(go.transform.position), Quaternion.Inverse(tel.transform.rotation) * go.transform.rotation,
                tel.transform.InverseTransformPoint(mf.transform.TransformPoint(cordonHaut)),
                go.transform.InverseTransformPoint(mf.transform.TransformPoint(cordonBas)),
                cordon, sonnerie);
            // Mur de droite, entre la fenêtre et le coin du tableau ; face avant (+Z du modèle) vers la pièce (−X).
            Placer(tel, new Vector3(MurInterieur - 0.03f - 0.15f, 1.0f, 2.45f), -90f);
            journal.Add($"téléphone mural : combiné détaché du modèle ({combine.triangles.Length / 3} triangles), cordon dynamique, sonnerie 3D");
            return phone;
        }

        /// <summary>
        /// Sépare le combiné (et le cordon spiralé figé) du maillage unique du téléphone : composantes connexes situées
        /// sur le côté −X du boîtier. Combiné = les deux composantes centrées vers y ≈ 0,22-0,28 (corps + écouteur/micro).
        /// </summary>
        private static (Mesh corps, Mesh combine, Vector3 centre, Vector3 cordonHaut, Vector3 cordonBas) DecouperTelephone(MeshFilter mf)
        {
            var src = mf.sharedMesh;
            var v = src.vertices; var tri = src.triangles; int n = v.Length;
            var parent = Enumerable.Range(0, n).ToArray();
            int F(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
            void U(int a, int b) { a = F(a); b = F(b); if (a != b) parent[a] = b; }
            var parPos = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < n; i++) { var k = Vector3Int.RoundToInt(v[i] * 1e5f); if (parPos.TryGetValue(k, out int j)) U(i, j); else parPos[k] = i; }
            for (int t = 0; t < tri.Length; t += 3) { U(tri[t], tri[t + 1]); U(tri[t], tri[t + 2]); }
            var groupes = new Dictionary<int, List<int>>();
            for (int t = 0; t < tri.Length; t += 3)
            {
                int r = F(tri[t]);
                if (!groupes.TryGetValue(r, out var l)) groupes[r] = l = new List<int>();
                l.Add(tri[t]); l.Add(tri[t + 1]); l.Add(tri[t + 2]);
            }
            // Repère du prefab (racine à l'origine) pour classer les composantes.
            Bounds B(List<int> g) { var b = new Bounds(mf.transform.TransformPoint(v[g[0]]), Vector3.zero); foreach (var i in g) b.Encapsulate(mf.transform.TransformPoint(v[i])); return b; }
            var combine = new List<int>(); var cordon = new List<int>(); var corps = new List<int>();
            foreach (var g in groupes.Values)
            {
                var b = B(g);
                bool cote = b.center.x < -0.14f && g.Count / 3 > 1000;
                if (cote && b.size.y > 0.35f) cordon.AddRange(g);                       // cordon spiralé (remplacé par la ligne)
                else if (cote && b.center.y < 0.3f && b.center.z > 0f) combine.AddRange(g); // corps du combiné + capsules
                else corps.AddRange(g);
            }
            if (combine.Count == 0) throw new System.Exception("Combiné introuvable dans le maillage du téléphone.");
            var bc = new Bounds(v[combine[0]], Vector3.zero); foreach (var i in combine) bc.Encapsulate(v[i]);
            Vector3 haut = cordon.Count > 0 ? cordon.Select(i => v[i]).OrderByDescending(p => mf.transform.TransformPoint(p).y).First() : bc.max;
            Vector3 bas = cordon.Count > 0 ? cordon.Select(i => v[i]).OrderBy(p => mf.transform.TransformPoint(p).y).First() : bc.center;
            // Point d'attache sur le combiné : le sommet du combiné le plus proche du bas du cordon.
            Vector3 attache = combine.Select(i => v[i]).OrderBy(p => (p - bas).sqrMagnitude).First();
            return (Sous(src, corps, Vector3.zero, "Telephone_Boitier"), Sous(src, combine, bc.center, "Telephone_Combine"),
                bc.center, haut, attache - bc.center);
        }

        /// <summary>Sous-maillage compact (sommets utilisés seulement), recentré, enregistré dans Art/Decor/Maillages.</summary>
        private static Mesh Sous(Mesh src, List<int> indices, Vector3 decalage, string nom)
        {
            var map = new Dictionary<int, int>();
            var v = src.vertices; var nrm = src.normals; var tan = src.tangents; var uv = src.uv;
            var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nt = new List<Vector4>(); var nu = new List<Vector2>();
            var ni = new int[indices.Count];
            for (int k = 0; k < indices.Count; k++)
            {
                int i = indices[k];
                if (!map.TryGetValue(i, out int j))
                {
                    j = nv.Count; map[i] = j;
                    nv.Add(v[i] - decalage);
                    if (nrm.Length > 0) nn.Add(nrm[i]);
                    if (tan.Length > 0) nt.Add(tan[i]);
                    if (uv.Length > 0) nu.Add(uv[i]);
                }
                ni[k] = j;
            }
            var m = new Mesh { name = nom, indexFormat = nv.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(nv);
            if (nn.Count > 0) m.SetNormals(nn);
            if (nt.Count > 0) m.SetTangents(nt);
            if (nu.Count > 0) m.SetUVs(0, nu);
            m.SetTriangles(ni, 0);
            m.RecalculateBounds();
            MeshUtility.SetMeshCompression(m, ModelImporterMeshCompression.Medium);
            MeshUtility.Optimize(m);
            if (!AssetDatabase.IsValidFolder(DossierMaillages)) AssetDatabase.CreateFolder("Assets/Art/Decor", "Maillages");
            string chemin = $"{DossierMaillages}/{nom}.asset";
            var existant = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
            if (existant != null) { EditorUtility.CopySerialized(m, existant); return existant; }
            AssetDatabase.CreateAsset(m, chemin);
            return m;
        }

        // ================================================================== Buffet et radio

        private static ToggleDevice Buffet()
        {
            // Buffet bas contre le mur de droite (devant la fenêtre côté entrée), la radio de police dessus.
            var buffet = DecorScene.Poser("painted_wooden_cabinet", neuf, new Vector3(MurInterieur - 0.03f - 0.617f / 2f, 0f, -1.75f), 90f, 1f, "Buffet");
            float dessus = DecorAssets.BoundsDe(buffet).max.y;
            var radio = DecorScene.Poser("boombox", neuf, new Vector3(3.5f, dessus, -1.9f), -90f, 1f, "RadioPolice");
            NonStatique(radio);
            var statique = radio.AddComponent<AudioSource>();
            statique.playOnAwake = false; statique.loop = true; statique.spatialBlend = 1f;
            statique.rolloffMode = AudioRolloffMode.Linear; statique.minDistance = 1f; statique.maxDistance = 10f;
            statique.clip = null; // RadioStatic synthétisé à l'exécution (ToggleDevice → AudioManager)
            var voix = new GameObject("VoixRadio").AddComponent<AudioSource>();
            voix.transform.SetParent(radio.transform, false);
            voix.transform.localPosition = Vector3.up * 0.25f;
            voix.playOnAwake = false; voix.spatialBlend = 1f; voix.rolloffMode = AudioRolloffMode.Linear; voix.minDistance = 1.5f; voix.maxDistance = 12f;
            var dev = Interactif<ToggleDevice>(radio, "story_radio");
            dev.Configure("la radio de police", null, null, null, Color.black, statique, SfxType.RadioSquelch);

            // Deux verres à whisky sur le buffet (fragiles).
            Verre("Verre_Buffet_1", new Vector3(3.58f, dessus, -1.4f), "story_verre_1");
            Verre("Verre_Buffet_2", new Vector3(3.44f, dessus, -1.3f), "story_verre_2");
            journal.Add($"buffet (dessus à {dessus:0.00} m) : radio de police allumable (grésillement + communications), deux verres");
            return dev;
        }

        private static void Verre(string nom, Vector3 pied, string id)
        {
            var verre = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            verre.name = nom;
            verre.transform.SetParent(neuf, false);
            verre.transform.position = pied + Vector3.up * 0.045f;
            verre.transform.localScale = new Vector3(0.075f, 0.045f, 0.075f);
            Object.DestroyImmediate(verre.GetComponent<Collider>());
            verre.GetComponent<Renderer>().sharedMaterial = Mat("M_Glass");
            var c = verre.AddComponent<BoxCollider>();
            c.size = new Vector3(1f, 2f, 1f);
            var whisky = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            whisky.name = "Whisky";
            Object.DestroyImmediate(whisky.GetComponent<Collider>());
            whisky.transform.SetParent(verre.transform, false);
            whisky.transform.localPosition = new Vector3(0, -0.55f, 0);
            whisky.transform.localScale = new Vector3(0.86f, 0.3f, 0.86f);
            whisky.GetComponent<Renderer>().sharedMaterial = Mat("M_Brass");
            Saisissable(verre, "le verre", id, 0.25f, false, 0.45f);
            verre.AddComponent<BreakableGlass>().Configure(Mat("M_Glass"));
        }

        // ================================================================== Meuble à tiroirs (mur d'entrée)

        private static GameObject meubleTiroirs;

        private static void MeubleTiroirs()
        {
            var m = PoserAOrigine("drawer_cabinet", "MeubleTiroirs");
            Tiroirs(m, "drawer_cabinet", "drawer_cabinet_drawer_", 0.28f, "story_meuble_tiroir");
            // Mur d'entrée (derrière le point de départ), face vers la pièce (+Z).
            Placer(m, new Vector3(1.6f, 0f, -MurInterieur + 0.03f + 0.4875f / 2f), 180f);
            meubleTiroirs = m;

            // Bibelots sur les étagères ouvertes (au-dessus des tiroirs).
            var plateaux = DecorScene.Plateaux(m, 1.6f, m.transform.position.z).Where(h => h > 1.2f).OrderBy(h => h).ToList(); // au-dessus du bloc de tiroirs
            journal.Add("meuble à tiroirs : étagères à " + string.Join(", ", plateaux.Select(h => h.ToString("0.00"))) + " m");
            float z = m.transform.position.z + 0.02f;
            if (plateaux.Count > 0)
            {
                Saisissable(DecorScene.Poser("brass_vase_03", neuf, new Vector3(1.2f, plateaux[0], z), 10f), "le vase en laiton", "story_vase_laiton", 1.2f);
                Saisissable(DecorScene.Poser("concrete_cat_statue", neuf, new Vector3(1.95f, plateaux[0], z), 200f), "le chat en béton", "story_chat", 2.5f);
            }
            if (plateaux.Count > 1)
            {
                Saisissable(DecorScene.Poser("ceramic_vase_01", neuf, new Vector3(1.25f, plateaux[1], z), 0f), "le vase en céramique", "story_vase_ceramique", 0.6f);
                // Troisième portrait : petit cadre debout sur l'étagère du haut.
                var cadre = DecorScene.Poser("standing_picture_frame_01", neuf, new Vector3(1.85f, plateaux[1], z), 8f, 1f, "Portrait_Etagere");
                Portrait(cadre, PhotoLarge);
                Saisissable(cadre, "le portrait", "story_portrait_etagere", 0.4f);
            }
            // Papier rangé dans le premier tiroir (il suit le tiroir tant qu'on ne l'a pas pris).
            var tiroir = m.GetComponentsInChildren<DrawerController>().OrderByDescending(d => d.GetComponent<Renderer>().bounds.center.y).First();
            var b = tiroir.GetComponent<Renderer>().bounds;
            // Vers l'avant du tiroir (façade en −Z du prefab… ici tourné vers +Z) : bien visible une fois le tiroir ouvert.
            Feuille("Note_Tiroir", new Vector3(b.center.x, b.min.y + 0.03f, b.max.z - 0.17f), 170f, "story_note_tiroir",
                "Note manuscrite",
                "Garage Ouellet - révision de la voiture de service faite.\nEssuie-glaces changés, phare droit à surveiller.\n\nRappel : rendre le rapport Morin avant vendredi.",
                tiroir.transform);
        }

        // ================================================================== Ordinateur

        private static void Ordinateur()
        {
            Retirer("Photo_Bureau_1", "Photo_Bureau_2", "Loupe_Cerclage", "Loupe_Verre", "Loupe_Manche", "Appareil_Photo", "Appareil_Objectif", "Cendrier");
            var pc = PoserAOrigine("classic_laptop", "Ordinateur");
            NonStatique(pc);
            var ecranNoeud = pc.GetComponentsInChildren<MeshFilter>().First(m => m.name == "classic_laptop_screen");
            // Dalle (sous-maillage 1) : plan vertical face −Z.
            var dalle = ecranNoeud.sharedMesh;
            var idx = dalle.GetTriangles(1);
            var vs = dalle.vertices;
            var b = new Bounds(ecranNoeud.transform.TransformPoint(vs[idx[0]]), Vector3.zero);
            foreach (var i in idx) b.Encapsulate(ecranNoeud.transform.TransformPoint(vs[i]));

            var ecran = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ecran.name = "EcranAllume";
            Object.DestroyImmediate(ecran.GetComponent<Collider>());
            ecran.transform.SetParent(pc.transform, false);
            ecran.transform.position = b.center + Vector3.back * 0.002f;
            ecran.transform.localScale = new Vector3(b.size.x, b.size.y, 1f);
            ecran.GetComponent<Renderer>().sharedMaterial = MateriauEcran();
            ecran.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var police = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            var t = Texte(ecran.transform,
                "BRIGADE DES HOMICIDES\n<size=70%>Terminal 4 - session : inspecteur\n\n> Affaire 1014-LC : LEMAIRE, Victor\n> Statut : ouverte - 0 h 47\n> Lieu : siège de Lemaire Capital\n\n_</size>",
                new Vector3(0, 0, -0.01f), Quaternion.identity, new Vector2(0.92f, 0.74f), 0.3f, new Color(0.55f, 1f, 0.65f), police);
            t.transform.localScale = new Vector3(1f, b.size.x / b.size.y, 1f); // compense l'échelle non uniforme du quad
            var lueur = new GameObject("LueurEcran").AddComponent<Light>();
            lueur.transform.SetParent(pc.transform, false);
            lueur.transform.position = b.center + Vector3.back * 0.25f;
            lueur.type = LightType.Point; lueur.color = new Color(0.5f, 1f, 0.7f); lueur.intensity = 0.35f * EchelleIntensite; lueur.range = 1.3f;
            lueur.shadows = LightShadows.None;
            ecran.SetActive(false);
            lueur.enabled = false;
            var dev = Interactif<ToggleDevice>(pc, "story_ordinateur");
            dev.Configure("l'ordinateur", new[] { lueur }, new[] { ecran }, null, Color.black, null, SfxType.Computer);
            Placer(pc, new Vector3(-1.28f, 0.788f, 2.36f), 0f);
            journal.Add("ordinateur portable : écran allumable (texte du dossier), lueur 1,3 m");
        }

        private static Material MateriauEcran()
        {
            string chemin = $"{DecorAssets.DossierMateriaux}/M_EcranOrdinateur.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(m, chemin);
            }
            m.SetColor("_BaseColor", new Color(0.02f, 0.09f, 0.05f));
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================================================================== Portraits du détective

        /// <summary>
        /// Photo du détective : recadrage de l'affiche du jeu (Assets/UI/Affiche/Affiche.png, 1402 × 1122), le seul visuel
        /// du détective du projet (M_Portrait0-2 ne sont que des aplats de couleur). Proportions proches de celles des cadres.
        /// </summary>
        /// <param name="u0">Bords du recadrage dans l'affiche (coordonnées de texture, v vers le haut).</param>
        private static Material PhotoDetective(string nom, float u0, float u1, float v0, float v1)
        {
            // La photo des cadres Poly Haven occupe u ∈ [0,165 ; 0,835], v ∈ [0 ; 1], retournée (180°) vue de face.
            var echelle = new Vector2((u0 - u1) / 0.67f, v0 - v1);
            var decalage = new Vector2(u1 - 0.165f * echelle.x, v1);
            string chemin = $"{DecorAssets.DossierMateriaux}/M_PhotoDetective_{nom}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, chemin);
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/Affiche/Affiche.png");
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", echelle);
            m.SetTextureOffset("_BaseMap", decalage);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.35f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void Portrait(GameObject cadre, Material photo)
        {
            var r = cadre.GetComponentInChildren<MeshRenderer>();
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null && mats[i].name.EndsWith("_artwork")) mats[i] = photo;
            // Cadre debout : la vitre (sous-maillage 0) n'a pas de carte d'opacité → verre transparent.
            if (cadre.name.Contains("Etagere") || cadre.name.Contains("Bureau")) mats[0] = VitreCadre();
            r.sharedMaterials = mats;
        }

        private static Material VitreCadre()
        {
            string chemin = $"{DecorAssets.DossierMateriaux}/M_VitreCadre.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetColor("_BaseColor", new Color(0.9f, 0.95f, 1f, 0.08f));
            m.SetFloat("_Smoothness", 0.85f);
            m.SetFloat("_EnvironmentReflections", 0f);
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            AssetDatabase.CreateAsset(m, chemin);
            return m;
        }

        private static Material PhotoBuste => PhotoDetective("Buste", 0.29f, 0.71f, 0.2f, 0.98f);
        private static Material PhotoVisage => PhotoDetective("Visage", 0.35f, 0.62f, 0.42f, 0.894f);
        private static Material PhotoLarge => PhotoDetective("Large", 0.2f, 0.77f, 0f, 1f);

        private static void Portraits()
        {
            // 1. Grand cadre au mur, derrière le fauteuil (face vers la pièce).
            var mur = DecorScene.Poser("hanging_picture_frame_01", neuf, new Vector3(-1.3f, 1.3f, MurInterieur - 0.01f), 180f, 1f, "Portrait_Mur");
            Portrait(mur, PhotoBuste);
            // 2. Petit cadre debout sur le bureau, tourné vers le visiteur.
            var bureau = DecorScene.Poser("standing_picture_frame_01", neuf, new Vector3(-0.42f, 0.788f, 2.62f), 160f, 1f, "Portrait_Bureau");
            Portrait(bureau, PhotoVisage);
            Saisissable(bureau, "le portrait", "story_portrait_bureau", 0.4f);
            journal.Add("photos du détective (recadrages de l'affiche) : mur (buste), bureau (visage), étagère (plan large)");
        }

        // ================================================================== Objets du bureau

        private static GrabbableObject ObjetsDuBureau()
        {
            // Dossier confidentiel : le classeur ouvert, lisible.
            var dossier = DecorScene.Poser("binder_notebook", neuf, new Vector3(-1.62f, 0.788f, 1.98f), 4f, 1f, "DossierConfidentiel");
            Saisissable(dossier, "le dossier confidentiel", "story_dossier", 0.6f, false, 0.5f);
            dossier.AddComponent<ReadablePaper>().Configure(IntroScript.CaseFileTitle, IntroScript.CaseFileBody);

            // Loupe (modèle debout → couchée sur le bureau).
            // Pivot au bout du manche : la loupe s'étend de 27 cm vers −X, sous la lampe.
            var loupe = DecorScene.Poser("magnifying_glass_01", neuf, Vector3.zero, 0f, 1f, "Loupe");
            loupe.transform.SetPositionAndRotation(new Vector3(-2.0f, 0.788f + 0.0145f, 1.93f),
                Quaternion.Euler(0f, -90f, 0f) * Quaternion.Euler(90f, 0f, 0f));
            Saisissable(loupe, "la loupe", "story_loupe", 0.3f, false, 0.4f);

            // Verre posé près de l'ordinateur.
            Verre("Verre_Bureau", new Vector3(-0.42f, 0.788f, 2.2f), "story_verre_3");

            // Feuille volante : rapport du légiste en retard.
            Feuille("Note_Bureau", new Vector3(-1.12f, 0.79f, 1.99f), 85f, "story_note_bureau", "Mémo du laboratoire",
                "Inspecteur,\n\nLes analyses toxicologiques de l'affaire Morin sont prêtes.\nRien d'anormal, sauf une trace de digitaline - à vérifier.\n\nL. Gagnon, laboratoire médico-légal", null);

            // Clés de voiture (anneau, clé, télécommande) au bord du bureau, côté joueur.
            var cles = new GameObject("ClesVoiture");
            cles.transform.SetParent(neuf, false);
            cles.transform.SetPositionAndRotation(new Vector3(-0.45f, 0.8f, 1.93f), Quaternion.Euler(0, 25f, 0));
            var anneau = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            anneau.name = "Anneau"; Object.DestroyImmediate(anneau.GetComponent<Collider>());
            anneau.transform.SetParent(cles.transform, false);
            anneau.transform.localPosition = new Vector3(-0.025f, -0.008f, 0); anneau.transform.localScale = new Vector3(0.032f, 0.0015f, 0.032f);
            anneau.GetComponent<Renderer>().sharedMaterial = Mat("M_Metal");
            var cle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cle.name = "Cle"; Object.DestroyImmediate(cle.GetComponent<Collider>());
            cle.transform.SetParent(cles.transform, false);
            cle.transform.localPosition = new Vector3(0.012f, -0.007f, 0.004f); cle.transform.localScale = new Vector3(0.055f, 0.003f, 0.014f);
            cle.GetComponent<Renderer>().sharedMaterial = Mat("M_Brass");
            var fob = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fob.name = "Telecommande"; Object.DestroyImmediate(fob.GetComponent<Collider>());
            fob.transform.SetParent(cles.transform, false);
            fob.transform.localPosition = new Vector3(-0.02f, -0.004f, -0.025f); fob.transform.localScale = new Vector3(0.03f, 0.011f, 0.045f);
            fob.GetComponent<Renderer>().sharedMaterial = Mat("M_Black");
            var bc = cles.AddComponent<BoxCollider>();
            bc.center = new Vector3(-0.005f, -0.006f, -0.008f); bc.size = new Vector3(0.1f, 0.014f, 0.07f);
            return Saisissable(cles, "les clés de voiture", "story_cles", 0.08f, false, 0.4f);
        }

        private static void Feuille(string nom, Vector3 pos, float yaw, string id, string titre, string texte, Transform parent)
        {
            var f = GameObject.CreatePrimitive(PrimitiveType.Cube);
            f.name = nom;
            f.transform.SetParent(neuf, false);
            f.transform.SetPositionAndRotation(pos + Vector3.up * 0.001f, Quaternion.Euler(0, yaw, 0));
            f.transform.localScale = new Vector3(0.21f, 0.002f, 0.297f);
            f.GetComponent<Renderer>().sharedMaterial = Mat("M_Paper");
            // Texte imprimé sur le dessus (lisible de près en VR) : un enfant sans échelle non uniforme.
            var support = new GameObject("Impression").transform;
            support.SetParent(f.transform, false);
            support.localPosition = new Vector3(0, 0.51f, 0);
            support.localRotation = Quaternion.Euler(90f, 0f, 0f);
            support.localScale = new Vector3(1f / 0.21f, 1f / 0.297f, 1f / 0.002f) * 0.001f; // 1 unité = 1 mm
            var caveat = Resources.Load<TMP_FontAsset>("Fonts/Caveat SDF");
            var t = Texte(support, $"<b>{titre}</b>\n\n{texte}", Vector3.zero, Quaternion.identity, new Vector2(180f, 260f), 150f, new Color(0.12f, 0.12f, 0.2f), caveat);
            t.alignment = TextAlignmentOptions.TopLeft;
            Saisissable(f, titre.ToLowerInvariant().StartsWith("note") ? "la note" : "le mémo", id, 0.02f, false, 0.4f);
            f.AddComponent<ReadablePaper>().Configure(titre, texte);
            if (parent != null)
            {
                f.transform.SetParent(parent, true);
                f.GetComponent<GrabbableObject>().Configure("la note", false, true, 0.4f);
                f.GetComponent<Rigidbody>().isKinematic = true;
            }
        }

        // ================================================================== Étagères (bibelots sur la planche du haut)

        private static void Etageres()
        {
            // Planches sans collider dans le décor du menu : on leur en donne un (les bibelots posés dessus peuvent tomber).
            foreach (var p in env.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Planche"))
                if (p.GetComponent<Collider>() == null) p.gameObject.AddComponent<BoxCollider>();
            float haut = 2.25f + 0.015f;
            Saisissable(DecorScene.Poser("marble_bust_01", neuf, new Vector3(-3.72f, haut, 1.95f), 90f), "le buste en marbre", "story_buste", 3f);
            Saisissable(DecorScene.Poser("horse_statue_01", neuf, new Vector3(-3.72f, haut, 1.45f), 70f), "le cheval cabré", "story_cheval", 1.5f);
            journal.Add("étagères : planches avec collider, buste et cheval sur la planche du haut");
        }

        // ================================================================== Chaises

        private static void Chaises()
        {
            Saisissable(DecorScene.Poser("painted_wooden_chair_01", neuf, new Vector3(2.9f, 0f, -0.9f), -70f, 1f, "Chaise_1"), "la chaise", "story_chaise_1", 5f, true);
            Saisissable(DecorScene.Poser("painted_wooden_chair_01", neuf, new Vector3(-2.7f, 0f, -2.6f), 150f, 1f, "Chaise_2"), "la chaise", "story_chaise_2", 5f, true);
        }

        // ================================================================== Plafonnier

        /// <summary>Clair de lune bleuté par la fenêtre : le téléphone, le buffet et le meuble restent lisibles dans la pénombre.</summary>
        private static void ClairDeLune()
        {
            var l = new GameObject("ClairDeLune").AddComponent<Light>();
            l.transform.SetParent(neuf, false);
            l.transform.position = new Vector3(2.7f, 2.3f, 0.3f);
            l.type = LightType.Point; l.color = new Color(0.62f, 0.72f, 1f);
            l.intensity = 0.5f * EchelleIntensite; l.range = 5.5f;
            l.shadows = LightShadows.None;
            journal.Add("clair de lune (fenêtre) : point bleuté, portée 5,5 m");
        }

        private static void Plafonnier()
        {
            var fill = Trouver("Fill")?.GetComponent<Light>();
            if (fill == null) return;
            // Interrupteur mural près du téléphone.
            var inter = GameObject.CreatePrimitive(PrimitiveType.Cube);
            inter.name = "Interrupteur";
            inter.transform.SetParent(neuf, false);
            inter.transform.position = new Vector3(MurInterieur - 0.01f, 1.35f, 3.2f);
            inter.transform.localScale = new Vector3(0.02f, 0.11f, 0.075f);
            inter.GetComponent<Renderer>().sharedMaterial = Mat("M_Brass");
            var sw = Interactif<SwitchController>(inter, "story_plafonnier");
            sw.Configure(new[] { fill }, new Renderer[0], true);
        }

        // ================================================================== Déroulement

        private static void Office(WallPhone telephone, GrabbableObject cles, ToggleDevice radio)
        {
            var go = new GameObject("BureauHistoire");
            go.transform.SetParent(neuf, false);
            go.AddComponent<PersistentObject>().SetId("story_bureau");
            var place = new GameObject("PlaceJoueur").transform;
            place.SetParent(go.transform, false);
            place.position = new Vector3(-1.3f, 0f, 1.2f);
            var voix = new List<IntroDirector.VoiceClip>();
            foreach (var line in IntroScript.AllLines())
                foreach (var ext in new[] { ".wav", ".ogg", ".mp3" })
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{IntroScript.VoiceFolder}/{line.Id}{ext}");
                    if (clip != null) { voix.Add(new IntroDirector.VoiceClip { id = line.Id, clip = clip }); break; }
                }
            var office = go.AddComponent<DetectiveOffice>();
            office.Configure(place, telephone, cles, radio, radio.GetComponentsInChildren<AudioSource>().First(a => a.name == "VoixRadio"), voix);
            journal.Add($"déroulement : téléphone → appel ({voix.Count} voix enregistrées) → raccrocher → clés ; place du joueur (-1,30 ; 1,20)");
        }
    }
}
