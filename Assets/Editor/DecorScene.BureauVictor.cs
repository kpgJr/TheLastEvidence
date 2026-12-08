using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LastEvidence.EditorTools
{
    /// <summary>
    /// Bureau de Victor (Zone2_Office) : vrais tiroirs du bureau métallique (la note du coffre est rangée dans l'un d'eux),
    /// photos avec une vraie image (la photo de famille accrochée au mur ouest, celle du chien sur le bureau, indice au verso),
    /// objets saisissables et fauteuils déplaçables comme dans le salon.
    /// </summary>
    public static partial class DecorScene
    {
        private const string DossierPhotos = "Assets/Art/Decor/Photos";

        /// <summary>Tolérances de déplacement propres à certains objets du jeu (par défaut 0,35 m).</summary>
        private static readonly Dictionary<string, float> ToleranceDeplacement = new Dictionary<string, float>();

        private static void BureauVictor(Transform zone, Transform z, GameObject bureau)
        {
            BureauTiroirs(zone, bureau);
            BureauPhotos(zone, z);
            BureauObjets(z);
        }

        // ------------------------------------------------------------------ Tiroirs

        private static void BureauTiroirs(Transform zone, GameObject bureau)
        {
            if (bureau == null) return;
            if (PrefabUtility.IsPartOfPrefabInstance(bureau))
                PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(bureau), PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            // Colliders d'origine (maillage non convexe) remplacés par des boîtes ; un collider par tiroir.
            foreach (var c in bureau.GetComponentsInChildren<Collider>(true).Where(c => !(c is BoxCollider && c.gameObject == bureau)).ToList())
                Object.DestroyImmediate(c);
            if (bureau.GetComponent<BoxCollider>() == null) bureau.AddComponent<BoxCollider>();
            DecorMenu.Tiroirs(bureau, "metal_office_desk", "metal_office_desk_drawer_", 0.3f, "bureau_victor_tiroir");

            var tiroirs = bureau.GetComponentsInChildren<DrawerController>(true).OrderBy(d => IdPersistant(d)).ToList();
            float[] hauteurs = { 0.9f, 1f, 1.1f, 1.2f, 1.32f, 1.45f };
            for (int i = 0; i < tiroirs.Count; i++) tiroirs[i].SoundPitch = hauteurs[i % hauteurs.Length];

            var indice = zone.GetComponentsInChildren<DrawerController>(true).FirstOrDefault(d => IdPersistant(d) == "drawer.office_desk");
            if (indice == null) { journal.Add("⚠ bureau : tiroir de la note du coffre introuvable"); return; }
            Vector3 face = indice.GetComponent<Collider>().bounds.center;
            var vrai = tiroirs.OrderBy(d =>
            {
                var b = d.GetComponent<Renderer>().bounds;
                return Vector2.Distance(new Vector2(b.center.x, b.center.y), new Vector2(face.x, face.y));
            }).First();
            // Ce tiroir-là s'ouvre avec le tiroir de l'indice (même identifiant de sauvegarde qu'avant) : on retire ses propres composants.
            float pitch = vrai.SoundPitch;
            var t = vrai.transform;
            foreach (var c in t.GetComponentsInChildren<Collider>(true).ToList()) Object.DestroyImmediate(c.gameObject == t.gameObject ? (Object)c : c.gameObject);
            Object.DestroyImmediate(t.GetComponent<InteractableHighlight>());
            Object.DestroyImmediate(vrai);
            Object.DestroyImmediate(t.GetComponent<PersistentObject>());
            // Façade du vrai tiroir au ras des autres (le tiroir de l'indice glisse dans le même axe −Z).
            FusionnerTiroirIndice(indice, t, "bureau");
            // Fond du vrai tiroir solide : la note y repose et reste visable une fois le tiroir ouvert.
            var b2 = t.GetComponent<Renderer>().bounds;
            ColliderEnfant(t, new Vector3(b2.center.x, b2.min.y + 0.005f, b2.center.z), new Vector3(b2.size.x * 0.95f, 0.01f, b2.size.z * 0.95f));
            indice.SoundPitch = pitch;
            journal.Add($"bureau : {tiroirs.Count} tiroirs ouvrables ; la note du coffre est dans « {t.name} »");
        }

        // ------------------------------------------------------------------ Photos

        private static Material MateriauPhoto(string fichier)
        {
            string chemin = $"Assets/Materials/Decor/M_Photo_{System.IO.Path.GetFileNameWithoutExtension(fichier)}.mat";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{DossierPhotos}/{fichier}");
            if (tex == null) { journal.Add($"⚠ photo introuvable : {fichier}"); return null; }
            var imp = (TextureImporter)AssetImporter.GetAtPath($"{DossierPhotos}/{fichier}");
            if (imp != null && (imp.maxTextureSize != 1024 || imp.mipmapEnabled == false))
            {
                imp.maxTextureSize = 1024; imp.mipmapEnabled = true; imp.SaveAndReimport();
            }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, chemin);
            }
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.45f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Image sur la face avant de la photo (quad juste devant la boîte) ; la légende imprimée est masquée, le verso reste.</summary>
        private static void HabillerPhoto(GameObject photo, string fichier)
        {
            var mat = MateriauPhoto(fichier);
            if (mat == null) return;
            var ancien = photo.transform.Find("Image");
            if (ancien != null) Object.DestroyImmediate(ancien.gameObject);
            var img = GameObject.CreatePrimitive(PrimitiveType.Quad);
            img.name = "Image";
            Object.DestroyImmediate(img.GetComponent<Collider>());
            img.transform.SetParent(photo.transform, false);
            img.transform.localPosition = new Vector3(0, 0, -0.76f);
            img.transform.localRotation = Quaternion.identity; // un quad se voit depuis −Z, comme la face avant
            img.transform.localScale = new Vector3(0.92f, 0.9f, 1f);
            var r = img.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var police = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/_Project/Resources/Fonts/Caveat SDF.asset");
            foreach (var txt in photo.GetComponentsInChildren<TMPro.TMP_Text>(true))
            {
                if (txt.transform.localPosition.z < 0f) txt.gameObject.SetActive(false);       // légende imprimée → l'image
                else if (police != null) { txt.font = police; txt.fontStyle = TMPro.FontStyles.Normal; txt.color = new Color(0.12f, 0.12f, 0.3f); }
            }
        }

        private static void BureauPhotos(Transform zone, Transform z)
        {
            // Photo de Victor et Rex : sur le bureau, avec un chevalet ; « Rex - été 2009 » au verso.
            var chien = Trouver(zone, "Photo_dog");
            if (chien != null)
            {
                HabillerPhoto(chien, "Photo_Victor_Rex.jpg");
                var p = chien.transform;
                var pied = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pied.name = "Chevalet_Photo_dog";
                Object.DestroyImmediate(pied.GetComponent<Collider>());
                pied.transform.SetParent(z, false);
                Vector3 dos = p.TransformDirection(Vector3.forward);
                pied.transform.position = p.position + dos * 0.035f + Vector3.down * 0.02f;
                pied.transform.rotation = Quaternion.LookRotation(dos, Vector3.up) * Quaternion.Euler(-25f, 0, 0);
                pied.transform.localScale = new Vector3(0.03f, 0.12f, 0.004f);
                pied.GetComponent<Renderer>().sharedMaterial = MatProjet("M_WoodDark");
                journal.Add("bureau : photo de Victor et Rex (image) sur chevalet, verso « Rex - été 2009 »");
            }

            // Photo de famille « Les 20 ans de Lemaire Capital » : accrochée au mur ouest, entre la bibliothèque et la fenêtre.
            var famille = Trouver(zone, "Photo_family");
            if (famille != null)
            {
                HabillerPhoto(famille, "Photo_20ans_LemaireCapital.jpg");
                var p = famille.transform;
                p.localScale = new Vector3(0.44f, 0.33f, 0.02f);
                p.rotation = Quaternion.Euler(0, -90f, 0); // face avant (−Z local) vers +X, la pièce
                p.position = new Vector3(MurOuestBureau + 0.01f + 0.004f, 1.55f, 11.99f);
                DeplacementsAutorises[famille.name] = "photo de famille accrochée au mur ouest (elle reposait sur la bibliothèque)";
                ToleranceDeplacement[famille.name] = 1.2f;
                // Clou et ombre douce derrière le cadre.
                var clou = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                clou.name = "Clou_Photo_family";
                Object.DestroyImmediate(clou.GetComponent<Collider>());
                clou.transform.SetParent(z, false);
                clou.transform.SetPositionAndRotation(new Vector3(MurOuestBureau + 0.006f, 1.55f + 0.175f, 11.99f), Quaternion.Euler(0, 0, 90));
                clou.transform.localScale = new Vector3(0.006f, 0.006f, 0.006f);
                clou.GetComponent<Renderer>().sharedMaterial = MatProjet("M_Metal");
                journal.Add("bureau : photo « Les 20 ans de Lemaire Capital » (image) accrochée au mur ouest");
            }
        }

        /// <summary>Face intérieure du mur ouest du bureau.</summary>
        private const float MurOuestBureau = -5.9f;

        // ------------------------------------------------------------------ Objets

        private static void BureauObjets(Transform z)
        {
            int objets = 0, meubles = 0;
            foreach (Transform t in z.Cast<Transform>().ToList())
            {
                string id = Physiques.Keys.FirstOrDefault(k => t.name == k);
                if (id == null) continue;
                var (masse, matiere, fragile, nom) = Physiques[id];
                ObjetPhysique(t.gameObject, nom, masse, matiere, $"bureau_objet_{objets + 1}_{id}");
                objets++;
            }
            foreach (var (nomObjet, nom, masse) in new[] { ("modern_arm_chair_01", "Fauteuil de bureau", 12f), ("mid_century_lounge_chair", "Fauteuil", 16f) })
            {
                var m = z.Find(nomObjet)?.gameObject;
                if (m == null) continue;
                MeubleDeplacable(m, nom, masse, ImpactMaterial.Soft, $"bureau_meuble_{nomObjet}", 1f);
                meubles++;
            }
            journal.Add($"bureau : {objets} objets saisissables, {meubles} fauteuils déplaçables");
        }

        /// <summary>Meuble traîné au sol : boîte du sol au sommet, reste debout, son de choc et de frottement.</summary>
        internal static void MeubleDeplacable(GameObject m, string nom, float masse, ImpactMaterial matiere, string id, float hauteurFrottement, float haut = float.NaN)
        {
            foreach (var c in m.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            var b = DecorAssets.BoundsDe(m);
            if (float.IsNaN(haut)) haut = b.max.y;
            var col = m.AddComponent<BoxCollider>();
            col.center = m.transform.InverseTransformPoint(new Vector3(b.center.x, (b.min.y + haut) / 2f, b.center.z));
            col.size = Abs(Quaternion.Inverse(m.transform.rotation) * new Vector3(b.size.x, haut - b.min.y, b.size.z));
            RendreMobile(m);
            var rb = Composant<Rigidbody>(m);
            rb.mass = masse;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            var g = InteractifSalon<GrabbableObject>(m, id);
            g.Configure(nom, true);
            m.AddComponent<ImpactSound>().Configure(matiere, 0.8f, 2f);
            m.AddComponent<ScrapeSound>().Configure(1.2f, 0.7f, hauteurFrottement);
        }
    }
}
