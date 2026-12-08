using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastEvidence.EditorTools
{
    /// <summary>
    /// Tiroirs et portes des meubles du décor (commode du hall, bureau métallique, meuble peint) rendus interactifs :
    ///  - les tiroirs entrouverts des modèles sont refermés ;
    ///  - le tiroir provisoire qui porte un indice (carte de visite, note du coffre) garde son script, son identifiant de
    ///    sauvegarde et son contenu, mais n'est plus visible : il entraîne avec lui le tiroir du modèle placé au même endroit
    ///    (plus de tiroir carré « posé » sur la façade du meuble) ;
    ///  - tous les autres tiroirs et portes s'ouvrent aussi, même vides.
    /// Appelé à la fin de DecorScene.Amenager ; relançable seul :
    ///   Unity -batchmode -quit -projectPath . -executeMethod LastEvidence.EditorTools.DecorTiroirs.AppliquerBatch
    /// </summary>
    public static class DecorTiroirs
    {
        private const string Scene = "Assets/_Project/Scenes/Investigation.unity";

        private class Meuble
        {
            public string modele;          // nom du prefab posé par DecorScene
            public string tiroirIndice;    // tiroir provisoire du jeu à reporter sur le modèle (ou null)
            public float tirage;           // distance d'ouverture des tiroirs (m)
            public float retrait = 0.12f;  // distance entre la façade et l'indice (m) : plus grande si la façade est haute
        }

        private static readonly Meuble[] Meubles =
        {
            // L'indice doit être dans la partie du tiroir qui sort du meuble (retrait < tirage) et assez loin derrière la façade
            // pour être vu et visé par-dessus elle depuis la hauteur des yeux.
            new Meuble { modele = "vintage_wooden_drawer_01", tiroirIndice = "Drawer_reception", tirage = 0.65f, retrait = 0.45f },
            new Meuble { modele = "metal_office_desk", tiroirIndice = "Drawer_office_desk", tirage = 0.55f, retrait = 0.32f },
            new Meuble { modele = "painted_wooden_cabinet", tirage = 0.25f },
        };

        [MenuItem("The Last Evidence/Décor/3. Tiroirs et portes des meubles interactifs")]
        public static void AppliquerMenu()
        {
            var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            foreach (var ligne in Appliquer(scene)) Debug.Log("[DecorTiroirs] " + ligne);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        public static void AppliquerBatch() => AppliquerMenu();

        /// <summary>Applique les réglages à la scène ouverte et renvoie un journal.</summary>
        public static List<string> Appliquer(UnityEngine.SceneManagement.Scene scene)
        {
            var journal = new List<string>();
            var tout = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            foreach (var meuble in Meubles)
            {
                // Racine du prefab posé par DecorScene (sous Decor_Nouveau), pas l'objet du FBX du même nom.
                var racine = tout.FirstOrDefault(t => t.name == meuble.modele && PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject));
                if (racine == null) { journal.Add($"⚠ meuble absent : {meuble.modele}"); continue; }

                var tiroirs = racine.GetComponentsInChildren<MeshFilter>(true).Select(f => f.transform)
                    .Where(t => Regex.IsMatch(t.name, @"_drawer_?\d+$")).ToList();
                var portes = racine.GetComponentsInChildren<MeshFilter>(true).Select(f => f.transform)
                    .Where(t => Regex.IsMatch(t.name, @"_door_?\d+$")).ToList();

                // 1. Refermer les tiroirs entrouverts du modèle : ils reculent au niveau du tiroir le plus enfoncé.
                if (tiroirs.Count > 0)
                {
                    var avant = racine.forward;
                    float fond = tiroirs.Max(t => Vector3.Dot(t.position, avant));
                    foreach (var t in tiroirs)
                        t.position += avant * (fond - Vector3.Dot(t.position, avant));
                }

                // 0. Les pièces mobiles ne sont plus Static (posé par DecorAssets) : le static batching fige leur maillage
                // au lancement du jeu, et le Transform bougerait sans que le tiroir ou la porte ne bouge à l'écran.
                foreach (var t in tiroirs.Concat(portes)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

                // 1 bis. La boîte de collision du meuble (posée par DecorAssets) s'arrête derrière les façades :
                // sinon la visée la touche avant les tiroirs et les portes, qui ne peuvent plus s'ouvrir.
                ReculerCollider(racine, tiroirs.Concat(portes), journal);

                // 2. Le tiroir provisoire de l'indice : invisible, il entraîne le tiroir du modèle le plus proche.
                Transform tiroirIndice = null;
                if (meuble.tiroirIndice != null)
                {
                    var provisoire = tout.FirstOrDefault(t => t.name == meuble.tiroirIndice);
                    var controleur = provisoire != null ? provisoire.GetComponentInChildren<DrawerController>(true) : null;
                    if (controleur == null) journal.Add($"⚠ tiroir du jeu absent : {meuble.tiroirIndice}");
                    else
                    {
                        Vector3 facade = controleur.transform.position;
                        tiroirIndice = tiroirs.OrderBy(t => Distance2D(Bornes(t).center, facade, racine)).First();
                        Reporter(controleur, provisoire, tiroirIndice, racine.forward, meuble.tirage, meuble.retrait);
                        journal.Add($"{meuble.tiroirIndice} : visuel reporté sur {tiroirIndice.name}");
                    }
                }

                // 3. Tous les autres tiroirs et les portes deviennent interactifs, même vides.
                foreach (var t in tiroirs.Where(t => t != tiroirIndice))
                {
                    var c = Interactif(t, "drawer.decor." + t.name);
                    c.Configure(t, t.parent.InverseTransformVector(-racine.forward * meuble.tirage), Vector3.zero,
                        "Ouvrir le tiroir", "Fermer le tiroir", true, false, true, SfxType.Drawer);
                }
                foreach (var p in portes)
                {
                    // Charnière au pivot de la porte ; elle s'ouvre vers l'avant du meuble, côté opposé à la charnière.
                    float cote = Vector3.Dot(Bornes(p).center - p.position, racine.right) >= 0 ? 1f : -1f;
                    Vector3 axe = Quaternion.Inverse(p.rotation) * Vector3.up;
                    var euler = Quaternion.AngleAxis(100f * cote, axe).eulerAngles;
                    var c = Interactif(p, "drawer.decor." + p.name);
                    c.Configure(p, Vector3.zero, euler, "Ouvrir la porte", "Fermer la porte", true, false, true, SfxType.Drawer);
                }
                journal.Add($"{meuble.modele} : {tiroirs.Count} tiroir(s), {portes.Count} porte(s) interactifs");
            }
            return journal;
        }

        /// <summary>Le tiroir du jeu garde script, identifiant et contenu ; son visuel devient le tiroir du modèle.</summary>
        private static void Reporter(DrawerController controleur, Transform racineTiroir, Transform modele, Vector3 avant, float tirage, float retrait)
        {
            // Visuel provisoire masqué (façade, poignée, fond) ; le contenu (indice) reste visible.
            var contenu = racineTiroir.Find("Contents");
            foreach (var r in racineTiroir.GetComponentsInChildren<Renderer>(true))
                if (contenu == null || !r.transform.IsChildOf(contenu)) r.enabled = false;

            // Le contenu est posé sur le fond du tiroir du modèle, un peu derrière la façade (visible quand on l'ouvre).
            var b = Bornes(modele);
            float profondeur = Vector3.Dot(b.extents, Abs(avant));
            Vector3 cible = b.center - avant * (profondeur - retrait);
            if (contenu != null && contenu.GetComponentsInChildren<Renderer>(true) is Renderer[] objets && objets.Length > 0)
            {
                float fond = Fond(modele, cible, b);
                var bc0 = objets.Aggregate(objets[0].bounds, (acc, r) => { acc.Encapsulate(r.bounds); return acc; });
                contenu.position += new Vector3(cible.x - bc0.center.x, fond + 0.002f - bc0.min.y, 0)
                                    + avant * Vector3.Dot(cible - bc0.center, avant);
            }

            // Visée : le collider couvre la façade du tiroir du modèle.
            if (controleur.GetComponent<BoxCollider>() is BoxCollider bc)
            {
                var tr = controleur.transform;
                var s = tr.lossyScale;
                Vector3 centreFacade = b.center - avant * (Vector3.Dot(b.center - b.min, Abs(avant)) - 0.02f);
                bc.center = tr.InverseTransformPoint(centreFacade);
                bc.size = new Vector3(b.size.x / Mathf.Abs(s.x), b.size.y / Mathf.Abs(s.y), 0.06f / Mathf.Abs(s.z));
            }

            // Même ouverture, et le tiroir du modèle suit le mouvement ; il s'éclaire quand on le vise.
            var so = new SerializedObject(controleur);
            var part = so.FindProperty("movingPart").objectReferenceValue as Transform ?? racineTiroir;
            so.FindProperty("openLocalOffset").vector3Value = part.parent != null ? part.parent.InverseTransformVector(-avant * tirage) : -avant * tirage;
            var suiveurs = so.FindProperty("followers");
            suiveurs.arraySize = 1;
            suiveurs.GetArrayElementAtIndex(0).objectReferenceValue = modele;
            so.ApplyModifiedPropertiesWithoutUndo();

            var surbrillance = controleur.GetComponent<InteractableHighlight>();
            if (surbrillance != null)
            {
                var sh = new SerializedObject(surbrillance);
                var extra = sh.FindProperty("extraRenderers");
                extra.arraySize = 1;
                extra.GetArrayElementAtIndex(0).objectReferenceValue = modele.GetComponent<Renderer>();
                sh.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>
        /// Avance la face avant du Box Collider de la racine jusqu'à 3 cm derrière la façade la plus enfoncée.
        /// L'avant du meuble est du côté -forward (les tiroirs s'ouvrent vers -forward). Relançable sans effet de plus.
        /// </summary>
        private static void ReculerCollider(Transform racine, IEnumerable<Transform> facades, List<string> journal)
        {
            var bc = racine.GetComponent<BoxCollider>();
            var liste = facades.ToList();
            if (bc == null || liste.Count == 0) return;
            Vector3 devant = -racine.forward;
            // Avant de chaque façade (le point de ses bornes le plus vers l'avant), puis la plus enfoncée.
            float plan = liste.Min(t => { var b = Bornes(t); return Vector3.Dot(b.center, devant) + Vector3.Dot(b.extents, Abs(devant)); }) - 0.03f;
            // Ce plan en coordonnée locale z de la racine (l'avant est vers -z en local).
            float zPlan = racine.InverseTransformPoint(racine.position + devant * (plan - Vector3.Dot(racine.position, devant))).z;
            float zAvant = bc.center.z - bc.size.z / 2f, zArriere = bc.center.z + bc.size.z / 2f;
            if (zPlan <= zAvant + 0.001f || zPlan >= zArriere) return; // déjà en retrait, ou plan incohérent : on ne touche pas
            bc.center = new Vector3(bc.center.x, bc.center.y, (zPlan + zArriere) / 2f);
            bc.size = new Vector3(bc.size.x, bc.size.y, zArriere - zPlan);
            journal.Add($"{racine.name} : collider reculé de {(zPlan - zAvant) * racine.lossyScale.z:F2} m derrière les façades");
        }

        private static DrawerController Interactif(Transform t, string id)
        {
            var go = t.gameObject;
            if (go.GetComponent<Collider>() == null) go.AddComponent<BoxCollider>(); // ajusté automatiquement au maillage
            var po = go.GetComponent<PersistentObject>() ?? go.AddComponent<PersistentObject>();
            po.SetId(id);
            if (go.GetComponent<InteractableHighlight>() == null) go.AddComponent<InteractableHighlight>();
            return go.GetComponent<DrawerController>() ?? go.AddComponent<DrawerController>();
        }

        private static Bounds Bornes(Transform t) => t.GetComponent<Renderer>().bounds;

        /// <summary>Hauteur du fond d'un tiroir sous un point : rayon vertical sur un collider temporaire du maillage.</summary>
        private static float Fond(Transform tiroir, Vector3 point, Bounds b)
        {
            var c = tiroir.gameObject.AddComponent<MeshCollider>();
            c.sharedMesh = tiroir.GetComponent<MeshFilter>().sharedMesh;
            Physics.SyncTransforms();
            float y = b.min.y + 0.02f;
            if (c.Raycast(new Ray(new Vector3(point.x, b.max.y - 0.005f, point.z), Vector3.down), out var hit, b.size.y + 0.1f)) y = hit.point.y;
            Object.DestroyImmediate(c);
            return y;
        }

        /// <summary>Distance dans le plan de la façade (on ignore la profondeur).</summary>
        private static float Distance2D(Vector3 a, Vector3 b, Transform racine)
        {
            Vector3 d = a - b;
            return (d - racine.forward * Vector3.Dot(d, racine.forward)).magnitude;
        }

        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    }
}
