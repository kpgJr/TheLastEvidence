using System.Linq;
using UnityEngine;

namespace LastEvidence.EditorTools
{
    public static partial class DecorScene
    {
        /// <summary>
        /// Fusionne un tiroir d'indice (objet du jeu en primitives, « drawer.xxx ») avec le vrai tiroir du meuble qui se trouve
        /// derrière lui. Le vrai tiroir devient l'enfant de la racine du tiroir d'indice : il s'ouvre avec lui, sous le même
        /// identifiant de sauvegarde. Les primitives sont masquées, la face cliquable couvre la façade du vrai tiroir, et le
        /// contenu (indice) est posé au fond du vrai tiroir, centré : il n'est plus superposé au meuble.
        /// </summary>
        internal static void FusionnerTiroirIndice(DrawerController indice, Transform vrai, string lieu)
        {
            var racine = indice.transform.parent;
            var contenu = racine.Find("Contents");
            var b = vrai.GetComponent<Renderer>().bounds;
            vrai.SetParent(racine, true);
            foreach (var r in racine.GetComponentsInChildren<Renderer>(true))
                if (!r.transform.IsChildOf(vrai) && (contenu == null || !r.transform.IsChildOf(contenu))) r.enabled = false;

            var bc = (BoxCollider)indice.GetComponent<Collider>();
            var it = indice.transform;
            var inv = new Vector3(1f / it.lossyScale.x, 1f / it.lossyScale.y, 1f / it.lossyScale.z);
            bc.center = it.InverseTransformPoint(new Vector3(b.center.x, b.center.y, b.min.z + 0.015f));
            bc.size = Abs(Vector3.Scale(new Vector3(b.size.x, b.size.y, 0.03f), inv));

            // Contenu : au fond du vrai tiroir (1,5 cm au-dessus de son point le plus bas), au milieu, derrière la façade.
            if (contenu != null)
                foreach (Transform objet in contenu)
                {
                    var rs = objet.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && r.GetComponent<TMPro.TMP_Text>() == null).ToArray();
                    if (rs.Length == 0) continue;
                    var bo = rs[0].bounds; foreach (var r in rs) bo.Encapsulate(r.bounds);
                    Vector3 cible = new Vector3(b.center.x, b.min.y + 0.015f + bo.extents.y, b.center.z + 0.02f);
                    objet.position += cible - bo.center;
                    foreach (var m in objet.GetComponentsInChildren<MonoBehaviour>(true).Where(m => m != null && m.GetType().GetInterfaces().Any(i => i.Name == "IInteractable")))
                    {
                        DeplacementsAutorises[m.name] = $"indice rangé au fond du vrai tiroir « {vrai.name} »";
                        ToleranceDeplacement[m.name] = 0.8f;
                    }
                }
            journal.Add($"{lieu} : tiroir « {vrai.name} » fusionné avec le tiroir d'indice « {racine.name} » (contenu posé au fond)");
        }
    }
}
