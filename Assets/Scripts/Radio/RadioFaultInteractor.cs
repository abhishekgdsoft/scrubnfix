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

namespace CrazyRepair.Radio
{
    /// <summary>
    /// Handles all 5 Retro Radio faults during FixFaults phase with pulsing target dots,
    /// tactile hold/tap circular progress ring, haptics, sounds, and smooth node swaps:
    /// 1) Dial_Cord (reroute snapped cord around pulleys)
    /// 2) Dial_Glass (replace cracked glass)
    /// 3) Tube_2 (replace burnt red-flickering vacuum tube)
    /// 4) Volume_Knob (pick up fallen knob & snap onto Volume_Pot)
    /// 5) Antenna_Upper (straighten bent 32-deg antenna to 0 deg)
    /// </summary>
    public class RadioFaultInteractor : MonoBehaviour
    {
        public enum FaultId
        {
            DialCord,
            DialGlass,
            Tube2,
            VolumeKnob,
            AntennaUpper
        }

        private RadioController radio;
        private RadioGlowController glowController;
        private InspectHints inspectHints;
        private Func<Transform> getCenteredRoot;

        private bool dialCordFixed;
        private bool dialGlassFixed;
        private bool tube2Fixed;
        private bool volumeKnobFixed;
        private bool antennaFixed;
        private bool isActive;
        private bool isAnimatingFix;

        private FaultId activeHoldFault;
        private bool isHoldingFault;
        private float holdProgress;
        private float ratchetTimer;
        private const float HoldDuration = 0.65f;

        private Image fixRingImage;
        private Image targetDotRingImage;
        private Image targetDotCoreImage;
        private Transform currentTargetTransform;
        private static Sprite cachedRingSprite;
        private static Sprite cachedDotSprite;

        public bool AllFaultsFixed => dialCordFixed && dialGlassFixed && tube2Fixed && volumeKnobFixed && antennaFixed;
        public int FixedCount =>
            (dialCordFixed ? 1 : 0) +
            (dialGlassFixed ? 1 : 0) +
            (tube2Fixed ? 1 : 0) +
            (volumeKnobFixed ? 1 : 0) +
            (antennaFixed ? 1 : 0);
        public int TotalFaults => 5;

        public event Action<FaultId, string> OnFaultFixed;
        public event Action<FaultId, Transform, string> OnNextFaultPrompt;
        public event Action OnAllFaultsFixed;

        public void Initialize(RadioController ctrl, RadioGlowController glow, InspectHints hints, Func<Transform> centeredRootGetter = null)
        {
            radio = ctrl;
            glowController = glow;
            inspectHints = hints;
            getCenteredRoot = centeredRootGetter;
            EnsureFaultColliders();
        }

        public void ActivateFaultPhase(bool silent = false)
        {
            isActive = true;
            EnsureFaultColliders();
            UpdateFaultDots();
            if (!silent)
                PromptNextFault();
        }

        private bool IsInCenteredGroup(Transform target)
        {
            if (target == null) return false;
            if (getCenteredRoot == null) return true;
            Transform center = getCenteredRoot();
            if (center == null) return true;
            return target == center || target.IsChildOf(center);
        }

        public bool TryGetPendingFaultInCenter(out Transform target, out string hint)
        {
            target = null;
            hint = null;
            if (radio == null || AllFaultsFixed) return false;
            if (!dialCordFixed && IsInCenteredGroup(radio.DialCord ?? radio.GetNode("Pulley_1")))
            { target = radio.DialCord ?? radio.GetNode("Pulley_1"); hint = "Hold on snapped Dial Cord to reroute!"; return true; }
            if (!dialGlassFixed && IsInCenteredGroup(radio.DialGlass))
            { target = radio.DialGlass; hint = "Hold on cracked Dial Glass to replace!"; return true; }
            if (!tube2Fixed && IsInCenteredGroup(radio.Tube2Glass ?? radio.Tube2Glow))
            { target = radio.Tube2Glass ?? radio.Tube2Glow; hint = "Hold on burnt Tube to swap!"; return true; }
            if (!volumeKnobFixed && IsInCenteredGroup(radio.VolumeKnob))
            { target = radio.VolumeKnob; hint = "Tap fallen Volume Knob to fit on shaft!"; return true; }
            if (!antennaFixed && IsInCenteredGroup(radio.AntennaUpper))
            { target = radio.AntennaUpper; hint = "Hold bent Antenna to straighten!"; return true; }
            return false;
        }

        public void Deactivate()
        {
            isActive = false;
            currentTargetTransform = null;
            HideRing();
            HideTargetDot();
        }

        public string GetNextFaultHint(out Transform target)
        {
            if (!dialCordFixed) { target = radio.DialCord ?? radio.GetNode("Pulley_1"); return "Hold on snapped Dial Cord to reroute!"; }
            if (!dialGlassFixed) { target = radio.DialGlass; return "Hold on cracked Dial Glass to replace!"; }
            if (!tube2Fixed) { target = radio.Tube2Glass ?? radio.Tube2Glow; return "Hold on burnt Tube to swap!"; }
            if (!volumeKnobFixed) { target = radio.VolumeKnob; return "Tap fallen Volume Knob to fit on shaft!"; }
            if (!antennaFixed) { target = radio.AntennaUpper; return "Hold bent Antenna to straighten!"; }
            target = null;
            return "All Radio faults repaired!";
        }

        private void PromptNextFault()
        {
            string msg = GetNextFaultHint(out Transform target);
            currentTargetTransform = target;
            FaultId next = !dialCordFixed ? FaultId.DialCord :
                !dialGlassFixed ? FaultId.DialGlass :
                !tube2Fixed ? FaultId.Tube2 :
                !volumeKnobFixed ? FaultId.VolumeKnob : FaultId.AntennaUpper;
            OnNextFaultPrompt?.Invoke(next, target, msg);
        }

        private void UpdateFaultDots()
        {
            if (inspectHints == null || radio == null) return;
            SetDot("fault_cord", !dialCordFixed, radio.DialCord ?? radio.GetNode("Pulley_1"));
            SetDot("fault_glass", !dialGlassFixed, radio.DialGlass);
            SetDot("fault_tube2", !tube2Fixed, radio.Tube2Glass ?? radio.Tube2Glow);
            SetDot("fault_volknob", !volumeKnobFixed, radio.VolumeKnob);
            SetDot("fault_antenna", !antennaFixed, radio.AntennaUpper);
        }

        private void SetDot(string id, bool show, Transform target)
        {
            if (show) inspectHints.CreateDotForDefect(id, target);
            else inspectHints.HideDot(id);
        }

        private void EnsureFaultColliders()
        {
            if (radio == null) return;
            EnsureBoxCollider(radio.DialCord, 0.025f);
            EnsureBoxCollider(radio.GetNode("Pulley_1"), 0.025f);
            EnsureBoxCollider(radio.GetNode("Pulley_2"), 0.025f);
            EnsureBoxCollider(radio.GetNode("Pulley_3"), 0.025f);
            EnsureBoxCollider(radio.DialGlass, 0.020f);
            EnsureBoxCollider(radio.Tube2Glass, 0.028f);
            EnsureBoxCollider(radio.Tube2Glow, 0.028f);
            EnsureBoxCollider(radio.VolumeKnob, 0.032f);
            EnsureBoxCollider(radio.AntennaUpper, 0.030f);
        }

        private static void EnsureBoxCollider(Transform tf, float pad)
        {
            if (tf == null) return;
            Collider existing = tf.GetComponent<Collider>();
            if (existing != null)
            {
                existing.enabled = true;
                existing.isTrigger = true;
                return;
            }
            BoxCollider bc = tf.gameObject.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            MeshFilter mf = tf.GetComponent<MeshFilter>();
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

        private void Update()
        {
            if (!isActive || isAnimatingFix || AllFaultsFixed || radio == null)
            {
                HideTargetDot();
                return;
            }

            // Only show target dot when a pending fault belongs to the component currently in Main Work Center
            if (TryGetPendingFaultInCenter(out Transform centerFaultTf, out _))
                currentTargetTransform = centerFaultTf;
            else
                currentTargetTransform = null;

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
                isHoldingFault = false;
                holdProgress = 0f;
                HideRing();
                UpdateTargetDot(currentTargetTransform);
                return;
            }

            if (!TryHitPendingFault(pos, out FaultId hitFault, out Transform hitTf))
            {
                isHoldingFault = false;
                holdProgress = 0f;
                HideRing();
                UpdateTargetDot(currentTargetTransform);
                return;
            }

            HideTargetDot();

            if (!isHoldingFault || activeHoldFault != hitFault)
            {
                isHoldingFault = true;
                activeHoldFault = hitFault;
                holdProgress = 0f;
                ratchetTimer = 0f;
                if (Application.isPlaying)
                    HapticFeedbackManager.EnsureInstance().PlayTipContact();
            }

            holdProgress += Time.unscaledDeltaTime / HoldDuration;
            ratchetTimer += Time.unscaledDeltaTime;
            if (ratchetTimer >= 0.16f)
            {
                ratchetTimer = 0f;
                if (Application.isPlaying)
                {
                    HapticFeedbackManager.EnsureInstance().PlayRatchetPulse();
                    RepairAudioManager.EnsureInstance().PlayGearClick();
                }
            }

            UpdateRing(GetVisualCenter(hitTf), Mathf.Clamp01(holdProgress));

            if (holdProgress >= 1f)
            {
                isHoldingFault = false;
                holdProgress = 0f;
                HideRing();
                StartCoroutine(ApplyFixRoutine(hitFault));
            }
        }

        private bool TryHitPendingFault(Vector2 screenPos, out FaultId fault, out Transform tf)
        {
            fault = FaultId.DialCord;
            tf = null;
            Camera cam = Camera.main;
            if (cam == null) return false;

            Ray ray = cam.ScreenPointToRay(screenPos);
            RaycastHit[] hits = Physics.RaycastAll(ray, 10f, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hits.Length; i++)
            {
                Transform ht = hits[i].transform;
                if (ht == null) continue;
                if (MatchPendingFault(ht, out fault, out tf)) return true;
            }

            // Generous screen-space fallback for small internal Radio parts ONLY inside currentCenterPart
            float maxDist = Mathf.Max(58f, Screen.width * 0.068f);
            Transform cordTf = radio.DialCord ?? radio.GetNode("Pulley_1");
            if (!dialCordFixed && IsInCenteredGroup(cordTf) && IsNearScreen(cam, cordTf, screenPos, maxDist))
            { fault = FaultId.DialCord; tf = cordTf; return true; }
            if (!dialGlassFixed && IsInCenteredGroup(radio.DialGlass) && IsNearScreen(cam, radio.DialGlass, screenPos, maxDist))
            { fault = FaultId.DialGlass; tf = radio.DialGlass; return true; }
            Transform tubeTf = radio.Tube2Glass ?? radio.Tube2Glow;
            if (!tube2Fixed && IsInCenteredGroup(tubeTf) && IsNearScreen(cam, tubeTf, screenPos, maxDist))
            { fault = FaultId.Tube2; tf = tubeTf; return true; }
            if (!volumeKnobFixed && IsInCenteredGroup(radio.VolumeKnob) && IsNearScreen(cam, radio.VolumeKnob, screenPos, maxDist))
            { fault = FaultId.VolumeKnob; tf = radio.VolumeKnob; return true; }
            if (!antennaFixed && IsInCenteredGroup(radio.AntennaUpper) && IsNearScreen(cam, radio.AntennaUpper, screenPos, maxDist))
            { fault = FaultId.AntennaUpper; tf = radio.AntennaUpper; return true; }
            return false;
        }

        private bool MatchPendingFault(Transform ht, out FaultId fault, out Transform tf)
        {
            fault = FaultId.DialCord;
            tf = null;
            Transform cordTf = radio.DialCord ?? radio.GetNode("Pulley_1");
            if (!dialCordFixed && IsInCenteredGroup(cordTf) &&
                (IsSelfOrChild(ht, radio.DialCord) || IsSelfOrChild(ht, radio.GetNode("Pulley_1")) ||
                 IsSelfOrChild(ht, radio.GetNode("Pulley_2")) || IsSelfOrChild(ht, radio.GetNode("Pulley_3"))))
            { fault = FaultId.DialCord; tf = cordTf; return true; }
            if (!dialGlassFixed && IsInCenteredGroup(radio.DialGlass) && IsSelfOrChild(ht, radio.DialGlass))
            { fault = FaultId.DialGlass; tf = radio.DialGlass; return true; }
            Transform tubeTf = radio.Tube2Glass ?? radio.Tube2Glow;
            if (!tube2Fixed && IsInCenteredGroup(tubeTf) && (IsSelfOrChild(ht, radio.Tube2Glass) || IsSelfOrChild(ht, radio.Tube2Glow)))
            { fault = FaultId.Tube2; tf = tubeTf; return true; }
            if (!volumeKnobFixed && IsInCenteredGroup(radio.VolumeKnob) && IsSelfOrChild(ht, radio.VolumeKnob))
            { fault = FaultId.VolumeKnob; tf = radio.VolumeKnob; return true; }
            if (!antennaFixed && IsInCenteredGroup(radio.AntennaUpper) && IsSelfOrChild(ht, radio.AntennaUpper))
            { fault = FaultId.AntennaUpper; tf = radio.AntennaUpper; return true; }
            return false;
        }

        private IEnumerator ApplyFixRoutine(FaultId fault)
        {
            isAnimatingFix = true;
            string label = "";

            if (fault == FaultId.DialCord)
            {
                radio.SwapToCorrectNode("Dial_Cord");
                dialCordFixed = true;
                label = "Dial Cord rerouted!";
            }
            else if (fault == FaultId.DialGlass)
            {
                radio.SwapToCorrectNode("Dial_Glass");
                dialGlassFixed = true;
                label = "Dial Glass replaced!";
            }
            else if (fault == FaultId.Tube2)
            {
                radio.SwapToCorrectNode("Tube_2_Glass");
                radio.SwapToCorrectNode("Tube_2_Glow");
                glowController?.SetTube2Fixed(true);
                tube2Fixed = true;
                label = "Vacuum Tube swapped!";
            }
            else if (fault == FaultId.VolumeKnob)
            {
                Transform vk = radio.VolumeKnob;
                Transform target = radio.FindCorrectReferenceNode("Volume_Knob");
                if (vk != null && target != null)
                {
                    Vector3 sp = vk.localPosition;
                    Quaternion sr = vk.localRotation;
                    float t = 0f;
                    const float dur = 0.35f;
                    while (t < dur)
                    {
                        t += Time.unscaledDeltaTime;
                        float p = Mathf.Clamp01(t / dur);
                        float ease = p * p * (3f - 2f * p);
                        vk.localPosition = Vector3.Lerp(sp, target.localPosition, ease);
                        vk.localRotation = Quaternion.Slerp(sr, target.localRotation, ease);
                        yield return null;
                    }
                    vk.localPosition = target.localPosition;
                    vk.localRotation = target.localRotation;
                }
                radio.SwapToCorrectNode("Volume_Knob", copyTransform: false);
                volumeKnobFixed = true;
                label = "Volume Knob fitted!";
            }
            else if (fault == FaultId.AntennaUpper)
            {
                Transform ant = radio.AntennaUpper;
                Transform target = radio.FindCorrectReferenceNode("Antenna_Upper");
                if (ant != null && target != null)
                {
                    Quaternion sr = ant.localRotation;
                    float t = 0f;
                    const float dur = 0.35f;
                    while (t < dur)
                    {
                        t += Time.unscaledDeltaTime;
                        float p = Mathf.Clamp01(t / dur);
                        float ease = p * p * (3f - 2f * p);
                        ant.localRotation = Quaternion.Slerp(sr, target.localRotation, ease);
                        yield return null;
                    }
                    ant.localRotation = target.localRotation;
                }
                radio.SwapToCorrectNode("Antenna_Upper", copyTransform: false);
                antennaFixed = true;
                label = "Antenna straightened!";
            }

            if (Application.isPlaying)
            {
                HapticFeedbackManager.EnsureInstance().PlaySnap();
                RepairAudioManager.EnsureInstance().PlayCleanCompleteDing();
            }

            UpdateFaultDots();
            OnFaultFixed?.Invoke(fault, label);
            isAnimatingFix = false;

            if (AllFaultsFixed)
            {
                isActive = false;
                currentTargetTransform = null;
                HideTargetDot();
                OnAllFaultsFixed?.Invoke();
            }
            else
            {
                PromptNextFault();
            }
        }

        private static bool IsSelfOrChild(Transform candidate, Transform target)
        {
            return target != null && (candidate == target || candidate.IsChildOf(target));
        }

        private static Vector3 GetVisualCenter(Transform tf)
        {
            if (tf == null) return Vector3.zero;
            Collider col = tf.GetComponent<Collider>();
            if (col != null) return col.bounds.center;
            Renderer r = tf.GetComponent<Renderer>();
            if (r != null) return r.bounds.center;
            return tf.position;
        }

        private static bool IsNearScreen(Camera cam, Transform tf, Vector2 screenPos, float maxDist)
        {
            if (tf == null) return false;
            Vector3 sp = cam.WorldToScreenPoint(GetVisualCenter(tf));
            if (sp.z <= 0f) return false;
            return Vector2.Distance(new Vector2(sp.x, sp.y), screenPos) <= maxDist;
        }

        private void EnsureRing()
        {
            if (fixRingImage != null) return;
            GameObject canvasGo = GameObject.Find("RadioHUDCanvas");
            Canvas canvas = canvasGo != null ? canvasGo.GetComponent<Canvas>() : null;
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            if (cachedRingSprite == null)
                cachedRingSprite = CreateRingSprite(128, 0.72f, 0.96f);

            var go = new GameObject("RadioFaultHoldRingHUD", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(canvas.transform, false);
            go.transform.SetAsLastSibling();
            fixRingImage = go.GetComponent<Image>();
            fixRingImage.sprite = cachedRingSprite;
            fixRingImage.type = Image.Type.Filled;
            fixRingImage.fillMethod = Image.FillMethod.Radial360;
            fixRingImage.fillOrigin = (int)Image.Origin360.Top;
            fixRingImage.fillClockwise = true;
            fixRingImage.raycastTarget = false;
            fixRingImage.rectTransform.sizeDelta = new Vector2(88f, 88f);
            fixRingImage.enabled = false;
        }

        private void UpdateRing(Vector3 worldPos, float progress)
        {
            EnsureRing();
            if (fixRingImage == null) return;
            Camera cam = Camera.main;
            if (cam == null) { HideRing(); return; }
            Vector3 sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z <= 0f) { HideRing(); return; }

            Canvas c = fixRingImage.canvas;
            Camera uiCam = c != null && c.renderMode != RenderMode.ScreenSpaceOverlay ? c.worldCamera : null;
            if (c != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(c.transform as RectTransform, sp, uiCam, out Vector3 worldUi))
                fixRingImage.rectTransform.position = worldUi;
            else
                fixRingImage.rectTransform.position = sp;

            fixRingImage.fillAmount = Mathf.Clamp01(progress);
            fixRingImage.color = Color.Lerp(new Color(0.10f, 0.90f, 1f, 0.95f), new Color(0.18f, 0.98f, 0.45f, 1f), progress);
            fixRingImage.enabled = true;
        }

        private void HideRing()
        {
            if (fixRingImage != null) fixRingImage.enabled = false;
        }

        private void EnsureTargetDot()
        {
            if (targetDotRingImage != null && targetDotCoreImage != null) return;
            GameObject canvasGo = GameObject.Find("RadioHUDCanvas");
            Canvas canvas = canvasGo != null ? canvasGo.GetComponent<Canvas>() : null;
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            if (cachedRingSprite == null)
                cachedRingSprite = CreateRingSprite(128, 0.72f, 0.96f);
            if (cachedDotSprite == null)
                cachedDotSprite = CreateRingSprite(64, 0f, 0.95f);

            var root = new GameObject("RadioFaultTargetDotHUD", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            root.transform.SetParent(canvas.transform, false);
            root.transform.SetAsLastSibling();
            targetDotRingImage = root.GetComponent<Image>();
            targetDotRingImage.sprite = cachedRingSprite;
            targetDotRingImage.raycastTarget = false;
            targetDotRingImage.rectTransform.sizeDelta = new Vector2(28f, 28f);
            targetDotRingImage.enabled = false;

            var coreGo = new GameObject("DotCore", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            coreGo.transform.SetParent(root.transform, false);
            targetDotCoreImage = coreGo.GetComponent<Image>();
            targetDotCoreImage.sprite = cachedDotSprite;
            targetDotCoreImage.raycastTarget = false;
            targetDotCoreImage.rectTransform.anchorMin = targetDotCoreImage.rectTransform.anchorMax = targetDotCoreImage.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            targetDotCoreImage.rectTransform.anchoredPosition = Vector2.zero;
            targetDotCoreImage.rectTransform.sizeDelta = new Vector2(12f, 12f);
            targetDotCoreImage.enabled = false;
        }

        private void UpdateTargetDot(Transform target)
        {
            if (target == null) { HideTargetDot(); return; }
            EnsureTargetDot();
            if (targetDotRingImage == null || targetDotCoreImage == null) return;
            Camera cam = Camera.main;
            if (cam == null) { HideTargetDot(); return; }

            Vector3 sp = cam.WorldToScreenPoint(GetVisualCenter(target));
            if (sp.z <= 0f) { HideTargetDot(); return; }

            Canvas c = targetDotRingImage.canvas;
            Camera uiCam = c != null && c.renderMode != RenderMode.ScreenSpaceOverlay ? c.worldCamera : null;
            if (c != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(c.transform as RectTransform, sp, uiCam, out Vector3 worldUi))
                targetDotRingImage.rectTransform.position = worldUi;
            else
                targetDotRingImage.rectTransform.position = sp;

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.0f);
            targetDotRingImage.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.88f, 1.20f, pulse);
            targetDotRingImage.color = new Color(0.12f, 0.92f, 1f, Mathf.Lerp(0.45f, 0.96f, 1f - pulse * 0.45f));
            targetDotCoreImage.color = new Color(0.60f, 1f, 1f, 1f);
            targetDotRingImage.enabled = true;
            targetDotCoreImage.enabled = true;
        }

        private void HideTargetDot()
        {
            if (targetDotRingImage != null) targetDotRingImage.enabled = false;
            if (targetDotCoreImage != null) targetDotCoreImage.enabled = false;
        }

        private void OnDisable()
        {
            HideRing();
            HideTargetDot();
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
                    float dx = (x - half) * inv;
                    float dy = (y - half) * inv;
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
    }
}
