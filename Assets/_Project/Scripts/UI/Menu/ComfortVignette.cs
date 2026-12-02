using UnityEngine;
using UnityEngine.UI;

namespace LastEvidence
{
    /// <summary>
    /// Vignette de confort et fondu au noir, attachés à la caméra (fonctionne sur Quest, où le
    /// post-traitement est désactivé) : un canvas en espace monde 25 cm devant les yeux.
    /// La vignette assombrit la vision périphérique pendant un déplacement automatique
    /// (réduit le mal des transports en RV). Le fondu au noir couvre tout le champ de vision.
    /// </summary>
    public class ComfortVignette : MonoBehaviour
    {
        private Image vignette;
        private Image noir;

        public static ComfortVignette Creer(Camera cam)
        {
            var go = new GameObject("ComfortVignette", typeof(RectTransform));
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.25f);
            go.transform.localRotation = Quaternion.identity;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 1000;
            canvas.worldCamera = cam;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(2000, 2000);
            rt.localScale = Vector3.one * 0.0012f; // 2,4 m de large à 25 cm : couvre tout le champ de vision.

            var c = go.AddComponent<ComfortVignette>();
            c.vignette = c.Couche("Vignette", GraphiquesMenu.Vignette);
            c.noir = c.Couche("Noir", null);
            c.Regler(0f, 0f);
            return c;
        }

        private Image Couche(string nom, Sprite sprite)
        {
            var go = new GameObject(nom, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = Color.black;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return img;
        }

        /// <summary>Règle l'intensité de la vignette et du fondu au noir (0 = invisible, 1 = maximum).</summary>
        public void Regler(float intensiteVignette, float intensiteNoir)
        {
            vignette.color = new Color(0f, 0f, 0f, Mathf.Clamp01(intensiteVignette));
            noir.color = new Color(0f, 0f, 0f, Mathf.Clamp01(intensiteNoir));
            bool visible = intensiteVignette > 0.001f || intensiteNoir > 0.001f;
            if (vignette.enabled != visible) { vignette.enabled = visible; noir.enabled = visible; }
        }
    }
}
