using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrazyRepair.Managers
{
    /// <summary>
    /// Seamless live-snapshot cross-scene transition manager (SlideLeft, SlideRight, ZoomIn, ZoomOut, Fade).
    /// Uses zero colored curtains or loading gear icons; waits for incoming scene readiness and at least
    /// one rendered frame before animating, and cleans up all temporary textures safely.
    /// </summary>
    public class SceneTransitionManager : MonoBehaviour
    {
        public enum SceneTransitionMode
        {
            SlideLeft,
            SlideRight,
            ZoomIn,
            ZoomOut,
            Fade
        }

        public static SceneTransitionManager Instance { get; private set; }
        public bool IsTransitioning => isTransitioning;

        private Canvas ownCanvas;
        private RawImage snapshotImage;
        private RectTransform snapshotRect;
        private Image inputBlocker;
        private Texture2D activeSnapshotTex;
        private SceneTransitionRoot activeIncomingRoot;
        private bool isTransitioning;

        public static SceneTransitionManager EnsureInstance(Sprite unusedIcon = null)
        {
            if (Instance != null)
                return Instance;

            GameObject go = new GameObject("SceneTransitionManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<SceneTransitionManager>();
            if (Instance.ownCanvas == null)
                Instance.BuildOverlayUI();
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
            DontDestroyOnLoad(gameObject);
            if (ownCanvas == null) BuildOverlayUI();
        }

        private void OnDestroy()
        {
            CleanupTransitionResources();
            if (Instance == this) Instance = null;
        }

        private void BuildOverlayUI()
        {
            if (ownCanvas != null) return;

            ownCanvas = GetComponent<Canvas>();
            if (ownCanvas == null) ownCanvas = gameObject.AddComponent<Canvas>();
            ownCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            ownCanvas.sortingOrder = 999;
            ownCanvas.enabled = false;

            CanvasScaler scaler = GetComponent<CanvasScaler>();
            if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

            if (GetComponent<GraphicRaycaster>() == null)
                gameObject.AddComponent<GraphicRaycaster>();

            GameObject blockerGo = new GameObject("TransitionInputBlocker", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            blockerGo.transform.SetParent(transform, false);
            StretchFull(blockerGo.GetComponent<RectTransform>());
            inputBlocker = blockerGo.GetComponent<Image>();
            inputBlocker.color = new Color(0f, 0f, 0f, 0f);
            inputBlocker.raycastTarget = false;

            GameObject snapGo = new GameObject("OutgoingSnapshot", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            snapGo.transform.SetParent(transform, false);
            snapshotRect = snapGo.GetComponent<RectTransform>();
            StretchFull(snapshotRect);
            snapshotImage = snapGo.GetComponent<RawImage>();
            snapshotImage.raycastTarget = false;
            snapshotImage.enabled = false;
        }

        public void TransitionToScene(string sceneName, Sprite unusedIcon = null)
        {
            TransitionToScene(sceneName, SceneTransitionMode.SlideLeft, unusedIcon);
        }

        public void TransitionToScene(string sceneName, SceneTransitionMode mode, Sprite unusedIcon = null)
        {
            if (ownCanvas == null) BuildOverlayUI();
            if (isTransitioning) return;

            if (string.IsNullOrEmpty(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError("[SceneTransitionManager] Cannot load invalid or unlisted scene: " + sceneName);
                return;
            }

            StartCoroutine(TransitionRoutine(sceneName, mode));
        }

        private IEnumerator TransitionRoutine(string sceneName, SceneTransitionMode mode)
        {
            isTransitioning = true;
            if (inputBlocker != null) inputBlocker.raycastTarget = true;

            // Ensure existing overlay is hidden before capturing so we never capture an old overlay
            if (ownCanvas != null) ownCanvas.enabled = false;

            yield return new WaitForEndOfFrame();

            try
            {
                int w = Screen.width;
                int h = Screen.height;
                if (w > 0 && h > 0)
                {
                    Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                    tex.Apply(false, false);

                    if (IsBlankWhiteTexture(tex))
                    {
                        Destroy(tex);
                        activeSnapshotTex = null;
                    }
                    else
                    {
                        activeSnapshotTex = tex;
                    }
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[SceneTransitionManager] Snapshot capture fallback: " + ex.Message);
                activeSnapshotTex = null;
            }

            bool hasSnapshot = activeSnapshotTex != null && snapshotImage != null;
            if (ownCanvas != null) ownCanvas.enabled = true;
            if (snapshotRect != null)
            {
                snapshotRect.anchoredPosition = Vector2.zero;
                snapshotRect.localScale = Vector3.one;
            }
            if (snapshotImage != null)
            {
                snapshotImage.texture = activeSnapshotTex;
                snapshotImage.color = Color.white;
                snapshotImage.enabled = hasSnapshot;
            }

            // Start async loading while keeping outgoing snapshot visible on top
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
            if (op == null)
            {
                Debug.LogError("[SceneTransitionManager] LoadSceneAsync returned null for: " + sceneName);
                CleanupTransitionResources();
                yield break;
            }

            while (!op.isDone)
            {
                yield return null;
            }

            // Wait for incoming scene initialization + at least one completed render frame
            yield return null;
            Canvas.ForceUpdateCanvases();

            activeIncomingRoot = FindAnyObjectByType<SceneTransitionRoot>();
            if (activeIncomingRoot != null) activeIncomingRoot.CaptureRestState();

            yield return new WaitForEndOfFrame();

            // Perform smooth cross-transition once incoming scene is ready
            float snapshotWidth = ownCanvas != null ? ownCanvas.GetComponent<RectTransform>().rect.width : Screen.width;
            if (snapshotWidth < 100f) snapshotWidth = Screen.width;
            float incomingWidth = activeIncomingRoot != null ? activeIncomingRoot.ReferenceWidth : 1080f;

            float duration = GetModeDuration(mode);

            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / duration);

                try
                {
                    ApplyFrame(mode, p, snapshotWidth, incomingWidth, hasSnapshot);
                }
                catch (System.Exception ex)
                {
                    Debug.LogError("[SceneTransitionManager] Animation error: " + ex.Message);
                    break;
                }

                yield return null;
            }

            CleanupTransitionResources();
        }

        private static bool IsBlankWhiteTexture(Texture2D tex)
        {
            if (tex == null || tex.width < 4 || tex.height < 4) return true;
            int w = tex.width;
            int h = tex.height;
            Color[] samples =
            {
                tex.GetPixel(w / 2, h / 2),
                tex.GetPixel(4, 4),
                tex.GetPixel(w - 5, 4),
                tex.GetPixel(4, h - 5),
                tex.GetPixel(w - 5, h - 5)
            };
            for (int i = 0; i < samples.Length; i++)
            {
                if (samples[i].r < 0.98f || samples[i].g < 0.98f || samples[i].b < 0.98f)
                    return false;
            }
            return true;
        }

        private void ApplyFrame(SceneTransitionMode mode, float p, float snapshotWidth, float incomingWidth, bool hasSnapshot)
        {
            if (mode == SceneTransitionMode.SlideLeft || mode == SceneTransitionMode.SlideRight)
            {
                float dir = mode == SceneTransitionMode.SlideLeft ? 1f : -1f;
                float ease = ScreenTransitionManager.EaseInOutCubic(p);

                if (hasSnapshot && snapshotRect != null)
                {
                    snapshotRect.anchoredPosition = new Vector2(-dir * snapshotWidth * ease, 0f);
                    snapshotImage.color = Color.white;
                }
                if (activeIncomingRoot != null)
                {
                    float alpha = hasSnapshot ? 1f : ScreenTransitionManager.EaseOutCubic(p);
                    activeIncomingRoot.ApplyTransitionState(new Vector2(dir * incomingWidth * (1f - ease), 0f), 1f, alpha);
                }
            }
            else if (mode == SceneTransitionMode.ZoomIn)
            {
                float outEase = ScreenTransitionManager.EaseOutCubic(p);
                float inBounce = ScreenTransitionManager.EaseOutBackSubtle(p);

                if (hasSnapshot && snapshotRect != null)
                {
                    snapshotRect.localScale = Vector3.one * Mathf.Lerp(1f, 1.08f, outEase);
                    snapshotImage.color = new Color(1f, 1f, 1f, 1f - outEase);
                }
                if (activeIncomingRoot != null)
                {
                    float scale = Mathf.LerpUnclamped(0.92f, 1f, inBounce);
                    float alpha = Mathf.Clamp01(p * 1.4f);
                    activeIncomingRoot.ApplyTransitionState(Vector2.zero, scale, alpha, scale);
                }
            }
            else if (mode == SceneTransitionMode.ZoomOut)
            {
                float ease = ScreenTransitionManager.EaseOutCubic(p);

                if (hasSnapshot && snapshotRect != null)
                {
                    snapshotRect.localScale = Vector3.one * Mathf.Lerp(1f, 0.92f, ease);
                    snapshotImage.color = new Color(1f, 1f, 1f, 1f - ease);
                }
                if (activeIncomingRoot != null)
                {
                    float scale = Mathf.Lerp(1.06f, 1f, ease);
                    activeIncomingRoot.ApplyTransitionState(Vector2.zero, scale, Mathf.Clamp01(p * 1.4f), scale);
                }
            }
            else // Fade
            {
                float ease = ScreenTransitionManager.EaseInOutCubic(p);
                if (hasSnapshot && snapshotImage != null)
                {
                    snapshotImage.color = new Color(1f, 1f, 1f, 1f - ease);
                    if (activeIncomingRoot != null) activeIncomingRoot.ResetToRestState();
                }
                else if (activeIncomingRoot != null)
                {
                    activeIncomingRoot.ApplyTransitionState(Vector2.zero, 1f, ease);
                }
            }
        }

        private void CleanupTransitionResources()
        {
            if (activeIncomingRoot != null)
            {
                activeIncomingRoot.ResetToRestState();
                activeIncomingRoot = null;
            }

            if (snapshotRect != null)
            {
                snapshotRect.anchoredPosition = Vector2.zero;
                snapshotRect.localScale = Vector3.one;
            }
            if (snapshotImage != null)
            {
                snapshotImage.texture = null;
                snapshotImage.color = Color.white;
                snapshotImage.enabled = false;
            }
            if (activeSnapshotTex != null)
            {
                Destroy(activeSnapshotTex);
                activeSnapshotTex = null;
            }

            if (inputBlocker != null) inputBlocker.raycastTarget = false;
            if (ownCanvas != null) ownCanvas.enabled = false;
            isTransitioning = false;
        }

        private static float GetModeDuration(SceneTransitionMode mode)
        {
            switch (mode)
            {
                case SceneTransitionMode.SlideLeft:
                case SceneTransitionMode.SlideRight:
                    return 0.30f;
                case SceneTransitionMode.ZoomIn:
                    return 0.32f;
                case SceneTransitionMode.ZoomOut:
                    return 0.28f;
                default:
                    return 0.26f;
            }
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
