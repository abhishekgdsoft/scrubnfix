using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CrazyRepair.Clock
{
    /// <summary>
    /// Handles direct touch/drag/tap interactions for all 8 DefectTasks (during Inspect/Repair)
    /// and circular drags on Knob_Time / Knob_Alarm (during PowerOn) when no tool is held.
    /// </summary>
    public class ClockDefectInteractor : MonoBehaviour
    {
        [SerializeField] private Camera worldCamera;
        [SerializeField] private ClockGameStateMachine stateMachine;
        [SerializeField] private ClockController clock;
        [SerializeField] private KnobController knobController;
        [SerializeField] private HandInputController handInput;
        [SerializeField] private UIManager uiManager;

        private DefectTask activeDefect;
        private string activeKnobName;
        private Transform activeKnobTransform;
        private Vector2 prevPointerPos;
        private Vector2 pressStartPos;
        private bool gearSeatedSoundPlayed;
        private bool temporarilySuspendedArcball;
        private float defectHapticCooldown;
        private int pausedToolIndex = -1;
        private Image defectRingImage;
        private static Sprite cachedDefectRingSprite;

        public void Configure(Camera cam, ClockGameStateMachine sm, ClockController ctrl, KnobController knobs, HandInputController hand)
        {
            worldCamera = cam;
            stateMachine = sm;
            clock = ctrl;
            knobController = knobs;
            handInput = hand;
        }

        private void Update()
        {
            if (defectHapticCooldown > 0f)
                defectHapticCooldown -= Time.unscaledDeltaTime;

            if (stateMachine == null) return;
            var phase = stateMachine.CurrentPhase;
            bool inRepair = phase == ClockGameStateMachine.ClockPhase.Repair || phase == ClockGameStateMachine.ClockPhase.Inspect;
            bool inPowerOn = phase == ClockGameStateMachine.ClockPhase.PowerOn;
            if (!inRepair && !inPowerOn) return;

            bool toolHeld = handInput != null && handInput.IsToolHeld;
            if (toolHeld && (!inRepair || activeDefect == null && (Pointer.current == null || !Pointer.current.press.wasPressedThisFrame)))
                return;

            Pointer ptr = Pointer.current;
            if (ptr == null) return;
            Camera cam = worldCamera != null ? worldCamera : Camera.main;
            if (cam == null) return;

            Vector2 pos = ptr.position.ReadValue();
            if (ptr.press.wasPressedThisFrame)
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
                prevPointerPos = pos;
                pressStartPos = pos;
                Ray ray = cam.ScreenPointToRay(pos);
                RaycastHit[] hits = Physics.RaycastAll(ray, 10f);
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                if (hits.Length > 0)
                {
                    if (inRepair)
                    {
                        DefectTask task = null;
                        for (int i = 0; i < hits.Length; i++)
                        {
                            Transform hitTf = hits[i].transform;
                            task = hitTf.GetComponentInParent<DefectTask>();
                            if (task == null && clock != null && hitTf.name == ClockController.BrokenSecondPieceName)
                                task = clock.HandSecond != null ? clock.HandSecond.GetComponent<DefectTask>() : null;
                            if (task == null && clock != null && hitTf.name == "Wind_Key")
                                task = clock.Mainspring != null ? clock.Mainspring.GetComponent<DefectTask>() : null;
                            if (task == null && clock != null && hitTf.name == "Bell_Stud_Right")
                                task = clock.BellRight != null ? clock.BellRight.GetComponent<DefectTask>() : null;
                            if (task == null && clock != null && hitTf.name == "Hand_Hour")
                                task = clock.HandMinute != null ? clock.HandMinute.GetComponent<DefectTask>() : null;
                            if (task != null && !task.IsCompleted) break;
                            task = null;
                        }

                        if (task == null && clock != null)
                        {
                            // Nearby screen-space fallback (< 85px) around incomplete defect dots on the centered part
                            Transform centeredRoot = clock.GetNode(stateMachine.CenteredPartName);
                            if (centeredRoot != null)
                            {
                                DefectTask[] centeredTasks = centeredRoot.GetComponentsInChildren<DefectTask>(true);
                                float bestDist = 85f;
                                for (int d = 0; d < centeredTasks.Length; d++)
                                {
                                    if (centeredTasks[d].IsCompleted) continue;
                                    Vector3 sp = cam.WorldToScreenPoint(centeredTasks[d].transform.position);
                                    if (sp.z <= 0f) continue;
                                    float dist = Vector2.Distance(pos, new Vector2(sp.x, sp.y));
                                    if (dist < bestDist)
                                    {
                                        bestDist = dist;
                                        task = centeredTasks[d];
                                    }
                                }
                            }
                        }

                        if (task != null && !task.IsCompleted)
                        {
                            // Only interact with defects on the currently centered group so tapping a top-row part centers it first
                            Transform centeredRoot = clock != null ? clock.GetNode(stateMachine.CenteredPartName) : null;
                            if (centeredRoot != null && !task.transform.IsChildOf(centeredRoot) && task.transform != centeredRoot)
                                return;

                            if (toolHeld)
                            {
                                if (uiManager == null) uiManager = FindFirstObjectByType<UIManager>();
                                pausedToolIndex = uiManager != null ? uiManager.HeldToolIndex : -1;
                                uiManager?.DeselectAllTools();
                            }
                            else
                            {
                                pausedToolIndex = -1;
                            }

                            activeDefect = task;
                            gearSeatedSoundPlayed = task.Progress >= 0.45f;
                            UpdateDefectRing(cam, activeDefect.transform.position, activeDefect.Progress);
                            if (Application.isPlaying)
                                CrazyRepair.Managers.HapticFeedbackManager.EnsureInstance().PlayTipContact();
                            if (handInput != null)
                            {
                                handInput.InputEnabled = false;
                                handInput.IsToolBusy = true;
                                temporarilySuspendedArcball = true;
                            }
                            if (phase == ClockGameStateMachine.ClockPhase.Inspect)
                                stateMachine.EnterPhase(ClockGameStateMachine.ClockPhase.Repair);
                        }
                    }
                    else if (inPowerOn)
                    {
                        for (int i = 0; i < hits.Length; i++)
                        {
                            Transform hitTf = hits[i].transform;
                            if (hitTf.name == "Knob_Time" || hitTf.name == "Knob_Alarm")
                            {
                                activeKnobName = hitTf.name;
                                activeKnobTransform = hitTf;
                                if (handInput != null)
                                {
                                    handInput.InputEnabled = false;
                                    handInput.IsToolBusy = true;
                                    temporarilySuspendedArcball = true;
                                }
                                break;
                            }
                        }
                    }
                }
            }
            else if (ptr.press.isPressed)
            {
                float movePx = Vector2.Distance(pos, prevPointerPos);
                if (activeDefect != null)
                {
                    if (activeDefect.Type == DefectTask.DefectType.SeatGear5)
                    {
                        if (movePx > 1.5f)
                            HandleMechanicalGear5Drag(cam, pos, movePx);
                        else
                            activeDefect.AdvanceProgress(Time.unscaledDeltaTime * 0.25f);
                    }
                    else
                    {
                        float dragDelta = movePx > 1.5f ? (movePx / 180f) : 0f;
                        float holdDelta = Time.unscaledDeltaTime * 0.72f;
                        activeDefect.AdvanceProgress(holdDelta + dragDelta);
                    }
                    if (Application.isPlaying && defectHapticCooldown <= 0f)
                    {
                        defectHapticCooldown = 0.18f;
                        CrazyRepair.Managers.HapticFeedbackManager.EnsureInstance().PlayRatchetPulse();
                    }
                    if (activeDefect.IsCompleted)
                    {
                        HideDefectRing();
                        activeDefect = null;
                        RestorePausedTool();
                    }
                    else
                    {
                        UpdateDefectRing(cam, activeDefect.transform.position, activeDefect.Progress);
                    }
                }
                else if (activeKnobTransform != null && knobController != null)
                {
                    Vector3 knobScreen = cam.WorldToScreenPoint(activeKnobTransform.position);
                    Vector2 center = new Vector2(knobScreen.x, knobScreen.y);
                    float deltaDeg = movePx > 1f
                        ? Vector2.SignedAngle(prevPointerPos - center, pos - center)
                        : Time.unscaledDeltaTime * 160f;
                    if (Mathf.Abs(deltaDeg) < 0.5f) deltaDeg = Time.unscaledDeltaTime * 160f;

                    if (activeKnobName == "Knob_Time") knobController.TurnTimeKnob(deltaDeg);
                    else if (activeKnobName == "Knob_Alarm") knobController.TurnAlarmKnob(deltaDeg);

                    if (Application.isPlaying && defectHapticCooldown <= 0f)
                    {
                        defectHapticCooldown = 0.18f;
                        CrazyRepair.Managers.HapticFeedbackManager.EnsureInstance().PlayRatchetPulse();
                    }
                }
                prevPointerPos = pos;
            }
            else if (ptr.press.wasReleasedThisFrame)
            {
                if (activeDefect != null)
                {
                    if (activeDefect.Type != DefectTask.DefectType.SeatGear5)
                    {
                        // Single tap on Hammer, Glass, or Hands/Leg also advances progress cleanly
                        activeDefect.AdvanceProgress(0.35f);
                        if (Application.isPlaying)
                            CrazyRepair.Managers.HapticFeedbackManager.EnsureInstance().PlayRatchetPulse();
                    }
                    HideDefectRing();
                    activeDefect = null;
                    RestorePausedTool();
                }
                activeKnobName = null;
                activeKnobTransform = null;
                if (temporarilySuspendedArcball && handInput != null)
                {
                    handInput.InputEnabled = true;
                    handInput.IsToolBusy = false;
                    temporarilySuspendedArcball = false;
                }
            }
        }

        private void HandleMechanicalGear5Drag(Camera cam, Vector2 pos, float movePx)
        {
            if (activeDefect == null) return;
            Transform gearTf = activeDefect.transform;
            Transform correctGear = clock != null ? clock.GetCorrectNode("Gear_5") : null;

            if (activeDefect.Progress < 0.45f)
            {
                // Stage 1: Seat Gear 5 onto its axle pin
                activeDefect.AdvanceProgress(movePx / 220f);
                if (correctGear != null)
                {
                    float seatT = Mathf.Clamp01(activeDefect.Progress / 0.45f);
                    gearTf.localPosition = Vector3.Lerp(gearTf.localPosition, correctGear.localPosition, seatT * 0.45f);
                }
                if (activeDefect.Progress >= 0.45f && !gearSeatedSoundPlayed)
                {
                    gearSeatedSoundPlayed = true;
                    if (correctGear != null) gearTf.localPosition = correctGear.localPosition;
                    if (Application.isPlaying)
                    {
                        CrazyRepair.Managers.RepairAudioManager.EnsureInstance().PlayGearClick();
                        CrazyRepair.Managers.HapticFeedbackManager.EnsureInstance().PlayTipContact();
                    }
                }
            }
            else
            {
                // Stage 2: Twist Gear 5 in an arc to mechanically mesh teeth
                Vector3 gearScreen = cam.WorldToScreenPoint(gearTf.position);
                Vector2 center = new Vector2(gearScreen.x, gearScreen.y);
                float deltaDeg = Vector2.SignedAngle(prevPointerPos - center, pos - center);
                gearTf.Rotate(Vector3.forward, deltaDeg, Space.Self);
                float twistAdvance = Mathf.Max(Mathf.Abs(deltaDeg) / 80f, movePx / 260f);
                activeDefect.AdvanceProgress(twistAdvance);
            }
        }

        private void EnsureDefectRing()
        {
            if (defectRingImage != null) return;
            Canvas canvas = GameObject.Find("ClockHUDCanvas")?.GetComponent<Canvas>() ?? FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            if (cachedDefectRingSprite == null)
                cachedDefectRingSprite = CreateDefectRingSprite(128, 0.72f, 0.96f);

            var go = new GameObject("DefectProgressRingHUD", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(canvas.transform, false);
            go.transform.SetAsLastSibling();
            defectRingImage = go.GetComponent<Image>();
            defectRingImage.sprite = cachedDefectRingSprite;
            defectRingImage.type = Image.Type.Filled;
            defectRingImage.fillMethod = Image.FillMethod.Radial360;
            defectRingImage.fillOrigin = (int)Image.Origin360.Top;
            defectRingImage.fillClockwise = true;
            defectRingImage.raycastTarget = false;
            defectRingImage.rectTransform.sizeDelta = new Vector2(84f, 84f);
            defectRingImage.enabled = false;
        }

        private static Sprite CreateDefectRingSprite(int size, float innerNorm, float outerNorm)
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

        private void UpdateDefectRing(Camera cam, Vector3 worldPos, float progress)
        {
            EnsureDefectRing();
            if (defectRingImage == null || cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z <= 0f) { HideDefectRing(); return; }
            Canvas canvas = defectRingImage.canvas;
            Camera uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (canvas != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(
                    canvas.transform as RectTransform, sp, uiCam, out Vector3 uiWorldPos))
            {
                defectRingImage.rectTransform.position = uiWorldPos;
            }
            else
            {
                defectRingImage.rectTransform.position = sp;
            }
            defectRingImage.fillAmount = Mathf.Clamp01(progress);
            defectRingImage.color = Color.Lerp(
                new Color(0.05f, 0.88f, 1.0f, 0.95f),
                new Color(0.15f, 0.96f, 0.45f, 1.0f),
                progress);
            defectRingImage.enabled = true;
        }

        private void HideDefectRing()
        {
            if (defectRingImage != null)
                defectRingImage.enabled = false;
        }

        private void RestorePausedTool()
        {
            if (pausedToolIndex != -1 && uiManager != null && uiManager.HeldToolIndex == -1)
            {
                uiManager.ToggleTool(pausedToolIndex);
            }
            pausedToolIndex = -1;
        }
    }
}
