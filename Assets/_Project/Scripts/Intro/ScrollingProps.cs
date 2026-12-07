using UnityEngine;

namespace LastEvidence
{
    /// <summary>
    /// Fait défiler le décor (lampadaires, marquage, immeubles) vers l'arrière pour simuler la conduite,
    /// sans déplacer le joueur (confortable en VR). Les enfants reviennent à l'avant une fois dépassés.
    /// </summary>
    public class ScrollingProps : MonoBehaviour
    {
        [SerializeField] private float speed = 25f;       // vitesse de la voiture, en mètres par seconde
        [SerializeField] private float minZ = -15f;       // en dessous de ce z (derrière la voiture), un objet est « dépassé »
        [SerializeField] private float loopLength = 125f; // longueur de la boucle de décor

        // Appelée par le générateur de scène (SceneFactory.Intro.cs) : ne pas changer sa signature.
        public void Configure(float metersPerSecond, float recycleZ, float length)
        {
            speed = metersPerSecond; minZ = recycleZ; loopLength = length;
        }

        private void Update()
        {
            float distance = speed * Time.deltaTime; //  Distance parcouru par la voiture pour une frame durant 0.15 s

            foreach(Transform child in transform)
            {
                Vector3 p = child.localPosition;
                p.z = p.z - distance;

                if(p.z < minZ)
                    p.z = p.z + loopLength;
                
                // Position de rafraichissement
                child.localPosition = p;
            }
        }
    }
}
