using UnityEngine;

namespace CrazyRepair.Managers
{
    /// <summary>
    /// Reusable per-scene transition root (HomeTransitionRoot, WorkshopTransitionRoot, ReassembleTransitionRoot).
    /// Animates the scene's root UI RectTransform and optional 3D worldRoot cleanly without moving child elements,
    /// and always restores exact resting layout values after transitions.
    /// </summary>
    public class SceneTransitionRoot : MonoBehaviour
    {
        [SerializeField] private RectTransform uiRoot;
        [SerializeField] private CanvasGroup uiCanvasGroup;
        [SerializeField] private Transform worldRoot;
        [SerializeField] private Camera sceneCamera;

        private Vector2 restAnchoredPos;
        private Vector3 restUiScale = Vector3.one;
        private Vector3 restWorldScale = Vector3.one;
        private bool restCaptured;

        public RectTransform UiRoot => uiRoot;
        public CanvasGroup UiCanvasGroup => uiCanvasGroup;
        public Transform WorldRoot => worldRoot;
        public Camera SceneCamera => sceneCamera;
        public float ReferenceWidth => uiRoot != null && uiRoot.rect.width > 10f ? uiRoot.rect.width : 1080f;

        private void Awake()
        {
            EnsureRuntimeContentRoot();
            CaptureRestState();
        }

        public void Configure(RectTransform ui, CanvasGroup cg, Transform world = null, Camera cam = null)
        {
            uiRoot = ui;
            uiCanvasGroup = cg;
            worldRoot = world;
            sceneCamera = cam;
            if (Application.isPlaying)
                EnsureRuntimeContentRoot();
            CaptureRestState();
        }

        private void EnsureRuntimeContentRoot()
        {
            if (!Application.isPlaying || uiRoot == null) return;
            Canvas c = uiRoot.GetComponent<Canvas>();
            if (c == null || c.renderMode != RenderMode.ScreenSpaceOverlay) return;

            Transform existing = uiRoot.Find("TransitionContentRoot");
            if (existing != null)
            {
                uiRoot = existing.GetComponent<RectTransform>();
                uiCanvasGroup = existing.GetComponent<CanvasGroup>();
                return;
            }

            GameObject contentGo = new GameObject("TransitionContentRoot", typeof(RectTransform), typeof(CanvasGroup));
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.SetParent(uiRoot, false);
            contentRt.anchorMin = Vector2.zero;
            contentRt.anchorMax = Vector2.one;
            contentRt.offsetMin = Vector2.zero;
            contentRt.offsetMax = Vector2.zero;
            contentRt.localScale = Vector3.one;

            int childCount = uiRoot.childCount;
            Transform[] children = new Transform[childCount];
            for (int i = 0; i < childCount; i++)
                children[i] = uiRoot.GetChild(i);

            for (int i = 0; i < childCount; i++)
            {
                if (children[i] != contentRt)
                    children[i].SetParent(contentRt, true);
            }

            uiRoot = contentRt;
            uiCanvasGroup = contentGo.GetComponent<CanvasGroup>();
        }

        public void CaptureRestState()
        {
            if (uiRoot == null)
            {
                Canvas c = FindAnyObjectByType<Canvas>();
                if (c != null) uiRoot = c.GetComponent<RectTransform>();
            }
            if (uiRoot != null && uiCanvasGroup == null)
            {
                uiCanvasGroup = uiRoot.GetComponent<CanvasGroup>();
                if (uiCanvasGroup == null) uiCanvasGroup = uiRoot.gameObject.AddComponent<CanvasGroup>();
            }
            if (uiRoot != null)
            {
                restAnchoredPos = uiRoot.anchoredPosition;
                restUiScale = uiRoot.localScale;
            }
            if (worldRoot != null)
            {
                restWorldScale = worldRoot.localScale;
            }
            restCaptured = true;
        }

        public void ApplyTransitionState(Vector2 uiOffset, float uiScale, float uiAlpha, float worldScaleMultiplier = 1f)
        {
            if (!restCaptured) CaptureRestState();

            if (uiRoot != null)
            {
                uiRoot.anchoredPosition = restAnchoredPos + uiOffset;
                uiRoot.localScale = restUiScale * uiScale;
            }
            if (uiCanvasGroup != null)
            {
                uiCanvasGroup.alpha = uiAlpha;
            }
            if (worldRoot != null)
            {
                worldRoot.localScale = restWorldScale * worldScaleMultiplier;
            }
        }

        public void ResetToRestState()
        {
            if (!restCaptured) CaptureRestState();

            if (uiRoot != null)
            {
                uiRoot.anchoredPosition = restAnchoredPos;
                uiRoot.localScale = restUiScale;
            }
            if (uiCanvasGroup != null)
            {
                uiCanvasGroup.alpha = 1f;
            }
            if (worldRoot != null)
            {
                worldRoot.localScale = restWorldScale;
            }
        }
    }
}
