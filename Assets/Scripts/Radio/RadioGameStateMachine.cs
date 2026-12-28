using System.Collections;
using System.Collections.Generic;
using CrazyRepair.Clock;
using CrazyRepair.Managers;
using CrazyRepair.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CrazyRepair.Radio
{
    /// <summary>
    /// Full Level 3 Retro Radio state machine:
    /// FlipAndUnscrew -> Open -> Clean -> FixFaults -> Reassemble -> ScrewBack -> PowerOn -> Completed.
    /// Uses Brick Game / Clock standards: frame-1 Speech_Bubble_HD with tail, single circular loading
    /// ring, fast Sponge cleaning, fixed mat positions, auto-align snap, haptics, and Level Complete popup.
    /// </summary>
    public class RadioGameStateMachine : MonoBehaviour
    {
        public enum RadioPhase
        {
            FlipAndUnscrew,
            Open,
            Clean,
            FixFaults,
            Reassemble,
            ScrewBack,
            PowerOn,
            Completed
        }

        [Header("Core References")]
        [SerializeField] private RadioController radio;
        [SerializeField] private RadioGlowController glowController;
        [SerializeField] private RadioFaultInteractor faultInteractor;
        [SerializeField] private RadioUIManager uiManager;
        [SerializeField] private HandInputController handInput;
        [SerializeField] private PartMover partMover;
        [SerializeField] private InspectHints inspectHints;
        [SerializeField] private ScrewdriverTool screwdriverTool;
        [SerializeField] private SpongeTool spongeTool;
        [SerializeField] private RadioToolClearance sdClearance;
        [SerializeField] private RadioToolClearance spClearance;
        [SerializeField] private Transform[] screwTraySlots;

        [Header("Back Panel Staging")]
        [SerializeField] private Vector3 backPanelSlotWorldPos = new Vector3(0.065f, 0.045f, 0.215f);
        [SerializeField] private float backPanelStagedScale = 0.72f;

        private readonly List<ClockScrewInteractable> screws = new List<ClockScrewInteractable>();
        private readonly List<WipeCleaner> cleaners = new List<WipeCleaner>();
        private SpeechBubbleHintUI bubbleHint;
        private RadioToolDragController toolDragController;
        private RadioPhase currentPhase = RadioPhase.FlipAndUnscrew;
        private Transform backPanelTf;
        private Vector3 backPanelOrigLocalPos;
        private Quaternion backPanelOrigLocalRot;
        private Vector3 backPanelOrigLocalScale = Vector3.one;
        private Transform backPanelOrigParent;
        private bool backPanelOpen;
        private bool isMovingBackPanel;
        private bool isDraggingBackPanel;
        private Vector3 backPanelDragOffset;
        private bool backPanelStagedForClean;
        private bool isAnimatingCleanStage;
        private bool isFinishingClean;
        private bool isDraggingBackPanelClean;
        private bool hasGrantedRunReward;
        private const int Level3Reward = 45;
        private Transform activeStagedRoot;
        private Transform currentCenterPart;
        private Vector3 mainWorkCenterPos = new Vector3(0f, 0.045f, -0.095f);
        private Quaternion mainWorkRot = Quaternion.Euler(14f, 0f, 0f);
        private Vector3 mainWorkScale = Vector3.one * 0.78f;
        private Vector2 swapTapStartPos;
        private bool swapTapArmed;
        private struct MatSlotPose
        {
            public Vector3 pos;
            public Quaternion rot;
            public Vector3 scale;
        }
        private const float BackPanelParkedScale = 0.50f;
        private readonly Dictionary<Transform, MatSlotPose> partSlotMap = new Dictionary<Transform, MatSlotPose>();
        private readonly Dictionary<Transform, MatSlotPose> permanentHomeSlots = new Dictionary<Transform, MatSlotPose>();
        private Vector3 radioParkedWorldPos = new Vector3(-0.135f, 0.045f, 0.145f);
        private Vector3 activeStagedSlotPos;
        private Quaternion activeStagedSlotRot;
        private Vector3 activeStagedSlotScale;
        private Vector3 backPanelCleanDragOffset;
        private Vector3 backPanelCleanFocusPos = new Vector3(0f, 0.145f, 0.04f);
        private Image cleanDotRingImage;
        private Image cleanDotCoreImage;
        private static Sprite cachedCleanRingSprite;
        private static Sprite cachedCleanDotSprite;
        private readonly Dictionary<WipeCleaner, string> cleanerDisplayNames = new Dictionary<WipeCleaner, string>();
        private int lastCleanStatusDone = -1;
        private string lastCleanStatusName = "";
        private class DisassemblyPart
        {
            public string name;
            public string displayName;
            public Transform tf;
            public Transform origParent;
            public Vector3 origLocalPos;
            public Quaternion origLocalRot;
            public Vector3 origLocalScale;
            public Vector3 slotWorldPos;
            public bool removed;
        }

        private readonly List<DisassemblyPart> internalParts = new List<DisassemblyPart>();
        private int nextRemoveIdx;
        private int nextReinstallIdx;
        private bool isMovingPart;
        private bool tuningDone;
        private float levelElapsed;
        private int mistakes;
        private float postScrewCooldown;

        public RadioPhase CurrentPhase => currentPhase;

        public void Configure(
            RadioController radioCtrl,
            RadioGlowController glow,
            RadioFaultInteractor faults,
            RadioUIManager ui,
            HandInputController hand,
            PartMover mover,
            InspectHints hints,
            ScrewdriverTool sd,
            SpongeTool sp,
            RadioToolClearance sdClr,
            RadioToolClearance spClr,
            Transform[] traySlots = null)
        {
            radio = radioCtrl;
            glowController = glow;
            faultInteractor = faults;
            uiManager = ui;
            handInput = hand;
            partMover = mover;
            inspectHints = hints;
            screwdriverTool = sd;
            spongeTool = sp;
            sdClearance = sdClr;
            spClearance = spClr;
            screwTraySlots = traySlots;
        }

        private void Start()
        {
            hasGrantedRunReward = false;
            RepairAudioManager.EnsureInstance().PlayWorkshopBGM();

            if (radio != null)
            {
                radio.CacheAllNodes();
                if (radio.ValidateRequiredNodes(out List<string> missing) > 0)
                    Debug.LogWarning("[RadioGameStateMachine] Missing nodes: " + string.Join(", ", missing));

                glowController?.Initialize(radio);
                backPanelTf = radio.BackPanelPlate;
                if (backPanelTf != null)
                {
                    backPanelOrigParent = backPanelTf.parent;
                    backPanelOrigLocalPos = backPanelTf.localPosition;
                    backPanelOrigLocalRot = backPanelTf.localRotation;
                    backPanelOrigLocalScale = backPanelTf.localScale;
                    EnsureBoxCollider(backPanelTf, 0f);
                }
                EnsureBoxCollider(radio.TuningKnob, 0.005f);
                ComputeDynamicMatSlots();
                SetupInternalParts();
                SetupScrews();
                SetupCleanables();

                if (faultInteractor != null)
                {
                    faultInteractor.Initialize(radio, glowController, inspectHints, () => currentCenterPart);
                    faultInteractor.OnFaultFixed += HandleFaultFixed;
                    faultInteractor.OnNextFaultPrompt += HandleNextFaultPrompt;
                    faultInteractor.OnAllFaultsFixed += HandleAllFaultsFixed;
                }
            }

            // Disable competing Clock/Brick tool controllers in RadioGameScene only,
            // and hand sole ownership to RadioToolDragController for silky 1:1 dragging & screen-space screw detection.
            if (screwdriverTool != null) screwdriverTool.enabled = false;
            if (spongeTool != null) spongeTool.enabled = false;
            var competingSdCtrls = FindObjectsByType<ClockScrewdriverController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < competingSdCtrls.Length; i++)
                if (competingSdCtrls[i] != null) competingSdCtrls[i].enabled = false;
            var competingRotators = FindObjectsByType<CrazyRepair.Repair.WorkshopToolStageRotator>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < competingRotators.Length; i++)
                if (competingRotators[i] != null) competingRotators[i].enabled = false;
            var competingDefectInteractors = FindObjectsByType<ClockDefectInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < competingDefectInteractors.Length; i++)
                if (competingDefectInteractors[i] != null) competingDefectInteractors[i].enabled = false;

            // Attach Brick/Clock-parity Interactable3DObject to Radio_Root so 1-finger/mouse rotation
            // ONLY triggers when touching directly on the Radio surface (never empty blue mat).
            if (radio != null)
            {
                GameObject modelStageGo = GameObject.Find("Model3DStage");
                var radioI3d = radio.GetComponent<CrazyRepair.Repair.Interactable3DObject>();
                if (radioI3d == null) radioI3d = radio.gameObject.AddComponent<CrazyRepair.Repair.Interactable3DObject>();
                radioI3d.SetAllowMove(false);
                radioI3d.SetFull360Rotation(true);
                radioI3d.Mode = CrazyRepair.Repair.Interactable3DObject.InteractionMode.Rotate;
                if (modelStageGo != null) radioI3d.SetToolStageToIgnore(modelStageGo.transform);
                radioI3d.SyncFromCurrentTransform();
            }

            toolDragController = GetComponent<RadioToolDragController>();
            if (toolDragController == null) toolDragController = gameObject.AddComponent<RadioToolDragController>();
            if (handInput != null) handInput.RequireHitTargetToRotate = true;
            toolDragController.Configure(
                screwdriverTool != null ? screwdriverTool.transform : null,
                spongeTool != null ? spongeTool.transform : null,
                handInput,
                uiManager,
                screws,
                cleaners,
                screwTraySlots,
                () => currentPhase == RadioPhase.Clean,
                msg =>
                {
                    uiManager?.SetStatus(msg);
                    ShowBubble(msg, radio != null ? radio.transform : null);
                },
                () => currentCenterPart);

            sdClearance?.Configure(radio != null ? radio.transform : null, true);
            spClearance?.Configure(radio != null ? radio.transform : null, false);

            EnterPhase(RadioPhase.FlipAndUnscrew);
        }

        private void Update()
        {
            if (currentPhase != RadioPhase.Completed)
                levelElapsed += Time.unscaledDeltaTime;

            if (postScrewCooldown > 0f)
                postScrewCooldown -= Time.unscaledDeltaTime;

            if (currentPhase == RadioPhase.FlipAndUnscrew || currentPhase == RadioPhase.ScrewBack)
            {
                UpdateScrewGuidance();
                return;
            }

            if (currentPhase == RadioPhase.Clean)
            {
                UpdateCleanGuidance();
                return;
            }

            if (currentPhase == RadioPhase.FixFaults)
            {
                if (backPanelOpen && !isAnimatingCleanStage)
                    UpdateDetachedCleanTapToFocus();
                UpdateFixFaultGuidance();
            }

            if (currentPhase == RadioPhase.Reassemble && !isMovingBackPanel && !isMovingPart && backPanelOpen && nextReinstallIdx >= internalParts.Count)
            {
                UpdateBackPanelReassemblyDrag();
                return;
            }

            bool pressed = false;
            Vector2 tapPos = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            if (Pointer.current != null && Pointer.current.press.wasPressedThisFrame)
            {
                pressed = true;
                tapPos = Pointer.current.position.ReadValue();
            }
#else
            if (Input.GetMouseButtonDown(0))
            {
                pressed = true;
                tapPos = Input.mousePosition;
            }
#endif
            if (!pressed || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
                return;

            if (currentPhase == RadioPhase.Open)
                TryTapBackPanel(tapPos, opening: true);
            else if (currentPhase == RadioPhase.FixFaults && backPanelOpen && backPanelTf != null)
            {
                Camera cam = Camera.main;
                if (cam != null && (IsRayHitOnPart(cam.ScreenPointToRay(tapPos), backPanelTf) || IsScreenNearPart(cam, backPanelTf, tapPos)))
                {
                    if (!CanReassembleNow(out string reason))
                    {
                        if (Application.isPlaying)
                        {
                            try
                            {
                                RepairAudioManager.EnsureInstance().PlayWrongOrderBuzz();
                                HapticFeedbackManager.EnsureInstance().PlayError();
                            }
                            catch { }
                        }
                        uiManager?.SetStatus(reason);
                        ShowBubble(reason, backPanelTf);
                    }
                }
            }
            else if (currentPhase == RadioPhase.Reassemble)
                TryTapBackPanel(tapPos, opening: false);
            else if (currentPhase == RadioPhase.PowerOn && !tuningDone)
                TryTapTuningKnob(tapPos);
        }

        public void EnterPhase(RadioPhase phase)
        {
            currentPhase = phase;
            switch (phase)
            {
                case RadioPhase.FlipAndUnscrew:
                    uiManager?.DeselectAllTools();
                    if (toolDragController != null) toolDragController.IsReinstallMode = false;
                    uiManager?.SetProgress(0f, $"Rotate Radio to the back & unscrew (0/{screws.Count})");
                    ShowBubble("Rotate Radio to the back!", radio != null ? radio.transform : null);
                    break;

                case RadioPhase.Open:
                    uiManager?.DeselectAllTools();
                    uiManager?.SetProgress(0f, "Tap Back Panel to open Radio!");
                    inspectHints?.CreateDotForDefect("open_back", backPanelTf);
                    ShowBubble("Tap Back Panel to open!", backPanelTf);
                    break;

                case RadioPhase.Clean:
                    inspectHints?.HideDot("open_back");
                    HideCleanIndicator();
                    backPanelStagedForClean = false;
                    activeStagedRoot = null;
                    isAnimatingCleanStage = false;
                    isFinishingClean = false;
                    isDraggingBackPanelClean = false;
                    lastCleanStatusDone = -1;
                    lastCleanStatusName = "";
                    InitializeWorkCenterAndSlots();
                    // Allow fixing faults on whichever component is currently in Main Work Center while cleaning
                    faultInteractor?.ActivateFaultPhase(silent: true);
                    UpdateCleanGuidance();
                    break;

                case RadioPhase.FixFaults:
                    HideBubble();
                    HideCleanIndicator();
                    inspectHints?.SetCleanDotsVisible(false);
                    uiManager?.DeselectAllTools();
                    uiManager?.SetProgress(0f, $"Fix internal faults (0/{faultInteractor?.TotalFaults ?? 5})");
                    faultInteractor?.ActivateFaultPhase();
                    break;

                case RadioPhase.Reassemble:
                    uiManager?.DeselectAllTools();
                    if (nextReinstallIdx < internalParts.Count)
                    {
                        var first = internalParts[nextReinstallIdx];
                        inspectHints?.CreateDotForDefect("re_" + first.name, first.tf);
                        uiManager?.SetProgress(0f, $"Tap {first.displayName} to reassemble!");
                        ShowBubble($"Tap {first.displayName} to fit!", first.tf);
                    }
                    else
                    {
                        inspectHints?.CreateDotForDefect("close_back", backPanelTf);
                        uiManager?.SetProgress(0.8f, "Tap or drag Back Panel to close!");
                        ShowBubble("Tap Back Panel to close!", backPanelTf);
                    }
                    break;

                case RadioPhase.ScrewBack:
                    inspectHints?.HideDot("close_back");
                    if (toolDragController != null) toolDragController.IsReinstallMode = true;
                    uiManager?.SetProgress(0f, $"Reinstall screws (0/{screws.Count})");
                    ShowBubble("Select Screwdriver to tighten screws!", radio != null ? radio.transform : null);
                    break;

                case RadioPhase.PowerOn:
                    uiManager?.DeselectAllTools();
                    if (radio != null)
                        radio.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
                    inspectHints?.CreateDotForKnob("tuning", radio != null ? radio.TuningKnob : null);
                    uiManager?.SetProgress(1f, "Tap Tuning Knob to test Radio!");
                    ShowBubble("Tap Tuning Knob to power on!", radio != null ? radio.TuningKnob : null);
                    break;

                case RadioPhase.Completed:
                    HideBubble();
                    HideCleanIndicator();
                    inspectHints?.HideDot("knob_tuning");
                    int stars = ComputeStars();
                    if (!hasGrantedRunReward && GameManager.Instance != null)
                    {
                        hasGrantedRunReward = true;
                        GameManager.Instance.AddMoney(Level3Reward);
                    }
                    SaveSystem.SaveStars(2, stars);
                    SaveSystem.UnlockLevel(3);
                    uiManager?.ShowLevelComplete(stars, Level3Reward);
                    break;
            }
        }

        private void SetupScrews()
        {
            screws.Clear();
            if (radio == null) return;
            for (int i = 1; i <= 4; i++)
            {
                Transform sTf = radio.GetNode("Screw_" + i);
                if (sTf == null) continue;
                sTf.localScale *= 1.35f;
                ClockScrewInteractable sc = sTf.GetComponent<ClockScrewInteractable>();
                if (sc == null) sc = sTf.gameObject.AddComponent<ClockScrewInteractable>();
                sc.Initialize(false, backPanelTf);
                if (screwTraySlots != null && (i - 1) < screwTraySlots.Length && screwTraySlots[i - 1] != null)
                    sc.SetFallbackTrayWorldPosition(screwTraySlots[i - 1].position);
                sc.OnUnscrewed += _ => CheckAllScrewsRemoved();
                sc.OnReinstalled += _ => CheckAllScrewsReinstalled();
                screws.Add(sc);
            }
        }

        private void SetupCleanables()
        {
            cleaners.Clear();
            cleanerDisplayNames.Clear();
            if (radio == null) return;
            string[] names = { "Cabinet_Shell", "Front_Panel_Plate", "Dial_Scale", "Speaker_Cloth", "Back_Panel_Plate", "Chassis_Board", "Capacitor_Stator" };
            string[] labels = { "Cabinet", "Front Panel", "Dial Scale", "Speaker Cloth", "Back Panel", "Chassis Board", "Tuning Mechanism" };
            for (int i = 0; i < names.Length; i++)
            {
                string nodeName = names[i];
                Transform t = radio.GetNode(nodeName);
                if (t == null && nodeName == "Capacitor_Stator")
                {
                    nodeName = "Tuning_Shaft";
                    t = radio.GetNode(nodeName);
                }
                if (t == null) continue;
                EnsureBoxCollider(t, 0f);
                MeshRenderer brokenMr = t.GetComponent<MeshRenderer>();
                if (brokenMr == null) continue;
                WipeCleaner wc = t.GetComponent<WipeCleaner>();
                if (wc == null) wc = t.gameObject.AddComponent<WipeCleaner>();
                Transform refNode = radio.FindCorrectReferenceNode(nodeName);
                Material cleanMat = refNode != null && refNode.GetComponent<MeshRenderer>() != null
                    ? refNode.GetComponent<MeshRenderer>().sharedMaterial
                    : null;
                wc.Initialize(brokenMr, brokenMr.sharedMaterial, cleanMat);
                wc.OnCleanCompleted += _ => CheckAllCleaned();
                cleaners.Add(wc);
                cleanerDisplayNames[wc] = labels[i];
            }
        }

        private void CheckAllScrewsRemoved()
        {
            postScrewCooldown = 0.55f;
            int removed = 0;
            for (int i = 0; i < screws.Count; i++)
                if (screws[i].State == ClockScrewInteractable.ScrewState.RemovedInTray) removed++;
            uiManager?.SetProgress((float)removed / Mathf.Max(1, screws.Count), $"Screws removed: {removed}/{screws.Count}");
            if (removed == screws.Count) EnterPhase(RadioPhase.Open);
        }

        private void CheckAllScrewsReinstalled()
        {
            postScrewCooldown = 0.55f;
            int installed = 0;
            for (int i = 0; i < screws.Count; i++)
                if (screws[i].State == ClockScrewInteractable.ScrewState.Installed) installed++;
            uiManager?.SetProgress((float)installed / Mathf.Max(1, screws.Count), $"Screws tightened: {installed}/{screws.Count}");
            if (installed == screws.Count) EnterPhase(RadioPhase.PowerOn);
        }

        private void InitializeWorkCenterAndSlots()
        {
            partSlotMap.Clear();
            permanentHomeSlots.Clear();
            if (radio != null)
            {
                mainWorkCenterPos = radio.transform.position;
                mainWorkRot = Quaternion.Euler(14f, 0f, 0f);
                mainWorkScale = radio.transform.localScale;
                currentCenterPart = radio.transform;
                permanentHomeSlots[radio.transform] = new MatSlotPose
                {
                    pos = radioParkedWorldPos,
                    rot = Quaternion.Euler(14f, 0f, 0f),
                    scale = mainWorkScale * 0.36f
                };
            }
            if (backPanelTf != null && backPanelOpen)
            {
                var bpPose = new MatSlotPose
                {
                    pos = backPanelSlotWorldPos,
                    rot = Quaternion.Euler(90f, 180f, 0f),
                    scale = backPanelOrigLocalScale * BackPanelParkedScale
                };
                permanentHomeSlots[backPanelTf] = bpPose;
                partSlotMap[backPanelTf] = bpPose;
            }
            for (int i = 0; i < internalParts.Count; i++)
            {
                DisassemblyPart p = internalParts[i];
                if (p != null && p.removed && p.tf != null)
                {
                    var pose = new MatSlotPose
                    {
                        pos = p.slotWorldPos,
                        rot = Quaternion.Euler(90f, 180f, 0f),
                        scale = p.origLocalScale * 0.50f
                    };
                    permanentHomeSlots[p.tf] = pose;
                    partSlotMap[p.tf] = pose;
                }
            }
        }

        private Vector3 GetParkedScaleForPart(Transform tf)
        {
            if (permanentHomeSlots.TryGetValue(tf, out MatSlotPose pose))
                return pose.scale;
            if (radio != null && tf == radio.transform)
                return mainWorkScale * 0.36f;
            if (tf == backPanelTf)
                return backPanelOrigLocalScale * BackPanelParkedScale;
            for (int i = 0; i < internalParts.Count; i++)
            {
                DisassemblyPart p = internalParts[i];
                if (p != null && p.tf == tf)
                    return p.origLocalScale * 0.50f;
            }
            return tf.localScale;
        }

        private Vector3 GetWorkCenterScaleForPart(Transform tf)
        {
            if (radio != null && tf == radio.transform)
                return mainWorkScale;
            if (tf == backPanelTf)
                return backPanelOrigLocalScale * 0.88f;
            for (int i = 0; i < internalParts.Count; i++)
            {
                DisassemblyPart p = internalParts[i];
                if (p != null && p.tf == tf)
                    return p.origLocalScale * 0.84f;
            }
            return tf.localScale;
        }

        private void UpdateFixFaultGuidance()
        {
            if (faultInteractor == null || faultInteractor.AllFaultsFixed) return;
            if (faultInteractor.TryGetPendingFaultInCenter(out Transform faultTf, out string hint))
            {
                ShowBubble(hint, faultTf);
            }
            else
            {
                faultInteractor.GetNextFaultHint(out Transform nextParkedFault);
                Transform owner = ResolveSwappableOwner(nextParkedFault);
                string ownerName = owner != null ? GetFriendlyGroupName(owner) : "faulty part";
                ShowBubble($"Tap {ownerName} to bring to center!", owner != null ? owner : nextParkedFault);
            }
        }

        private Transform ResolveSwappableOwner(Transform tf)
        {
            if (tf == null) return null;
            if (backPanelTf != null && (tf == backPanelTf || tf.IsChildOf(backPanelTf))) return backPanelTf;
            for (int i = 0; i < internalParts.Count; i++)
            {
                DisassemblyPart p = internalParts[i];
                if (p != null && p.removed && p.tf != null && (tf == p.tf || tf.IsChildOf(p.tf)))
                    return p.tf;
            }
            return radio != null ? radio.transform : null;
        }

        private string GetFriendlyGroupName(Transform root)
        {
            if (root == null) return "part";
            if (radio != null && root == radio.transform) return "Radio";
            if (root == backPanelTf) return "Back Panel";
            for (int i = 0; i < internalParts.Count; i++)
                if (internalParts[i] != null && internalParts[i].tf == root)
                    return internalParts[i].displayName;
            return root.name;
        }

        private void UpdateCleanGuidance()
        {
            HideCleanIndicator();
            if (isFinishingClean || uiManager == null || cleaners.Count == 0)
                return;

            // Quick-tap switching works BOTH with and without Sponge selected (no auto-pop!)
            if (backPanelOpen && !isAnimatingCleanStage)
                UpdateDetachedCleanTapToFocus();

            WipeCleaner centeredDirty = null;
            WipeCleaner nextParkedDirty = null;
            int done = 0;
            for (int i = 0; i < cleaners.Count; i++)
            {
                WipeCleaner wc = cleaners[i];
                if (wc == null) continue;
                if (wc.IsCleaned)
                {
                    done++;
                }
                else
                {
                    bool inCenter = currentCenterPart != null && (wc.transform == currentCenterPart || wc.transform.IsChildOf(currentCenterPart));
                    if (inCenter && centeredDirty == null)
                        centeredDirty = wc;
                    else if (!inCenter && nextParkedDirty == null)
                        nextParkedDirty = wc;
                }
            }

            if (centeredDirty == null && nextParkedDirty == null)
                return;

            WipeCleaner displayTarget = centeredDirty != null ? centeredDirty : nextParkedDirty;
            string partName = cleanerDisplayNames.TryGetValue(displayTarget, out string lbl) ? lbl : displayTarget.name;
            string statusMsg;
            if (centeredDirty != null)
            {
                statusMsg = uiManager.HeldToolIndex == 1
                    ? $"Clean {partName}! ({done}/{cleaners.Count})"
                    : $"Select Sponge to clean {partName}! ({done}/{cleaners.Count})";
            }
            else if (faultInteractor != null && faultInteractor.TryGetPendingFaultInCenter(out Transform cFaultTf, out string cFaultHint))
            {
                displayTarget = null;
                ShowBubble(cFaultHint, cFaultTf);
                return;
            }
            else
            {
                statusMsg = $"Clean! Tap any dirty part next! ({done}/{cleaners.Count})";
            }

            ShowBubble(statusMsg, displayTarget.transform);
            if (lastCleanStatusDone != done || lastCleanStatusName != partName)
            {
                lastCleanStatusDone = done;
                lastCleanStatusName = partName;
                string barMsg = centeredDirty != null
                    ? $"Cleaned: {done}/{cleaners.Count} — {partName}"
                    : $"Cleaned: {done}/{cleaners.Count} — Tap any dirty part";
                uiManager.SetProgress((float)done / Mathf.Max(1, cleaners.Count), barMsg);
            }
        }

        private Transform ResolveDetachedOwner(Transform tf)
        {
            if (tf == null) return null;
            if (backPanelTf != null && backPanelOpen && (tf == backPanelTf || tf.IsChildOf(backPanelTf)))
                return backPanelTf;
            for (int i = 0; i < internalParts.Count; i++)
            {
                DisassemblyPart p = internalParts[i];
                if (p != null && p.removed && p.tf != null && (tf == p.tf || tf.IsChildOf(p.tf)))
                    return p.tf;
            }
            return null;
        }

        private void GetDetachedSlotPose(Transform root, out Vector3 slotPos, out Quaternion slotRot, out Vector3 slotScale)
        {
            if (root == backPanelTf)
            {
                slotPos = backPanelSlotWorldPos;
                slotRot = Quaternion.Euler(90f, 180f, 0f);
                slotScale = backPanelOrigLocalScale * BackPanelParkedScale;
                return;
            }
            for (int i = 0; i < internalParts.Count; i++)
            {
                DisassemblyPart p = internalParts[i];
                if (p != null && p.tf == root)
                {
                    slotPos = p.slotWorldPos;
                    slotRot = Quaternion.Euler(90f, 180f, 0f);
                    slotScale = p.origLocalScale * 0.50f;
                    return;
                }
            }
            slotPos = root.position;
            slotRot = root.rotation;
            slotScale = root.localScale;
        }

        private void UpdateDetachedCleanTapToFocus()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            bool down = false, up = false;
            Vector2 pos = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            if (Pointer.current != null)
            {
                down = Pointer.current.press.wasPressedThisFrame;
                up = Pointer.current.press.wasReleasedThisFrame;
                pos = Pointer.current.position.ReadValue();
            }
#else
            down = Input.GetMouseButtonDown(0);
            up = Input.GetMouseButtonUp(0);
            pos = Input.mousePosition;
#endif
            if (down)
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                {
                    swapTapArmed = false;
                    return;
                }
                swapTapStartPos = pos;
                swapTapArmed = true;
                return;
            }
            if (!up || !swapTapArmed) return;
            swapTapArmed = false;

            // Distinguish quick tap (< 14px drag) from Sponge scrubbing or 3D rotation drags
            if (Vector2.Distance(pos, swapTapStartPos) > 14f)
                return;
            // Live same-frame check on active tool bounds (zero stale boolean blocking taps!)
            if (toolDragController != null && toolDragController.IsScreenPointOnActiveTool(cam, swapTapStartPos))
                return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            Transform tapped = FindParkedPartUnderScreenPoint(cam, pos);
            if (tapped != null && tapped != currentCenterPart)
                StartCoroutine(SwapCenteredPartRoutine(tapped));
        }

        private Transform FindParkedPartUnderScreenPoint(Camera cam, Vector2 screenPos)
        {
            float pad = Mathf.Max(22f, Screen.width * 0.022f);
            float bestArea = float.MaxValue;
            Transform bestRectMatch = null;
            float bestDist = float.MaxValue;
            Transform bestNearest = null;
            float maxFallbackDist = Mathf.Max(72f, Screen.width * 0.085f);

            foreach (var kv in partSlotMap)
            {
                Transform root = kv.Key;
                if (root == null || root == currentCenterPart) continue;

                bool excludeAntenna = radio != null && root == radio.transform;
                if (!TryGetProjectedRect(cam, root, excludeAntenna, out Rect r, out Vector2 center))
                    continue;

                if (screenPos.x >= r.xMin - pad && screenPos.x <= r.xMax + pad &&
                    screenPos.y >= r.yMin - pad && screenPos.y <= r.yMax + pad)
                {
                    float area = r.width * r.height;
                    if (area < bestArea)
                    {
                        bestArea = area;
                        bestRectMatch = root;
                    }
                }

                float d = Vector2.Distance(center, screenPos);
                if (d <= maxFallbackDist && d < bestDist)
                {
                    bestDist = d;
                    bestNearest = root;
                }
            }
            return bestRectMatch != null ? bestRectMatch : bestNearest;
        }

        private static bool TryGetProjectedRect(Camera cam, Transform root, bool excludeAntenna, out Rect screenRect, out Vector2 center)
        {
            screenRect = default;
            center = Vector2.zero;
            Renderer[] rends = root.GetComponentsInChildren<Renderer>(false);
            bool hasAny = false;
            float minX = float.MaxValue, maxX = float.MinValue;
            float minY = float.MaxValue, maxY = float.MinValue;

            for (int i = 0; i < rends.Length; i++)
            {
                Renderer mr = rends[i];
                if (mr == null || !mr.enabled) continue;
                if (excludeAntenna && mr.name.StartsWith("Antenna_")) continue;

                Bounds b = mr.bounds;
                Vector3 mn = b.min;
                Vector3 mx = b.max;
                for (int cx = 0; cx < 2; cx++)
                {
                    for (int cy = 0; cy < 2; cy++)
                    {
                        for (int cz = 0; cz < 2; cz++)
                        {
                            Vector3 corner = new Vector3(cx == 0 ? mn.x : mx.x, cy == 0 ? mn.y : mx.y, cz == 0 ? mn.z : mx.z);
                            Vector3 sp = cam.WorldToScreenPoint(corner);
                            if (sp.z <= 0f) continue;
                            hasAny = true;
                            if (sp.x < minX) minX = sp.x;
                            if (sp.x > maxX) maxX = sp.x;
                            if (sp.y < minY) minY = sp.y;
                            if (sp.y > maxY) maxY = sp.y;
                        }
                    }
                }
            }

            if (!hasAny) return false;
            screenRect = Rect.MinMaxRect(minX, minY, maxX, maxY);
            center = screenRect.center;
            return true;
        }

        private IEnumerator SwapCenteredPartRoutine(Transform incoming)
        {
            if (incoming == null || isAnimatingCleanStage || incoming == currentCenterPart) yield break;
            if (!partSlotMap.TryGetValue(incoming, out MatSlotPose incomingSlot)) yield break;

            isAnimatingCleanStage = true;
            Transform outgoing = currentCenterPart;
            if (Application.isPlaying)
                HapticFeedbackManager.EnsureInstance().PlaySnap();

            Vector3 inStartPos = incoming.position;
            Quaternion inStartRot = incoming.rotation;
            Vector3 inStartScale = incoming.localScale;
            Vector3 inEndPos = mainWorkCenterPos;
            Quaternion inEndRot = (radio != null && incoming == radio.transform) ? mainWorkRot : Quaternion.Euler(78f, 180f, 0f);
            Vector3 inEndScale = GetWorkCenterScaleForPart(incoming);

            // Always send outgoing part straight back to its OWN permanent home slot (never shuffled!)
            MatSlotPose outHomePose = new MatSlotPose
            {
                pos = incomingSlot.pos,
                rot = (radio != null && outgoing == radio.transform) ? Quaternion.Euler(14f, 0f, 0f) : Quaternion.Euler(90f, 180f, 0f),
                scale = outgoing != null ? GetParkedScaleForPart(outgoing) : Vector3.one
            };
            if (outgoing != null && permanentHomeSlots.TryGetValue(outgoing, out MatSlotPose savedHome))
                outHomePose = savedHome;

            Vector3 outStartPos = outgoing != null ? outgoing.position : Vector3.zero;
            Quaternion outStartRot = outgoing != null ? outgoing.rotation : Quaternion.identity;
            Vector3 outStartScale = outgoing != null ? outgoing.localScale : Vector3.one;
            Vector3 outEndPos = outHomePose.pos;
            Quaternion outEndRot = outHomePose.rot;
            Vector3 outEndScale = outHomePose.scale;

            partSlotMap.Remove(incoming);
            if (outgoing != null)
                partSlotMap[outgoing] = outHomePose;

            var outI3d = outgoing != null ? outgoing.GetComponent<CrazyRepair.Repair.Interactable3DObject>() : null;
            if (outI3d != null) outI3d.enabled = false;
            var inI3dBefore = incoming.GetComponent<CrazyRepair.Repair.Interactable3DObject>();
            if (inI3dBefore != null) inI3dBefore.enabled = false;

            float t = 0f;
            const float dur = 0.36f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / dur), 3f);
                incoming.position = Vector3.Lerp(inStartPos, inEndPos, ease);
                incoming.rotation = Quaternion.Slerp(inStartRot, inEndRot, ease);
                incoming.localScale = Vector3.Lerp(inStartScale, inEndScale, ease);
                if (outgoing != null)
                {
                    outgoing.position = Vector3.Lerp(outStartPos, outEndPos, ease);
                    outgoing.rotation = Quaternion.Slerp(outStartRot, outEndRot, ease);
                    outgoing.localScale = Vector3.Lerp(outStartScale, outEndScale, ease);
                }
                yield return null;
            }
            incoming.position = inEndPos;
            incoming.rotation = inEndRot;
            incoming.localScale = inEndScale;
            if (outgoing != null)
            {
                outgoing.position = outEndPos;
                outgoing.rotation = outEndRot;
                outgoing.localScale = outEndScale;
            }

            currentCenterPart = incoming;
            activeStagedRoot = (radio != null && incoming == radio.transform) ? null : incoming;
            backPanelStagedForClean = incoming == backPanelTf;
            var inI3dAfter = incoming.GetComponent<CrazyRepair.Repair.Interactable3DObject>();
            if (inI3dAfter == null)
            {
                inI3dAfter = incoming.gameObject.AddComponent<CrazyRepair.Repair.Interactable3DObject>();
                inI3dAfter.SetAllowMove(false);
                inI3dAfter.SetFull360Rotation(true);
                inI3dAfter.Mode = CrazyRepair.Repair.Interactable3DObject.InteractionMode.Rotate;
                GameObject modelStageGo = GameObject.Find("Model3DStage");
                if (modelStageGo != null) inI3dAfter.SetToolStageToIgnore(modelStageGo.transform);
            }
            inI3dAfter.enabled = true;
            inI3dAfter.SyncFromCurrentTransform();
            handInput?.SetActiveTarget(incoming, inEndScale);
            isAnimatingCleanStage = false;
        }

        private IEnumerator SwapStagedPartRoutine(Transform targetRoot)
        {
            yield return StartCoroutine(SwapCenteredPartRoutine(targetRoot));
        }

        private IEnumerator ReturnActiveStagedPartRoutine()
        {
            if (radio != null && currentCenterPart != null && currentCenterPart != radio.transform)
                yield return StartCoroutine(SwapCenteredPartRoutine(radio.transform));
        }

        private IEnumerator FinishCleanAndReturnBackPanelRoutine()
        {
            isFinishingClean = true;
            HideCleanIndicator();
            uiManager?.SetProgress(1f, "All clean! Great job!");
            ShowBubble("All clean! Great job!", activeStagedRoot != null ? activeStagedRoot : (radio != null ? radio.transform : null));
            if (Application.isPlaying)
                RepairAudioManager.EnsureInstance().PlayCleanCompleteDing();

            while (isAnimatingCleanStage) yield return null;
            if (activeStagedRoot != null)
                yield return StartCoroutine(ReturnActiveStagedPartRoutine());

            yield return new WaitForSecondsRealtime(0.25f);
            isFinishingClean = false;
            if (faultInteractor == null || faultInteractor.AllFaultsFixed)
            {
                EnterPhase(RadioPhase.Reassemble);
            }
            else
            {
                EnterPhase(RadioPhase.FixFaults);
            }
        }

        private void UpdateBackPanelReassemblyDrag()
        {
            if (backPanelTf == null || radio == null || Camera.main == null) return;
            Camera cam = Camera.main;

            bool down = false, held = false, up = false;
            Vector2 pos = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            if (Pointer.current != null)
            {
                down = Pointer.current.press.wasPressedThisFrame;
                held = Pointer.current.press.isPressed;
                up = Pointer.current.press.wasReleasedThisFrame;
                pos = Pointer.current.position.ReadValue();
            }
#else
            down = Input.GetMouseButtonDown(0);
            held = Input.GetMouseButton(0);
            up = Input.GetMouseButtonUp(0);
            pos = Input.mousePosition;
#endif
            if (down && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
            {
                Ray ray = cam.ScreenPointToRay(pos);
                RaycastHit[] hits = Physics.RaycastAll(ray, 10f);
                bool hit = false;
                for (int i = 0; i < hits.Length; i++)
                    if (hits[i].transform == backPanelTf || hits[i].transform.IsChildOf(backPanelTf)) { hit = true; break; }
                if (hit)
                {
                    isDraggingBackPanel = true;
                    Plane plane = new Plane(Vector3.up, new Vector3(0f, backPanelTf.position.y, 0f));
                    if (plane.Raycast(ray, out float enter))
                        backPanelDragOffset = backPanelTf.position - ray.GetPoint(enter);
                    else
                        backPanelDragOffset = Vector3.zero;
                    if (handInput != null) handInput.IsToolBusy = true;
                }
            }
            else if (held && isDraggingBackPanel)
            {
                Plane plane = new Plane(Vector3.up, new Vector3(0f, backPanelTf.position.y, 0f));
                Ray ray = cam.ScreenPointToRay(pos);
                if (plane.Raycast(ray, out float enter))
                {
                    Vector3 target = ray.GetPoint(enter) + backPanelDragOffset;
                    target.y = backPanelSlotWorldPos.y + 0.02f;
                    backPanelTf.position = Vector3.Lerp(backPanelTf.position, target, 1f - Mathf.Exp(-20f * Time.unscaledDeltaTime));
                }

                // Auto-fit smoothly as soon as Back Panel enters proximity of the Radio casing
                Vector3 radioTarget = backPanelOrigParent != null
                    ? backPanelOrigParent.TransformPoint(backPanelOrigLocalPos)
                    : radio.transform.position;
                if (Vector2.Distance(new Vector2(backPanelTf.position.x, backPanelTf.position.z), new Vector2(radioTarget.x, radioTarget.z)) <= 0.16f)
                {
                    isDraggingBackPanel = false;
                    if (handInput != null) handInput.IsToolBusy = false;
                    StartCoroutine(MoveBackPanelRoutine(open: false));
                }
            }
            else if (up && isDraggingBackPanel)
            {
                isDraggingBackPanel = false;
                if (handInput != null) handInput.IsToolBusy = false;
                // Tap or release smoothly auto-fits Back Panel back into place
                StartCoroutine(MoveBackPanelRoutine(open: false));
            }
        }

        private void CheckAllCleaned()
        {
            if (isFinishingClean) return;
            int done = 0;
            for (int i = 0; i < cleaners.Count; i++)
            {
                if (cleaners[i] != null && cleaners[i].IsCleaned)
                    done++;
            }
            uiManager?.SetProgress((float)done / Mathf.Max(1, cleaners.Count), $"Cleaned: {done}/{cleaners.Count} parts");
            if (done >= cleaners.Count)
                StartCoroutine(FinishCleanAndReturnBackPanelRoutine());
        }

        private bool CanReassembleNow(out string blockReason)
        {
            blockReason = null;
            for (int i = 0; i < cleaners.Count; i++)
            {
                if (cleaners[i] != null && !cleaners[i].IsCleaned)
                {
                    string lbl = cleanerDisplayNames.TryGetValue(cleaners[i], out string name) ? name : cleaners[i].name;
                    blockReason = $"Clean {lbl} before reassembling!";
                    return false;
                }
            }
            if (faultInteractor != null && !faultInteractor.AllFaultsFixed)
            {
                faultInteractor.GetNextFaultHint(out _);
                blockReason = "Fix all broken Radio parts before reassembling!";
                return false;
            }
            return true;
        }

        private void HandleFaultFixed(RadioFaultInteractor.FaultId _, string msg)
        {
            uiManager?.SetProgress((float)faultInteractor.FixedCount / faultInteractor.TotalFaults, msg);
        }

        private void HandleNextFaultPrompt(RadioFaultInteractor.FaultId _, Transform target, string msg)
        {
            ShowBubble(msg, target);
        }

        private void HandleAllFaultsFixed()
        {
            if (currentPhase == RadioPhase.FixFaults || AllCleanablesDone())
                StartCoroutine(ReturnAndEnterReassembleRoutine());
        }

        private bool AllCleanablesDone()
        {
            for (int i = 0; i < cleaners.Count; i++)
                if (cleaners[i] != null && !cleaners[i].IsCleaned) return false;
            return true;
        }

        private IEnumerator ReturnAndEnterReassembleRoutine()
        {
            while (isAnimatingCleanStage) yield return null;
            if (activeStagedRoot != null)
                yield return StartCoroutine(ReturnActiveStagedPartRoutine());
            EnterPhase(RadioPhase.Reassemble);
        }

        private void ComputeDynamicMatSlots()
        {
            // Override any stale scene-serialized backPanelSlotWorldPos by measuring LargeRepairMat directly
            GameObject matGo = GameObject.Find("LargeRepairMat");
            if (matGo != null)
            {
                Renderer r = matGo.GetComponentInChildren<Renderer>(true);
                if (r != null && r.bounds.size.x > 0.1f && r.bounds.size.z > 0.1f)
                {
                    Bounds b = r.bounds;
                    backPanelSlotWorldPos = new Vector3(
                        Mathf.Lerp(b.min.x, b.max.x, 0.68f),
                        0.045f,
                        Mathf.Lerp(b.min.z, b.max.z, 0.89f));
                    radioParkedWorldPos = new Vector3(
                        Mathf.Lerp(b.min.x, b.max.x, 0.17f),
                        0.045f,
                        Mathf.Lerp(b.min.z, b.max.z, 0.70f));
                    backPanelCleanFocusPos = new Vector3(
                        Mathf.Lerp(b.min.x, b.max.x, 0.50f),
                        0.145f,
                        Mathf.Lerp(b.min.z, b.max.z, 0.48f));
                    // Reposition the 4 removed screws cleanly in the top-left corner above Chassis PCB
                    if (screwTraySlots != null)
                    {
                        float[] sx = { 0.14f, 0.24f, 0.14f, 0.24f };
                        float[] sz = { 0.91f, 0.91f, 0.85f, 0.85f };
                        for (int i = 0; i < screwTraySlots.Length && i < 4; i++)
                        {
                            if (screwTraySlots[i] == null) continue;
                            screwTraySlots[i].position = new Vector3(
                                Mathf.Lerp(b.min.x, b.max.x, sx[i]),
                                0.015f,
                                Mathf.Lerp(b.min.z, b.max.z, sz[i]));
                        }
                    }
                    return;
                }
            }
            backPanelSlotWorldPos = new Vector3(0.065f, 0.045f, 0.215f);
            backPanelCleanFocusPos = new Vector3(0f, 0.145f, 0.04f);
        }

        private void SetupInternalParts()
        {
            internalParts.Clear();
            nextRemoveIdx = 0;
            nextReinstallIdx = 0;
            if (radio == null) return;

            GameObject matGo = GameObject.Find("LargeRepairMat");
            Bounds mb = new Bounds(new Vector3(0f, 0f, 0f), new Vector3(0.42f, 0.02f, 0.60f));
            if (matGo != null)
            {
                Renderer r = matGo.GetComponentInChildren<Renderer>(true);
                if (r != null && r.bounds.size.x > 0.1f && r.bounds.size.z > 0.1f)
                    mb = r.bounds;
            }

            (string node, string label, float fx, float fz)[] specs =
            {
                ("Chassis", "Chassis", 0.41f, 0.70f),
                ("Speaker", "Speaker", 0.64f, 0.68f),
                ("Tuning_Mechanism", "Tuning Mechanism", 0.85f, 0.69f)
            };
            for (int i = 0; i < specs.Length; i++)
            {
                Transform tf = radio.GetNode(specs[i].node);
                if (tf == null) continue;
                EnsureBoxCollider(tf, 0f);
                internalParts.Add(new DisassemblyPart
                {
                    name = specs[i].node,
                    displayName = specs[i].label,
                    tf = tf,
                    origParent = tf.parent,
                    origLocalPos = tf.localPosition,
                    origLocalRot = tf.localRotation,
                    origLocalScale = tf.localScale,
                    slotWorldPos = new Vector3(
                        Mathf.Lerp(mb.min.x, mb.max.x, specs[i].fx),
                        0.045f,
                        Mathf.Lerp(mb.min.z, mb.max.z, specs[i].fz)),
                    removed = false
                });
            }
        }

        private void TryTapBackPanel(Vector2 screenPos, bool opening)
        {
            if (backPanelTf == null) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            Ray ray = cam.ScreenPointToRay(screenPos);

            if (opening && !backPanelOpen)
            {
                if (IsRayHitOnPart(ray, backPanelTf) || IsScreenNearPart(cam, backPanelTf, screenPos))
                    StartCoroutine(MoveBackPanelRoutine(open: true));
            }
            else if (opening && backPanelOpen && !isMovingPart && nextRemoveIdx < internalParts.Count)
            {
                DisassemblyPart next = internalParts[nextRemoveIdx];
                if (next.tf != null && (IsRayHitOnPart(ray, next.tf) || IsScreenNearPart(cam, next.tf, screenPos)))
                    StartCoroutine(MoveInternalPartRoutine(next, remove: true));
            }
            else if (!opening && backPanelOpen)
            {
                if (!CanReassembleNow(out string blockReason))
                {
                    if (Application.isPlaying)
                    {
                        try
                        {
                            RepairAudioManager.EnsureInstance().PlayWrongOrderBuzz();
                            HapticFeedbackManager.EnsureInstance().PlayError();
                        }
                        catch { }
                    }
                    uiManager?.SetStatus(blockReason);
                    ShowBubble(blockReason, backPanelTf);
                    return;
                }
                if (!isMovingPart && nextReinstallIdx < internalParts.Count)
                {
                    DisassemblyPart next = internalParts[nextReinstallIdx];
                    if (next.tf != null && (IsRayHitOnPart(ray, next.tf) || IsScreenNearPart(cam, next.tf, screenPos)))
                        StartCoroutine(MoveInternalPartRoutine(next, remove: false));
                }
                else if (nextReinstallIdx >= internalParts.Count &&
                         (IsRayHitOnPart(ray, backPanelTf) || IsScreenNearPart(cam, backPanelTf, screenPos)))
                {
                    StartCoroutine(MoveBackPanelRoutine(open: false));
                }
            }
        }

        private static bool IsRayHitOnPart(Ray ray, Transform target)
        {
            RaycastHit[] hits = Physics.RaycastAll(ray, 10f);
            for (int i = 0; i < hits.Length; i++)
                if (hits[i].transform == target || hits[i].transform.IsChildOf(target)) return true;
            return false;
        }

        private static bool IsScreenNearPart(Camera cam, Transform target, Vector2 screenPos)
        {
            Renderer[] rends = target.GetComponentsInChildren<Renderer>(false);
            Vector3 center = target.position;
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                center = b.center;
            }
            Vector3 sp = cam.WorldToScreenPoint(center);
            return sp.z > 0f && Vector2.Distance(new Vector2(sp.x, sp.y), screenPos) <= Mathf.Max(70f, Screen.width * 0.085f);
        }

        private IEnumerator MoveInternalPartRoutine(DisassemblyPart part, bool remove)
        {
            isMovingPart = true;
            if (Application.isPlaying)
            {
                HapticFeedbackManager.EnsureInstance().PlaySnap();
                RepairAudioManager.EnsureInstance().PlayPartDetach();
            }

            if (remove)
            {
                part.tf.SetParent(null, true);
                Vector3 sp = part.tf.position;
                Quaternion sr = part.tf.rotation;
                Vector3 ss = part.tf.localScale;
                Vector3 ts = ss * 0.50f;
                Quaternion tr = Quaternion.Euler(90f, 180f, 0f);
                float t = 0f;
                while (t < 0.42f)
                {
                    t += Time.unscaledDeltaTime;
                    float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.42f), 3f);
                    part.tf.position = Vector3.Lerp(sp, part.slotWorldPos, ease);
                    part.tf.rotation = Quaternion.Slerp(sr, tr, ease);
                    part.tf.localScale = Vector3.Lerp(ss, ts, ease);
                    yield return null;
                }
                part.tf.position = part.slotWorldPos;
                part.tf.rotation = tr;
                part.tf.localScale = ts;
                part.removed = true;
                sdClearance?.RegisterDetachedPart(part.tf);
                spClearance?.RegisterDetachedPart(part.tf);
                inspectHints?.HideDot("part_" + part.name);
                nextRemoveIdx++;
                isMovingPart = false;

                if (nextRemoveIdx < internalParts.Count)
                {
                    var nxt = internalParts[nextRemoveIdx];
                    inspectHints?.CreateDotForDefect("part_" + nxt.name, nxt.tf);
                    uiManager?.SetProgress((float)(nextRemoveIdx + 1) / (internalParts.Count + 1), $"Tap {nxt.displayName} to disassemble!");
                    ShowBubble($"Tap {nxt.displayName} to remove!", nxt.tf);
                }
                else
                {
                    uiManager?.SetProgress(1f, "All parts disassembled! Select Sponge to clean.");
                    EnterPhase(RadioPhase.Clean);
                }
            }
            else
            {
                part.tf.SetParent(part.origParent, true);
                Vector3 sp = part.tf.localPosition;
                Quaternion sr = part.tf.localRotation;
                Vector3 ss = part.tf.localScale;
                float t = 0f;
                while (t < 0.42f)
                {
                    t += Time.unscaledDeltaTime;
                    float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.42f), 3f);
                    part.tf.localPosition = Vector3.Lerp(sp, part.origLocalPos, ease);
                    part.tf.localRotation = Quaternion.Slerp(sr, part.origLocalRot, ease);
                    part.tf.localScale = Vector3.Lerp(ss, part.origLocalScale, ease);
                    yield return null;
                }
                part.tf.localPosition = part.origLocalPos;
                part.tf.localRotation = part.origLocalRot;
                part.tf.localScale = part.origLocalScale;
                part.removed = false;
                inspectHints?.HideDot("re_" + part.name);
                nextReinstallIdx++;
                isMovingPart = false;
                if (Application.isPlaying) RepairAudioManager.EnsureInstance().PlaySnapClick();

                if (nextReinstallIdx < internalParts.Count)
                {
                    var nxt = internalParts[nextReinstallIdx];
                    inspectHints?.CreateDotForDefect("re_" + nxt.name, nxt.tf);
                    uiManager?.SetProgress((float)nextReinstallIdx / (internalParts.Count + 1), $"Tap {nxt.displayName} to reassemble!");
                    ShowBubble($"Tap {nxt.displayName} to fit!", nxt.tf);
                }
                else
                {
                    inspectHints?.CreateDotForDefect("close_back", backPanelTf);
                    uiManager?.SetProgress(0.8f, "Tap or drag Back Panel to close!");
                    ShowBubble("Tap Back Panel to close!", backPanelTf);
                }
            }
        }

        private IEnumerator MoveBackPanelRoutine(bool open)
        {
            if (isMovingBackPanel) yield break;
            isMovingBackPanel = true;
            if (Application.isPlaying)
            {
                HapticFeedbackManager.EnsureInstance().PlaySnap();
                RepairAudioManager.EnsureInstance().PlayPartDetach();
            }

            if (open)
            {
                backPanelTf.SetParent(null, true);
                Vector3 sp = backPanelTf.position;
                Quaternion sr = backPanelTf.rotation;
                Vector3 ss = backPanelTf.localScale;
                Vector3 tp = backPanelSlotWorldPos;
                Quaternion tr = Quaternion.Euler(90f, 180f, 0f);
                Vector3 ts = ss * BackPanelParkedScale;
                float t = 0f;
                while (t < 0.45f)
                {
                    t += Time.unscaledDeltaTime;
                    float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.45f), 3f);
                    backPanelTf.position = Vector3.Lerp(sp, tp, ease);
                    backPanelTf.rotation = Quaternion.Slerp(sr, tr, ease);
                    backPanelTf.localScale = Vector3.Lerp(ss, ts, ease);
                    yield return null;
                }
                backPanelTf.position = tp;
                backPanelTf.rotation = tr;
                backPanelTf.localScale = ts;
                backPanelOpen = true;
                isMovingBackPanel = false;
                sdClearance?.RegisterDetachedPart(backPanelTf);
                spClearance?.RegisterDetachedPart(backPanelTf);
                inspectHints?.HideDot("open_back");

                // Prompt player to disassemble remaining internal parts BEFORE entering Clean phase
                if (internalParts.Count > 0)
                {
                    var first = internalParts[0];
                    inspectHints?.CreateDotForDefect("part_" + first.name, first.tf);
                    uiManager?.SetProgress(0.25f, $"Tap {first.displayName} to disassemble!");
                    ShowBubble($"Tap {first.displayName} to remove!", first.tf);
                }
                else
                {
                    EnterPhase(RadioPhase.Clean);
                }
            }
            else
            {
                backPanelTf.SetParent(backPanelOrigParent, true);
                Vector3 sp = backPanelTf.localPosition;
                Quaternion sr = backPanelTf.localRotation;
                Vector3 ss = backPanelTf.localScale;
                float t = 0f;
                while (t < 0.45f)
                {
                    t += Time.unscaledDeltaTime;
                    float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.45f), 3f);
                    backPanelTf.localPosition = Vector3.Lerp(sp, backPanelOrigLocalPos, ease);
                    backPanelTf.localRotation = Quaternion.Slerp(sr, backPanelOrigLocalRot, ease);
                    backPanelTf.localScale = Vector3.Lerp(ss, backPanelOrigLocalScale, ease);
                    yield return null;
                }
                backPanelTf.localPosition = backPanelOrigLocalPos;
                backPanelTf.localRotation = backPanelOrigLocalRot;
                backPanelTf.localScale = backPanelOrigLocalScale;
                backPanelOpen = false;
                isMovingBackPanel = false;
                if (Application.isPlaying)
                    RepairAudioManager.EnsureInstance().PlaySnapClick();
                EnterPhase(RadioPhase.ScrewBack);
            }
        }

        private void TryTapTuningKnob(Vector2 screenPos)
        {
            Transform tk = radio != null ? radio.TuningKnob : null;
            if (tk == null) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            bool hit = false;
            RaycastHit[] hits = Physics.RaycastAll(cam.ScreenPointToRay(screenPos), 10f);
            for (int i = 0; i < hits.Length; i++)
                if (hits[i].transform == tk || hits[i].transform.IsChildOf(tk)) { hit = true; break; }

            if (!hit)
            {
                Renderer r = tk.GetComponentInChildren<Renderer>();
                Vector3 sp = cam.WorldToScreenPoint(r != null ? r.bounds.center : tk.position);
                if (sp.z > 0f && Vector2.Distance(new Vector2(sp.x, sp.y), screenPos) <= Mathf.Max(60f, Screen.width * 0.07f))
                    hit = true;
            }
            if (!hit) return;

            tuningDone = true;
            StartCoroutine(PowerOnRoutine());
        }

        private IEnumerator PowerOnRoutine()
        {
            HideBubble();
            inspectHints?.HideDot("knob_tuning");
            glowController?.SetPoweredOn(true);
            if (Application.isPlaying)
            {
                HapticFeedbackManager.EnsureInstance().PlaySnap();
                RepairAudioManager.EnsureInstance().PlayPowerOnChime();
            }

            Transform tk = radio.TuningKnob;
            Transform needle = radio.DialNeedle;
            Quaternion tkStart = tk != null ? tk.localRotation : Quaternion.identity;
            Vector3 nStart = needle != null ? needle.localPosition : Vector3.zero;
            Vector3 nEnd = nStart + new Vector3(0.045f, 0f, 0f);

            float t = 0f;
            while (t < 1.3f)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / 1.3f);
                float ease = p * p * (3f - 2f * p);
                if (tk != null) tk.localRotation = tkStart * Quaternion.Euler(0f, 0f, ease * 180f);
                if (needle != null) needle.localPosition = Vector3.Lerp(nStart, nEnd, ease);
                yield return null;
            }

            uiManager?.SetStatus("Clear station locked! Radio Repaired!");
            yield return new WaitForSecondsRealtime(0.8f);
            EnterPhase(RadioPhase.Completed);
        }

        private void UpdateScrewGuidance()
        {
            if (radio == null || Camera.main == null) return;
            if (toolDragController != null && (toolDragController.IsEngaged || toolDragController.IsAnimatingSpin))
            {
                HideBubble();
                return;
            }
            Vector3 toCam = (Camera.main.transform.position - radio.transform.position).normalized;
            float backFacing = Vector3.Dot(-radio.transform.forward, toCam);
            if (currentPhase == RadioPhase.FlipAndUnscrew)
            {
                if (backFacing < 0.15f)
                    ShowBubble("Rotate Radio to the back!", radio.transform);
                else if (uiManager != null && uiManager.HeldToolIndex != 0)
                    ShowBubble("Select Screwdriver to remove screws!", screws.Count > 0 ? screws[0].transform : radio.transform);
                else
                    ShowBubble("Hold on screw • Drag mat to turn tip!", screws.Count > 0 ? screws[0].transform : radio.transform);
            }
            else if (currentPhase == RadioPhase.ScrewBack)
            {
                if (uiManager != null && uiManager.HeldToolIndex != 0)
                    ShowBubble("Select Screwdriver to tighten screws!", screws.Count > 0 ? screws[0].transform : radio.transform);
                else
                    HideBubble();
            }
        }

        private static void EnsureBoxCollider(Transform tf, float pad)
        {
            if (tf == null) return;
            Collider existing = tf.GetComponent<Collider>();
            if (existing != null) { existing.enabled = true; return; }

            MeshFilter mf = tf.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                BoxCollider bc = tf.gameObject.AddComponent<BoxCollider>();
                bc.center = mf.sharedMesh.bounds.center;
                bc.size = mf.sharedMesh.bounds.size + Vector3.one * pad;
                return;
            }

            // Empty group nodes (e.g. Chassis, Speaker, Tuning_Mechanism) have no MeshFilter:
            // compute tight local bounds from child meshes so Unity NEVER leaves a default 1x1x1m BoxCollider!
            MeshFilter[] childMfs = tf.GetComponentsInChildren<MeshFilter>(true);
            bool hasBounds = false;
            Bounds localBounds = default;
            for (int i = 0; i < childMfs.Length; i++)
            {
                MeshFilter cmf = childMfs[i];
                if (cmf == null || cmf.sharedMesh == null) continue;
                Bounds cb = cmf.sharedMesh.bounds;
                Vector3 mn = cb.min;
                Vector3 mx = cb.max;
                Transform ctf = cmf.transform;
                for (int cx = 0; cx < 2; cx++)
                {
                    for (int cy = 0; cy < 2; cy++)
                    {
                        for (int cz = 0; cz < 2; cz++)
                        {
                            Vector3 corner = new Vector3(cx == 0 ? mn.x : mx.x, cy == 0 ? mn.y : mx.y, cz == 0 ? mn.z : mx.z);
                            Vector3 localPt = tf.InverseTransformPoint(ctf.TransformPoint(corner));
                            if (!hasBounds)
                            {
                                localBounds = new Bounds(localPt, Vector3.zero);
                                hasBounds = true;
                            }
                            else
                            {
                                localBounds.Encapsulate(localPt);
                            }
                        }
                    }
                }
            }
            if (hasBounds)
            {
                BoxCollider bc = tf.gameObject.AddComponent<BoxCollider>();
                bc.center = localBounds.center;
                bc.size = localBounds.size + Vector3.one * pad;
            }
        }

        private void EnsureBubble()
        {
            if (bubbleHint != null) return;
            bubbleHint = FindFirstObjectByType<SpeechBubbleHintUI>(FindObjectsInactive.Include);
            if (bubbleHint != null) return;

            GameObject canvasGo = GameObject.Find("RadioHUDCanvas");
            Canvas canvas = canvasGo != null ? canvasGo.GetComponent<Canvas>() : null;
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            var go = new GameObject("RadioSpeechBubbleHint", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            go.transform.SetParent(canvas.transform, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);

            var bg = go.GetComponent<Image>();
            Sprite spr = Resources.Load<Sprite>("UI/Speech_Bubble_HD");
            if (spr != null)
            {
                bg.sprite = spr;
                bg.type = Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 1.6f;
                bg.color = new Color(1f, 0.985f, 0.94f, 0.98f);
            }
            bg.raycastTarget = false;

            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0.18f, 0.10f, 0.04f, 0.25f);
            sh.effectDistance = new Vector2(0f, -4f);

            var hlg = go.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(62, 62, 22, 28);
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var csf = go.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var cg = go.GetComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;

            var txtGo = new GameObject("MessageText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TMPro.TextMeshProUGUI), typeof(LayoutElement));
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

            var le = txtGo.GetComponent<LayoutElement>();
            le.preferredWidth = 290f;
            le.minWidth = 140f;
            le.flexibleWidth = 0f;

            bubbleHint = go.AddComponent<SpeechBubbleHintUI>();
            bubbleHint.Configure(rt, cg, null, tmp, Camera.main);
        }

        private void ShowBubble(string msg, Transform target)
        {
            EnsureBubble();
            bubbleHint?.ShowHint(msg, null, target);
        }

        private void HideBubble() => bubbleHint?.HideHint();

        private static Vector3 GetVisualCenterWorld(Transform target)
        {
            if (target == null) return Vector3.zero;
            Renderer[] rends = target.GetComponentsInChildren<Renderer>(false);
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                return b.center;
            }
            Collider col = target.GetComponent<Collider>();
            if (col != null) return col.bounds.center;
            return target.position;
        }

        private void EnsureCleanIndicator()
        {
            if (cleanDotRingImage != null && cleanDotCoreImage != null) return;
            GameObject canvasGo = GameObject.Find("RadioHUDCanvas");
            Canvas canvas = canvasGo != null ? canvasGo.GetComponent<Canvas>() : null;
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            if (cachedCleanRingSprite == null)
                cachedCleanRingSprite = CreateCircleSprite(128, 0.70f, 0.96f);
            if (cachedCleanDotSprite == null)
                cachedCleanDotSprite = CreateCircleSprite(64, 0f, 0.95f);

            var root = new GameObject("RadioCleanIndicatorHUD", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            root.transform.SetParent(canvas.transform, false);
            root.transform.SetAsLastSibling();
            cleanDotRingImage = root.GetComponent<Image>();
            cleanDotRingImage.sprite = cachedCleanRingSprite;
            cleanDotRingImage.raycastTarget = false;
            cleanDotRingImage.rectTransform.sizeDelta = new Vector2(68f, 68f);
            cleanDotRingImage.enabled = false;

            var coreGo = new GameObject("DotCore", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            coreGo.transform.SetParent(root.transform, false);
            cleanDotCoreImage = coreGo.GetComponent<Image>();
            cleanDotCoreImage.sprite = cachedCleanDotSprite;
            cleanDotCoreImage.raycastTarget = false;
            cleanDotCoreImage.rectTransform.anchorMin = cleanDotCoreImage.rectTransform.anchorMax = cleanDotCoreImage.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            cleanDotCoreImage.rectTransform.anchoredPosition = Vector2.zero;
            cleanDotCoreImage.rectTransform.sizeDelta = new Vector2(20f, 20f);
            cleanDotCoreImage.enabled = false;
        }

        private void UpdateCleanIndicator(Camera cam, Vector3 worldPos)
        {
            EnsureCleanIndicator();
            if (cleanDotRingImage == null || cleanDotCoreImage == null || cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z <= 0f) { HideCleanIndicator(); return; }

            Canvas c = cleanDotRingImage.canvas;
            Camera uiCam = c != null && c.renderMode != RenderMode.ScreenSpaceOverlay ? c.worldCamera : null;
            if (c != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(c.transform as RectTransform, sp, uiCam, out Vector3 uiWorld))
                cleanDotRingImage.rectTransform.position = uiWorld;
            else
                cleanDotRingImage.rectTransform.position = sp;

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.2f);
            float scale = Mathf.Lerp(0.85f, 1.32f, pulse);
            cleanDotRingImage.rectTransform.localScale = Vector3.one * scale;
            cleanDotRingImage.color = new Color(1f, 0.80f, 0.14f, Mathf.Lerp(0.45f, 0.96f, 1f - pulse * 0.45f));
            cleanDotCoreImage.color = new Color(1f, 0.93f, 0.45f, 1f);
            cleanDotRingImage.enabled = true;
            cleanDotCoreImage.enabled = true;
        }

        private void HideCleanIndicator()
        {
            if (cleanDotRingImage != null) cleanDotRingImage.enabled = false;
            if (cleanDotCoreImage != null) cleanDotCoreImage.enabled = false;
        }

        private void OnDisable()
        {
            HideCleanIndicator();
        }

        private static Sprite CreateCircleSprite(int size, float innerNorm, float outerNorm)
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
                    {
                        float innerEdge = innerNorm <= 0.001f ? 1f : Mathf.Clamp01((r - innerNorm) * 14f);
                        float outerEdge = Mathf.Clamp01((outerNorm - r) * 14f);
                        a = Mathf.Min(innerEdge, outerEdge);
                    }
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private int ComputeStars()
        {
            if (levelElapsed <= 110f && mistakes <= 1) return 3;
            if (levelElapsed <= 180f && mistakes <= 4) return 2;
            return 1;
        }
    }
}
