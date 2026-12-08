using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LastEvidence.EditorTools
{
    /// <summary>
    /// Scène 1 : le hall de la scène Investigation devient le salon de la maison (voir PLAN.md).
    /// Étape 1 : murs (papier peint, lambris, cimaise), lustre, œuvres murales avec ombre portée.
    /// </summary>
    public static partial class DecorScene
    {
        // Faces intérieures des murs du hall (murs de 20 cm centrés sur x = ±6, z = 0 et z = 8) et hauteur sous plafond.
        private const float SalonX0 = -5.9f, SalonX1 = 5.9f, SalonZ0 = 0.1f, SalonZ1 = 7.9f, SalonPlafond = 3f;
        private const float HauteurLambris = 0.9f;

        /// <summary>Ouverture dans un mur : abscisse le long du mur (u0..u1) et hauteur (y0..y1).</summary>
        private struct Ouverture
        {
            public float u0, u1, y0, y1;
            public Ouverture(float u0, float u1, float y0, float y1) { this.u0 = u0; this.u1 = u1; this.y0 = y0; this.y1 = y1; }
        }

        /// <summary>Un mur du salon : origine (u = 0 au sol, sur la face intérieure), direction u le long du mur, normale vers la pièce.</summary>
        private struct MurSalon
        {
            public string nom; public Vector3 origine, u, normale; public float longueur; public Ouverture[] ouvertures;
        }

        private static MurSalon[] MursSalon()
        {
            // Portes (ouverture de 1,2 m, 2,25 m de haut) et fenêtres (cadre de 1,5 × 1,2 m centré à 1,6 m).
            var porte = new System.Func<float, Ouverture>(c => new Ouverture(c - 0.6f, c + 0.6f, 0f, 2.25f));
            var fenetre = new System.Func<float, Ouverture>(c => new Ouverture(c - 0.75f, c + 0.75f, 1.0f, 2.2f));
            return new[]
            {
                // Sud (entrée) : u = x + 5,9
                new MurSalon { nom = "Sud", origine = new Vector3(SalonX0, 0, SalonZ0), u = Vector3.right, normale = Vector3.forward, longueur = 11.8f,
                    ouvertures = new[] { porte(0f + 5.9f) } },
                // Nord (porte du bureau en x = −3) : u = x + 5,9
                new MurSalon { nom = "Nord", origine = new Vector3(SalonX0, 0, SalonZ1), u = Vector3.right, normale = Vector3.back, longueur = 11.8f,
                    ouvertures = new[] { porte(-3f + 5.9f) } },
                // Ouest (fenêtre en z = 6,4) : u = z − 0,1
                new MurSalon { nom = "Ouest", origine = new Vector3(SalonX0, 0, SalonZ0), u = Vector3.forward, normale = Vector3.right, longueur = 7.8f,
                    ouvertures = new[] { fenetre(6.4f - 0.1f) } },
                // Est (fenêtre en z = 5,5) : u = z − 0,1
                new MurSalon { nom = "Est", origine = new Vector3(SalonX1, 0, SalonZ0), u = Vector3.forward, normale = Vector3.left, longueur = 7.8f,
                    ouvertures = new[] { fenetre(5.5f - 0.1f) } },
            };
        }

        private static bool salonOk = true;
        /// <summary>Meubles posés au sol du salon (canapé, commode et nouveaux meubles) : contrôle des chevauchements.</summary>
        private static readonly List<GameObject> mobilierSalon = new List<GameObject>();
        /// <summary>Objets posés sur un meuble (livres, statues, vases) : contrôle « posé, pas en l'air ».</summary>
        private static readonly List<GameObject> objetsSalon = new List<GameObject>();

        private static void Salon(Transform zone, Transform z)
        {
            objetsSalon.Clear();
            SalonMurs(z);
            SalonLustre(zone, z);
            SalonOeuvres(z);
            SalonMobilier(zone, z);
            SalonVerifier(zone);
            SalonInteractions(zone, z);
            SalonSouris(z);
            PreparerTorche();
            SalonCamera(z);
            SalonFenetres(zone, z);
            SalonTele(z);
            SalonLod(z);
        }

        // ================================================================== Murs

        /// <summary>
        /// Habillage des quatre murs côté salon, sans toucher aux murs partagés (bureau, porche) : papier peint au-dessus d'un
        /// lambris avec cimaise. Un maillage par mur et par matériau, UV en mètres dans le repère du mur : le motif est continu
        /// d'un panneau à l'autre autour des portes et fenêtres, à la taille réelle de la texture.
        /// </summary>
        private static void SalonMurs(Transform z)
        {
            var papier = DecorAssets.MateriauSurface("decrepit_wallpaper", new Color(0.93f, 0.86f, 0.76f), 0.6f, "_salon");
            var lambris = DecorAssets.MateriauSurface("dark_paneled_wood", null, 0.7f, "_lambris");
            var murs = new GameObject("Murs").transform; murs.SetParent(z, false);
            foreach (var m in MursSalon())
            {
                Habillage(murs, $"PapierPeint_{m.nom}", m, HauteurLambris, SalonPlafond, 0.008f, 1.5f, papier);
                Habillage(murs, $"Lambris_{m.nom}", m, 0f, HauteurLambris, 0.02f, 1.1f, lambris);
                Habillage(murs, $"Cimaise_{m.nom}", m, HauteurLambris - 0.02f, HauteurLambris + 0.03f, 0.035f, 1f, MatProjet("M_WoodDark"));
            }
            journal.Add("salon : papier peint decrepit_wallpaper (motif à l'échelle, 1,5 m), lambris dark_paneled_wood (0,9 m), cimaise, ouvertures des portes et fenêtres conservées");
        }

        private static Material MatProjet(string nom) => AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Materials/{nom}.mat");

        /// <summary>
        /// Une bande horizontale (y0..y1) d'un mur, d'épaisseur « epaisseur » devant la face intérieure, découpée autour des ouvertures.
        /// Rendu : un maillage (faces avant et chants) ; physique : une boîte par panneau.
        /// </summary>
        private static void Habillage(Transform parent, string nom, MurSalon m, float y0, float y1, float epaisseur, float tuile, Material mat)
        {
            var go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            go.isStatic = true;
            var rects = Decouper(0f, m.longueur, y0, y1, m.ouvertures);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int i = v.Count;
                v.AddRange(new[] { a, b, c, d }); uv.AddRange(new[] { ua, ub, uc, ud });
                tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            Vector3 P(float u, float y, float e) => m.origine + m.u * u + Vector3.up * y + m.normale * e;
            // Sens des triangles (Unity : sens horaire vu de face) : la normale géométrique doit pointer vers « dehors ».
            void Quad(Vector3 dehors, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), dehors) >= 0f) Face(a, b, c, d, ua, ub, uc, ud);
                else Face(a, d, c, b, ua, ud, uc, ub);
            }
            foreach (var r in rects)
            {
                float e = epaisseur;
                // Face avant
                Quad(m.normale, P(r.u0, r.y0, e), P(r.u1, r.y0, e), P(r.u1, r.y1, e), P(r.u0, r.y1, e),
                    new Vector2(r.u0, r.y0) / tuile, new Vector2(r.u1, r.y0) / tuile, new Vector2(r.u1, r.y1) / tuile, new Vector2(r.u0, r.y1) / tuile);
                // Chants (dessus, dessous, côtés) : l'épaisseur se voit au bord des ouvertures et sur la cimaise.
                Quad(Vector3.up, P(r.u0, r.y1, e), P(r.u1, r.y1, e), P(r.u1, r.y1, 0), P(r.u0, r.y1, 0),
                    new Vector2(r.u0, 0) / tuile, new Vector2(r.u1, 0) / tuile, new Vector2(r.u1, e) / tuile, new Vector2(r.u0, e) / tuile);
                Quad(Vector3.down, P(r.u0, r.y0, 0), P(r.u1, r.y0, 0), P(r.u1, r.y0, e), P(r.u0, r.y0, e),
                    new Vector2(r.u0, 0) / tuile, new Vector2(r.u1, 0) / tuile, new Vector2(r.u1, e) / tuile, new Vector2(r.u0, e) / tuile);
                Quad(-m.u, P(r.u0, r.y0, 0), P(r.u0, r.y0, e), P(r.u0, r.y1, e), P(r.u0, r.y1, 0),
                    new Vector2(0, r.y0) / tuile, new Vector2(e, r.y0) / tuile, new Vector2(e, r.y1) / tuile, new Vector2(0, r.y1) / tuile);
                Quad(m.u, P(r.u1, r.y0, e), P(r.u1, r.y0, 0), P(r.u1, r.y1, 0), P(r.u1, r.y1, e),
                    new Vector2(0, r.y0) / tuile, new Vector2(e, r.y0) / tuile, new Vector2(e, r.y1) / tuile, new Vector2(0, r.y1) / tuile);

                var c = go.AddComponent<BoxCollider>();
                c.center = P((r.u0 + r.u1) / 2f, (r.y0 + r.y1) / 2f, e / 2f);
                c.size = Abs(m.u * (r.u1 - r.u0) + Vector3.up * (r.y1 - r.y0) + m.normale * e);
            }
            var mesh = MaillageSalon(nom);
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static Vector3 Abs(Vector3 a) => new Vector3(Mathf.Abs(a.x), Mathf.Abs(a.y), Mathf.Abs(a.z));

        /// <summary>Maillage enregistré (créé une fois, puis vidé et réécrit à chaque aménagement).</summary>
        private static Mesh MaillageSalon(string nom)
        {
            if (!AssetDatabase.IsValidFolder(DossierMaillages)) AssetDatabase.CreateFolder("Assets/Art/Decor", "Maillages");
            string chemin = $"{DossierMaillages}/Salon_{nom}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
            if (mesh == null) { mesh = new Mesh { name = "Salon_" + nom }; AssetDatabase.CreateAsset(mesh, chemin); }
            mesh.Clear();
            return mesh;
        }

        /// <summary>Rectangle (u0..u1) × (y0..y1) moins les ouvertures, en bandes verticales.</summary>
        private static List<Ouverture> Decouper(float u0, float u1, float y0, float y1, IEnumerable<Ouverture> ouvertures)
        {
            var trous = ouvertures.Where(o => o.u1 > u0 && o.u0 < u1 && o.y1 > y0 && o.y0 < y1).ToList();
            var coupes = new SortedSet<float> { u0, u1 };
            foreach (var o in trous) { coupes.Add(Mathf.Max(u0, o.u0)); coupes.Add(Mathf.Min(u1, o.u1)); }
            var xs = coupes.ToList();
            var res = new List<Ouverture>();
            for (int i = 0; i + 1 < xs.Count; i++)
            {
                float a = xs[i], b = xs[i + 1], milieu = (a + b) / 2f;
                if (b - a < 1e-4f) continue;
                float bas = y0;
                foreach (var o in trous.Where(o => o.u0 < milieu && milieu < o.u1).OrderBy(o => o.y0))
                {
                    if (o.y0 > bas) res.Add(new Ouverture(a, b, bas, Mathf.Min(o.y0, y1)));
                    bas = Mathf.Max(bas, o.y1);
                }
                if (y1 > bas) res.Add(new Ouverture(a, b, bas, y1));
            }
            return res;
        }

        // ================================================================== Lustre

        /// <summary>Lustre fourni (Chandelier_03) au centre du salon : une seule lumière ponctuelle sans ombre pour toutes ses ampoules.</summary>
        private static void SalonLustre(Transform zone, Transform z)
        {
            var centre = new Vector3(0f, 0f, 3.8f);
            var lustre = Poser("Chandelier_03", z, new Vector3(centre.x, SalonPlafond - DecorAssets.Dimensions["Chandelier_03"].y, centre.z), 0f, 1f, "Lustre");
            var b = DecorAssets.BoundsDe(lustre);
            var lum = new GameObject("LumiereLustre").AddComponent<Light>();
            lum.transform.SetParent(lustre.transform, false);
            lum.transform.position = new Vector3(centre.x, b.min.y + b.size.y * 0.35f, centre.z);
            lum.type = LightType.Point; lum.color = Chaud; lum.intensity = 2.4f * EchelleIntensite; lum.range = 9f;
            lum.shadows = LightShadows.None;
            // Le lustre remplace le plafonnier ouest ; le plafonnier qui grésille (ambiance) reste.
            Ranger(Trouver(zone, "Ceiling_A"));
            journal.Add($"salon : lustre Chandelier_03 au centre (bas à {b.min.y:0.00} m), 1 lumière ponctuelle chaude sans ombre ; plafonnier Ceiling_A rangé");
        }

        // ================================================================== Œuvres murales

        /// <summary>Tableaux alignés (centre à 1,6 m), décollés du papier peint, avec une ombre portée douce vers le bas.</summary>
        private static void SalonOeuvres(Transform z)
        {
            float mur = 0.008f; // épaisseur du papier peint
            // Est, au-dessus du salon (face vers −X).
            var d2 = DecorAssets.Dimensions["fancy_picture_frame_02"];
            var t2 = Poser("fancy_picture_frame_02", z, new Vector3(SalonX1 - mur - d2.z / 2f - 0.005f, 1.6f - d2.y / 2f, 2.6f), 90f, 1f, "Tableau_Est");
            // Sud, au-dessus de la salle à manger (face vers +Z).
            var dh = DecorAssets.Dimensions["hanging_picture_frame_01"];
            // Ce modèle a sa face avant vers +Z (vérifié en capture) : yaw 0 pour regarder la pièce.
            var th = Poser("hanging_picture_frame_01", z, new Vector3(-3f, 1.6f - dh.y / 2f, SalonZ0 + mur + dh.z / 2f + 0.005f), 0f, 1f, "Tableau_Sud");
            // … et il est la tête en bas (texte de l'affiche retourné, ficelle d'accrochage en bas) : demi-tour dans le plan du mur.
            th.transform.rotation = Quaternion.Euler(0f, 0f, 180f);
            th.transform.position += Vector3.up * dh.y;
            OmbrePortee(t2, Vector3.left);
            OmbrePortee(th, Vector3.forward);
            foreach (Transform c in z) if (c.name == "fancy_picture_frame_01") OmbrePortee(c.gameObject, Vector3.right);
            journal.Add("salon : 3 œuvres murales (fancy_picture_frame_01 à l'ouest, fancy_picture_frame_02 à l'est, hanging_picture_frame_01 au sud), ombres portées");
        }

        /// <summary>Ombre douce derrière un cadre (quad transparent sombre, décalé vers le bas comme sous une lumière de plafond).</summary>
        private static void OmbrePortee(GameObject cadre, Vector3 avant)
        {
            var b = DecorAssets.BoundsDe(cadre);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Ombre";
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(cadre.transform, true);
            Vector3 dos = b.center - avant * (Vector3.Scale(b.extents, Abs(avant)).magnitude - 0.002f);
            q.transform.position = dos + Vector3.down * 0.035f;
            q.transform.rotation = Quaternion.LookRotation(-avant, Vector3.up);
            float largeur = Vector3.Scale(b.size, Abs(Vector3.Cross(Vector3.up, avant))).magnitude;
            q.transform.localScale = Vector3.one; // annule l'échelle du parent avant de fixer la taille du monde
            q.transform.localScale = new Vector3((largeur + 0.12f) / cadre.transform.lossyScale.x, (b.size.y + 0.12f) / cadre.transform.lossyScale.y, 1f);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = MateriauOmbre();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            q.isStatic = true;
        }

        private static Material MateriauOmbre()
        {
            const string chemin = "Assets/Materials/Decor/M_OmbreCadre.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (mat != null) return mat;
            const string cheminTex = "Assets/Materials/Decor/Textures/Ombre_Cadre.png";
            if (!File.Exists(cheminTex))
            {
                // Rectangle aux bords très flous : alpha 0,55 au centre, 0 au bord.
                const int n = 128;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = Mathf.Min(x, n - 1 - x) / (n * 0.12f), dy = Mathf.Min(y, n - 1 - y) / (n * 0.12f);
                        float a = Mathf.SmoothStep(0, 1, Mathf.Clamp01(dx)) * Mathf.SmoothStep(0, 1, Mathf.Clamp01(dy));
                        tex.SetPixel(x, y, new Color(0, 0, 0, a * 0.55f));
                    }
                tex.Apply();
                File.WriteAllBytes(cheminTex, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(cheminTex);
                var ti = (TextureImporter)AssetImporter.GetAtPath(cheminTex);
                ti.alphaIsTransparency = true; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 128;
                ti.SaveAndReimport();
            }
            mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(cheminTex));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent - 10;
            AssetDatabase.CreateAsset(mat, chemin);
            return mat;
        }

        // ================================================================== Mobilier

        private static GameObject Meuble(string id, Transform z, Vector3 pos, float yaw, string nom)
        {
            var go = Poser(id, z, pos, yaw, 1f, nom);
            mobilierSalon.Add(go);
            return go;
        }

        /// <summary>Profondeur depuis le mur pour un meuble adossé : papier peint, lambris et cimaise (3,5 cm), plus 1 cm de jeu.</summary>
        private const float Adosse = 0.045f;

        private static void SalonMobilier(Transform zone, Transform z)
        {
            var dims = DecorAssets.Dimensions;
            // ---- Coin salon (est) : télévision contre le mur sud, canapé en face (posé dans Hall), table basse, fauteuil, pouf.
            var meubleTele = MeubleTele(z, new Vector3(3.9f, 0f, SalonZ0 + Adosse + 0.225f));
            var dessusTele = DecorAssets.BoundsDe(meubleTele).max.y;
            // Television_01 a son écran vers +Z (vérifié en capture) : yaw 0 pour regarder le canapé.
            var tele = Poser("Television_01", z, new Vector3(3.9f, dessusTele, meubleTele.transform.position.z), 0f, 1f, "Television");
            objetsSalon.Add(tele);
            Meuble("modern_coffee_table_01", z, new Vector3(3.9f, 0f, 1.9f), 0f, "TableBasse");
            Meuble("mid_century_lounge_chair", z, new Vector3(5.25f, 0f, 1.45f), 90f, "Fauteuil");
            Meuble("Ottoman_01", z, new Vector3(2.45f, 0f, 1.6f), 0f, "Pouf");

            // ---- Salle à manger (ouest) : table et 4 chaises, à 2 m du tableau d'affichage (indice) et hors du battant de la porte.
            var table = Meuble("dining_table", z, new Vector3(-2.8f, 0f, 2.2f), 0f, "TableAManger");
            var bt = DecorAssets.BoundsDe(table);
            float prof = dims["dining_chair_02"].z;
            int n = 0;
            foreach (float x in new[] { -3.4f, -2.2f })
            {
                Meuble("dining_chair_02", z, new Vector3(x, 0f, bt.min.z - 0.03f - prof / 2f), 180f, $"Chaise_{++n}");
                Meuble("dining_chair_02", z, new Vector3(x, 0f, bt.max.z + 0.03f + prof / 2f), 0f, $"Chaise_{++n}");
            }

            // Tables : dalle à la hauteur mesurée du plateau (la boîte pleine d'origine monte jusqu'aux plis de la nappe).
            foreach (var t in new[] { table, mobilierSalon.First(g => g.name == "TableBasse") })
            {
                foreach (var c in t.GetComponents<Collider>()) Object.DestroyImmediate(c);
                DallePlateau(t);
            }
            // Vases (fragiles) sur les tables.
            SurPlanche(table, z, "ceramic_vase_01", bt.center.x, bt.center.z, 0f, bt.max.y, "Vase_Table");
            var basse = mobilierSalon.First(g => g.name == "TableBasse");
            var bb = DecorAssets.BoundsDe(basse);
            SurPlanche(basse, z, "brass_vase_03", bb.center.x + 0.3f, bb.center.z, 0f, bb.max.y, "Vase_TableBasse");

            // ---- Armoires ouvertes contre le mur nord : bibliothèque (livres) et étagères cubiques (œuvres d'art, 3 tiroirs).
            var dB = dims["wooden_bookshelf_worn"];
            var biblio = Meuble("wooden_bookshelf_worn", z, new Vector3(-0.9f, 0f, SalonZ1 - Adosse - dB.z / 2f), 0f, "Bibliotheque");
            // Planches, fond et côtés en boîtes au lieu d'une boîte pleine : les livres posés ne sont pas pris dans le collider.
            foreach (var c in biblio.GetComponents<Collider>()) Object.DestroyImmediate(c);
            DecorMenu.CollidersSimples(biblio, DecorAssets.BoundsDe(biblio), new List<Bounds>());
            var dE = dims["wooden_display_shelves_01"];
            var etag = Poser("wooden_display_shelves_01", z, Vector3.zero, 0f, 1f, "Etageres");
            DecorMenu.Tiroirs(etag, "wooden_display_shelves_01", "wooden_display_shelves_01_drawer_", 0.24f, "salon_etagere_tiroir");
            etag.transform.SetPositionAndRotation(new Vector3(0.75f, 0f, SalonZ1 - Adosse - dE.z / 2f), Quaternion.identity);
            mobilierSalon.Add(etag);
            RemplirBibliotheque(biblio, z);
            RemplirEtageres(etag, z);

            journal.Add($"salon : meuble télé (2 tiroirs) et télévision, table basse, fauteuil, pouf ; table à manger et 4 chaises ; bibliothèque et étagères (3 tiroirs) remplies");
        }

        /// <summary>
        /// Meuble télé bas (1,4 × 0,47 × 0,45 m) en bois, construit en boîtes : plateau, côtés, fond, socle, deux tiroirs.
        /// Construit façade vers −Z puis tourné vers le canapé (+Z).
        /// </summary>
        private static GameObject MeubleTele(Transform z, Vector3 pos)
        {
            var bois = DecorAssets.MateriauSurface("plank_flooring_02", new Color(0.55f, 0.4f, 0.3f), 0.5f, "_meuble");
            var laiton = MatProjet("M_Brass");
            var racine = new GameObject("MeubleTele").transform;
            racine.SetParent(z, false);
            const float L = 1.4f, H = 0.47f, P = 0.45f, e = 0.025f;
            void B(Transform parent, string nom, Vector3 centre, Vector3 taille, Material mat, bool collider = true)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = nom;
                go.transform.SetParent(parent, false);
                go.transform.localPosition = centre;
                go.transform.localScale = taille;
                go.GetComponent<MeshFilter>().sharedMesh = BoiteUV(taille, 1.98f);
                go.GetComponent<Renderer>().sharedMaterial = mat;
                if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            }
            B(racine, "Plateau", new Vector3(0, H - e / 2f, 0), new Vector3(L, e, P), bois);
            B(racine, "Socle", new Vector3(0, 0.04f, 0), new Vector3(L - 0.04f, 0.08f, P - 0.03f), bois);
            B(racine, "Fond", new Vector3(0, H / 2f, P / 2f - 0.01f), new Vector3(L - 2 * e, H - e, 0.02f), bois);
            B(racine, "Cote_G", new Vector3(-L / 2f + e / 2f, H / 2f, 0), new Vector3(e, H - e, P), bois);
            B(racine, "Cote_D", new Vector3(L / 2f - e / 2f, H / 2f, 0), new Vector3(e, H - e, P), bois);
            B(racine, "Separation", new Vector3(0, H / 2f, 0), new Vector3(0.02f, H - e, P - 0.02f), bois);
            B(racine, "Tablette", new Vector3(0, 0.26f, 0.01f), new Vector3(L - 2 * e, 0.018f, P - 0.04f), bois);
            // Deux tiroirs sous le plateau (au-dessus de la tablette ouverte, où l'on range un magnétoscope).
            float lt = (L - 2 * e - 0.02f) / 2f;
            for (int i = 0; i < 2; i++)
            {
                float cx = (i == 0 ? -1 : 1) * (lt / 2f + 0.01f);
                var t = new GameObject($"Tiroir_{i + 1}").transform;
                t.SetParent(racine, false);
                t.localPosition = new Vector3(cx, 0.355f, 0f);
                float h = 0.15f, pr = P - 0.06f;
                B(t, "Facade", new Vector3(0, 0, -P / 2f + 0.01f), new Vector3(lt - 0.006f, h, 0.02f), bois);
                B(t, "FondTiroir", new Vector3(0, -h / 2f + 0.01f, -P / 2f + 0.02f + pr / 2f), new Vector3(lt - 0.03f, 0.01f, pr), bois);
                B(t, "Arriere", new Vector3(0, -0.01f, -P / 2f + 0.02f + pr), new Vector3(lt - 0.03f, h - 0.04f, 0.01f), bois, false);
                B(t, "Flanc_G", new Vector3(-lt / 2f + 0.02f, -0.01f, -P / 2f + 0.02f + pr / 2f), new Vector3(0.01f, h - 0.04f, pr), bois, false);
                B(t, "Flanc_D", new Vector3(lt / 2f - 0.02f, -0.01f, -P / 2f + 0.02f + pr / 2f), new Vector3(0.01f, h - 0.04f, pr), bois, false);
                B(t, "Poignee", new Vector3(0, 0, -P / 2f - 0.012f), new Vector3(0.12f, 0.015f, 0.015f), laiton, false);
                var d = InteractifSalon<DrawerController>(t.gameObject, $"salon_tele_tiroir_{i + 1}");
                d.Configure(t, new Vector3(0, 0, -0.3f), Vector3.zero, "Ouvrir le tiroir", "Fermer le tiroir", true, false, true, SfxType.Drawer);
            }
            racine.SetPositionAndRotation(pos, Quaternion.Euler(0, 180f, 0));
            foreach (var t in racine.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = !t.name.StartsWith("Tiroir") && t.GetComponentInParent<DrawerController>() == null;
            mobilierSalon.Add(racine.gameObject);
            return racine.gameObject;
        }

        /// <summary>Table : une dalle de 3 cm sous la surface mesurée au centre du plateau (pas de boîte pleine jusqu'au sol).</summary>
        private static void DallePlateau(GameObject table)
        {
            var b = DecorAssets.BoundsDe(table);
            float h = Plateaux(table, b.center.x, b.center.z).DefaultIfEmpty(b.max.y).Max();
            var go = new GameObject("Plateau");
            go.transform.SetParent(table.transform, false);
            var c = go.AddComponent<BoxCollider>();
            c.center = table.transform.InverseTransformPoint(new Vector3(b.center.x, h - 0.015f, b.center.z));
            c.size = Abs(Quaternion.Inverse(table.transform.rotation) * new Vector3(b.size.x - 0.04f, 0.03f, b.size.z - 0.04f));
        }

        private static T InteractifSalon<T>(GameObject go, string id) where T : Component
        {
            var p = Composant<PersistentObject>(go);
            p.SetId(id);
            if (go.GetComponent<InteractableHighlight>() == null) go.AddComponent<InteractableHighlight>();
            return Composant<T>(go);
        }

        /// <summary>Pose un objet sur la planche la plus proche d'une hauteur voulue, s'il y tient (hauteur libre mesurée).</summary>
        private static GameObject SurPlanche(GameObject meuble, Transform z, string id, float x, float zz, float yaw, float hauteurVoulue, string nom = null)
        {
            var hs = Plateaux(meuble, x, zz).OrderBy(h => h).ToList();
            if (hs.Count == 0) { journal.Add($"⚠ salon : aucune planche sous {id}"); return null; }
            float h0 = hs.OrderBy(h => Mathf.Abs(h - hauteurVoulue)).First();
            float libre = hs.Where(h => h > h0 + 0.03f).DefaultIfEmpty(SalonPlafond).Min() - h0 - 0.03f;
            float haut = DecorAssets.Dimensions[id].y;
            if (haut > libre) { journal.Add($"⚠ salon : {id} ({haut:0.00} m) ne tient pas sous la planche (libre {libre:0.00} m)"); return null; }
            var go = Poser(id, z, new Vector3(x, h0 + 0.002f, zz), yaw, 1f, nom ?? "Deco_" + id);
            objetsSalon.Add(go);
            return go;
        }

        private static void RemplirBibliotheque(GameObject biblio, Transform z)
        {
            var b = DecorAssets.BoundsDe(biblio);
            float zc = b.center.z - 0.05f, cx = b.center.x;
            var hs = Plateaux(biblio, cx, zc).Where(h => h > 0.25f && h < b.max.y - 0.1f).OrderBy(h => h).ToList();
            int k = 0;
            // Les encyclopédies fournies pèsent 67 000 triangles par série : 3 séries (une planche sur deux), bibelots ailleurs.
            string[] bibelots = { "horse_statue_01", "brass_vase_03", "binder_notebook", "brass_vase_03", "horse_statue_01" };
            int livres = 0;
            foreach (var h in hs)
            {
                if (k % 2 == 0 && livres < 3)
                {
                    SurPlanche(biblio, z, "book_encyclopedia_set_01", cx - 0.3f, zc, 0f, h, $"Livres_{++livres}");
                    SurPlanche(biblio, z, bibelots[k % bibelots.Length], cx + 0.35f, zc, -15f, h);
                }
                else
                {
                    SurPlanche(biblio, z, bibelots[k % bibelots.Length], cx - 0.35f, zc, 20f, h);
                    SurPlanche(biblio, z, bibelots[(k + 2) % bibelots.Length], cx + 0.3f, zc, -10f, h);
                }
                k++;
            }
            journal.Add($"salon : bibliothèque, {hs.Count} planches garnies ({livres} séries d'encyclopédies)");
        }

        private static void RemplirEtageres(GameObject etag, Transform z)
        {
            var b = DecorAssets.BoundsDe(etag);
            float zc = b.center.z, pas = b.size.x / 3f;
            // Buste sur le dessus, statuettes et vases dans les cases (au-dessus des tiroirs).
            SurPlanche(etag, z, "marble_bust_01", b.center.x, zc, 10f, b.max.y);
            string[] cases = { "concrete_cat_statue", "brass_vase_03", "horse_statue_01", "ceramic_vase_02", "book_encyclopedia_set_01", "concrete_cat_statue" };
            var hs = Plateaux(etag, b.center.x, zc).Where(h => h > 0.3f && h < b.max.y - 0.05f).OrderBy(h => h).ToList();
            int k = 0;
            foreach (var h in hs.Skip(0).Take(2))
                for (int c = -1; c <= 1; c += 2)
                {
                    string id = cases[k++ % cases.Length];
                    if (id == "book_encyclopedia_set_01") continue; // trop large pour une case
                    SurPlanche(etag, z, id, b.center.x + c * pas, zc, c * 20f, h);
                }
            journal.Add($"salon : étagères cubiques garnies (buste, statuettes, vases)");
        }

        // ================================================================== Vérifications

        /// <summary>Aucun meuble ne chevauche un autre (ni un objet du jeu au sol), aucun objet ne flotte.</summary>
        private static void SalonVerifier(Transform zone)
        {
            var fixes = new[] { "SmallTable", "FloorLamp", "CoatRack" }.Select(n => Trouver(zone, n)).Where(g => g != null);
            var tous = mobilierSalon.Concat(fixes).Where(g => g != null).ToList();
            int chevauchements = 0;
            for (int i = 0; i < tous.Count; i++)
                for (int j = i + 1; j < tous.Count; j++)
                {
                    Bounds a = DecorAssets.BoundsDe(tous[i]), c = DecorAssets.BoundsDe(tous[j]);
                    a.Expand(-0.02f); c.Expand(-0.02f);
                    if (a.Intersects(c)) { chevauchements++; journal.Add($"✗ salon : {tous[i].name} chevauche {tous[j].name}"); }
                }
            journal.Add($"{(chevauchements == 0 ? "✓" : "✗")} salon : {tous.Count} meubles, chevauchements : {chevauchements}");

            // Chaque objet décoratif repose sur une surface (rayon vers le bas depuis 1 cm au-dessus de sa base).
            int enLAir = 0;
            var temp = new List<MeshCollider>();
            foreach (var m in mobilierSalon.Where(g => g != null))
                foreach (var mf in m.GetComponentsInChildren<MeshFilter>())
                    if (mf.GetComponent<Collider>() == null) { var c = mf.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = mf.sharedMesh; temp.Add(c); }
            Physics.SyncTransforms();
            foreach (var o in objetsSalon.Where(g => g != null))
            {
                var b = DecorAssets.BoundsDe(o);
                var cols = o.GetComponentsInChildren<Collider>(); foreach (var c in cols) c.enabled = false;
                // Rayon lancé de 10 cm au-dessus de la base (pas depuis l'intérieur d'un collider) : appui à 3 cm près.
                bool pose = Physics.Raycast(new Vector3(b.center.x, b.min.y + 0.1f, b.center.z), Vector3.down, out var hit, 0.2f)
                            && Mathf.Abs(hit.point.y - b.min.y) < 0.03f;
                foreach (var c in cols) c.enabled = true;
                if (!pose) { enLAir++; journal.Add($"✗ salon : {o.name} ne repose sur rien (base {b.min.y:0.000} m, surface {(hit.collider != null ? hit.point.y.ToString("0.000") + " m, " + hit.collider.name : "aucune")})"); }
            }
            foreach (var c in temp) Object.DestroyImmediate(c);
            journal.Add($"{(enLAir == 0 ? "✓" : "✗")} salon : {objetsSalon.Count} objets posés, en l'air : {enLAir}");
            salonOk &= chevauchements == 0 && enLAir == 0;
        }

        // ================================================================== Interactions (étape 3)

        /// <summary>Objets du jeu que l'aménagement du salon a le droit de déplacer (avec la raison, consignée au journal).</summary>
        private static readonly Dictionary<string, string> DeplacementsAutorises = new Dictionary<string, string>
        {
            { "Key_Office", "clé du bureau accrochée à un clou contre le mur, derrière la nouvelle horloge (5 cm plus près du mur)" },
        };

        /// <summary>Masse (kg), matière et fragilité des objets décoratifs du salon.</summary>
        private static readonly Dictionary<string, (float masse, ImpactMaterial matiere, bool fragile, string nom)> Physiques =
            new Dictionary<string, (float, ImpactMaterial, bool, string)>
        {
            { "book_encyclopedia_set_01", (4f, ImpactMaterial.Soft, false, "Encyclopédies") },
            { "horse_statue_01", (0.8f, ImpactMaterial.Ceramic, false, "Statuette de cheval") },
            { "concrete_cat_statue", (2.5f, ImpactMaterial.Ceramic, false, "Chat en béton") },
            { "marble_bust_01", (9f, ImpactMaterial.Ceramic, false, "Buste en marbre") },
            { "brass_vase_03", (0.6f, ImpactMaterial.Metal, false, "Vase en laiton") },
            { "ceramic_vase_01", (1.2f, ImpactMaterial.Ceramic, true, "Vase en céramique") },
            { "ceramic_vase_02", (1f, ImpactMaterial.Ceramic, true, "Vase en céramique") },
            { "binder_notebook", (0.4f, ImpactMaterial.Soft, false, "Classeurs") },
            { "potted_plant_04", (0.9f, ImpactMaterial.Ceramic, false, "Plante en pot") },
        };

        private static void SalonInteractions(Transform zone, Transform z)
        {
            int objets = 0, fragiles = 0, meubles = 0;
            // ---- Objets décoratifs : saisissables, physiques, sonores ; vases en céramique cassables.
            var deco = objetsSalon.Where(o => o != null && o.name != "Television")
                .Concat(z.Cast<Transform>().Where(t => t.name == "potted_plant_04" || t.name == "ceramic_vase_02").Select(t => t.gameObject)).ToList();
            foreach (var o in deco)
            {
                string id = Physiques.Keys.FirstOrDefault(k => o.name.Contains(k) || PrefabUtility.GetCorrespondingObjectFromSource(o)?.name == "P_" + k);
                if (id == null) { journal.Add($"⚠ salon : {o.name} sans réglage physique"); continue; }
                var (masse, matiere, fragile, nom) = Physiques[id];
                ObjetPhysique(o, nom, masse, matiere, $"salon_objet_{objets + 1}_{id}");
                if (fragile)
                {
                    var bg = o.AddComponent<BreakableGlass>();
                    bg.Configure(MateriauEclats(o), 2.6f, 12, SfxType.CeramicBreak);
                    fragiles++;
                }
                objets++;
            }

            // ---- Meubles déplaçables : traînés au sol, restent debout, frottent.
            foreach (var (nomObjet, nom, masse, matiere) in new[]
            {
                ("Fauteuil", "Fauteuil", 18f, ImpactMaterial.Soft), ("Pouf", "Pouf", 7f, ImpactMaterial.Soft),
                ("TableBasse", "Table basse", 14f, ImpactMaterial.Wood),
                ("Chaise_1", "Chaise", 6f, ImpactMaterial.Wood), ("Chaise_2", "Chaise", 6f, ImpactMaterial.Wood),
                ("Chaise_3", "Chaise", 6f, ImpactMaterial.Wood), ("Chaise_4", "Chaise", 6f, ImpactMaterial.Wood),
            })
            {
                var m = mobilierSalon.FirstOrDefault(g => g != null && g.name == nomObjet);
                if (m == null) continue;
                foreach (var c in m.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                var b = DecorAssets.BoundsDe(m);
                // Une boîte : du sol au dessus (pour la table basse, au plateau mesuré, où l'on pose le vase).
                float haut = nomObjet == "TableBasse" ? Plateaux(m, b.center.x, b.center.z).DefaultIfEmpty(b.max.y).Max() : b.max.y;
                var col = m.AddComponent<BoxCollider>();
                col.center = m.transform.InverseTransformPoint(new Vector3(b.center.x, (b.min.y + haut) / 2f, b.center.z));
                col.size = Abs(Quaternion.Inverse(m.transform.rotation) * new Vector3(b.size.x, haut - b.min.y, b.size.z));
                RendreMobile(m);
                var rb = Composant<Rigidbody>(m);
                rb.mass = masse;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                var g = InteractifSalon<GrabbableObject>(m, $"salon_meuble_{nomObjet.ToLowerInvariant()}");
                g.Configure(nom, true);
                m.AddComponent<ImpactSound>().Configure(matiere, 0.8f, 2f);
                m.AddComponent<ScrapeSound>().Configure(1.2f, 0.7f, nomObjet.StartsWith("Chaise") ? 1.1f : 0.85f);
                meubles++;
            }

            // ---- Tiroirs : tous ouvrables, chacun avec son propre son (hauteur différente).
            int tiroirs = SalonTiroirs(zone, z);

            // ---- Horloge fournie (décrochable) et vraie clé derrière.
            SalonHorloge(zone, z);

            // ---- Lustre : interrupteur mural à droite de la porte d'entrée.
            var lustre = z.Find("Lustre");
            if (lustre != null)
            {
                var plaque = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plaque.name = "Interrupteur_Lustre";
                plaque.transform.SetParent(z, false);
                plaque.transform.position = new Vector3(0.95f, 1.25f, SalonZ0 + 0.008f + 0.006f);
                plaque.transform.localScale = new Vector3(0.08f, 0.12f, 0.012f);
                plaque.GetComponent<Renderer>().sharedMaterial = MatProjet("M_Paper") ?? MatProjet("M_Photo");
                var bouton = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bouton.name = "Bascule";
                Object.DestroyImmediate(bouton.GetComponent<Collider>());
                bouton.transform.SetParent(plaque.transform, false);
                bouton.transform.localPosition = new Vector3(0, 0, -0.7f);
                bouton.transform.localScale = new Vector3(0.35f, 0.4f, 0.8f);
                bouton.GetComponent<Renderer>().sharedMaterial = MatProjet("M_Black");
                var sw = InteractifSalon<SwitchController>(plaque, "switch.salon_lustre");
                sw.Configure(lustre.GetComponentsInChildren<Light>(), new Renderer[0], true);
            }
            journal.Add($"salon : {objets} objets saisissables ({fragiles} vases cassables), {meubles} meubles déplaçables (frottement), {tiroirs} tiroirs, interrupteur du lustre");
        }

        private static T Composant<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        private static string IdPersistant(Component c)
        {
            var p = c.GetComponent<PersistentObject>();
            return p != null ? p.PersistentId ?? "" : "";
        }

        private static void RendreMobile(GameObject go)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
        }

        /// <summary>Objet décoratif physique : collider simple à sa taille (capsule pour les vases), masse, saisie, son de choc.</summary>
        private static void ObjetPhysique(GameObject o, string nom, float masse, ImpactMaterial matiere, string id)
        {
            foreach (var c in o.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            var b = DecorAssets.BoundsDe(o);
            Vector3 centre = o.transform.InverseTransformPoint(b.center);
            Vector3 taille = Abs(Quaternion.Inverse(o.transform.rotation) * b.size);
            bool rond = nom.Contains("Vase") && b.size.y > Mathf.Max(b.size.x, b.size.z);
            if (rond)
            {
                var cap = o.AddComponent<CapsuleCollider>();
                cap.center = centre; cap.direction = 1;
                cap.radius = Mathf.Min(taille.x, taille.z) / 2f; cap.height = taille.y;
            }
            else
            {
                var box = o.AddComponent<BoxCollider>();
                box.center = centre; box.size = taille;
            }
            RendreMobile(o);
            var rb = Composant<Rigidbody>(o);
            rb.mass = masse;
            var g = InteractifSalon<GrabbableObject>(o, id);
            g.Configure(nom, false, false, Mathf.Clamp(b.size.magnitude * 1.2f, 0.45f, 0.9f));
            // Petit objet : son plus aigu.
            o.AddComponent<ImpactSound>().Configure(matiere, Mathf.Lerp(1.3f, 0.8f, Mathf.InverseLerp(0.1f, 0.6f, b.size.magnitude)), 3f);
        }

        /// <summary>Matériau des éclats de céramique : couleur du vase (teinte moyenne de sa texture), unie.</summary>
        private static Material MateriauEclats(GameObject vase)
        {
            const string chemin = "Assets/Materials/Decor/M_EclatsCeramique.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (mat != null) return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", new Color(0.86f, 0.83f, 0.76f));
            mat.SetFloat("_Smoothness", 0.7f);
            AssetDatabase.CreateAsset(mat, chemin);
            return mat;
        }

        /// <summary>
        /// Tiroirs du salon : commode (3), étagères (3, posés avec le meuble), meuble télé (2). Le tiroir de la carte de visite
        /// (objet du jeu « drawer.reception ») est fusionné avec le vrai tiroir de la commode qui se trouve derrière lui :
        /// c'est ce tiroir-là qui s'ouvre, avec la carte, sous le même identifiant de sauvegarde.
        /// </summary>
        private static int SalonTiroirs(Transform zone, Transform z)
        {
            int n = 0;
            float[] hauteurs = { 0.88f, 0.96f, 1.04f, 1.12f, 1.2f, 1.3f, 1.42f, 1.55f };
            var commode = mobilierSalon.FirstOrDefault(g => g != null && g.name == "vintage_wooden_drawer_01");
            var indice = zone.GetComponentsInChildren<DrawerController>(true).FirstOrDefault(d => IdPersistant(d) == "drawer.reception");
            if (commode != null)
            {
                // Le tiroir fusionné change de parent : la commode n'est plus une instance de prefab.
                if (PrefabUtility.IsPartOfPrefabInstance(commode))
                    PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(commode), PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                var tiroirs = commode.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("vintage_wooden_drawer_01_drawer")).OrderBy(t => t.name).ToList();
                // Tiroirs bien fermés : la façade de chacun au ras de la plus en retrait (le modèle en a un entrouvert).
                float ras = tiroirs.Max(t => t.GetComponent<Renderer>().bounds.min.z);
                foreach (var t in tiroirs) t.position += new Vector3(0, 0, ras - t.GetComponent<Renderer>().bounds.min.z);
                Transform fusionne = null;
                if (indice != null)
                {
                    var face = indice.GetComponent<Collider>().bounds.center;
                    fusionne = tiroirs.FirstOrDefault(t => { var b = t.GetComponent<Renderer>().bounds; return face.x > b.min.x && face.x < b.max.x && face.y > b.min.y && face.y < b.max.y; });
                }
                foreach (var t in tiroirs)
                {
                    RendreMobile(t.gameObject);
                    var b = t.GetComponent<Renderer>().bounds;
                    if (t == fusionne)
                    {
                        // Le vrai tiroir suit le tiroir de l'indice ; les pièces en primitives de l'indice deviennent invisibles.
                        var racineIndice = indice.transform.parent; // Drawer_reception (déplacé par le DrawerController)
                        t.SetParent(racineIndice, true);
                        foreach (var r in racineIndice.GetComponentsInChildren<Renderer>(true))
                            if (!r.transform.IsChildOf(t) && r.GetComponent<TMPro.TMP_Text>() == null && !r.transform.IsChildOf(racineIndice.Find("Contents"))) r.enabled = false;
                        // La face cliquable couvre la façade du vrai tiroir (sans bouger l'objet du jeu).
                        var bc = (BoxCollider)indice.GetComponent<Collider>();
                        var it = indice.transform;
                        bc.center = it.InverseTransformPoint(new Vector3(b.center.x, b.center.y, b.min.z + 0.015f));
                        bc.size = Abs(Vector3.Scale(new Vector3(b.size.x, b.size.y, 0.03f), new Vector3(1f / it.lossyScale.x, 1f / it.lossyScale.y, 1f / it.lossyScale.z)));
                        indice.SoundPitch = hauteurs[n % hauteurs.Length];
                        journal.Add($"salon : tiroir de la commode « {t.name} » fusionné avec le tiroir de l'indice (carte de visite)");
                    }
                    else
                    {
                        // Façade et fond (un objet rangé reste visable), course de 35 cm vers la pièce (−Z).
                        ColliderEnfant(t, new Vector3(b.center.x, b.center.y, b.min.z + 0.015f), new Vector3(b.size.x, b.size.y, 0.03f));
                        ColliderEnfant(t, new Vector3(b.center.x, b.min.y + 0.005f, b.center.z), new Vector3(b.size.x * 0.95f, 0.01f, b.size.z * 0.95f));
                        var d = InteractifSalon<DrawerController>(t.gameObject, $"salon_commode_tiroir_{t.name.Substring(t.name.Length - 1)}");
                        d.Configure(t, new Vector3(0, 0, -0.35f), Vector3.zero, "Ouvrir le tiroir", "Fermer le tiroir", true, false, true, SfxType.Drawer);
                        d.SoundPitch = hauteurs[n % hauteurs.Length];
                    }
                    n++;
                }
                // Corps de la commode : boîte derrière les façades (le rayon touche toujours la façade d'un tiroir).
                foreach (var c in commode.GetComponents<Collider>()) Object.DestroyImmediate(c);
                var bc2 = DecorAssets.BoundsDe(commode);
                var corps = commode.AddComponent<BoxCollider>();
                corps.center = commode.transform.InverseTransformPoint(new Vector3(bc2.center.x, bc2.center.y, bc2.center.z + 0.04f));
                corps.size = bc2.size - new Vector3(0, 0, 0.08f);
            }
            foreach (var d in z.GetComponentsInChildren<DrawerController>(true).Where(d => IdPersistant(d).StartsWith("salon_") && !IdPersistant(d).StartsWith("salon_commode")))
            {
                d.SoundPitch = hauteurs[n % hauteurs.Length];
                n++;
            }
            return n;
        }

        private static void ColliderEnfant(Transform t, Vector3 centreMonde, Vector3 tailleMonde)
        {
            var c = t.gameObject.AddComponent<BoxCollider>();
            c.center = t.InverseTransformPoint(centreMonde);
            c.size = Abs(Vector3.Scale(Quaternion.Inverse(t.rotation) * tailleMonde, new Vector3(1f / t.lossyScale.x, 1f / t.lossyScale.y, 1f / t.lossyScale.z)));
        }

        /// <summary>
        /// Horloge fournie (wall_clock) à la place de l'horloge en primitives : accrochée au mur, aiguilles à l'heure réelle,
        /// décrochable (objet saisissable). La clé du bureau pend à un clou juste derrière : on la voit et on la prend une fois
        /// l'horloge décrochée. L'ancienne horloge (objet du jeu « clock.face ») reste en place, invisible et sans collider.
        /// </summary>
        private static void SalonHorloge(Transform zone, Transform z)
        {
            var ancienne = Trouver(zone, "WallClock");
            var cle = Trouver(zone, "Key_Office");
            if (ancienne == null || cle == null) { journal.Add("⚠ salon : horloge ou clé introuvable"); return; }
            Vector3 centre = new Vector3(2.8f, 1.85f, 0f);
            foreach (var r in ancienne.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            foreach (var c in ancienne.GetComponentsInChildren<Collider>(true)) c.enabled = false;

            // Clé : sur un clou, 4 mm devant le papier peint, à 5 cm sous le centre du cadran.
            float mur = SalonZ1 - 0.008f;
            cle.transform.position = new Vector3(centre.x, centre.y - 0.05f, mur - 0.006f);
            foreach (var r in cle.GetComponents<Renderer>()) r.enabled = false;
            var vieux = cle.transform.Find("Modele_Cle"); if (vieux != null) Object.DestroyImmediate(vieux.gameObject);
            var modele = new GameObject("Modele_Cle");
            modele.transform.SetParent(cle.transform, false);
            modele.transform.SetPositionAndRotation(cle.transform.position, Quaternion.identity);
            modele.transform.localScale = new Vector3(1f / cle.transform.lossyScale.x, 1f / cle.transform.lossyScale.y, 1f / cle.transform.lossyScale.z);
            modele.AddComponent<MeshFilter>().sharedMesh = MaillageCle();
            modele.AddComponent<MeshRenderer>().sharedMaterial = MatProjet("M_Brass");
            // Collider à la taille réelle de la clé (6,5 × 2,4 cm), un peu épaissi pour la visée.
            var bc = cle.GetComponent<BoxCollider>();
            Vector3 s = cle.transform.lossyScale;
            bc.center = Vector3.zero;
            bc.size = new Vector3(0.026f / s.x, 0.07f / s.y, 0.02f / s.z);
            var clou = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            clou.name = "Clou";
            Object.DestroyImmediate(clou.GetComponent<Collider>());
            clou.transform.SetParent(z, false);
            clou.transform.position = new Vector3(centre.x, centre.y - 0.05f + 0.028f, mur - 0.006f);
            clou.transform.rotation = Quaternion.Euler(90, 0, 0);
            clou.transform.localScale = new Vector3(0.004f, 0.007f, 0.004f);
            clou.GetComponent<Renderer>().sharedMaterial = MatProjet("M_Metal");

            // Horloge : dos à 1,2 cm du mur (place de la clé), face vers la pièce (−Z).
            var h = Poser("wall_clock", z, Vector3.zero, 0f, 1f, "Horloge");
            Transform A(string nom) => h.GetComponentsInChildren<Transform>().First(t => t.name == nom);
            var heures = A("wall_clock_hours_hand"); var minutes = A("wall_clock_minute_hand"); var secondes = A("wall_clock_second_hand");
            Vector3 pivot = heures.position;
            float Angle(Transform t)
            {
                Vector3 d = t.GetComponent<Renderer>().bounds.center - pivot;
                return Mathf.Repeat(Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, 360f);
            }
            var repos = new Vector3(Angle(heures), Angle(minutes), Angle(secondes));
            h.AddComponent<ClockHands>().Configure(heures, minutes, secondes, Vector3.back, repos);
            var dh = DecorAssets.Dimensions["wall_clock"];
            h.transform.position = new Vector3(centre.x, centre.y - dh.y / 2f, mur - 0.012f - dh.z / 2f);
            ObjetPhysique(h, "Horloge", 1.4f, ImpactMaterial.Wood, "salon_horloge");
            // Reste au mur tant qu'on ne l'a pas décrochée.
            var g = h.GetComponent<GrabbableObject>();
            g.Configure("Horloge", false, true, 0.55f);

            // Indice de l'énigme : l'horloge se décroche (le cadran ne s'ouvre plus).
            var enigme = Object.FindObjectsByType<PuzzleBase>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(p => p.name == "Puzzle1_Key");
            if (enigme != null)
            {
                var so = new SerializedObject(enigme);
                var indices = so.FindProperty("hints");
                if (indices.arraySize >= 3)
                {
                    indices.GetArrayElementAtIndex(2).stringValue = "Examinez l'horloge murale du hall, à droite de la porte du bureau : décrochez-la du mur.";
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            journal.Add($"salon : horloge wall_clock décrochable (aiguilles à l'heure réelle), clé du bureau sur un clou derrière ; ancienne horloge masquée");
        }

        /// <summary>Clé à l'ancienne (anneau, tige, panneton), 6,5 cm, à plat dans le plan XY : maillage enregistré.</summary>
        private static Mesh MaillageCle()
        {
            string chemin = $"{DossierMaillages}/Salon_Cle.asset";
            var existant = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
            if (existant != null) return existant;
            var combine = new List<CombineInstance>();
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var cyl = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            void Piece(Mesh m, Vector3 pos, Vector3 rot, Vector3 echelle) =>
                combine.Add(new CombineInstance { mesh = m, transform = Matrix4x4.TRS(pos, Quaternion.Euler(rot), echelle) });
            // Anneau : 8 segments autour du centre (en haut), tige verticale, panneton à deux dents.
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                Piece(cube, new Vector3(Mathf.Sin(a) * 0.009f, 0.024f + Mathf.Cos(a) * 0.009f, 0), new Vector3(0, 0, -i * 45f), new Vector3(0.0075f, 0.004f, 0.003f));
            }
            Piece(cyl, new Vector3(0, -0.006f, 0), Vector3.zero, new Vector3(0.004f, 0.021f, 0.004f));
            Piece(cube, new Vector3(0.004f, -0.022f, 0), Vector3.zero, new Vector3(0.008f, 0.005f, 0.003f));
            Piece(cube, new Vector3(0.004f, -0.013f, 0), Vector3.zero, new Vector3(0.006f, 0.004f, 0.003f));
            var mesh = new Mesh { name = "Salon_Cle" };
            mesh.CombineMeshes(combine.ToArray(), true, true);
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, chemin);
            return mesh;
        }

        // ================================================================== Souris (étape 4)

        /// <summary>Souris (street_rat à 15 cm) : traverse le salon environ une fois par minute, au ras du sol, devant le joueur.</summary>
        private static void SalonSouris(Transform z)
        {
            var souris = Poser("street_rat", z, new Vector3(0f, 0f, 1f), 0f, 1f, "Souris");
            if (PrefabUtility.IsPartOfPrefabInstance(souris))
                PrefabUtility.UnpackPrefabInstance(souris, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            RendreMobile(souris);
            foreach (var c in souris.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var r in souris.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            souris.AddComponent<MouseRunner>().Configure(new Vector3(SalonX0 + 0.2f, 0f, SalonZ0 + 0.2f), new Vector3(SalonX1 - 0.2f, 0f, SalonZ1 - 0.2f), 0f,
                new Vector2(45f, 75f), 2.6f);
            journal.Add("salon : souris (street_rat, 15 cm) qui traverse toutes les 45 à 75 s à 2,6 m/s, sans collider, bruit de pas");
        }

        // ================================================================== Torche (étape 5)

        /// <summary>
        /// Prefab de la torche chargé en jeu (Resources/Props/Torche) : small_plastic_torch centré sur la poignée, lentille
        /// vers +Z, enfant « Bout » au centre de la lentille (départ du faisceau). La tête est le bout le plus large du modèle.
        /// </summary>
        public static void PreparerTorche()
        {
            const string chemin = "Assets/_Project/Resources/Props/Torche.prefab";
            Directory.CreateDirectory(Path.GetDirectoryName(chemin));
            var racine = new GameObject("Torche");
            var modele = Poser("small_plastic_torch", racine.transform, Vector3.zero, 0f, 1f, "Modele");
            if (PrefabUtility.IsPartOfPrefabInstance(modele))
                PrefabUtility.UnpackPrefabInstance(modele, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var c in modele.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            RendreMobile(modele);
            // Sommets dans le repère de la racine : axe long = Z (22,7 cm).
            var pts = modele.GetComponentsInChildren<MeshFilter>().SelectMany(mf => mf.sharedMesh.vertices.Select(v => mf.transform.TransformPoint(v))).ToList();
            var b = new Bounds(pts[0], Vector3.zero); foreach (var p in pts) b.Encapsulate(p);
            float Rayon(System.Func<float, bool> tranche) => pts.Where(p => tranche(p.z)).Select(p => new Vector2(p.x - b.center.x, p.y - b.center.y).magnitude).DefaultIfEmpty(0f).Max();
            float avant = Rayon(zz => zz > b.max.z - b.size.z * 0.12f), arriere = Rayon(zz => zz < b.min.z + b.size.z * 0.12f);
            bool teteVersPlusZ = avant >= arriere;
            // Centre de la poignée à l'origine, tête vers +Z.
            modele.transform.position -= b.center;
            if (!teteVersPlusZ) modele.transform.RotateAround(Vector3.zero, Vector3.up, 180f);
            var bout = new GameObject("Bout").transform;
            bout.SetParent(racine.transform, false);
            bout.localPosition = new Vector3(0f, 0f, b.size.z / 2f + 0.003f);
            PrefabUtility.SaveAsPrefabAsset(racine, chemin);
            Object.DestroyImmediate(racine);
            journal.Add($"torche : prefab {chemin} (tête {(teteVersPlusZ ? "+Z" : "−Z")} dans le modèle, rayons tête/culot {Mathf.Max(avant, arriere) * 100f:0.0}/{Mathf.Min(avant, arriere) * 100f:0.0} cm)");
        }

        // ================================================================== Caméra de surveillance (étape 6)

        /// <summary>
        /// security_camera_01 en haut du coin nord-est, fixée au mur est : le support reste au mur, la tête pivote autour d'un
        /// axe vertical (balayage de 10 s par passage), inclinée vers le sol ; voyant rouge clignotant.
        /// </summary>
        private static void SalonCamera(Transform z)
        {
            var d = DecorAssets.Dimensions["security_camera_01"];
            float mur = SalonX1 - 0.008f;
            var cam = Poser("security_camera_01", z, new Vector3(mur - d.z / 2f, SalonPlafond - 0.12f - d.y, SalonZ1 - 0.45f), 90f, 1f, "CameraSurveillance");
            if (PrefabUtility.IsPartOfPrefabInstance(cam))
                PrefabUtility.UnpackPrefabInstance(cam, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            RendreMobile(cam);
            foreach (var c in cam.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            var parts = cam.GetComponentsInChildren<MeshRenderer>(true).ToList();
            journal.Add("caméra : pièces " + string.Join(", ", parts.Select(r => $"{r.name} [{r.bounds.min.x:0.00}..{r.bounds.max.x:0.00}]")));
            string[] support = { "mount", "bracket", "base", "holder", "arm", "wall", "stand", "support" };
            var tete = parts.Where(r => !support.Any(m => r.name.ToLowerInvariant().Contains(m))).ToList();
            if (tete.Count == parts.Count && parts.Count > 1) tete = parts.Where(r => r.bounds.max.x < mur - 0.05f).ToList();
            var bAll = DecorAssets.BoundsDe(cam);
            Bounds bTete = tete.Count > 0 ? tete[0].bounds : bAll;
            foreach (var r in tete) bTete.Encapsulate(r.bounds);
            // Pivot : à l'arrière de la tête (côté mur), en haut, axe vertical du monde.
            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(cam.transform, false);
            pivot.SetPositionAndRotation(new Vector3(bTete.max.x - 0.02f, bTete.center.y, bTete.center.z), Quaternion.identity);
            if (tete.Count == parts.Count)
            {
                // Modèle d'un seul tenant : platine et bras ajoutés au mur, tout le modèle pivote.
                var platine = GameObject.CreatePrimitive(PrimitiveType.Cube);
                platine.name = "Platine"; Object.DestroyImmediate(platine.GetComponent<Collider>());
                platine.transform.SetParent(cam.transform, false);
                platine.transform.position = new Vector3(mur - 0.006f, pivot.position.y, pivot.position.z);
                platine.transform.localScale = Vector3.Scale(new Vector3(0.012f, 0.11f, 0.08f), new Vector3(1f / cam.transform.lossyScale.x, 1f / cam.transform.lossyScale.y, 1f / cam.transform.lossyScale.z));
                platine.transform.rotation = Quaternion.identity;
                platine.GetComponent<Renderer>().sharedMaterial = MatProjet("M_Metal");
                pivot.position = new Vector3(mur - 0.03f, pivot.position.y, pivot.position.z);
            }
            foreach (var r in tete) r.transform.SetParent(pivot, true);
            // Voyant rouge à l'avant de la tête.
            var led = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            led.name = "Voyant"; Object.DestroyImmediate(led.GetComponent<Collider>());
            led.transform.SetParent(pivot, false);
            led.transform.position = new Vector3(bTete.min.x + 0.06f, bTete.max.y + 0.004f, bTete.center.z);
            led.transform.localScale = Vector3.one * 0.012f / pivot.lossyScale.x;
            var mLed = MatProjet("M_RedLight");
            led.GetComponent<Renderer>().sharedMaterial = mLed;
            led.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            // Inclinaison vers le sol (la tête regarde vers −X au repos), puis repos tourné vers le sud-ouest de la pièce.
            foreach (Transform t in pivot) t.RotateAround(pivot.position, Vector3.forward, 22f);
            pivot.rotation = Quaternion.Euler(0f, -35f, 0f);
            cam.AddComponent<SecurityCameraSweep>().Configure(pivot, 35f, 10f, 1.2f, led.GetComponent<Renderer>());
            journal.Add($"salon : caméra de surveillance au coin nord-est (haut à {bAll.max.y:0.00} m), balayage ±35° en 10 s, voyant et moteur");
        }

        // ================================================================== Fenêtres (étape 7)

        /// <summary>
        /// Fenêtres du salon. Avant : une boîte peinte collée dans le plan du mur (scintillement par z-fighting). Après : le mur
        /// est réellement percé (embrasure en plâtre), châssis et croisillons en bois, appui, vitre transparente au milieu de
        /// l'épaisseur du mur, gouttes qui coulent sur la vitre, pluie dehors et rue de nuit éclairée en fond (panorama tiré de
        /// l'HDRI cobblestone_street_night). Aucune surface n'est coplanaire avec une autre.
        /// </summary>
        private static void SalonFenetres(Transform zone, Transform z)
        {
            var fenetres = new[] { (cote: -1f, zc: 6.4f, nom: "Ouest"), (cote: 1f, zc: 5.5f, nom: "Est") };
            int percees = 0;
            foreach (var f in fenetres)
            {
                Vector3 centre = new Vector3(6f * f.cote, 1.6f, f.zc);
                foreach (var n in new[] { "Window", "WindowFrame", "Mullion" }) Ranger(Trouver(zone, n, centre));
                if (PercerMur(centre)) percees++;
                var racine = new GameObject("Fenetre_" + f.nom).transform;
                racine.SetParent(z, false);
                // Repère local : +Z vers la pièce, X le long du mur, origine au centre de l'ouverture, au milieu du mur.
                racine.SetPositionAndRotation(centre, Quaternion.LookRotation(new Vector3(-f.cote, 0f, 0f)));
                FenetreBois(racine);
                FenetreVitre(racine, f.nom);
                FenetreDehors(racine, f.nom);
            }
            journal.Add($"salon : 2 fenêtres refaites (murs percés : {percees}/2), vitre transparente, gouttes, pluie, rue de nuit ; plus de surfaces coplanaires (fin du scintillement)");
        }

        private const float FenLargeur = 1.5f, FenHauteur = 1.2f, FenBas = 1.0f, MurEpaisseur = 0.2f;

        /// <summary>Remplace le pan de mur qui contient l'ouverture par 4 blocs autour d'elle (mêmes matériau et collider).</summary>
        private static bool PercerMur(Vector3 centre)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var mur = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BoxCollider>(true))
                .Where(c => c.gameObject.name == "Wall" && !c.transform.IsChildOf(ancien))
                .FirstOrDefault(c => { var b = c.bounds; return b.Contains(centre) && b.size.x < 0.5f && b.size.z > 2f; });
            if (mur == null)
            {
                // Déjà percé lors d'un aménagement précédent : le linteau est en place au-dessus de l'ouverture.
                bool deja = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BoxCollider>(true))
                    .Any(c => c.gameObject.name == "Wall" && !c.transform.IsChildOf(ancien) && Mathf.Abs(c.bounds.min.y - (FenBas + FenHauteur)) < 0.01f
                              && c.bounds.Contains(new Vector3(centre.x, FenBas + FenHauteur + 0.1f, centre.z)));
                journal.Add(deja ? $"mur déjà percé en {centre}" : $"⚠ mur à percer introuvable en {centre}");
                return deja;
            }
            var b0 = mur.bounds;
            var mat = mur.GetComponent<Renderer>().sharedMaterial;
            var parent = mur.transform.parent;
            float y0 = FenBas, y1 = FenBas + FenHauteur, z0 = centre.z - FenLargeur / 2f, z1 = centre.z + FenLargeur / 2f;
            void Bloc(string nom, float ya, float yb, float za, float zb)
            {
                if (yb - ya < 0.001f || zb - za < 0.001f) return;
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Wall";
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(b0.center.x, (ya + yb) / 2f, (za + zb) / 2f);
                go.transform.rotation = Quaternion.identity;
                go.transform.localScale = new Vector3(b0.size.x, yb - ya, zb - za);
                go.GetComponent<Renderer>().sharedMaterial = mat;
                GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(mur.gameObject));
            }
            Bloc("Allege", b0.min.y, y0, z0, z1);
            Bloc("Linteau", y1, b0.max.y, z0, z1);
            Bloc("Gauche", b0.min.y, b0.max.y, b0.min.z, z0);
            Bloc("Droite", b0.min.y, b0.max.y, z1, b0.max.z);
            Ranger(mur.gameObject);
            return true;
        }

        private static void Planche(Transform racine, string nom, Vector3 centre, Vector3 taille, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = nom;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(racine, false);
            go.transform.localPosition = centre;
            go.transform.localScale = taille;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Chambranle intérieur (en saillie sur le papier peint), appui, châssis et croisillons au plan de la vitre.</summary>
        private static void FenetreBois(Transform r)
        {
            var bois = AssetDatabase.LoadAssetAtPath<Material>($"{DecorAssets.DossierMateriaux}/M_plank_flooring_02_meuble.mat") ?? MatProjet("M_WoodDark");
            float W = FenLargeur, H = FenHauteur, demi = MurEpaisseur / 2f;
            float yc = 0f; // centre vertical de l'ouverture (1,6 m)
            // Chambranle : 7 cm de large, 2,5 cm d'épaisseur, posé sur le papier peint (8 mm) : face avant à 3,3 cm du mur.
            float zc = demi + 0.008f + 0.0125f, l = 0.07f;
            Planche(r, "Chambranle_Haut", new Vector3(0, yc + H / 2f + l / 2f, zc), new Vector3(W + 2 * l, l, 0.025f), bois);
            Planche(r, "Chambranle_Gauche", new Vector3(-W / 2f - l / 2f, yc, zc), new Vector3(l, H, 0.025f), bois);
            Planche(r, "Chambranle_Droit", new Vector3(W / 2f + l / 2f, yc, zc), new Vector3(l, H, 0.025f), bois);
            // Appui : déborde de 6 cm dans la pièce.
            Planche(r, "Appui", new Vector3(0, yc - H / 2f - 0.02f, demi - 0.04f + 0.05f), new Vector3(W + 0.2f, 0.04f, 0.18f), bois);
            // Châssis au plan de la vitre (léger retrait vers l'intérieur pour ne pas toucher la vitre) et croisillons.
            float zs = 0.02f, e = 0.05f, p = 0.05f;
            Planche(r, "Chassis_Haut", new Vector3(0, yc + H / 2f - e / 2f, zs), new Vector3(W, e, p), bois);
            Planche(r, "Chassis_Bas", new Vector3(0, yc - H / 2f + e / 2f, zs), new Vector3(W, e, p), bois);
            Planche(r, "Chassis_Gauche", new Vector3(-W / 2f + e / 2f, yc, zs), new Vector3(e, H - 2 * e, p), bois);
            Planche(r, "Chassis_Droit", new Vector3(W / 2f - e / 2f, yc, zs), new Vector3(e, H - 2 * e, p), bois);
            Planche(r, "Montant", new Vector3(0, yc, zs + 0.005f), new Vector3(0.045f, H - 2 * e, p - 0.01f), bois);
            Planche(r, "Traverse", new Vector3(0, yc + H * 0.17f, zs + 0.005f), new Vector3(W - 2 * e, 0.035f, p - 0.01f), bois);
        }

        /// <summary>Vitre transparente (au milieu du mur) et gouttes qui coulent juste devant.</summary>
        private static void FenetreVitre(Transform r, string nom)
        {
            const string chemin = "Assets/Materials/Decor/M_VitreSalon.mat";
            var vitre = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (vitre == null)
            {
                vitre = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(vitre, chemin);
            }
            vitre.shader = Shader.Find("Universal Render Pipeline/Unlit");
            DecorAssetsTransparent(vitre);
            vitre.SetColor("_BaseColor", new Color(0.55f, 0.62f, 0.7f, 0.1f));
            EditorUtility.SetDirty(vitre);
            Vector2 taille = new Vector2(FenLargeur - 0.1f, FenHauteur - 0.1f);
            var q = QuadFenetre(r, "Vitre", new Vector3(0, 0, 0f), taille, vitre);
            var gouttes = MateriauGouttes();
            var g = QuadFenetre(r, "Gouttes", new Vector3(0, 0, 0.006f), taille, gouttes);
            g.AddComponent<WindshieldRain>().ConfigureWindow(160, 14f, 0.05f, 10f);
        }

        /// <summary>
        /// Gouttes de la vitre : comme celles du pare-brise, mais avec une texture transparente par défaut (la texture des
        /// gouttes n'existe qu'en jeu) : hors jeu et dans la copie du vestibule, la vitre n'est pas peinte en blanc.
        /// </summary>
        private static Material MateriauGouttes()
        {
            const string chemin = "Assets/Materials/Decor/M_GouttesFenetre.mat", png = "Assets/Materials/Decor/Textures/Transparent_4.png";
            if (!File.Exists(png))
            {
                var t = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                t.SetPixels32(Enumerable.Repeat(new Color32(0, 0, 0, 0), 16).ToArray());
                File.WriteAllBytes(png, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(png);
                var ti = (TextureImporter)AssetImporter.GetAtPath(png);
                ti.alphaIsTransparency = true; ti.mipmapEnabled = false; ti.SaveAndReimport();
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, chemin); }
            DecorAssetsTransparent(m);
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(png));
            EditorUtility.SetDirty(m);
            return m;
        }

        private static GameObject QuadFenetre(Transform r, string nom, Vector3 pos, Vector2 taille, Material mat)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = nom;
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(r, false);
            q.transform.localPosition = pos;
            // Le quad Unity est visible du côté −Z local : on le retourne pour qu'il regarde la pièce (+Z du repère).
            q.transform.localRotation = Quaternion.Euler(0, 180, 0);
            q.transform.localScale = new Vector3(taille.x, taille.y, 1f);
            var rend = q.GetComponent<Renderer>();
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            return q;
        }

        private static void DecorAssetsTransparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        /// <summary>Dehors : pluie (particules) entre la vitre et la rue, rue de nuit en fond à 7 m.</summary>
        private static void FenetreDehors(Transform r, string nom)
        {
            string img = $"Assets/Art/Decor/Ciels/Fenetre_Rue_{nom}.png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(img);
            if (tex == null) { journal.Add($"⚠ {img} manquante"); return; }
            var ti = (TextureImporter)AssetImporter.GetAtPath(img);
            if (ti.maxTextureSize != 1024 || ti.wrapMode != TextureWrapMode.Clamp)
            {
                ti.maxTextureSize = 1024; ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = true; ti.sRGBTexture = true;
                ti.SaveAndReimport();
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(img);
            }
            string chemin = $"Assets/Materials/Decor/M_Rue_{nom}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(mat, chemin); }
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", new Color(0.62f, 0.62f, 0.66f));
            EditorUtility.SetDirty(mat);
            // Horizon de l'image à 47 % du bas : aligné sur la hauteur des yeux (1,65 m).
            // Côté est, la pièce voisine (x 6..12, z > 8) est toute proche : fond plus près et plus étroit, qui la masque
            // sans entrer dedans. Côté ouest, rien dehors : fond large à 7 m.
            bool est = nom == "Est";
            float H = est ? 3.6f : 6.5f, L = est ? 4.6f : 12f, D = est ? 3.2f : 7f;
            float yHorizon = 1.65f - 1.6f;
            var fond = QuadFenetre(r, "Rue", new Vector3(0, yHorizon - 0.47f * H + H / 2f, -D), new Vector2(L, H), mat);
            GameObjectUtility.SetStaticEditorFlags(fond, StaticEditorFlags.BatchingStatic);

            var pluie = new GameObject("Pluie");
            pluie.transform.SetParent(r, false);
            pluie.transform.localPosition = new Vector3(0, 2.2f, -1.6f);
            pluie.transform.localRotation = Quaternion.identity;
            var ps = pluie.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = 0.5f; main.startSpeed = 8.5f; main.startSize = 0.01f;
            main.startColor = new Color(0.72f, 0.78f, 0.9f, 0.28f);
            main.maxParticles = 260;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 220;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box;
            sh.rotation = new Vector3(90, 0, 0);
            sh.scale = new Vector3(4f, 2.4f, 0.1f);
            var pr = pluie.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Stretch;
            pr.velocityScale = 0.03f; pr.lengthScale = 1f;
            pr.sharedMaterial = MatProjet("M_Pointer");
            pr.shadowCastingMode = ShadowCastingMode.Off; pr.receiveShadows = false;
        }

        // ================================================================== Télévision (étape 8)

        /// <summary>
        /// Télévision commandée uniquement par la télécommande posée sur la table basse. Allumée : photo du détective à
        /// l'écran avec un bandeau, lueur bleutée, voix du détective JR (Piper) en boucle, son 3D venant de la télé.
        /// </summary>
        private static void SalonTele(Transform z)
        {
            var tele = objetsSalon.FirstOrDefault(o => o != null && o.name == "Television");
            var table = mobilierSalon.FirstOrDefault(o => o != null && o.name == "TableBasse");
            if (tele == null || table == null) { journal.Add("⚠ télé ou table basse introuvable"); return; }
            var b = DecorAssets.BoundsDe(tele);

            // Électronique : sans collider, la télé elle-même ne répond pas au rayon.
            var elec = new GameObject("Electronique").transform;
            elec.SetParent(tele.transform, false);
            elec.SetPositionAndRotation(new Vector3(b.center.x, b.center.y, b.max.z), Quaternion.identity);

            // Écran (vu du canapé, +Z) : la dalle est à droite des boutons, vers −X.
            float W = b.size.x, H = b.size.y;
            var ecran = new GameObject("Ecran").transform;
            ecran.SetParent(elec, false);
            ecran.position = new Vector3(b.center.x - 0.095f * W, b.min.y + 0.40f * H, b.max.z + 0.003f);
            ecran.rotation = Quaternion.LookRotation(Vector3.forward);
            float ew = 0.62f * W, eh = 0.6f * H;
            const string chemin = "Assets/Materials/Decor/M_EcranTele.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(mat, chemin); }
            // Photo du détective : recadrage du buste sur l'affiche du jeu (comme les photos du bureau).
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/Affiche/Affiche.png"));
            mat.SetTextureScale("_BaseMap", new Vector2(0.42f, 0.66f));
            mat.SetTextureOffset("_BaseMap", new Vector2(0.29f, 0.32f));
            mat.SetColor("_BaseColor", new Color(0.85f, 0.92f, 1f));
            EditorUtility.SetDirty(mat);
            var image = QuadEcran(ecran, "Image", Vector3.zero, new Vector2(ew, eh), mat);
            var bandeau = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Decor/M_BandeauTele.mat");
            if (bandeau == null) { bandeau = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(bandeau, "Assets/Materials/Decor/M_BandeauTele.mat"); }
            bandeau.SetColor("_BaseColor", new Color(0.55f, 0.05f, 0.05f));
            QuadEcran(ecran, "Bandeau", new Vector3(0, -eh * 0.36f, 0.001f), new Vector2(ew, eh * 0.24f), bandeau);
            var texte = new GameObject("Texte_Bandeau");
            texte.transform.SetParent(ecran, false);
            texte.transform.localPosition = new Vector3(0, -eh * 0.36f, 0.002f);
            texte.transform.localRotation = Quaternion.Euler(0, 180, 0);
            var t = texte.AddComponent<TMPro.TextMeshPro>();
            t.text = "<b>DÉTECTIVE JR</b>  ·  EN DIRECT";
            t.fontSize = 0.22f;
            t.color = Color.white;
            t.alignment = TMPro.TextAlignmentOptions.Center;
            t.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(ew * 0.95f, eh * 0.22f);
            t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Lueur de l'écran : une seule lumière, sans ombre, allumée avec la télé.
            var lueur = new GameObject("Lueur").AddComponent<Light>();
            lueur.transform.SetParent(elec, false);
            lueur.transform.position = ecran.position + Vector3.forward * 0.35f;
            lueur.type = LightType.Point; lueur.color = new Color(0.6f, 0.72f, 1f);
            lueur.intensity = 0.5f * EchelleIntensite; lueur.range = 3.2f; lueur.shadows = LightShadows.None;

            // Voix du détective JR, en boucle (4 s de silence entre deux passages), depuis la télé.
            var voix = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Voice/tv_detective_jr.wav");
            if (voix == null) journal.Add("⚠ voix tv_detective_jr.wav absente (Tools/generate_voices.py --only tv_detective_jr)");
            var src = elec.gameObject.AddComponent<AudioSource>();
            src.clip = voix; src.loop = true; src.playOnAwake = false;
            src.spatialBlend = 1f; src.minDistance = 1.2f; src.maxDistance = 12f; src.rolloffMode = AudioRolloffMode.Linear;

            var po = Composant<PersistentObject>(elec.gameObject);
            po.SetId("salon_tele");
            var tv = elec.gameObject.AddComponent<ToggleDevice>();
            tv.Configure("la télévision", new[] { lueur }, new[] { ecran.gameObject }, new Renderer[0], Color.black, src, SfxType.Electric);
            // Éteinte dans la scène (et donc dans la copie du vestibule de l'intro) : c'est la télécommande qui l'allume.
            lueur.enabled = false;
            ecran.gameObject.SetActive(false);

            // Télécommande sur la table basse.
            var bt = DecorAssets.BoundsDe(table);
            float dessus = Plateaux(table, bt.center.x, bt.center.z).DefaultIfEmpty(bt.max.y).Max();
            var tc = new GameObject("Telecommande");
            tc.transform.SetParent(z, false);
            tc.transform.SetPositionAndRotation(new Vector3(bt.center.x - 0.22f, dessus + 0.0005f, bt.center.z + 0.08f), Quaternion.Euler(0, 25f, 0));
            var corps = GameObject.CreatePrimitive(PrimitiveType.Cube);
            corps.name = "Corps"; Object.DestroyImmediate(corps.GetComponent<Collider>());
            corps.transform.SetParent(tc.transform, false);
            corps.transform.localPosition = new Vector3(0, 0.009f, 0);
            corps.transform.localScale = new Vector3(0.048f, 0.018f, 0.17f);
            corps.GetComponent<Renderer>().sharedMaterial = MatProjet("M_Black");
            for (int i = 0; i < 6; i++)
            {
                var touche = GameObject.CreatePrimitive(PrimitiveType.Cube);
                touche.name = "Touche"; Object.DestroyImmediate(touche.GetComponent<Collider>());
                touche.transform.SetParent(tc.transform, false);
                touche.transform.localPosition = new Vector3((i % 2 == 0 ? -1 : 1) * 0.011f, 0.0185f, 0.01f - (i / 2) * 0.02f);
                touche.transform.localScale = new Vector3(0.012f, 0.003f, 0.01f);
                touche.GetComponent<Renderer>().sharedMaterial = MatProjet("M_Metal");
            }
            var bouton = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bouton.name = "Bouton";
            Object.DestroyImmediate(bouton.GetComponent<Collider>());
            bouton.transform.SetParent(tc.transform, false);
            bouton.transform.localPosition = new Vector3(0, 0.0195f, -0.06f);
            bouton.transform.localScale = new Vector3(0.014f, 0.0015f, 0.014f);
            bouton.GetComponent<Renderer>().sharedMaterial = MatProjet("M_RedLight");
            var bc = bouton.AddComponent<BoxCollider>();
            bc.size = new Vector3(2.2f, 8f, 2.2f); // ≈ 3 × 1,2 × 3 cm : facile à viser
            var col = tc.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.009f, 0); col.size = new Vector3(0.048f, 0.018f, 0.17f);
            var rb = tc.AddComponent<Rigidbody>(); rb.mass = 0.15f;
            var g = InteractifSalon<GrabbableObject>(tc, "salon_telecommande");
            g.Configure("Télécommande", false, false, 0.4f);
            tc.AddComponent<ImpactSound>().Configure(ImpactMaterial.Wood, 1.5f, 2.5f);
            var remote = tc.AddComponent<TvRemote>();
            remote.Configure(tv);
            InteractifSalon<TvRemoteButton>(bouton, "salon_telecommande_bouton").Configure(remote);
            journal.Add("salon : télévision (photo du détective, bandeau, lueur, voix du détective JR en boucle) commandée par la télécommande de la table basse");
        }

        private static GameObject QuadEcran(Transform parent, string nom, Vector3 pos, Vector2 taille, Material mat)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = nom;
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            q.transform.localPosition = pos;
            q.transform.localRotation = Quaternion.Euler(0, 180, 0); // visible depuis +Z (le canapé)
            q.transform.localScale = new Vector3(taille.x, taille.y, 1f);
            q.GetComponent<Renderer>().sharedMaterial = mat;
            q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            return q;
        }

        // ================================================================== Optimisation (Quest)

        /// <summary>
        /// Niveaux de détail (Mesh LOD de Unity 6) : les petits objets (souris, bibelots) et les livres sont affichés à un
        /// niveau simplifié fixe, invisible à leur taille à l'écran ; les autres modèles lourds passent plus tôt aux niveaux
        /// simplifiés (biais). Journal : triangles au niveau 0 et triangles effectivement affichés de près.
        /// </summary>
        private static void SalonLod(Transform z)
        {
            long avant = 0, apres = 0; int forces = 0, biais = 0;
            foreach (var r in z.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>();
                var m = mf != null ? mf.sharedMesh : null;
                if (m == null) continue;
                long Tris(int niveau)
                {
                    long t = 0;
                    for (int sm = 0; sm < m.subMeshCount; sm++)
                        t += (m.lodCount > 1 ? m.GetLod(sm, Mathf.Min(niveau, m.lodCount - 1)).indexCount : m.GetIndexCount(sm)) / 3;
                    return t;
                }
                long t0 = Tris(0);
                avant += t0;
                if (m.lodCount <= 1) { apres += t0; continue; }
                float taille = Mathf.Max(r.bounds.size.x, r.bounds.size.y, r.bounds.size.z);
                int niveau = -1;
                if (taille < 0.25f) niveau = 2;
                else if (m.name.Contains("book_encyclopedia")) niveau = 1;
                if (niveau >= 0)
                {
                    r.forceMeshLod = (short)Mathf.Min(niveau, m.lodCount - 1);
                    apres += Tris(r.forceMeshLod);
                    forces++;
                }
                else
                {
                    r.meshLodSelectionBias = 0.5f;
                    apres += t0;
                    biais++;
                }
            }
            journal.Add($"salon : Mesh LOD forcé sur {forces} rendus (petits objets, livres), biais sur {biais} ; triangles du salon {avant:N0} → {apres:N0} au plus près");
        }
    }
}
