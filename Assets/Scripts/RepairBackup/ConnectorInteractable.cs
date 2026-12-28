using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CrazyRepair.RepairBackup
{
    /// <summary>
    /// Interactive controller for real GLB ribbon/board connectors (e.g., PCB_FPC_8).
    /// Unplugs slightly when unlocked, shows a pulsing circular guide, and triggers haptic
    /// + expanding circle feedback when tapped to seat into its socket.
    /// </summary>
    public class ConnectorInteractable : MonoBehaviour
    {
        public enum ConnectorState
        {
            Locked,
            ReadyToConnect,
            Seating,
            Connected
        }

        [SerializeField] private Vector3 unpluggedOffset = new Vector3(0f, 0f, -0.008f);
        [SerializeField] private Color readyHighlightColor = new Color(0.15f, 0.90f, 1.0f, 1f);

        private Vector3 originalLocalPos;
        private Quaternion originalLocalRot;
        private ConnectorState state = ConnectorState.Locked;
        private MeshRenderer meshRenderer;
        private MaterialPropertyBlock propBlock;
        private Image guideRingImage;
        private static Sprite cachedRingSprite;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public ConnectorState State => state;
        public event Action<ConnectorInteractable> OnConnected;

        public void Initialize()
        {
            originalLocalPos = transform.localPosition;
            originalLocalRot = transform.localRotation;
            meshRenderer = GetComponent<MeshRenderer>();
            propBlock = new MaterialPropertyBlock();

            if (GetComponent<Collider>() == null)
            {
                BoxCollider bc = gameObject.AddComponent<BoxCollider>();
                MeshFilter mf = GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    bc.center = mf.sharedMesh.bounds.center;
                    bc.size = mf.sharedMesh.bounds.size + new Vector3(0.025f, 0.025f, 0.025f);
                }
            }
        }

        public void UnlockForConnection()
        {
            if (state == ConnectorState.Connected) return;
            state = ConnectorState.ReadyToConnect;
            transform.localPosition = originalLocalPos + unpluggedOffset;
            SetHighlight(true);
            UpdateGuideRing(true, 1f, new Color(0.12f, 0.90f, 1.0f, 0.92f));
        }

        public void SeatConnector()
        {
            if (state != ConnectorState.ReadyToConnect && state != ConnectorState.Locked) return;
            if (Application.isPlaying)
            {
                CrazyRepair.Managers.HapticFeedbackManager.EnsureInstance().PlayTipContact();
                CrazyRepair.Managers.RepairAudioManager.EnsureInstance().PlayScrewTap();
            }
            StartCoroutine(SeatRoutine());
        }

        private void Update()
        {
            if (state != ConnectorState.ReadyToConnect) return;

            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 5.0f) * 0.14f;
            float alpha = 0.65f + Mathf.Sin(Time.unscaledTime * 5.0f) * 0.30f;
            UpdateGuideRing(true, pulse, new Color(0.12f, 0.90f, 1.0f, alpha));

            bool pressed = false;
            Vector2 pos = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            if (Pointer.current != null)
            {
                pressed = Pointer.current.press.wasPressedThisFrame;
                pos = Pointer.current.position.ReadValue();
            }
#else
            pressed = Input.GetMouseButtonDown(0);
            pos = Input.mousePosition;
#endif
            if (!pressed) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            Camera cam = Camera.main;
            if (cam == null) return;
            Ray ray = cam.ScreenPointToRay(pos);
            RaycastHit[] hits = Physics.RaycastAll(ray, 10f);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].transform == transform)
                {
                    SeatConnector();
                    break;
                }
            }
        }

        private IEnumerator SeatRoutine()
        {
            state = ConnectorState.Seating;
            SetHighlight(false);

            Vector3 startPos = transform.localPosition;
            float dur = 0.25f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / dur);
                transform.localPosition = Vector3.Lerp(startPos, originalLocalPos, p);
                // Expanding green circular pulse feedback while seating
                UpdateGuideRing(true, Mathf.Lerp(1.0f, 1.95f, p), new Color(0.18f, 0.98f, 0.45f, 1f - p));
                yield return null;
            }

            HideGuideRing();
            transform.localPosition = originalLocalPos;
            transform.localRotation = originalLocalRot;
            state = ConnectorState.Connected;
            if (Application.isPlaying)
                CrazyRepair.Managers.HapticFeedbackManager.EnsureInstance().PlaySnap();
            OnConnected?.Invoke(this);
        }

        private void OnDisable()
        {
            HideGuideRing();
        }

        private void OnDestroy()
        {
            if (guideRingImage != null)
                Destroy(guideRingImage.gameObject);
        }

        private void EnsureGuideRing()
        {
            if (guideRingImage != null) return;
            Canvas canvas = GameObject.Find("RepairCanvas")?.GetComponent<Canvas>() ?? FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            if (cachedRingSprite == null)
                cachedRingSprite = CreateRingSprite(128, 0.72f, 0.96f);

            var go = new GameObject("ConnectorTapRingHUD", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(canvas.transform, false);
            go.transform.SetAsLastSibling();
            guideRingImage = go.GetComponent<Image>();
            guideRingImage.sprite = cachedRingSprite;
            guideRingImage.raycastTarget = false;
            guideRingImage.rectTransform.sizeDelta = new Vector2(82f, 82f);
            guideRingImage.enabled = false;
        }

        private void UpdateGuideRing(bool visible, float scale, Color color)
        {
            if (!visible) { HideGuideRing(); return; }
            EnsureGuideRing();
            if (guideRingImage == null) return;

            Camera cam = Camera.main;
            if (cam == null) { HideGuideRing(); return; }

            Vector3 worldCenter = meshRenderer != null ? meshRenderer.bounds.center : transform.position;
            Collider col = GetComponent<Collider>();
            if (col != null) worldCenter = col.bounds.center;

            Vector3 screenPos = cam.WorldToScreenPoint(worldCenter);
            if (screenPos.z <= 0f) { HideGuideRing(); return; }

            Canvas canvas = guideRingImage.canvas;
            Camera uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (canvas != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(
                    canvas.transform as RectTransform, screenPos, uiCam, out Vector3 worldUiPos))
            {
                guideRingImage.rectTransform.position = worldUiPos;
            }
            else
            {
                guideRingImage.rectTransform.position = screenPos;
            }

            guideRingImage.rectTransform.localScale = Vector3.one * scale;
            guideRingImage.color = color;
            guideRingImage.enabled = true;
        }

        private void HideGuideRing()
        {
            if (guideRingImage != null)
                guideRingImage.enabled = false;
        }

        private static Sprite CreateRingSprite(int size, float innerNorm, float outerNorm)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float half = (size - 1) * 0.5f;
            float invHalf = 1f / half;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) * invHalf;
                    float dy = (y - half) * invHalf;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 0f;
                    if (r >= innerNorm && r <= outerNorm)
                        a = Mathf.Min(Mathf.Clamp01((r - innerNorm) * 16f), Mathf.Clamp01((outerNorm - r) * 16f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private void SetHighlight(bool active)
        {
            if (meshRenderer == null) return;
            if (propBlock == null) propBlock = new MaterialPropertyBlock();
            meshRenderer.GetPropertyBlock(propBlock);
            propBlock.SetColor(EmissionColorId, active ? readyHighlightColor * 0.55f : Color.black);
            meshRenderer.SetPropertyBlock(propBlock);
        }
    }
}
