using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastEvidence
{
    /// <summary>
    /// Couche visuelle de l'introduction, identique sur PC et sur Meta Quest :
    ///  - fondu au noir (canvas plein écran sur PC, plaque collée à la caméra en VR) ;
    ///  - bandes noires de cinéma (PC uniquement : en VR elles masqueraient le champ de vision) ;
    ///  - cartons-titres, sous-titres, objectif courant, indication d'interaction et indication « passer ».
    /// Les textes sont placés sur le canvas HUD de UIRoot (attaché à la tête en VR, à distance lisible).
    /// </summary>
    public class CinematicOverlay : MonoBehaviour
    {
        private const float LetterboxHeight = 130f;

        private CanvasGroup fade;
        private RectTransform letterTop, letterBottom;
        private CanvasGroup titleGroup;
        private TextMeshProUGUI titleText, titleSubText;
        private CanvasGroup subtitleGroup;
        private TextMeshProUGUI subtitleText;
        private GameObject objectiveBox;
        private TextMeshProUGUI objectiveText;
        private TextMeshProUGUI promptText;
        private Image crosshair;
        private float letterboxValue, letterboxTarget;
        private bool interactive;
        private Coroutine titleRoutine;

        public float FadeAlpha => fade != null ? fade.alpha : 0f;

        public static CinematicOverlay Create(Camera cam)
        {
            var go = new GameObject("CinematicOverlay");
            var overlay = go.AddComponent<CinematicOverlay>();
            overlay.Build(cam);
            return overlay;
        }

        private void Build(Camera cam)
        {
            bool vr = PlatformMode.IsVR;

            // --- Fondu au noir (sous le HUD : les cartons-titres restent lisibles sur le noir).
            var fadeGo = new GameObject("FadeCanvas", typeof(RectTransform));
            fadeGo.layer = LayerMask.NameToLayer("UI");
            var canvas = fadeGo.AddComponent<Canvas>();
            canvas.sortingOrder = 5;
            if (vr && cam != null)
            {
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = cam;
                fadeGo.transform.SetParent(cam.transform, false);
                fadeGo.transform.localPosition = new Vector3(0, 0, 0.1f);
                fadeGo.transform.localRotation = Quaternion.identity;
                ((RectTransform)fadeGo.transform).sizeDelta = new Vector2(1000, 1000);
                fadeGo.transform.localScale = Vector3.one * 0.0008f;
            }
            else
            {
                fadeGo.transform.SetParent(transform, false);
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            var black = UIFactory.CreateImage("Black", fadeGo.transform, Color.black);
            black.raycastTarget = false;
            black.rectTransform.Stretch();
            fade = fadeGo.AddComponent<CanvasGroup>();
            fade.blocksRaycasts = false;
            fade.interactable = false;
            fade.alpha = 1f;

            if (UIRoot.Instance == null) return;
            var root = UIFactory.CreateRect("Cinematic", UIRoot.Instance.HudRoot).Stretch();

            // --- Bandes noires (PC).
            if (!vr)
            {
                letterTop = Bar(root, "LetterboxTop", 1f);
                letterBottom = Bar(root, "LetterboxBottom", 0f);
            }

            // --- Carton-titre.
            var titleRect = UIFactory.CreateRect("Title", root).Anchor(0.1f, 0.4f, 0.9f, 0.68f);
            titleGroup = titleRect.gameObject.AddComponent<CanvasGroup>();
            titleGroup.alpha = 0f;
            titleText = UIFactory.CreateText(titleRect, "", vr ? 62 : 70, TextAlignmentOptions.Bottom, UIStyle.Amber);
            titleText.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
            titleText.characterSpacing = 12f;
            titleText.rectTransform.Anchor(0, 0.45f, 1, 1);
            titleSubText = UIFactory.CreateText(titleRect, "", vr ? 32 : 34, TextAlignmentOptions.Top, UIStyle.OldBeige);
            titleSubText.fontStyle = FontStyles.Italic;
            titleSubText.rectTransform.Anchor(0, 0, 1, 0.42f);

            // --- Sous-titres.
            var subRect = UIFactory.CreateRect("Subtitles", root).Anchor(0.1f, vr ? 0.17f : 0.03f, 0.9f, vr ? 0.36f : 0.2f);
            subtitleGroup = subRect.gameObject.AddComponent<CanvasGroup>();
            subtitleGroup.alpha = 0f;
            var subBg = UIFactory.CreateImage("Background", subRect, new Color(0, 0, 0, vr ? 0.55f : 0.35f));
            subBg.raycastTarget = false;
            subBg.rectTransform.Stretch();
            subtitleText = UIFactory.CreateText(subRect, "", vr ? 34 : 33, TextAlignmentOptions.Center);
            subtitleText.rectTransform.Stretch(24, 8, 24, 8);
            subtitleText.outlineWidth = 0.15f;
            subtitleText.outlineColor = Color.black;

            // --- Objectif courant.
            var objBg = UIFactory.CreateImage("Objective", root, new Color(0, 0, 0, 0.5f));
            objBg.raycastTarget = false;
            objBg.rectTransform.Anchor(vr ? 0.2f : 0.01f, vr ? 0.8f : 0.9f, vr ? 0.8f : 0.42f, vr ? 0.9f : 0.985f);
            objectiveText = UIFactory.CreateText(objBg.transform, "", vr ? 28 : 24, TextAlignmentOptions.MidlineLeft);
            objectiveText.rectTransform.Stretch(16, 4, 16, 4);
            objectiveBox = objBg.gameObject;
            objectiveBox.SetActive(false);

            // --- Indication d'interaction et réticule.
            promptText = UIFactory.CreateText(root, "", vr ? 34 : 28, TextAlignmentOptions.Center);
            promptText.rectTransform.Anchor(0.25f, vr ? 0.4f : 0.36f, 0.75f, vr ? 0.5f : 0.46f);
            promptText.outlineWidth = 0.2f;
            promptText.outlineColor = Color.black;
            if (!vr)
            {
                crosshair = UIFactory.CreateImage("Crosshair", root, new Color(1, 1, 1, 0.55f));
                crosshair.raycastTarget = false;
                crosshair.rectTransform.anchorMin = crosshair.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                crosshair.rectTransform.sizeDelta = new Vector2(6, 6);
                crosshair.enabled = false;
            }

            // --- Passer l'introduction.
            string skipKey = vr ? "B" : GameInput.GetKeyboardDisplay(GameInput.Pause);
            var skip = UIFactory.CreateText(root, $"{skipKey} - Passer l'introduction", vr ? 22 : 20,
                vr ? TextAlignmentOptions.Center : TextAlignmentOptions.BottomRight, UIStyle.TextMuted);
            skip.rectTransform.Anchor(vr ? 0.3f : 0.7f, vr ? 0.1f : 0.205f, vr ? 0.7f : 0.99f, vr ? 0.16f : 0.25f);
            skip.fontStyle = FontStyles.Italic;
        }

        private static RectTransform Bar(RectTransform parent, string name, float anchorY)
        {
            var img = UIFactory.CreateImage(name, parent, Color.black);
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0, anchorY);
            rt.anchorMax = new Vector2(1, anchorY);
            rt.pivot = new Vector2(0.5f, anchorY);
            rt.sizeDelta = new Vector2(0, 0);
            return rt;
        }

        private void OnEnable() => GameEvents.InteractionPromptChanged += OnPrompt;
        private void OnDisable() => GameEvents.InteractionPromptChanged -= OnPrompt;

        private void OnPrompt(string prompt)
        {
            if (promptText != null) promptText.text = interactive ? prompt ?? string.Empty : string.Empty;
        }

        private void Update()
        {
            letterboxValue = Mathf.MoveTowards(letterboxValue, letterboxTarget, Time.unscaledDeltaTime * 0.8f);
            float h = Mathf.SmoothStep(0, LetterboxHeight, letterboxValue);
            if (letterTop != null) letterTop.sizeDelta = new Vector2(0, h);
            if (letterBottom != null) letterBottom.sizeDelta = new Vector2(0, h);
            if (crosshair != null)
                crosshair.enabled = interactive && (GameManager.Instance == null || GameManager.Instance.IsGameplayActive);
        }

        /// <summary>
        /// Moment cinématique (bandes noires, pas d'indication) ou moment interactif (réticule, indications).
        /// </summary>
        public void SetInteractive(bool on)
        {
            interactive = on;
            letterboxTarget = on ? 0f : 1f;
            if (!on && promptText != null) promptText.text = string.Empty;
        }

        public IEnumerator FadeTo(float alpha, float duration)
        {
            float start = fade.alpha;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                fade.alpha = Mathf.Lerp(start, alpha, Mathf.SmoothStep(0, 1, t / duration));
                yield return null;
            }
            fade.alpha = alpha;
        }

        public void SetBlack(float alpha) => fade.alpha = alpha;

        public void ShowTitle(string title, string subtitle, float fadeDuration = 1.2f)
        {
            if (titleGroup == null) return;
            titleText.text = title ?? string.Empty;
            titleSubText.text = subtitle ?? string.Empty;
            if (titleRoutine != null) StopCoroutine(titleRoutine);
            titleRoutine = StartCoroutine(FadeGroup(titleGroup, 1f, fadeDuration));
        }

        public void HideTitle(float fadeDuration = 1f)
        {
            if (titleGroup == null) return;
            if (titleRoutine != null) StopCoroutine(titleRoutine);
            titleRoutine = StartCoroutine(FadeGroup(titleGroup, 0f, fadeDuration));
        }

        public void ShowSubtitle(IntroLine line)
        {
            if (subtitleText == null) return;
            string label = IntroScript.SpeakerLabel(line.Speaker);
            string text = line.Speaker == IntroSpeaker.VoiceOver ? $"<i>{line.Text}</i>" : line.Text;
            if (line.IsRadio) text = $"<color=#C4B49A>« {line.Text} »</color>";
            subtitleText.text = string.IsNullOrEmpty(label)
                ? text
                : $"<color=#D49A52><b>{label}</b></color>\n{text}";
            subtitleGroup.alpha = 1f;
        }

        public void HideSubtitle()
        {
            if (subtitleGroup != null) subtitleGroup.alpha = 0f;
        }

        public void SetObjective(string objective)
        {
            if (objectiveBox == null) return;
            bool show = !string.IsNullOrEmpty(objective);
            objectiveBox.SetActive(show);
            if (show) objectiveText.text = $"<color=#D49A52>Objectif :</color> {objective}";
        }

        private static IEnumerator FadeGroup(CanvasGroup group, float target, float duration)
        {
            float start = group.alpha;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(start, target, t / duration);
                yield return null;
            }
            group.alpha = target;
        }
    }
}
