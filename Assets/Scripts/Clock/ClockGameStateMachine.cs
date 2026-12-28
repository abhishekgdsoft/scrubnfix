using System;
using System.Collections;
using System.Collections.Generic;
using CrazyRepair.Managers;
using UnityEngine;

namespace CrazyRepair.Clock
{
    /// <summary>
    /// 9-stage state machine for the Twin-Bell Alarm Clock level:
    /// INTRO -> FLIP_AND_UNSCREW -> OPEN -> INSPECT -> REPAIR -> CLEAN -> REASSEMBLE -> SCREW_BACK -> POWER_ON.
    /// </summary>
    public class ClockGameStateMachine : MonoBehaviour
    {
        public enum ClockPhase
        {
            Intro,
            FlipAndUnscrew,
            Open,
            Inspect,
            Repair,
            Clean,
            Reassemble,
            ScrewBack,
            PowerOn,
            Completed
        }

        [SerializeField] private LevelData levelData;
        [SerializeField] private ClockController clock;
        [SerializeField] private PartMover partMover;
        [SerializeField] private HandInputController handInput;
        [SerializeField] private ScrewdriverTool screwdriverTool;
        [SerializeField] private SpongeTool spongeTool;
        [SerializeField] private GearTrain gearTrain;
        [SerializeField] private KnobController knobController;
        [SerializeField] private InspectHints inspectHints;
        [SerializeField] private UIManager uiManager;

        [Header("Scene-Scoped V2 Preview Layout (Optional)")]
        [SerializeField] private bool useV2PreviewLayout;
        [SerializeField] private float v2TopRowScale = 0.48f;
        [SerializeField] private Vector3 v2WorkCenter = new Vector3(0f, 0.045f, -0.090f);
        [SerializeField] private float v2WorkScaleBoost = 1.08f;

        private readonly List<ClockScrewInteractable> screws = new List<ClockScrewInteractable>();
        private readonly List<DefectTask> defects = new List<DefectTask>();
        private readonly List<WipeCleaner> cleaners = new List<WipeCleaner>();
        private readonly string[] reassembleOrder = { "Rear_Casing", "Movement", "Dial_Face", "Hands", "Front_Bezel", "Bell_Set" };
        private readonly string[] manualDismantleOrder = { "Rear_Casing", "Bell_Set", "Front_Bezel", "Dial_Face", "Hands" };
        private readonly string[] stageGroupNames = { "Movement", "Rear_Casing", "Bell_Set", "Front_Bezel", "Dial_Face", "Hands" };
        private readonly Dictionary<string, int> dismantledSlotByPart = new Dictionary<string, int>();
        private string centeredPartName = "Movement";
        private int dismantleIndex;
        private CrazyRepair.UI.SpeechBubbleHintUI bubbleHint;
        private ClockScrewdriverController cachedScrewdriverCtrl;
        private bool dismissedUnscrewBubble;
        private bool dismissedScrewBackBubble;
        private Transform currentWorkCenterRoot;

        private ClockPhase currentPhase = ClockPhase.Intro;
        private int reassembleIndex;
        private float levelElapsed;
        private int mistakes;
        private bool alarmRinging;
        private float tickAccum;

        public ClockPhase CurrentPhase => currentPhase;
        public string CenteredPartName => centeredPartName;
        public event Action<ClockPhase> OnPhaseChanged;

        public void Configure(
            LevelData data,
            ClockController clockCtrl,
            PartMover mover,
            HandInputController hand,
            ScrewdriverTool sd,
            SpongeTool sp,
            GearTrain gears,
            KnobController knobs,
            InspectHints hints,
            UIManager ui)
        {
            levelData = data;
            clock = clockCtrl;
            partMover = mover;
            handInput = hand;
            screwdriverTool = sd;
            spongeTool = sp;
            gearTrain = gears;
            knobController = knobs;
            inspectHints = hints;
            uiManager = ui;
        }

        private void Start()
        {
            Application.targetFrameRate = levelData != null ? levelData.targetFrameRate : 60;
            RepairAudioManager.EnsureInstance().PlayWorkshopBGM();
            if (clock != null)
            {
                clock.Initialize(levelData != null ? levelData.correctModel : null);
                SetupScrews();
                SetupDefects();
                SetupCleaners();
                if (gearTrain != null) gearTrain.Initialize(clock);
                if (knobController != null)
                {
                    knobController.Initialize(clock);
                    knobController.OnAlarmTriggered += HandleAlarmTriggered;
                }
            }

            if (handInput != null)
            {
                handInput.OnSwipeGesture += HandleSwipeGesture;
            }

            if (spongeTool != null)
            {
                spongeTool.SetCleanGate(
                    () => currentPhase == ClockPhase.Clean,
                    () => currentWorkCenterRoot,
                    msg =>
                    {
                        uiManager?.SetStatus(msg);
                        ShowRoundBubble(msg, clock != null ? clock.transform : null);
                    });
            }

            EnterPhase(ClockPhase.FlipAndUnscrew);
        }

        private void Update()
        {
            if (currentPhase != ClockPhase.Intro && currentPhase != ClockPhase.Completed)
                levelElapsed += Time.unscaledDeltaTime;

            if (currentPhase == ClockPhase.FlipAndUnscrew || currentPhase == ClockPhase.ScrewBack)
            {
                UpdateScrewGuidanceBubble();
            }
            else if (currentPhase == ClockPhase.Open)
            {
                if (UnityEngine.InputSystem.Pointer.current != null &&
                    UnityEngine.InputSystem.Pointer.current.press.wasPressedThisFrame &&
                    (UnityEngine.EventSystems.EventSystem.current == null || !UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()))
                {
                    TryDismantleTappedPart(UnityEngine.InputSystem.Pointer.current.position.ReadValue());
                }
            }
            else if (currentPhase == ClockPhase.Inspect || currentPhase == ClockPhase.Repair || currentPhase == ClockPhase.Clean)
            {
                if (UnityEngine.InputSystem.Pointer.current != null &&
                    UnityEngine.InputSystem.Pointer.current.press.wasPressedThisFrame &&
                    (UnityEngine.EventSystems.EventSystem.current == null || !UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()))
                {
                    TryCenterTappedTopPart(UnityEngine.InputSystem.Pointer.current.position.ReadValue());
                }
            }
            else if (currentPhase == ClockPhase.PowerOn)
            {
                if (!alarmRinging)
                {
                    bool pressed = false;
                    Vector2 tapPos = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
                    if (UnityEngine.InputSystem.Pointer.current != null &&
                        UnityEngine.InputSystem.Pointer.current.press.wasPressedThisFrame)
                    {
                        pressed = true;
                        tapPos = UnityEngine.InputSystem.Pointer.current.position.ReadValue();
                    }
#else
                    if (Input.GetMouseButtonDown(0))
                    {
                        pressed = true;
                        tapPos = Input.mousePosition;
                    }
#endif
                    if (pressed && (UnityEngine.EventSystems.EventSystem.current == null || !UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()))
                    {
                        TryHandleKnobTap(tapPos);
                    }
                }

                tickAccum += Time.unscaledDeltaTime;
                if (tickAccum >= 1f)
                {
                    tickAccum -= 1f;
                    if (knobController != null) knobController.TickSecondHand(1f);
                    RepairAudioManager.EnsureInstance().PlayTickTock();
                }
            }
        }

        public void StartRepairFromIntro()
        {
            if (currentPhase == ClockPhase.Intro)
                EnterPhase(ClockPhase.FlipAndUnscrew);
        }

        public void EnterPhase(ClockPhase phase)
        {
            currentPhase = phase;
            OnPhaseChanged?.Invoke(phase);

            switch (phase)
            {
                case ClockPhase.Intro:
                    uiManager?.SetStatus("Twin-Bell Alarm Clock — Tap Start to Repair!");
                    break;
                case ClockPhase.FlipAndUnscrew:
                    dismissedUnscrewBubble = false;
                    if (screwdriverTool != null) screwdriverTool.IsReinstallMode = false;
                    var sdcOff = FindFirstObjectByType<ClockScrewdriverController>(FindObjectsInactive.Include);
                    if (sdcOff != null) sdcOff.IsReinstallMode = false;
                    uiManager?.SetStatus($"Double-tap to flip & remove screws (0/{screws.Count})");
                    break;
                case ClockPhase.Open:
                    dismantleIndex = 0;
                    dismantledSlotByPart.Clear();
                    centeredPartName = "Movement";
                    uiManager?.DeselectAllTools();
                    if (clock != null)
                        clock.transform.localRotation = Quaternion.Euler(14f, 180f, 0f);
                    uiManager?.SetStatus($"Tap clock to dismantle parts ({dismantleIndex}/{manualDismantleOrder.Length}): {manualDismantleOrder[0]}");
                    ShowRoundBubble("Tap clock parts to dismantle!", clock != null ? clock.transform : null);
                    break;
                case ClockPhase.Inspect:
                    uiManager?.SetBlowButtonVisible(false);
                    TriggerBlowDust();
                    break;
                case ClockPhase.Repair:
                    uiManager?.SetBlowButtonVisible(false);
                    uiManager?.DeselectAllTools();
                    if (centeredPartName == "Movement" && clock != null && clock.Movement != null)
                    {
                        currentWorkCenterRoot = clock.Movement;
                        handInput?.SetActiveTarget(clock.Movement, clock.Movement.localScale);
                    }
                    UpdateDefectProgressUI();
                    ShowRoundBubble("Tap or drag glowing part to fix!");
                    break;
                case ClockPhase.Clean:
                    dismissedUnscrewBubble = true;
                    HideRoundBubble();
                    inspectHints?.SetCleanDotsVisible(true);
                    UpdateCleanProgressUI();
                    break;
                case ClockPhase.Reassemble:
                    inspectHints?.SetCleanDotsVisible(false);
                    StartGuidedReassemble();
                    break;
                case ClockPhase.ScrewBack:
                    dismissedScrewBackBubble = false;
                    if (clock != null)
                    {
                        clock.transform.localRotation = Quaternion.Euler(14f, 180f, 0f);
                        currentWorkCenterRoot = clock.transform;
                        handInput?.SetActiveTarget(clock.transform, Vector3.one);
                    }
                    if (screwdriverTool != null) screwdriverTool.IsReinstallMode = true;
                    var sdcOn = FindFirstObjectByType<ClockScrewdriverController>(FindObjectsInactive.Include);
                    if (sdcOn != null) sdcOn.IsReinstallMode = true;
                    uiManager?.SetStatus($"Screw back clockwise (0/{screws.Count})");
                    ShowRoundBubble("Hold screwdriver on each screw hole!", clock != null ? clock.transform : null);
                    break;
                case ClockPhase.PowerOn:
                    HideRoundBubble();
                    uiManager?.DeselectAllTools();
                    if (clock != null)
                    {
                        clock.transform.localRotation = Quaternion.Euler(14f, 180f, 0f);
                        handInput?.SetActiveTarget(clock.transform, clock.transform.localScale);
                        Transform timeKnob = clock.GetNode("Knob_Time");
                        Transform alarmKnob = clock.GetNode("Knob_Alarm");
                        EnsureKnobCollider(timeKnob);
                        EnsureKnobCollider(alarmKnob);
                        inspectHints?.CreateDotForKnob("time", timeKnob);
                        inspectHints?.CreateDotForKnob("alarm", alarmKnob);
                    }
                    if (gearTrain != null) gearTrain.SetRunning(true);
                    uiManager?.SetStatus("Tap either black knob on back to ring alarm!");
                    ShowRoundBubble("Tap either black knob on back!", clock != null ? clock.transform : null);
                    break;
                case ClockPhase.Completed:
                    int stars = ComputeStars();
                    int idx = levelData != null ? levelData.levelIndex : 1;
                    SaveSystem.SaveStars(idx, stars);
                    SaveSystem.UnlockLevel(idx + 1);
                    uiManager?.ShowLevelComplete(stars);
                    break;
            }
        }

        private void SetupScrews()
        {
            screws.Clear();
            Transform rearCover = clock != null ? (clock.GetNode("Rear_Shell") ?? clock.GetNode("Rear_Casing")) : null;
            for (int i = 1; i <= 4; i++)
            {
                Transform sTf = clock.GetNode("Screw_" + i);
                if (sTf == null) continue;
                // Scale screws slightly up for clear visibility & proportional screwdriver tip fit
                sTf.localScale = sTf.localScale * 1.35f;
                SphereCollider sc = sTf.GetComponent<SphereCollider>();
                if (sc == null) sc = sTf.gameObject.AddComponent<SphereCollider>();
                sc.isTrigger = true;
                sc.radius = Mathf.Max(sc.radius, 0.018f);

                var zone = sTf.GetComponent<CrazyRepair.Repair.ScrewInteractionZone>();
                if (zone == null) zone = sTf.gameObject.AddComponent<CrazyRepair.Repair.ScrewInteractionZone>();
                zone.Configure("Screw_" + i, sTf.GetComponentInChildren<MeshRenderer>(true));

                ClockScrewInteractable s = sTf.GetComponent<ClockScrewInteractable>();
                if (s == null) s = sTf.gameObject.AddComponent<ClockScrewInteractable>();
                s.Initialize(rusty: true, rearCoverParent: rearCover);
                s.OnUnscrewed += _ => CheckAllScrewsRemoved();
                s.OnReinstalled += _ => CheckAllScrewsReinstalled();
                screws.Add(s);
            }
        }

        private void SetupDefects()
        {
            defects.Clear();
            var types = new[]
            {
                ("hand_minute", "Straighten Minute Hand", DefectTask.DefectType.StraightenMinuteHand, "Hand_Minute"),
                ("hand_second", "Repair Second Hand", DefectTask.DefectType.AttachSecondHand, "Hand_Second"),
                ("gear_5", "Seat & Mesh Gear 5", DefectTask.DefectType.SeatGear5, "Gear_5"),
                ("mainspring", "Reconnect & Wind Mainspring", DefectTask.DefectType.WindMainspring, "Mainspring"),
                ("bell_right", "Fix Right Bell & Stud", DefectTask.DefectType.FixRightBellAndStud, "Bell_Right"),
                ("hammer", "Straighten & Test Hammer", DefectTask.DefectType.StraightenHammer, "Hammer"),
                ("leg_right", "Straighten Right Leg", DefectTask.DefectType.StraightenRightLeg, "Leg_Right"),
                ("glass", "Replace Cracked Glass", DefectTask.DefectType.ReplaceCrackedGlass, "Glass")
            };

            for (int i = 0; i < types.Length; i++)
            {
                Transform target = clock.GetNode(types[i].Item4);
                if (target == null) continue;
                EnsureInteractiveCollider(target, types[i].Item4.StartsWith("Hand_"));
                DefectTask task = target.gameObject.AddComponent<DefectTask>();
                task.Initialize(this.clock, types[i].Item1, types[i].Item2, types[i].Item3);
                task.OnCompleted += HandleDefectCompleted;
                defects.Add(task);
                inspectHints?.CreateDotForDefect(types[i].Item1, target);
            }

            if (clock.HandHour != null) EnsureInteractiveCollider(clock.HandHour, true);
            if (clock.HandSecondBrokenPiece != null) EnsureInteractiveCollider(clock.HandSecondBrokenPiece, true);
            Transform legR = clock.GetNode("Leg_Right");
            if (legR != null)
            {
                BoxCollider legBc = legR.GetComponent<BoxCollider>();
                if (legBc == null) legBc = legR.gameObject.AddComponent<BoxCollider>();
                legBc.size = Vector3.Max(legBc.size, new Vector3(0.028f, 0.028f, 0.024f));
            }
            Transform footR = clock.GetNode("Foot_Right");
            if (footR != null) EnsureInteractiveCollider(footR, true);
        }

        private static void EnsureInteractiveCollider(Transform tf, bool isThinHand)
        {
            BoxCollider bc = tf.GetComponent<BoxCollider>();
            if (bc == null) bc = tf.gameObject.AddComponent<BoxCollider>();
            if (isThinHand)
            {
                bc.size = Vector3.Max(bc.size, new Vector3(0.018f, 0.018f, 0.014f));
            }
        }

        private void SetupCleaners()
        {
            cleaners.Clear();
            string[] cleanNodes = { "Rear_Shell", "Dial_Disc", "Bezel_Ring", "Bell_Left", "Bell_Right", "Knob_Time", "Knob_Alarm", "Mainspring" };
            for (int i = 0; i < cleanNodes.Length; i++)
            {
                Transform t = clock.GetNode(cleanNodes[i]);
                Transform c = clock.GetCorrectNode(cleanNodes[i]);
                if (t == null) continue;
                Renderer r = t.GetComponent<Renderer>();
                Renderer cr = c != null ? c.GetComponent<Renderer>() : null;
                EnsureInteractiveCollider(t, cleanNodes[i] == "Bezel_Ring" || cleanNodes[i] == "Mainspring");
                WipeCleaner wc = t.gameObject.AddComponent<WipeCleaner>();
                wc.Initialize(r, r != null ? r.sharedMaterial : null, cr != null ? cr.sharedMaterial : null);
                string cleanId = cleanNodes[i];
                inspectHints?.CreateDotForClean(cleanId, t);
                wc.OnCleanCompleted += _ =>
                {
                    inspectHints?.HideDot("clean_" + cleanId);
                    CheckAllCleaned();
                };
                cleaners.Add(wc);
            }
        }

        private void HandleSwipeGesture(Vector2 swipe)
        {
            if (currentPhase == ClockPhase.FlipAndUnscrew || currentPhase == ClockPhase.ScrewBack)
            {
                UpdateScrewGuidanceBubble();
            }
            else if (currentPhase == ClockPhase.Open)
            {
                DismantleNextPartToMat();
            }
        }

        /// <summary>
        /// Manually dismantles the next part 1-by-1 into a world-space viewport-projected
        /// horizontal top row strictly inside the blue repair mat, keeping Movement centered.
        /// </summary>
        public void TryDismantleTappedPart(Vector2 screenPos)
        {
            if (currentPhase != ClockPhase.Open || clock == null) return;
            Camera cam = Camera.main;
            if (cam == null)
            {
                DismantleNextPartToMat();
                return;
            }

            Ray ray = cam.ScreenPointToRay(screenPos);
            RaycastHit[] hits = Physics.RaycastAll(ray, 10f);
            for (int i = 0; i < hits.Length; i++)
            {
                Transform hitTf = hits[i].transform;
                for (int j = dismantleIndex; j < manualDismantleOrder.Length; j++)
                {
                    Transform candidate = clock.GetNode(manualDismantleOrder[j]);
                    if (candidate != null && (hitTf == candidate || hitTf.IsChildOf(candidate)))
                    {
                        DismantleSpecificPart(j);
                        return;
                    }
                }
            }
            DismantleNextPartToMat();
        }

        public void DismantleNextPartToMat()
        {
            if (currentPhase != ClockPhase.Open || clock == null || dismantleIndex >= manualDismantleOrder.Length)
                return;
            DismantleSpecificPart(dismantleIndex);
        }

        private void DismantleSpecificPart(int orderIndex)
        {
            string nodeName = manualDismantleOrder[orderIndex];
            if (orderIndex != dismantleIndex)
            {
                // Swap so sequential tracking remains consistent
                string tmp = manualDismantleOrder[dismantleIndex];
                manualDismantleOrder[dismantleIndex] = nodeName;
                manualDismantleOrder[orderIndex] = tmp;
            }

            Transform part = clock.GetNode(nodeName);
            int slotIndex = dismantleIndex;
            dismantledSlotByPart[nodeName] = slotIndex;
            Vector3 worldSlot = GetSlotWorldForCurrentLayout(slotIndex);
            Quaternion uprightMatRot = Quaternion.Euler(14f, 180f, 0f);
            float topScale = useV2PreviewLayout ? v2TopRowScale : 0.38f;
            Vector3 compactScale = Vector3.one * topScale;

            dismantleIndex++;
            if (part != null)
            {
                part.SetParent(null, true);
                // Offset slot by bounds center so the visual mesh centers squarely inside the mat slot
                Vector3 boundsOffset = ComputeHierarchyBoundsCenter(part) - part.position;
                Vector3 centeredTarget = worldSlot - boundsOffset * topScale;
                RepairAudioManager.EnsureInstance().PlayPartDetach();
                HapticFeedbackManager.EnsureInstance().PlaySnap();
                partMover?.MoveWorld(part, centeredTarget, uprightMatRot, compactScale, 0.42f, () =>
                {
                    var interactable = part.GetComponent<CrazyRepair.Repair.Interactable3DObject>();
                    if (interactable == null) interactable = part.gameObject.AddComponent<CrazyRepair.Repair.Interactable3DObject>();
                    interactable.SetAllowMove(true);
                    interactable.ConfigureBounds(new Vector2(0.18f, 0.24f));
                    interactable.SyncFromCurrentTransform();

                    if (dismantleIndex >= manualDismantleOrder.Length)
                        EnterPhase(ClockPhase.Inspect);
                    else
                        uiManager?.SetStatus($"Tap back parts to dismantle ({dismantleIndex}/{manualDismantleOrder.Length}): {manualDismantleOrder[dismantleIndex]}");
                });
            }
            else if (dismantleIndex >= manualDismantleOrder.Length)
            {
                EnterPhase(ClockPhase.Inspect);
            }
        }

        private static Vector3 ComputeHierarchyBoundsCenter(Transform root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return root.position;
            Bounds combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                combined.Encapsulate(renderers[i].bounds);
            return combined.center;
        }

        private Vector3 GetSlotWorldForCurrentLayout(int index)
        {
            if (useV2PreviewLayout)
            {
                Vector3[] v2Slots =
                {
                    new Vector3(-0.112f, 0.045f, 0.270f), // Rear_Casing
                    new Vector3(-0.022f, 0.045f, 0.270f), // Bell_Set
                    new Vector3( 0.068f, 0.045f, 0.270f), // Front_Bezel
                    new Vector3(-0.068f, 0.045f, 0.195f), // Dial_Face
                    new Vector3( 0.022f, 0.045f, 0.195f)  // Hands
                };
                return v2Slots[Mathf.Clamp(index, 0, v2Slots.Length - 1)];
            }
            return GetViewportMatSlotWorld(index);
        }

        private static Vector3 GetViewportMatSlotWorld(int index)
        {
            // Clean 3+2 grid strictly inside the upper area of the blue repair mat,
            // reserving the top-right corner for the 4 fixed screws and leaving the center-lower mat open
            Vector3[] slots =
            {
                new Vector3(-0.115f, 0.045f, 0.215f), // Rear_Casing
                new Vector3(-0.025f, 0.045f, 0.215f), // Bell_Set
                new Vector3( 0.065f, 0.045f, 0.215f), // Front_Bezel
                new Vector3(-0.070f, 0.045f, 0.140f), // Dial_Face
                new Vector3( 0.020f, 0.045f, 0.140f)  // Hands
            };
            return slots[Mathf.Clamp(index, 0, slots.Length - 1)];
        }

        public void TriggerExplodeAnimation()
        {
            if (clock == null) return;
            for (int i = 0; i < manualDismantleOrder.Length; i++)
            {
                string nodeName = manualDismantleOrder[i];
                Transform part = clock.GetNode(nodeName);
                if (part == null) continue;
                part.SetParent(null, true);
                part.position = GetViewportMatSlotWorld(i);
                part.rotation = Quaternion.Euler(14f, 180f, 0f);
                part.localScale = Vector3.one * 0.38f;
            }
            dismantleIndex = manualDismantleOrder.Length;
            EnterPhase(ClockPhase.Inspect);
        }

        public void TriggerBlowDust()
        {
            if (currentPhase == ClockPhase.Inspect)
                EnterPhase(ClockPhase.Repair);
        }

        private void StartGuidedReassemble()
        {
            uiManager?.DeselectAllTools();
            if (clock == null) return;

            // Orient clock cleanly at center facing front so Dial_Face & Gears read right-side up
            clock.transform.position = new Vector3(0f, 0.045f, -0.045f);
            clock.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
            handInput?.SetActiveTarget(clock.transform, clock.transform.localScale);

            // Auto-place Rear_Casing first as the starting base so user has a clear 3D target
            Transform rearCasing = clock.GetNode(reassembleOrder[0]);
            if (rearCasing != null)
            {
                var i3d = rearCasing.GetComponent<CrazyRepair.Repair.Interactable3DObject>();
                if (i3d != null) i3d.enabled = false;
                if (rearCasing.parent != clock.transform)
                    rearCasing.SetParent(clock.transform, true);
                rearCasing.localScale = Vector3.one;
                partMover?.MoveLocal(rearCasing, clock.GetAssembledLocalPosition(reassembleOrder[0]), clock.GetAssembledLocalRotation(reassembleOrder[0]), 0.35f);
            }

            // Park the remaining 5 parts neatly in the top-row slots (no off-mat drift)
            Quaternion topRot = Quaternion.Euler(14f, 0f, 0f);
            float topScale = useV2PreviewLayout ? v2TopRowScale : 0.40f;
            for (int i = 1; i < reassembleOrder.Length; i++)
            {
                Transform p = clock.GetNode(reassembleOrder[i]);
                if (p == null) continue;
                var i3d = p.GetComponent<CrazyRepair.Repair.Interactable3DObject>();
                if (i3d != null) i3d.enabled = false;
                if (p.parent != null) p.SetParent(null, true);
                Vector3 slot = GetSlotWorldForCurrentLayout(i - 1);
                Vector3 boundsOffset = ComputeHierarchyBoundsCenter(p) - p.position;
                Vector3 targetPos = slot - boundsOffset * topScale;
                partMover?.MoveWorld(p, targetPos, topRot, Vector3.one * topScale, 0.32f);
            }

            reassembleIndex = 1;
            UpdateReassembleGuidance();
            ShowRoundBubble("Tap or drag glowing part to Clock!");
        }

        private void EnsureSpeechBubble()
        {
            if (bubbleHint != null) return;
            bubbleHint = FindFirstObjectByType<CrazyRepair.UI.SpeechBubbleHintUI>(FindObjectsInactive.Include);
            if (bubbleHint != null) return;

            Canvas canvas = GameObject.Find("ClockHUDCanvas")?.GetComponent<Canvas>() ?? FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            var go = new GameObject("ClockSpeechBubbleHint", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image), typeof(CanvasGroup), typeof(UnityEngine.UI.HorizontalLayoutGroup), typeof(UnityEngine.UI.ContentSizeFitter));
            go.transform.SetParent(canvas.transform, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);

            var bg = go.GetComponent<UnityEngine.UI.Image>();
            Sprite bubbleSpr = Resources.Load<Sprite>("UI/Speech_Bubble_HD");
            if (bubbleSpr != null)
            {
                bg.sprite = bubbleSpr;
                bg.type = UnityEngine.UI.Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 1.6f;
                bg.color = new Color(1f, 0.985f, 0.94f, 0.98f);
            }
            else
            {
                bg.sprite = CreateRoundedBubbleSprite(160, 64, 30);
                bg.type = UnityEngine.UI.Image.Type.Sliced;
                bg.color = new Color(1.0f, 0.96f, 0.86f, 0.97f);
            }
            bg.raycastTarget = false;

            var shadow = go.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color(0.18f, 0.10f, 0.04f, 0.25f);
            shadow.effectDistance = new Vector2(0f, -4f);

            var hlg = go.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(62, 62, 22, 28);
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var csf = go.GetComponent<UnityEngine.UI.ContentSizeFitter>();
            csf.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            var cg = go.GetComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;

            var txtGo = new GameObject("MessageText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TMPro.TextMeshProUGUI), typeof(UnityEngine.UI.LayoutElement));
            txtGo.transform.SetParent(go.transform, false);
            var tmp = txtGo.GetComponent<TMPro.TextMeshProUGUI>();
            tmp.fontSize = 22f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 17f;
            tmp.fontSizeMax = 22f;
            tmp.fontStyle = TMPro.FontStyles.Bold;
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            tmp.textWrappingMode = TMPro.TextWrappingModes.Normal;
            tmp.color = new Color(0.24f, 0.14f, 0.06f, 1f);
            tmp.raycastTarget = false;

            var le = txtGo.GetComponent<UnityEngine.UI.LayoutElement>();
            le.preferredWidth = 290f;
            le.minWidth = 140f;
            le.flexibleWidth = 0f;

            bubbleHint = go.AddComponent<CrazyRepair.UI.SpeechBubbleHintUI>();
            bubbleHint.Configure(rt, cg, null, tmp, Camera.main);
        }

        private static Sprite CreateRoundedBubbleSprite(int w, int h, float r)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            float hw = w * 0.5f, hh = h * 0.5f;
            float bx = hw - r, by = hh - r;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x - hw + 0.5f) - bx, 0f);
                    float dy = Mathf.Max(Mathf.Abs(y - hh + 0.5f) - by, 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - r;
                    float a = Mathf.Clamp01(1f - dist);
                    Color c = dist > -2.5f ? new Color(0.76f, 0.65f, 0.48f, a) : new Color(1f, 1f, 1f, a);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r * 0.6f, r, r * 0.6f));
        }

        private void ShowRoundBubble(string message, Transform target = null)
        {
            EnsureSpeechBubble();
            bubbleHint?.ShowHint(message, null, target);
        }

        private void HideRoundBubble()
        {
            bubbleHint?.HideHint();
        }

        private void UpdateReassembleGuidance()
        {
            if (reassembleIndex >= reassembleOrder.Length) return;
            string nextNode = reassembleOrder[reassembleIndex];
            inspectHints?.HighlightReassembleTarget(clock != null ? clock.GetNode(nextNode) : null);
            int totalSteps = reassembleOrder.Length - 1;
            float prog = (float)(reassembleIndex - 1) / Mathf.Max(1, totalSteps);
            uiManager?.SetProgress(prog, $"Tap or drag glowing {nextNode.Replace('_', ' ')} to Clock! ({reassembleIndex}/{totalSteps})");
        }

        private void TryCenterTappedTopPart(Vector2 screenPos)
        {
            if (clock == null) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            Ray ray = cam.ScreenPointToRay(screenPos);
            RaycastHit[] hits = Physics.RaycastAll(ray, 10f);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            // Never steal a tap that hit the currently centered part;
            // allow tapping any top-row parked part (even if it has an unfixed defect) to bring it to center.
            Transform centeredRoot = clock.GetNode(centeredPartName);
            for (int i = 0; i < hits.Length; i++)
            {
                Transform hitTf = hits[i].transform;
                if (centeredRoot != null && (hitTf == centeredRoot || hitTf.IsChildOf(centeredRoot)))
                    return;

                for (int g = 0; g < stageGroupNames.Length; g++)
                {
                    string groupName = stageGroupNames[g];
                    if (groupName == centeredPartName) continue;
                    Transform candidate = clock.GetNode(groupName);
                    if (candidate != null && (hitTf == candidate || hitTf.IsChildOf(candidate)))
                    {
                        CenterComponentForWork(groupName);
                        return;
                    }
                }
            }
        }

        public void CenterComponentForWork(string targetGroup)
        {
            if (clock == null || string.IsNullOrEmpty(targetGroup) || targetGroup == centeredPartName)
                return;
            if (!dismantledSlotByPart.TryGetValue(targetGroup, out int slotIndex))
                return;

            string outgoingGroup = centeredPartName;
            Transform incoming = clock.GetNode(targetGroup);
            Transform outgoing = clock.GetNode(outgoingGroup);
            Quaternion uprightMatRot = Quaternion.Euler(14f, 180f, 0f);
            float topScale = useV2PreviewLayout ? v2TopRowScale : 0.38f;
            Vector3 compactScale = Vector3.one * topScale;
            Vector3 worldSlot = GetSlotWorldForCurrentLayout(slotIndex);

            dismantledSlotByPart.Remove(targetGroup);
            dismantledSlotByPart[outgoingGroup] = slotIndex;
            centeredPartName = targetGroup;

            if (outgoing != null)
            {
                if (outgoing.parent != null) outgoing.SetParent(null, true);
                Vector3 outOffset = ComputeHierarchyBoundsCenter(outgoing) - outgoing.position;
                Vector3 outTarget = worldSlot - outOffset * topScale;
                var outInteractable = outgoing.GetComponent<CrazyRepair.Repair.Interactable3DObject>();
                if (outInteractable != null) outInteractable.enabled = true;
                partMover?.MoveWorld(outgoing, outTarget, uprightMatRot, compactScale, 0.32f);
            }

            if (incoming != null)
            {
                float medScale = GetMediumWorkScale(targetGroup) * (useV2PreviewLayout ? v2WorkScaleBoost : 1f);
                Vector3 workScale = Vector3.one * medScale;
                Vector3 workCenter = useV2PreviewLayout ? v2WorkCenter : new Vector3(0f, 0.045f, -0.035f);
                Vector3 inOffset = ComputeHierarchyBoundsCenter(incoming) - incoming.position;
                Vector3 inScaleRatio = incoming.localScale.x > 0.001f ? (medScale / incoming.localScale.x) * Vector3.one : Vector3.one;
                Vector3 scaledOffset = Vector3.Scale(inOffset, inScaleRatio);
                // Clamp offset so off-center sub-pieces (e.g. broken hand piece) never push the part out of the mat center
                scaledOffset = Vector3.ClampMagnitude(scaledOffset, 0.045f);
                Vector3 inTarget = workCenter - scaledOffset;

                var inInteractable = incoming.GetComponent<CrazyRepair.Repair.Interactable3DObject>();
                if (inInteractable != null)
                {
                    inInteractable.SetAllowMove(false);
                    inInteractable.enabled = false;
                }

                partMover?.MoveWorld(incoming, inTarget, uprightMatRot, workScale, 0.32f);
                currentWorkCenterRoot = incoming;
                handInput?.SetActiveTarget(incoming, workScale);
            }

            if (Application.isPlaying)
                HapticFeedbackManager.EnsureInstance().PlaySnap();
            if (currentPhase == ClockPhase.Repair)
                UpdateDefectProgressUI();
            else if (currentPhase == ClockPhase.Clean)
                UpdateCleanProgressUI();
            else
                uiManager?.SetStatus($"Working on {targetGroup} — tap any top part to switch");
        }

        private static float GetMediumWorkScale(string groupName)
        {
            switch (groupName)
            {
                case "Hands": return 1.65f;
                case "Bell_Set": return 1.45f;
                case "Dial_Face": return 1.25f;
                case "Front_Bezel": return 1.15f;
                default: return 1.05f;
            }
        }

        private void UpdateScrewGuidanceBubble()
        {
            if (cachedScrewdriverCtrl == null)
                cachedScrewdriverCtrl = FindFirstObjectByType<ClockScrewdriverController>(FindObjectsInactive.Include);

            bool engaged = cachedScrewdriverCtrl != null && (cachedScrewdriverCtrl.IsEngaged || cachedScrewdriverCtrl.IsAnimatingSpin);
            if (currentPhase == ClockPhase.FlipAndUnscrew)
            {
                if (engaged || dismissedUnscrewBubble)
                {
                    dismissedUnscrewBubble = true;
                    HideRoundBubble();
                    return;
                }
                if (clock != null && Camera.main != null)
                {
                    Vector3 toCam = (Camera.main.transform.position - clock.transform.position).normalized;
                    float backFacing = Vector3.Dot(-clock.transform.forward, toCam);
                    if (backFacing < 0.15f)
                    {
                        ShowRoundBubble("Flip clock to the back!", clock.transform);
                    }
                    else
                    {
                        Transform s1 = screws.Count > 0 && screws[0] != null ? screws[0].transform : clock.transform;
                        ShowRoundBubble("Hold screwdriver on the screw!", s1);
                    }
                }
            }
            else if (currentPhase == ClockPhase.ScrewBack)
            {
                if (engaged || dismissedScrewBackBubble)
                {
                    dismissedScrewBackBubble = true;
                    HideRoundBubble();
                }
            }
        }

        private void CheckAllScrewsRemoved()
        {
            dismissedUnscrewBubble = true;
            HideRoundBubble();
            int removed = 0;
            for (int i = 0; i < screws.Count; i++)
                if (screws[i].State == ClockScrewInteractable.ScrewState.RemovedInTray) removed++;
            uiManager?.SetStatus($"Screws removed: {removed}/{screws.Count}");
            if (removed == screws.Count) EnterPhase(ClockPhase.Open);
        }

        private void CheckAllScrewsReinstalled()
        {
            dismissedScrewBackBubble = true;
            HideRoundBubble();
            int installed = 0;
            for (int i = 0; i < screws.Count; i++)
                if (screws[i].State == ClockScrewInteractable.ScrewState.Installed) installed++;
            uiManager?.SetStatus($"Screws tightened: {installed}/{screws.Count}");
            if (installed == screws.Count) EnterPhase(ClockPhase.PowerOn);
        }

        private void HandleDefectCompleted(DefectTask task)
        {
            HideRoundBubble();
            inspectHints?.MarkSeenOrFixed(task.DefectId);
            if (task.Type == DefectTask.DefectType.SeatGear5 && gearTrain != null)
            {
                gearTrain.SetMeshed(true);
                gearTrain.FlickTest();
                RepairAudioManager.EnsureInstance().PlayGearClick();
            }
            else if (task.Type == DefectTask.DefectType.WindMainspring)
            {
                RepairAudioManager.EnsureInstance().PlaySpringTwang();
            }

            UpdateDefectProgressUI();
            if (AllDefectsComplete()) EnterPhase(ClockPhase.Clean);
        }

        private void UpdateDefectProgressUI()
        {
            int done = 0;
            DefectTask nextTask = null;
            for (int i = 0; i < defects.Count; i++)
            {
                if (defects[i].IsCompleted) done++;
                else if (nextTask == null) nextTask = defects[i];
            }
            string label = nextTask != null
                ? $"Next Fix: {nextTask.DisplayName} ({done}/{defects.Count})"
                : $"Repairs: {done}/{defects.Count}";
            uiManager?.SetProgress(defects.Count > 0 ? (float)done / defects.Count : 1f, label);
        }

        private bool AllDefectsComplete()
        {
            for (int i = 0; i < defects.Count; i++)
                if (!defects[i].IsCompleted) return false;
            return true;
        }

        private void CheckAllCleaned()
        {
            UpdateCleanProgressUI();
            for (int i = 0; i < cleaners.Count; i++)
                if (!cleaners[i].IsCleaned) return;
            EnterPhase(ClockPhase.Reassemble);
        }

        private void UpdateCleanProgressUI()
        {
            int done = 0;
            WipeCleaner nextCleaner = null;
            for (int i = 0; i < cleaners.Count; i++)
            {
                if (cleaners[i].IsCleaned) done++;
                else if (nextCleaner == null) nextCleaner = cleaners[i];
            }
            string nextName = nextCleaner != null ? nextCleaner.gameObject.name.Replace('_', ' ') : "All Done";
            string label = nextCleaner != null
                ? $"Next Clean: {nextName} ({done}/{cleaners.Count})"
                : $"Cleaned: {done}/{cleaners.Count}";
            uiManager?.SetProgress(cleaners.Count > 0 ? (float)done / cleaners.Count : 1f, label);
        }

        public bool TrySnapReassemblePart(string nodeName)
        {
            if (currentPhase != ClockPhase.Reassemble || reassembleIndex >= reassembleOrder.Length) return false;
            if (nodeName != reassembleOrder[reassembleIndex])
            {
                mistakes++;
                partMover?.Jiggle(clock.GetNode(nodeName));
                HapticFeedbackManager.EnsureInstance().PlayError();
                uiManager?.SetStatus($"Tap or drag glowing {reassembleOrder[reassembleIndex].Replace('_', ' ')} first!");
                return false;
            }

            Transform part = clock.GetNode(nodeName);
            if (part != null)
            {
                var i3d = part.GetComponent<CrazyRepair.Repair.Interactable3DObject>();
                if (i3d != null) i3d.enabled = false;
                if (part.parent != clock.transform)
                    part.SetParent(clock.transform, true);
                part.localScale = Vector3.one;
            }
            partMover?.MoveLocal(part, clock.GetAssembledLocalPosition(nodeName), clock.GetAssembledLocalRotation(nodeName), 0.35f);
            RepairAudioManager.EnsureInstance().PlaySnapClick();
            HapticFeedbackManager.EnsureInstance().PlaySnap();
            reassembleIndex++;

            if (reassembleIndex >= reassembleOrder.Length)
            {
                inspectHints?.HideReassembleHighlight();
                EnterPhase(ClockPhase.ScrewBack);
            }
            else
            {
                UpdateReassembleGuidance();
            }
            return true;
        }

        private static void EnsureKnobCollider(Transform knob)
        {
            if (knob == null) return;
            Collider existing = knob.GetComponent<Collider>();
            if (existing != null)
            {
                existing.enabled = true;
                return;
            }
            BoxCollider bc = knob.gameObject.AddComponent<BoxCollider>();
            MeshFilter mf = knob.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                bc.center = mf.sharedMesh.bounds.center;
                bc.size = mf.sharedMesh.bounds.size + new Vector3(0.03f, 0.03f, 0.03f);
            }
        }

        private void TryHandleKnobTap(Vector2 screenPos)
        {
            if (clock == null || alarmRinging) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            Transform timeKnob = clock.GetNode("Knob_Time");
            Transform alarmKnob = clock.GetNode("Knob_Alarm");
            bool hitKnob = false;

            Ray ray = cam.ScreenPointToRay(screenPos);
            RaycastHit[] hits = Physics.RaycastAll(ray, 10f);
            for (int i = 0; i < hits.Length; i++)
            {
                Transform ht = hits[i].transform;
                if (ht == null) continue;
                if ((timeKnob != null && (ht == timeKnob || ht.IsChildOf(timeKnob))) ||
                    (alarmKnob != null && (ht == alarmKnob || ht.IsChildOf(alarmKnob))))
                {
                    hitKnob = true;
                    break;
                }
            }

            // Generous screen-space fallback so tapping either black knob dot always works smoothly on mobile
            if (!hitKnob)
            {
                float maxDist = Mathf.Max(56f, Screen.width * 0.065f);
                if (IsNearScreenPoint(cam, timeKnob, screenPos, maxDist) ||
                    IsNearScreenPoint(cam, alarmKnob, screenPos, maxDist))
                {
                    hitKnob = true;
                }
            }

            if (!hitKnob) return;

            if (Application.isPlaying)
                HapticFeedbackManager.EnsureInstance().PlaySnap();

            if (knobController != null) knobController.TriggerAlarmFromKnobTap();
            else HandleAlarmTriggered();
        }

        private static bool IsNearScreenPoint(Camera cam, Transform target, Vector2 screenPos, float maxDist)
        {
            if (target == null) return false;
            Renderer r = target.GetComponentInChildren<Renderer>();
            Vector3 worldPt = r != null ? r.bounds.center : target.position;
            Vector3 sp = cam.WorldToScreenPoint(worldPt);
            if (sp.z <= 0f) return false;
            return Vector2.Distance(new Vector2(sp.x, sp.y), screenPos) <= maxDist;
        }

        private void HandleAlarmTriggered()
        {
            if (alarmRinging) return;
            alarmRinging = true;
            StartCoroutine(AlarmRingRoutine());
        }

        private IEnumerator AlarmRingRoutine()
        {
            HideRoundBubble();
            inspectHints?.HideDot("knob_time");
            inspectHints?.HideDot("knob_alarm");
            uiManager?.SetStatus("Alarm Ringing! Clock Repaired!");
            RepairAudioManager.EnsureInstance().PlayBellRing();

            Vector3 basePos = clock != null ? clock.transform.position : Vector3.zero;
            if (clock != null)
                clock.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);

            float t = 0f;
            float hapticTimer = 0f;
            while (t < 2.2f)
            {
                t += Time.unscaledDeltaTime;
                hapticTimer += Time.unscaledDeltaTime;
                if (hapticTimer >= 0.18f)
                {
                    hapticTimer = 0f;
                    if (Application.isPlaying)
                        HapticFeedbackManager.EnsureInstance().PlayRatchetPulse();
                }

                if (clock != null)
                {
                    float sway = Mathf.Sin(t * 48f);
                    clock.transform.position = basePos + Vector3.right * (sway * 0.006f);
                    clock.transform.localRotation = Quaternion.Euler(14f, 0f, sway * 4.5f);
                }
                if (clock.Hammer != null)
                    clock.Hammer.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 42f) * 18f);
                if (clock.BellLeft != null)
                    clock.BellLeft.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 50f) * 4f);
                if (clock.BellRight != null)
                    clock.BellRight.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Sin(t * 50f) * 4f);
                yield return null;
            }

            if (clock != null)
            {
                clock.transform.position = basePos;
                clock.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
            }
            EnterPhase(ClockPhase.Completed);
        }

        private int ComputeStars()
        {
            Vector3 par = levelData != null ? levelData.parStarsSeconds : new Vector3(180f, 120f, 75f);
            if (levelElapsed <= par.z && mistakes <= 1) return 3;
            if (levelElapsed <= par.y && mistakes <= 4) return 2;
            return 1;
        }
    }
}
