using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace CrazyRepair.Managers
{
    /// <summary>
    /// Reusable mobile UI screen & popup transition manager supporting
    /// Slide (left/right + reverse), Zoom (with subtle bounce), Pop & Bounce (elastic),
    /// and Fade transitions using RectTransform, CanvasGroup, and unscaled coroutines.
    /// Prevents concurrent transitions and blocks input while animating.
    /// </summary>
    public class ScreenTransitionManager : MonoBehaviour
    {
        public enum TransitionType
        {
            SlideLeft,
            SlideRight,
            Zoom,
            PopAndBounce,
            Fade
        }

        public static ScreenTransitionManager Instance { get; private set; }
        public bool IsTransitioning { get; private set; }

        private CanvasGroup inputShieldGroup;
        private TransitionType lastSlideDirection = TransitionType.SlideLeft;

        public static ScreenTransitionManager EnsureInstance(Transform canvasRoot = null)
        {
            if (Instance != null)
            {
                Instance.EnsureShieldParent(canvasRoot);
                return Instance;
            }

            GameObject go = new GameObject("ScreenTransitionManager");
            Instance = go.AddComponent<ScreenTransitionManager>();
            Instance.EnsureShieldParent(canvasRoot);
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void EnsureShieldParent(Transform canvasRoot)
        {
            if (canvasRoot == null)
            {
                Canvas c = FindAnyObjectByType<Canvas>();
                if (c != null) canvasRoot = c.transform;
            }
            if (canvasRoot == null) return;

            if (inputShieldGroup == null)
            {
                GameObject shieldGo = new GameObject("TransitionInputShield", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
                shieldGo.transform.SetParent(canvasRoot, false);
                RectTransform rt = shieldGo.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;

                Image img = shieldGo.GetComponent<Image>();
                img.color = new Color(0f, 0f, 0f, 0f);
                img.raycastTarget = true;

                inputShieldGroup = shieldGo.GetComponent<CanvasGroup>();
                inputShieldGroup.alpha = 0f;
                inputShieldGroup.blocksRaycasts = false;
                shieldGo.SetActive(false);
            }
            else if (inputShieldGroup.transform.parent != canvasRoot)
            {
                inputShieldGroup.transform.SetParent(canvasRoot, false);
            }
        }

        public void TransitionScreens(
            GameObject fromScreen,
            GameObject toScreen,
            TransitionType type,
            float customDuration = -1f,
            Action onComplete = null)
        {
            if (IsTransitioning || toScreen == null) return;
            if (fromScreen == toScreen && toScreen.activeSelf) return;

            if (type == TransitionType.SlideLeft || type == TransitionType.SlideRight)
            {
                lastSlideDirection = type;
            }

            StartCoroutine(RunScreenTransition(fromScreen, toScreen, type, customDuration, onComplete));
        }

        public void ReverseLastSlide(GameObject fromScreen, GameObject toScreen, float customDuration = -1f, Action onComplete = null)
        {
            TransitionType reverse = lastSlideDirection == TransitionType.SlideLeft
                ? TransitionType.SlideRight
                : TransitionType.SlideLeft;
            TransitionScreens(fromScreen, toScreen, reverse, customDuration, onComplete);
        }

        public void ShowPopup(
            GameObject overlayRoot,
            GameObject cardRoot,
            TransitionType type = TransitionType.PopAndBounce,
            float customDuration = -1f,
            Action onComplete = null)
        {
            if (IsTransitioning || overlayRoot == null) return;
            GameObject target = cardRoot != null ? cardRoot : overlayRoot;
            StartCoroutine(RunPopupIn(overlayRoot, target, type, customDuration, onComplete));
        }

        public void HidePopup(
            GameObject overlayRoot,
            GameObject cardRoot,
            float duration = 0.20f,
            Action onComplete = null)
        {
            if (IsTransitioning || overlayRoot == null || !overlayRoot.activeSelf) return;
            GameObject target = cardRoot != null ? cardRoot : overlayRoot;
            StartCoroutine(RunPopupOut(overlayRoot, target, duration, onComplete));
        }

        private IEnumerator RunScreenTransition(
            GameObject fromScreen,
            GameObject toScreen,
            TransitionType type,
            float customDuration,
            Action onComplete)
        {
            IsTransitioning = true;
            SetInputLocked(true);

            RectTransform fromRt = fromScreen != null ? fromScreen.GetComponent<RectTransform>() : null;
            RectTransform toRt = toScreen.GetComponent<RectTransform>();
            CanvasGroup fromCg = EnsureCanvasGroup(fromScreen);
            CanvasGroup toCg = EnsureCanvasGroup(toScreen);

            Vector2 fromRestPos = fromRt != null ? fromRt.anchoredPosition : Vector2.zero;
            Vector2 toRestPos = toRt != null ? toRt.anchoredPosition : Vector2.zero;
            float slideWidth = ResolveSlideWidth(toRt);

            toScreen.SetActive(true);

            float duration = customDuration > 0f ? customDuration : GetDefaultDuration(type);

            if (type == TransitionType.SlideLeft || type == TransitionType.SlideRight)
            {
                float dir = type == TransitionType.SlideLeft ? 1f : -1f;
                Vector2 fromTargetPos = fromRestPos + new Vector2(-dir * slideWidth, 0f);
                Vector2 toStartPos = toRestPos + new Vector2(dir * slideWidth, 0f);

                if (toRt != null) toRt.anchoredPosition = toStartPos;
                if (toCg != null) toCg.alpha = 1f;
                if (fromCg != null) fromCg.alpha = 1f;

                float t = 0f;
                while (t < duration)
                {
                    t += Time.unscaledDeltaTime;
                    float u = EaseInOutCubic(Mathf.Clamp01(t / duration));
                    if (fromRt != null) fromRt.anchoredPosition = Vector2.LerpUnclamped(fromRestPos, fromTargetPos, u);
                    if (toRt != null) toRt.anchoredPosition = Vector2.LerpUnclamped(toStartPos, toRestPos, u);
                    yield return null;
                }
            }
            else if (type == TransitionType.Zoom)
            {
                if (toRt != null) toRt.localScale = Vector3.one * 0.9f;
                if (toCg != null) toCg.alpha = 0f;

                float t = 0f;
                while (t < duration)
                {
                    t += Time.unscaledDeltaTime;
                    float p = Mathf.Clamp01(t / duration);
                    float outEase = EaseOutCubic(p);
                    float inBounce = EaseOutBackSubtle(p);

                    if (fromRt != null) fromRt.localScale = Vector3.one * Mathf.Lerp(1f, 0.92f, outEase);
                    if (fromCg != null) fromCg.alpha = 1f - outEase;

                    if (toRt != null) toRt.localScale = Vector3.one * Mathf.LerpUnclamped(0.9f, 1f, inBounce);
                    if (toCg != null) toCg.alpha = Mathf.Clamp01(p * 1.4f);
                    yield return null;
                }
            }
            else if (type == TransitionType.PopAndBounce)
            {
                if (toRt != null) toRt.localScale = Vector3.one * 0.8f;
                if (toCg != null) toCg.alpha = 0f;

                float t = 0f;
                while (t < duration)
                {
                    t += Time.unscaledDeltaTime;
                    float p = Mathf.Clamp01(t / duration);
                    float elastic = EaseOutElasticSubtle(p);

                    if (fromCg != null) fromCg.alpha = 1f - EaseOutCubic(p);
                    if (toRt != null) toRt.localScale = Vector3.one * Mathf.LerpUnclamped(0.8f, 1f, elastic);
                    if (toCg != null) toCg.alpha = Mathf.Clamp01(p * 1.8f);
                    yield return null;
                }
            }
            else // Fade
            {
                if (toCg != null) toCg.alpha = 0f;
                float t = 0f;
                while (t < duration)
                {
                    t += Time.unscaledDeltaTime;
                    float u = EaseInOutCubic(Mathf.Clamp01(t / duration));
                    if (fromCg != null) fromCg.alpha = 1f - u;
                    if (toCg != null) toCg.alpha = u;
                    yield return null;
                }
            }

            // Reset outgoing & incoming transforms cleanly so repeated transitions never drift
            if (fromScreen != null && fromScreen != toScreen)
            {
                if (fromRt != null)
                {
                    fromRt.anchoredPosition = fromRestPos;
                    fromRt.localScale = Vector3.one;
                }
                if (fromCg != null) fromCg.alpha = 1f;
                fromScreen.SetActive(false);
            }

            if (toRt != null)
            {
                toRt.anchoredPosition = toRestPos;
                toRt.localScale = Vector3.one;
            }
            if (toCg != null) toCg.alpha = 1f;

            SetInputLocked(false);
            IsTransitioning = false;
            onComplete?.Invoke();
        }

        private IEnumerator RunPopupIn(
            GameObject overlayRoot,
            GameObject cardRoot,
            TransitionType type,
            float customDuration,
            Action onComplete)
        {
            IsTransitioning = true;
            SetInputLocked(true);

            CanvasGroup overlayCg = EnsureCanvasGroup(overlayRoot);
            CanvasGroup cardCg = EnsureCanvasGroup(cardRoot);
            RectTransform cardRt = cardRoot.GetComponent<RectTransform>();

            float startScale = type == TransitionType.PopAndBounce ? 0.80f : 0.90f;
            float duration = customDuration > 0f
                ? customDuration
                : (type == TransitionType.PopAndBounce ? 0.25f : 0.35f);

            overlayRoot.SetActive(true);
            if (overlayCg != null) overlayCg.alpha = 0f;
            if (cardCg != null && cardCg != overlayCg) cardCg.alpha = 0f;
            if (cardRt != null) cardRt.localScale = Vector3.one * startScale;

            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / duration);
                float alphaEase = EaseOutCubic(p);
                float scaleEase = type == TransitionType.PopAndBounce
                    ? EaseOutElasticSubtle(p)
                    : EaseOutBackSubtle(p);

                if (overlayCg != null) overlayCg.alpha = alphaEase;
                if (cardCg != null && cardCg != overlayCg) cardCg.alpha = Mathf.Clamp01(p * 1.6f);
                if (cardRt != null) cardRt.localScale = Vector3.one * Mathf.LerpUnclamped(startScale, 1f, scaleEase);
                yield return null;
            }

            if (overlayCg != null) overlayCg.alpha = 1f;
            if (cardCg != null) cardCg.alpha = 1f;
            if (cardRt != null) cardRt.localScale = Vector3.one;

            SetInputLocked(false);
            IsTransitioning = false;
            onComplete?.Invoke();
        }

        private IEnumerator RunPopupOut(
            GameObject overlayRoot,
            GameObject cardRoot,
            float duration,
            Action onComplete)
        {
            IsTransitioning = true;
            SetInputLocked(true);

            CanvasGroup overlayCg = EnsureCanvasGroup(overlayRoot);
            RectTransform cardRt = cardRoot.GetComponent<RectTransform>();

            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / duration);
                float ease = EaseInCubic(p);

                if (overlayCg != null) overlayCg.alpha = 1f - ease;
                if (cardRt != null) cardRt.localScale = Vector3.one * Mathf.Lerp(1f, 0.88f, ease);
                yield return null;
            }

            if (cardRt != null) cardRt.localScale = Vector3.one;
            if (overlayCg != null) overlayCg.alpha = 1f;
            overlayRoot.SetActive(false);

            SetInputLocked(false);
            IsTransitioning = false;
            onComplete?.Invoke();
        }

        private void SetInputLocked(bool locked)
        {
            if (inputShieldGroup == null) return;
            inputShieldGroup.gameObject.SetActive(locked);
            inputShieldGroup.blocksRaycasts = locked;
            if (locked) inputShieldGroup.transform.SetAsLastSibling();
        }

        private static CanvasGroup EnsureCanvasGroup(GameObject go)
        {
            if (go == null) return null;
            CanvasGroup cg = go.GetComponent<CanvasGroup>();
            if (cg == null) cg = go.AddComponent<CanvasGroup>();
            return cg;
        }

        private static float ResolveSlideWidth(RectTransform rt)
        {
            if (rt != null)
            {
                Canvas parentCanvas = rt.GetComponentInParent<Canvas>();
                if (parentCanvas != null)
                {
                    RectTransform canvasRt = parentCanvas.GetComponent<RectTransform>();
                    if (canvasRt != null && canvasRt.rect.width > 100f)
                        return canvasRt.rect.width;
                }
            }
            return 1080f;
        }

        private static float GetDefaultDuration(TransitionType type)
        {
            switch (type)
            {
                case TransitionType.SlideLeft:
                case TransitionType.SlideRight:
                    return 0.30f;
                case TransitionType.Zoom:
                    return 0.35f;
                case TransitionType.PopAndBounce:
                    return 0.25f;
                default:
                    return 0.20f;
            }
        }

        public static float EaseInOutCubic(float t)
        {
            return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
        }

        public static float EaseOutCubic(float t)
        {
            return 1f - Mathf.Pow(1f - t, 3f);
        }

        public static float EaseInCubic(float t)
        {
            return t * t * t;
        }

        public static float EaseOutBackSubtle(float t)
        {
            const float c1 = 1.25f;
            const float c3 = c1 + 1f;
            float x = t - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }

        public static float EaseOutElasticSubtle(float t)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            const float c4 = (2f * Mathf.PI) / 2.6f;
            return Mathf.Pow(2f, -9f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
        }
    }
}
