using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CrazyRepair.UI
{
    /// <summary>
    /// Soft, responsive cartoon speech-bubble hint for guiding first-time players
    /// without blocking 3D touch/drag interactions.
    /// </summary>
    public class SpeechBubbleHintUI : MonoBehaviour
    {
        [SerializeField] private RectTransform bubbleRect;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private Image iconImage;
        [SerializeField] private TextMeshProUGUI messageText;
        [SerializeField] private Camera worldCamera;

        private RectTransform parentRect;
        private Canvas parentCanvas;
        private Transform trackedTarget;
        private string currentMessage;

        private bool isShowing;
        private float animTimer;
        private const float PopInDuration = 0.25f;
        private const float FadeOutDuration = 0.20f;
        private float fadeTimer;
        private bool isFadingOut;
        private Vector2 smoothedAnchorPos;
        private bool hasSmoothedPos;

        public bool IsShowing => isShowing;

        public void Configure(
            RectTransform bubble,
            CanvasGroup group,
            Image icon,
            TextMeshProUGUI message,
            Camera cam = null)
        {
            bubbleRect = bubble;
            canvasGroup = group;
            iconImage = icon;
            messageText = message;
            worldCamera = cam;
            CacheParent();
            if (canvasGroup != null) canvasGroup.alpha = 0f;
            if (bubbleRect != null) bubbleRect.localScale = Vector3.one * 0.85f;
        }

        private void Awake()
        {
            CacheParent();
            if (canvasGroup != null) canvasGroup.alpha = 0f;
            isShowing = false;
            isFadingOut = false;
        }

        private void CacheParent()
        {
            if (bubbleRect == null) bubbleRect = GetComponent<RectTransform>();
            if (bubbleRect != null && bubbleRect.parent != null)
                parentRect = bubbleRect.parent as RectTransform;
            parentCanvas = GetComponentInParent<Canvas>();
        }

        /// <summary>
        /// Displays the speech bubble with a soft pop-in animation and optional world-space target tracking.
        /// </summary>
        public void ShowHint(string message, Sprite icon = null, Transform worldTarget = null)
        {
            if (string.IsNullOrEmpty(message))
            {
                HideHint();
                return;
            }

            if (isShowing && !isFadingOut && currentMessage == message && trackedTarget == worldTarget)
                return;

            currentMessage = message;
            trackedTarget = worldTarget;
            isShowing = true;
            isFadingOut = false;
            animTimer = 0f;

            if (messageText != null)
            {
                messageText.text = message;
                messageText.alignment = (icon == null) ? TextAlignmentOptions.Center : TextAlignmentOptions.Left;
                messageText.margin = Vector4.zero;
                messageText.fontSizeMax = 22f;
                var le = messageText.GetComponent<LayoutElement>();
                if (le == null) le = messageText.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = 290f;
                le.minWidth = 140f;
                le.flexibleWidth = 0f;
            }
            if (iconImage != null)
            {
                iconImage.sprite = icon;
                iconImage.preserveAspect = true;
                var iconLe = iconImage.GetComponent<LayoutElement>();
                if (iconLe == null) iconLe = iconImage.gameObject.AddComponent<LayoutElement>();
                iconLe.preferredWidth = 44f;
                iconLe.preferredHeight = 44f;
                iconLe.minWidth = 36f;
                iconLe.minHeight = 36f;
                iconLe.flexibleWidth = 0f;
                iconLe.flexibleHeight = 0f;
                iconImage.gameObject.SetActive(icon != null);
            }

            if (bubbleRect != null)
            {
                var hlg = bubbleRect.GetComponent<HorizontalLayoutGroup>();
                if (hlg != null)
                {
                    hlg.padding = new RectOffset(62, 62, 22, 28);
                    hlg.childControlWidth = true;
                    hlg.childControlHeight = true;
                }
            }

            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (bubbleRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(bubbleRect);
            UpdateBubblePosition(immediate: true);
        }

        /// <summary>
        /// Smoothly fades out and hides the speech bubble.
        /// </summary>
        public void HideHint()
        {
            if (!isShowing || isFadingOut) return;
            isFadingOut = true;
            fadeTimer = 0f;
            currentMessage = null;
            trackedTarget = null;
        }

        private void LateUpdate()
        {
            if (!isShowing && !isFadingOut) return;

            if (isFadingOut)
            {
                fadeTimer += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(fadeTimer / FadeOutDuration);
                if (canvasGroup != null) canvasGroup.alpha = 1f - p;
                if (bubbleRect != null) bubbleRect.localScale = Vector3.one * Mathf.Lerp(1f, 0.92f, p);
                if (p >= 1f)
                {
                    isShowing = false;
                    isFadingOut = false;
                    hasSmoothedPos = false;
                    if (canvasGroup != null) canvasGroup.alpha = 0f;
                }
                return;
            }

            animTimer = Mathf.Min(PopInDuration, animTimer + Time.unscaledDeltaTime);
            float t = Mathf.Clamp01(animTimer / PopInDuration);
            float easeOutBack = EaseOutBack(t);

            if (canvasGroup != null) canvasGroup.alpha = Mathf.Clamp01(t * 1.35f);
            if (bubbleRect != null) bubbleRect.localScale = Vector3.one * Mathf.LerpUnclamped(0.85f, 1f, easeOutBack);

            UpdateBubblePosition(immediate: false);
        }

        private void UpdateBubblePosition(bool immediate)
        {
            if (bubbleRect == null || parentRect == null) return;

            // Compute half-size before positioning so left-pointing tail aligns accurately with the target
            float halfW = Mathf.Max(140f, bubbleRect.rect.width * 0.5f);
            float halfH = Mathf.Max(55f, bubbleRect.rect.height * 0.5f);

            Vector2 desiredPos = new Vector2(0f, parentRect.rect.height * 0.24f);
            if (trackedTarget != null)
            {
                Camera cam = worldCamera != null ? worldCamera : Camera.main;
                if (cam != null)
                {
                    Vector3 worldPoint = GetTargetVisualCenter(trackedTarget);
                    Vector3 screenPt = cam.WorldToScreenPoint(worldPoint);
                    if (screenPt.z > 0f)
                    {
                        Camera uiCam = parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                            ? parentCanvas.worldCamera
                            : null;
                        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, screenPt, uiCam, out Vector2 localPt))
                        {
                            // Place bubble directly beside target so the left-pointing tail aims right at its center
                            desiredPos = localPt + new Vector2(halfW + 34f, 0f);
                        }
                    }
                }
            }

            // Clamp inside safe responsive viewport bounds
            float minX = parentRect.rect.xMin + halfW + 28f;
            float maxX = parentRect.rect.xMax - halfW - 28f;
            float minY = parentRect.rect.yMin + parentRect.rect.height * 0.19f + halfH;
            float maxY = parentRect.rect.yMax - parentRect.rect.height * 0.18f - halfH;

            if (minX <= maxX) desiredPos.x = Mathf.Clamp(desiredPos.x, minX, maxX);
            else desiredPos.x = 0f;
            if (minY <= maxY) desiredPos.y = Mathf.Clamp(desiredPos.y, minY, maxY);

            // Soft idle float
            float floatY = Mathf.Sin(Time.unscaledTime * 2.4f) * 5f;
            Vector2 targetWithFloat = desiredPos + new Vector2(0f, floatY);

            if (immediate || !hasSmoothedPos)
            {
                smoothedAnchorPos = targetWithFloat;
                hasSmoothedPos = true;
            }
            else
            {
                smoothedAnchorPos = Vector2.Lerp(smoothedAnchorPos, targetWithFloat, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            }

            bubbleRect.anchoredPosition = smoothedAnchorPos;
        }

        private static Vector3 GetTargetVisualCenter(Transform target)
        {
            if (target == null) return Vector3.zero;
            Collider col = target.GetComponent<Collider>();
            if (col != null) return col.bounds.center;
            Renderer ren = target.GetComponent<Renderer>();
            if (ren != null) return ren.bounds.center;
            return target.position;
        }

        private static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float xm1 = x - 1f;
            return 1f + c3 * xm1 * xm1 * xm1 + c1 * xm1 * xm1;
        }
    }
}
