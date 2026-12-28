using System;
using System.Collections;
using CrazyRepair.Clock;
using CrazyRepair.Managers;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CrazyRepair.CameraLevel
{
    /// <summary>
    /// Handles bare-hand fixing of all Camera faults inside the Main Work Center using the
    /// same 2D HUD radial circular loading ring and compact cyan dot indicator as Radio/Clock.
    /// Flash-gated faults (1, 4, 5) require Aether Flash reveal before fixing.
    /// </summary>
    public class CameraFaultInteractor : MonoBehaviour
    {
        private CameraController cameraCtrl;
        private CameraFaultTracker tracker;
        private CameraAetherFlash aetherFlash;
        private CameraUIManager uiManager;
        private System.Func<Transform> getCenteredRoot;
        private bool isActive;
        private CameraFaultTracker.FaultRuntimeState activeHoldFault;
        private float holdTimer;
        private Image fixRingImage;
        private Image targetDotRing;
        private Image targetDotCore;
        private static Sprite cachedRingSprite;
        private static Sprite cachedDotSprite;

        public event Action<CameraFaultTracker.FaultRuntimeState> OnFaultFixed;
        public event Action<string> OnStatusPrompt;

        public void Initialize(
            CameraController ctrl,
            CameraFaultTracker faultTracker,
            CameraAetherFlash flash,
            CameraUIManager ui,
            System.Func<Transform> centeredRootCallback)
        {
            cameraCtrl = ctrl;
            tracker = faultTracker;
            aetherFlash = flash;
            uiManager = ui;
            getCenteredRoot = centeredRootCallback;
            SetupFaultTriggerColliders();
        }

        public void SetPhaseActive(bool active)
        {
            isActive = active;
            if (!active)
            {
                activeHoldFault = null;
                holdTimer = 0f;
                HideRing();
                HideDot();
            }
        }

        private void SetupFaultTriggerColliders()
        {
            if (cameraCtrl == null || tracker == null) return;
            for (int i = 0; i < tracker.Faults.Count; i++)
            {
                var f = tracker.Faults[i];
                Transform tf = cameraCtrl.GetNode(f.brokenNodeName);
                if (tf == null) continue;
                EnsureTriggerBox(tf, 0.018f);
            }
        }

        private static void EnsureTriggerBox(Transform tf, float pad)
        {
            if (tf == null) return;
            Collider existing = tf.GetComponent<Collider>();
            if (existing != null)
            {
                existing.enabled = true;
                existing.isTrigger = true;
                return;
            }
            MeshFilter mf = tf.GetComponent<MeshFilter>();
            BoxCollider bc = tf.gameObject.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            if (mf != null && mf.sharedMesh != null)
            {
                bc.center = mf.sharedMesh.bounds.center;
                bc.size = mf.sharedMesh.bounds.size + Vector3.one * pad;
            }
            else
            {
                bc.size = Vector3.one * (pad * 1.6f);
            }
        }

        public bool TryGetPendingFaultInCenter(out CameraFaultTracker.FaultRuntimeState foundFault, out Transform faultTf)
        {
            foundFault = null;
            faultTf = null;
            if (cameraCtrl == null || tracker == null) return false;
            Transform center = getCenteredRoot != null ? getCenteredRoot() : null;
            for (int i = 0; i < tracker.Faults.Count; i++)
            {
                var f = tracker.Faults[i];
                if (f.isFixed || f.fixType == CameraFixType.Reattach) continue;
                Transform tf = cameraCtrl.GetNode(f.brokenNodeName);
                if (tf == null) continue;
                if (center == null || tf == center || tf.IsChildOf(center))
                {
                    foundFault = f;
                    faultTf = tf;
                    return true;
                }
            }
            return false;
        }

        private void Update()
        {
            if (!isActive || cameraCtrl == null || tracker == null) return;
            if (uiManager != null && uiManager.HeldToolIndex != -1)
            {
                activeHoldFault = null;
                holdTimer = 0f;
                HideRing();
                return;
            }

            Camera cam = Camera.main;
            if (cam == null) return;

            if (TryGetPendingFaultInCenter(out var nextCenterFault, out Transform nextTf))
                UpdateDot(cam, nextTf.position);
            else
                HideDot();

            bool held = false;
            Vector2 pos = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            if (Pointer.current != null)
            {
                held = Pointer.current.press.isPressed;
                pos = Pointer.current.position.ReadValue();
            }
#else
            held = Input.GetMouseButton(0);
            pos = Input.mousePosition;
#endif

            if (!held || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
            {
                activeHoldFault = null;
                holdTimer = 0f;
                HideRing();
                return;
            }

            CameraFaultTracker.FaultRuntimeState hitFault = FindFaultUnderScreenPoint(cam, pos);
            if (hitFault == null)
            {
                activeHoldFault = null;
                holdTimer = 0f;
                HideRing();
                return;
            }

            if (hitFault.requiresFlashReveal && (aetherFlash == null || !aetherFlash.HasFiredOnce))
            {
                if (activeHoldFault != hitFault)
                {
                    activeHoldFault = hitFault;
                    tracker.RecordMistake();
                    try
                    {
                        HapticFeedbackManager.EnsureInstance().PlayError();
                        RepairAudioManager.EnsureInstance().PlayWrongOrderBuzz();
                    }
                    catch { }
                    OnStatusPrompt?.Invoke("Tap FLASH first to reveal hidden damage!");
                }
                HideRing();
                return;
            }

            if (activeHoldFault != hitFault)
            {
                activeHoldFault = hitFault;
                holdTimer = 0f;
            }

            holdTimer += Time.unscaledDeltaTime;
            float norm = Mathf.Clamp01(holdTimer / hitFault.holdDuration);
            Transform targetTf = cameraCtrl.GetNode(hitFault.brokenNodeName);
            if (targetTf != null) UpdateRing(cam, targetTf.position, norm);
            OnStatusPrompt?.Invoke($"Fixing {hitFault.displayName}... {Mathf.RoundToInt(norm * 100f)}%");

            if (norm >= 1f)
            {
                HideRing();
                var finished = activeHoldFault;
                activeHoldFault = null;
                holdTimer = 0f;
                StartCoroutine(ExecuteFixAnimation(finished));
            }
        }

        private CameraFaultTracker.FaultRuntimeState FindFaultUnderScreenPoint(Camera cam, Vector2 screenPos)
        {
            Transform center = getCenteredRoot != null ? getCenteredRoot() : null;
            Ray ray = cam.ScreenPointToRay(screenPos);
            RaycastHit[] hits = Physics.RaycastAll(ray, 10f, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            for (int i = 0; i < hits.Length; i++)
            {
                Transform ht = hits[i].transform;
                if (ht == null) continue;
                for (int j = 0; j < tracker.Faults.Count; j++)
                {
                    var f = tracker.Faults[j];
                    if (f.isFixed || f.fixType == CameraFixType.Reattach) continue;
                    Transform ftf = cameraCtrl.GetNode(f.brokenNodeName);
                    if (ftf == null) continue;
                    if (center != null && ftf != center && !ftf.IsChildOf(center)) continue;
                    if (ht == ftf || ht.IsChildOf(ftf))
                        return f;
                }
            }

            // Screen-space fallback ONLY inside active centered part for tiny springs/blades/gears
            float pxRadius = Mathf.Max(52f, Screen.width * 0.048f);
            float bestDist = float.MaxValue;
            CameraFaultTracker.FaultRuntimeState best = null;
            for (int j = 0; j < tracker.Faults.Count; j++)
            {
                var f = tracker.Faults[j];
                if (f.isFixed || f.fixType == CameraFixType.Reattach) continue;
                Transform ftf = cameraCtrl.GetNode(f.brokenNodeName);
                if (ftf == null) continue;
                if (center != null && ftf != center && !ftf.IsChildOf(center)) continue;
                Vector3 sp = cam.WorldToScreenPoint(ftf.position);
                if (sp.z <= 0f) continue;
                float d = Vector2.Distance(new Vector2(sp.x, sp.y), screenPos);
                if (d <= pxRadius && d < bestDist)
                {
                    bestDist = d;
                    best = f;
                }
            }
            return best;
        }

        private IEnumerator ExecuteFixAnimation(CameraFaultTracker.FaultRuntimeState fault)
        {
            Transform node = cameraCtrl.GetNode(fault.brokenNodeName);
            Transform correct = cameraCtrl.FindCorrectReferenceNode(fault.correctNodeName);

            if (node != null && correct != null)
            {
                Vector3 sp = node.localPosition;
                Quaternion sr = node.localRotation;
                float t = 0f;
                const float dur = 0.30f;
                while (t < dur)
                {
                    t += Time.unscaledDeltaTime;
                    float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / dur), 3f);
                    node.localPosition = Vector3.Lerp(sp, correct.localPosition, ease);
                    node.localRotation = Quaternion.Slerp(sr, correct.localRotation, ease);
                    yield return null;
                }
                cameraCtrl.SwapToCorrectNode(fault.brokenNodeName, true);
            }

            if (fault.id == "film_strip")
                cameraCtrl.SwapToCorrectNode("Film_Cartridge", true);
            if (fault.id == "back_door")
                cameraCtrl.SwapToCorrectNode("Back_Door_Panel", true);

            if (Application.isPlaying)
            {
                try
                {
                    RepairAudioManager.EnsureInstance().PlayCleanCompleteDing();
                    HapticFeedbackManager.EnsureInstance().PlaySnap();
                }
                catch { }
            }

            tracker.MarkFixed(fault);
            OnStatusPrompt?.Invoke($"{fault.displayName} fixed!");
            OnFaultFixed?.Invoke(fault);
        }

        private void EnsureHUD()
        {
            if (fixRingImage != null && targetDotRing != null) return;
            GameObject canvasGo = GameObject.Find("CameraHUDCanvas");
            Canvas canvas = canvasGo != null ? canvasGo.GetComponent<Canvas>() : FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            if (cachedRingSprite == null) cachedRingSprite = CreateRingSprite(128, 0.72f, 0.96f);
            if (cachedDotSprite == null) cachedDotSprite = CreateDotSprite(64);

            if (fixRingImage == null)
            {
                var rGo = new GameObject("CameraFaultFixRingHUD", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                rGo.transform.SetParent(canvas.transform, false);
                rGo.transform.SetAsLastSibling();
                fixRingImage = rGo.GetComponent<Image>();
                fixRingImage.sprite = cachedRingSprite;
                fixRingImage.type = Image.Type.Filled;
                fixRingImage.fillMethod = Image.FillMethod.Radial360;
                fixRingImage.fillOrigin = (int)Image.Origin360.Top;
                fixRingImage.fillClockwise = true;
                fixRingImage.raycastTarget = false;
                fixRingImage.rectTransform.sizeDelta = new Vector2(88f, 88f);
                fixRingImage.enabled = false;
            }

            if (targetDotRing == null)
            {
                var dGo = new GameObject("CameraFaultTargetDotHUD", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                dGo.transform.SetParent(canvas.transform, false);
                targetDotRing = dGo.GetComponent<Image>();
                targetDotRing.sprite = cachedRingSprite;
                targetDotRing.color = new Color(0.10f, 0.90f, 1.0f, 0.85f);
                targetDotRing.raycastTarget = false;
                targetDotRing.rectTransform.sizeDelta = new Vector2(28f, 28f);
                targetDotRing.enabled = false;

                var cGo = new GameObject("Core", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                cGo.transform.SetParent(dGo.transform, false);
                targetDotCore = cGo.GetComponent<Image>();
                targetDotCore.sprite = cachedDotSprite;
                targetDotCore.color = new Color(0.25f, 1.0f, 0.95f, 0.95f);
                targetDotCore.raycastTarget = false;
                targetDotCore.rectTransform.sizeDelta = new Vector2(12f, 12f);
                targetDotCore.enabled = false;
            }
        }

        private void UpdateRing(Camera cam, Vector3 worldPos, float progress)
        {
            EnsureHUD();
            if (fixRingImage == null) return;
            Vector3 sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z <= 0f) { HideRing(); return; }
            PlaceOnCanvas(fixRingImage.rectTransform, sp);
            fixRingImage.fillAmount = Mathf.Clamp01(progress);
            fixRingImage.color = Color.Lerp(new Color(0.08f, 0.88f, 1f, 0.95f), new Color(0.18f, 0.98f, 0.45f, 1f), progress);
            fixRingImage.enabled = true;
        }

        private void UpdateDot(Camera cam, Vector3 worldPos)
        {
            EnsureHUD();
            if (targetDotRing == null) return;
            Vector3 sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z <= 0f) { HideDot(); return; }
            PlaceOnCanvas(targetDotRing.rectTransform, sp);
            float pulse = 0.88f + 0.18f * Mathf.Sin(Time.unscaledTime * 6f);
            targetDotRing.rectTransform.localScale = Vector3.one * pulse;
            targetDotRing.enabled = true;
            if (targetDotCore != null) targetDotCore.enabled = true;
        }

        private static void PlaceOnCanvas(RectTransform rt, Vector3 screenPt)
        {
            Canvas c = rt.GetComponentInParent<Canvas>();
            Camera uiCam = c != null && c.renderMode != RenderMode.ScreenSpaceOverlay ? c.worldCamera : null;
            if (c != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(c.transform as RectTransform, screenPt, uiCam, out Vector3 worldUi))
                rt.position = worldUi;
            else
                rt.position = screenPt;
        }

        private void HideRing() { if (fixRingImage != null) fixRingImage.enabled = false; }
        private void HideDot()
        {
            if (targetDotRing != null) targetDotRing.enabled = false;
            if (targetDotCore != null) targetDotCore.enabled = false;
        }

        private static Sprite CreateRingSprite(int size, float innerNorm, float outerNorm)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float half = (size - 1) * 0.5f;
            float inv = 1f / half;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float r = Mathf.Sqrt(((x - half) * inv) * ((x - half) * inv) + ((y - half) * inv) * ((y - half) * inv));
                    float a = (r >= innerNorm && r <= outerNorm)
                        ? Mathf.Min(Mathf.Clamp01((r - innerNorm) * 16f), Mathf.Clamp01((outerNorm - r) * 16f))
                        : 0f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateDotSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float half = (size - 1) * 0.5f;
            float inv = 1f / half;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float r = Mathf.Sqrt(((x - half) * inv) * ((x - half) * inv) + ((y - half) * inv) * ((y - half) * inv));
                    float a = Mathf.Clamp01((1f - r) * 5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
