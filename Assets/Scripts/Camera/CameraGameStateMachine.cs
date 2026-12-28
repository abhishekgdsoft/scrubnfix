using System.Collections;
using System.Collections.Generic;
using CrazyRepair.Clock;
using CrazyRepair.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CrazyRepair.CameraLevel
{
    /// <summary>
    /// Level 4 Retro 35mm "SNAPFIX 35" Camera state machine.
    /// Reuses exact Radio/Clock workshop mechanics:
    /// - Tight child-bounds EnsureBoxCollider (zero 1x1x1m empty-group cubes)
    /// - Interactable3DObject surface-only rotation
    /// - Permanent home mat slots & true 2-way Main Work Center swap
    /// - Free-order clean + fix inside center, strict CanReassembleNow gate
    /// - Aether Flash reveal for hidden faults (1, 4, 5), Lens_Screw_1..3, Shutter power-on sequence
    /// - Stars/time/reward persistence via PlayerPrefs
    /// </summary>
    public class CameraGameStateMachine : MonoBehaviour
    {
        public enum CameraPhase
        {
            FlashAndUnscrew,
            Disassemble,
            RepairAndClean,
            Reassemble,
            ScrewBack,
            PowerOn,
            Completed
        }

        private class DisassemblyPart
        {
            public string groupName;
            public string displayName;
            public Transform tf;
            public Transform origParent;
            public Vector3 origLocalPos;
            public Quaternion origLocalRot;
            public Vector3 origLocalScale;
            public Vector3 slotWorldPos;
            public bool removed;
        }

        private struct MatSlotPose
        {
            public Vector3 pos;
            public Quaternion rot;
            public Vector3 scale;
        }

        [Header("Data & References")]
        [SerializeField] private CameraLevelData levelData;
        [SerializeField] private CameraController cameraCtrl;
        [SerializeField] private CameraAetherFlash aetherFlash;
        [SerializeField] private CameraFaultTracker faultTracker;
        [SerializeField] private CameraFaultInteractor faultInteractor;
        [SerializeField] private CameraLevelStepRunner stepRunner;
        [SerializeField] private CameraPowerSequence powerSequence;
        [SerializeField] private CameraUIManager uiManager;
        [SerializeField] private HandInputController handInput;
        [SerializeField] private Transform screwdriverTransform;
        [SerializeField] private Transform spongeTransform;
        [SerializeField] private Transform[] screwTraySlots;

        private CameraToolDragController toolDragController;
        private readonly List<ClockScrewInteractable> frontScrews = new List<ClockScrewInteractable>();
        private readonly List<ClockScrewInteractable> lensScrews = new List<ClockScrewInteractable>();
        private readonly List<ClockScrewInteractable> allManagedScrews = new List<ClockScrewInteractable>();
        private readonly List<CameraCleanablePart> cleanables = new List<CameraCleanablePart>();
        private readonly List<DisassemblyPart> parts = new List<DisassemblyPart>();
        private readonly Dictionary<Transform, MatSlotPose> permanentHomeSlots = new Dictionary<Transform, MatSlotPose>();

        private CameraPhase currentPhase = CameraPhase.FlashAndUnscrew;
        private Transform currentCenterPart;
        private Vector3 mainWorkCenterPos = new Vector3(0f, 0.045f, -0.095f);
        private Quaternion mainWorkRot = Quaternion.Euler(14f, 0f, 0f);
        private Vector3 cameraOrigScale = Vector3.one;
        private bool isAnimatingSwap;
        private bool isMovingPart;
        private int nextReinstallIdx;
        private float levelElapsed;
        private bool hasGrantedRunReward;
        private bool powerSeqStarted;
        private Vector2 pointerDownPos;
        private bool pointerWasDown;
        private Bounds matBoundsWorld;
        private bool hasMatBounds;
        private Image dotRing;
        private Image dotCore;
        private TextMeshProUGUI bubbleTmp;
        private GameObject bubbleGo;
        private static Sprite cachedDotRing;
        private static Sprite cachedDotCore;

        public const string BestStarsPrefKey = "Camera_BestStars";
        public const string BestTimePrefKey = "Camera_BestTime";

        public void Configure(
            CameraLevelData data, CameraController ctrl, CameraAetherFlash flash,
            CameraFaultTracker tracker, CameraFaultInteractor interactor, CameraLevelStepRunner steps,
            CameraPowerSequence powerSeq, CameraUIManager ui, HandInputController hand,
            Transform sdTf, Transform spTf, Transform[] traySlots)
        {
            levelData = data;
            cameraCtrl = ctrl;
            aetherFlash = flash;
            faultTracker = tracker;
            faultInteractor = interactor;
            stepRunner = steps;
            powerSequence = powerSeq;
            uiManager = ui;
            handInput = hand;
            screwdriverTransform = sdTf;
            spongeTransform = spTf;
            screwTraySlots = traySlots;
        }

        private void Start()
        {
            hasGrantedRunReward = false;
            powerSeqStarted = false;
            Application.targetFrameRate = levelData != null ? levelData.targetFrameRate : 60;
            try { RepairAudioManager.EnsureInstance().PlayWorkshopBGM(); } catch { }

            ComputeMatBounds();

            if (cameraCtrl != null)
            {
                cameraOrigScale = cameraCtrl.transform.localScale;
                mainWorkCenterPos = cameraCtrl.transform.position;
                mainWorkRot = cameraCtrl.transform.rotation;
                if (levelData != null && levelData.correctModel != null)
                    cameraCtrl.CorrectReferencePrefab = levelData.correctModel;

                cameraCtrl.CacheAllNodes();
                if (cameraCtrl.ValidateRequiredNodes(out List<string> missing) > 0)
                    Debug.LogWarning("[CameraGameStateMachine] Missing nodes: " + string.Join(", ", missing));

                AttachRootInteractable();
                SetupDisassemblyParts();
                SetupScrews();
                SetupCleanables();
            }

            if (faultTracker != null) faultTracker.InitializeFromDefaultsOrData(levelData);
            if (aetherFlash != null && uiManager != null)
            {
                aetherFlash.Initialize(cameraCtrl, uiManager.FlashButton, uiManager.FlashCooldownFill, uiManager.FlashCooldownText);
                aetherFlash.OnFlashRevealed += HandleFlashRevealed;
            }
            if (faultInteractor != null)
            {
                faultInteractor.Initialize(cameraCtrl, faultTracker, aetherFlash, uiManager, () => currentCenterPart);
                faultInteractor.OnFaultFixed += HandleFaultFixed;
                faultInteractor.OnStatusPrompt += msg => uiManager?.SetStatus(msg);
            }
            if (uiManager != null)
                uiManager.OnHintRequested += ShowNextHint;

            // Disable any competing Clock/Brick tool scripts in CameraGameScene
            var compSd = FindObjectsByType<ClockScrewdriverController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < compSd.Length; i++) if (compSd[i] != null) compSd[i].enabled = false;
            var compRot = FindObjectsByType<CrazyRepair.Repair.WorkshopToolStageRotator>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < compRot.Length; i++) if (compRot[i] != null) compRot[i].enabled = false;

            toolDragController = GetComponent<CameraToolDragController>();
            if (toolDragController == null) toolDragController = gameObject.AddComponent<CameraToolDragController>();
            toolDragController.Configure(
                screwdriverTransform, spongeTransform, handInput, uiManager,
                cameraCtrl != null ? cameraCtrl.transform : null,
                allManagedScrews, cleanables, screwTraySlots,
                () => currentPhase == CameraPhase.RepairAndClean,
                msg =>
                {
                    uiManager?.SetStatus(msg);
                    ShowBubble(msg, cameraCtrl != null ? cameraCtrl.transform : null);
                },
                () => currentCenterPart,
                msg =>
                {
                    faultTracker?.RecordMistake();
                    uiManager?.SetStatus(msg);
                    try
                    {
                        HapticFeedbackManager.EnsureInstance().PlayError();
                        RepairAudioManager.EnsureInstance().PlayWrongOrderBuzz();
                    }
                    catch { }
                });

            if (handInput != null) handInput.RequireHitTargetToRotate = true;
            currentCenterPart = cameraCtrl != null ? cameraCtrl.transform : null;
            stepRunner?.ResetSteps();
            EnterPhase(CameraPhase.FlashAndUnscrew);
        }

        private void AttachRootInteractable()
        {
            if (cameraCtrl == null) return;
            EnsureBoxCollider(cameraCtrl.BodyShellMesh, 0f);
            EnsureBoxCollider(cameraCtrl.TopPlateGroup, 0f);
            EnsureBoxCollider(cameraCtrl.ShutterButton, 0.006f);
            GameObject stageGo = GameObject.Find("Model3DStage");
            var i3d = cameraCtrl.GetComponent<CrazyRepair.Repair.Interactable3DObject>();
            if (i3d == null) i3d = cameraCtrl.gameObject.AddComponent<CrazyRepair.Repair.Interactable3DObject>();
            i3d.SetAllowMove(false);
            i3d.SetFull360Rotation(true);
            i3d.Mode = CrazyRepair.Repair.Interactable3DObject.InteractionMode.Rotate;
            if (stageGo != null) i3d.SetToolStageToIgnore(stageGo.transform);
            i3d.SyncFromCurrentTransform();
        }

        private void ComputeMatBounds()
        {
            GameObject matGo = GameObject.Find("LargeRepairMat");
            if (matGo != null)
            {
                Renderer r = matGo.GetComponentInChildren<Renderer>(true);
                if (r != null && r.bounds.size.x > 0.1f)
                {
                    matBoundsWorld = r.bounds;
                    hasMatBounds = true;
                    return;
                }
            }
            matBoundsWorld = new Bounds(new Vector3(0f, 0.04f, 0f), new Vector3(0.44f, 0.02f, 0.66f));
            hasMatBounds = true;
        }

        private void SetupDisassemblyParts()
        {
            parts.Clear();
            permanentHomeSlots.Clear();
            if (cameraCtrl == null) return;

            (string group, string label, float fx, float fz)[] specs =
            {
                ("Top_Plate", "Top Plate", 0.44f, 0.89f),
                ("Viewfinder", "Viewfinder", 0.67f, 0.89f),
                ("Flash_Unit", "Flash Unit", 0.86f, 0.89f),
                ("Lens_Assembly", "Lens Assembly", 0.18f, 0.70f),
                ("Shutter_Mechanism", "Shutter Mechanism", 0.41f, 0.70f),
                ("Film_Chamber", "Film Chamber", 0.64f, 0.70f),
                ("Back_Door", "Back Door", 0.85f, 0.70f)
            };

            for (int i = 0; i < specs.Length; i++)
            {
                Transform tf = cameraCtrl.GetNode(specs[i].group);
                if (tf == null) continue;
                EnsureBoxCollider(tf, 0f);
                Vector3 slotPos = new Vector3(
                    Mathf.Lerp(matBoundsWorld.min.x, matBoundsWorld.max.x, specs[i].fx),
                    0.045f,
                    Mathf.Lerp(matBoundsWorld.min.z, matBoundsWorld.max.z, specs[i].fz));
                parts.Add(new DisassemblyPart
                {
                    groupName = specs[i].group,
                    displayName = specs[i].label,
                    tf = tf,
                    origParent = tf.parent,
                    origLocalPos = tf.localPosition,
                    origLocalRot = tf.localRotation,
                    origLocalScale = tf.localScale,
                    slotWorldPos = slotPos,
                    removed = false
                });
            }
            if (cameraCtrl.BodyShellMesh != null)
            {
                permanentHomeSlots[cameraCtrl.transform] = new MatSlotPose
                {
                    pos = new Vector3(Mathf.Lerp(matBoundsWorld.min.x, matBoundsWorld.max.x, 0.18f), 0.045f, Mathf.Lerp(matBoundsWorld.min.z, matBoundsWorld.max.z, 0.56f)),
                    rot = Quaternion.Euler(14f, 0f, 0f),
                    scale = cameraOrigScale * 0.42f
                };
            }
        }

        private void SetupScrews()
        {
            frontScrews.Clear();
            lensScrews.Clear();
            allManagedScrews.Clear();
            if (cameraCtrl == null) return;

            for (int i = 1; i <= 4; i++)
            {
                Transform tf = cameraCtrl.GetNode($"Screw_{i}");
                if (tf == null) continue;
                ClockScrewInteractable sc = tf.GetComponent<ClockScrewInteractable>();
                if (sc == null) sc = tf.gameObject.AddComponent<ClockScrewInteractable>();
                sc.Initialize(true, cameraCtrl.BodyShellGroup);
                sc.OnUnscrewed += HandleFrontScrewUnscrewed;
                sc.OnReinstalled += HandleFrontScrewReinstalled;
                frontScrews.Add(sc);
                allManagedScrews.Add(sc);
            }

            for (int i = 1; i <= 3; i++)
            {
                Transform tf = cameraCtrl.GetNode($"Lens_Screw_{i}");
                if (tf == null) continue;
                ClockScrewInteractable sc = tf.GetComponent<ClockScrewInteractable>();
                if (sc == null) sc = tf.gameObject.AddComponent<ClockScrewInteractable>();
                sc.Initialize(false, cameraCtrl.LensAssemblyGroup);
                sc.OnUnscrewed += HandleLensScrewUnscrewed;
                sc.OnReinstalled += HandleLensScrewReinstalled;
                lensScrews.Add(sc);
                allManagedScrews.Add(sc);
            }
        }

        private void SetupCleanables()
        {
            cleanables.Clear();
            if (cameraCtrl == null) return;
            Texture2D bodyDirt = levelData != null ? levelData.bodyDirtOverlayTexture : null;

            (string node, string label, bool useOverlay)[] targets =
            {
                ("Body_Shell_Mesh", "Camera Body", true),
                ("Top_Plate_Shell", "Top Plate", false),
                ("Prism", "Viewfinder", false),
                ("Flash_Housing", "Flash Unit", false),
                ("Lens_Tube", "Lens Barrel", false),
                ("Mechanism_Plate", "Shutter Plate", false),
                ("Back_Door_Panel", "Back Door", false)
            };

            for (int i = 0; i < targets.Length; i++)
            {
                Transform tf = cameraCtrl.GetNode(targets[i].node);
                if (tf == null) continue;
                EnsureBoxCollider(tf, 0f);
                MeshRenderer mr = tf.GetComponent<MeshRenderer>();
                if (mr == null) continue;
                CameraCleanablePart cp = tf.GetComponent<CameraCleanablePart>();
                if (cp == null) cp = tf.gameObject.AddComponent<CameraCleanablePart>();
                Transform refTf = cameraCtrl.FindCorrectReferenceNode(targets[i].node);
                Material cleanMat = refTf != null && refTf.GetComponent<MeshRenderer>() != null
                    ? refTf.GetComponent<MeshRenderer>().sharedMaterial
                    : null;
                cp.Initialize(mr, mr.sharedMaterial, cleanMat, targets[i].label, targets[i].useOverlay ? bodyDirt : null);
                cp.OnCleanCompleted += _ => CheckAllCleaned();
                cleanables.Add(cp);
            }
        }

        public void EnterPhase(CameraPhase phase)
        {
            currentPhase = phase;
            switch (phase)
            {
                case CameraPhase.FlashAndUnscrew:
                    if (toolDragController != null) toolDragController.IsReinstallMode = false;
                    faultInteractor?.SetPhaseActive(false);
                    uiManager?.SetProgress(0.02f, "Tap FLASH, then unscrew front Screw 1..4!");
                    uiManager?.SetStepLabel(stepRunner != null ? stepRunner.GetNextStepLabel() : "Step 1: Flash & Unscrew");
                    ShowBubble("Tap FLASH to reveal hidden damage!", cameraCtrl != null ? cameraCtrl.FlashUnitGroup : null);
                    break;
                case CameraPhase.Disassemble:
                    uiManager?.DeselectAllTools();
                    faultInteractor?.SetPhaseActive(false);
                    uiManager?.SetProgress(0.18f, "Tap glowing parts to disassemble onto the mat!");
                    uiManager?.SetStepLabel(stepRunner != null ? stepRunner.GetNextStepLabel() : "Step 3: Disassemble");
                    if (parts.Count > 0) ShowBubble($"Tap {parts[0].displayName} to remove!", parts[0].tf);
                    break;
                case CameraPhase.RepairAndClean:
                    faultInteractor?.SetPhaseActive(true);
                    uiManager?.SetProgress(0.35f, "Tap any part to bring to center • Fix & Clean!");
                    uiManager?.SetStepLabel(stepRunner != null ? stepRunner.GetNextStepLabel() : "Repair & Clean");
                    ShowBubble("Fix glowing faults & Sponge-clean each part!", currentCenterPart);
                    break;
                case CameraPhase.Reassemble:
                    uiManager?.DeselectAllTools();
                    faultInteractor?.SetPhaseActive(false);
                    nextReinstallIdx = parts.Count - 1;
                    uiManager?.SetProgress(0.78f, "Tap parked parts in reverse order to reassemble!");
                    uiManager?.SetStepLabel(stepRunner != null ? stepRunner.GetNextStepLabel() : "Step 12: Reassemble");
                    if (nextReinstallIdx >= 0) ShowBubble($"Tap {parts[nextReinstallIdx].displayName} to fit!", parts[nextReinstallIdx].tf);
                    break;
                case CameraPhase.ScrewBack:
                    if (toolDragController != null) toolDragController.IsReinstallMode = true;
                    uiManager?.SetProgress(0.88f, "Select Screwdriver to tighten Screw 1..4!");
                    uiManager?.SetStepLabel("Step 12: Tighten front screws");
                    ShowBubble("Hold Screwdriver on each front screw!", cameraCtrl != null ? cameraCtrl.transform : null);
                    break;
                case CameraPhase.PowerOn:
                    uiManager?.DeselectAllTools();
                    faultInteractor?.SetPhaseActive(false);
                    uiManager?.SetProgress(0.95f, "Tap the SHUTTER BUTTON to test the Camera!");
                    uiManager?.SetStepLabel("Step 13: Test Shutter!");
                    ShowBubble("Tap Shutter Button!", cameraCtrl != null ? cameraCtrl.ShutterButton : null);
                    break;
                case CameraPhase.Completed:
                    HideBubble();
                    HideDot();
                    GrantRewardAndShowComplete();
                    break;
            }
        }

        private void HandleFlashRevealed()
        {
            faultTracker?.MarkFlashRevealed();
            stepRunner?.MarkStepDone(1);
            uiManager?.SetStatus("Hidden damage revealed! Unscrew Screw 1..4!");
            uiManager?.SetStepLabel(stepRunner != null ? stepRunner.GetNextStepLabel() : "");
        }

        private void HandleFrontScrewUnscrewed(ClockScrewInteractable s)
        {
            int removed = CountScrewsInState(frontScrews, ClockScrewInteractable.ScrewState.RemovedInTray);
            uiManager?.SetStatus($"Front screws removed: {removed}/{frontScrews.Count}");
            if (removed >= frontScrews.Count)
            {
                stepRunner?.MarkStepDone(2);
                if (currentPhase == CameraPhase.FlashAndUnscrew)
                    EnterPhase(CameraPhase.Disassemble);
            }
        }

        private void HandleFrontScrewReinstalled(ClockScrewInteractable s)
        {
            int installed = CountScrewsInState(frontScrews, ClockScrewInteractable.ScrewState.Installed);
            uiManager?.SetStatus($"Front screws tightened: {installed}/{frontScrews.Count}");
            if (installed >= frontScrews.Count && currentPhase == CameraPhase.ScrewBack)
            {
                stepRunner?.MarkStepDone(12);
                EnterPhase(CameraPhase.PowerOn);
            }
        }

        private void HandleLensScrewUnscrewed(ClockScrewInteractable s)
        {
            int removed = CountScrewsInState(lensScrews, ClockScrewInteractable.ScrewState.RemovedInTray);
            if (removed >= lensScrews.Count)
                stepRunner?.MarkStepDone(4);
            // Allow CW reinstall after Lens Glass is fixed (or Fault 2 reattach)
            if (s.name == "Lens_Screw_3")
                toolDragController?.SetScrewReinstallAllowed(s, true);
        }

        private void HandleLensScrewReinstalled(ClockScrewInteractable s)
        {
            if (s.name == "Lens_Screw_3")
            {
                var f2 = faultTracker?.GetFaultById("lens_screw_3");
                if (f2 != null && !f2.isFixed) faultTracker.MarkFixed(f2);
            }
            int installed = CountScrewsInState(lensScrews, ClockScrewInteractable.ScrewState.Installed);
            if (installed >= lensScrews.Count)
                CheckReadyForReassembly();
        }

        private void HandleFaultFixed(CameraFaultTracker.FaultRuntimeState f)
        {
            if (f.id == "lens_glass")
            {
                for (int i = 0; i < lensScrews.Count; i++)
                    toolDragController?.SetScrewReinstallAllowed(lensScrews[i], true);
                stepRunner?.MarkStepDone(5);
            }
            else if (f.id == "shutter_blade_b" || f.id == "shutter_spring" || f.id == "advance_gear_2" || f.id == "advance_lever")
                stepRunner?.MarkStepDone(6);
            else if (f.id == "mirror")
                stepRunner?.MarkStepDone(7);
            else if (f.id == "flash_bulb")
                stepRunner?.MarkStepDone(8);
            else if (f.id == "film_strip")
                stepRunner?.MarkStepDone(9);
            else if (f.id == "back_door")
                stepRunner?.MarkStepDone(10);

            uiManager?.SetStepLabel(stepRunner != null ? stepRunner.GetNextStepLabel() : "");
            CheckReadyForReassembly();
        }

        private void CheckAllCleaned()
        {
            int done = 0;
            for (int i = 0; i < cleanables.Count; i++) if (cleanables[i].IsCleaned) done++;
            uiManager?.SetStatus($"Cleaned: {done}/{cleanables.Count}");
            if (done >= cleanables.Count)
            {
                stepRunner?.MarkStepDone(11);
                CheckReadyForReassembly();
            }
        }

        public bool CanReassembleNow(out string blockReason)
        {
            blockReason = null;
            if (faultTracker != null && !faultTracker.AllFixed)
            {
                var next = faultTracker.GetFirstPendingFault();
                blockReason = next != null ? $"Fix {next.displayName} first!" : "Fix remaining faults first!";
                return false;
            }
            for (int i = 0; i < cleanables.Count; i++)
            {
                if (!cleanables[i].IsCleaned)
                {
                    blockReason = $"Clean {cleanables[i].DisplayName} ({cleanables[i].CleanedPercent}%) first!";
                    return false;
                }
            }
            return true;
        }

        private void CheckReadyForReassembly()
        {
            if (currentPhase != CameraPhase.RepairAndClean) return;
            if (CanReassembleNow(out _))
                EnterPhase(CameraPhase.Reassemble);
        }

        private void Update()
        {
            if (currentPhase != CameraPhase.Completed)
                levelElapsed += Time.unscaledDeltaTime;

            if (currentPhase == CameraPhase.Disassemble && !isMovingPart)
            {
                DisassemblyPart nxt = FindNextUnremovedPart();
                if (nxt != null) UpdateDot(nxt.tf.position);
                else HideDot();
            }
            else if (currentPhase == CameraPhase.Reassemble && !isMovingPart && nextReinstallIdx >= 0)
            {
                UpdateDot(parts[nextReinstallIdx].tf.position);
            }
            else if (currentPhase == CameraPhase.PowerOn && !powerSeqStarted && cameraCtrl != null && cameraCtrl.ShutterButton != null)
            {
                UpdateDot(cameraCtrl.ShutterButton.position);
            }
            else
            {
                HideDot();
            }

            HandleSceneTaps();
        }

        private void HandleSceneTaps()
        {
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
            if (down && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
            {
                pointerWasDown = true;
                pointerDownPos = pos;
            }
            if (!up || !pointerWasDown) return;
            pointerWasDown = false;
            if (Vector2.Distance(pointerDownPos, pos) > 14f) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            Camera cam = Camera.main;
            if (cam == null) return;
            if (toolDragController != null && toolDragController.IsScreenPointOnActiveTool(cam, pos)) return;

            // Tapping Flash_Unit directly also fires Aether Flash!
            if (currentPhase == CameraPhase.FlashAndUnscrew && cameraCtrl != null && cameraCtrl.FlashUnitGroup != null && aetherFlash != null)
            {
                if (IsRayHitOnTransform(cam, pos, cameraCtrl.FlashUnitGroup))
                {
                    aetherFlash.TriggerFlash();
                    return;
                }
            }

            if (currentPhase == CameraPhase.Disassemble && !isMovingPart)
            {
                for (int i = 0; i < parts.Count; i++)
                {
                    if (parts[i].removed) continue;
                    if (IsRayHitOnTransform(cam, pos, parts[i].tf))
                    {
                        StartCoroutine(RemovePartRoutine(parts[i]));
                        return;
                    }
                }
            }
            else if (currentPhase == CameraPhase.RepairAndClean && !isAnimatingSwap)
            {
                Transform tapped = FindParkedPartUnderScreenPoint(cam, pos);
                if (tapped != null && tapped != currentCenterPart)
                {
                    StartCoroutine(SwapCenteredPartRoutine(tapped));
                }
            }
            else if (currentPhase == CameraPhase.Reassemble && !isMovingPart && nextReinstallIdx >= 0)
            {
                DisassemblyPart expected = parts[nextReinstallIdx];
                if (IsRayHitOnTransform(cam, pos, expected.tf))
                {
                    StartCoroutine(ReinstallPartRoutine(expected));
                }
            }
            else if (currentPhase == CameraPhase.PowerOn && !powerSeqStarted && cameraCtrl != null && cameraCtrl.ShutterButton != null)
            {
                if (IsRayHitOnTransform(cam, pos, cameraCtrl.ShutterButton) || IsRayHitOnTransform(cam, pos, cameraCtrl.TopPlateGroup))
                {
                    powerSeqStarted = true;
                    HideBubble();
                    HideDot();
                    stepRunner?.MarkStepDone(13);
                    if (powerSequence != null)
                        powerSequence.PlaySequence(cameraCtrl, aetherFlash, () => EnterPhase(CameraPhase.Completed));
                    else
                        EnterPhase(CameraPhase.Completed);
                }
            }
        }

        private IEnumerator RemovePartRoutine(DisassemblyPart p)
        {
            isMovingPart = true;
            try
            {
                RepairAudioManager.EnsureInstance().PlayPartDetach();
                HapticFeedbackManager.EnsureInstance().PlaySnap();
            }
            catch { }

            Vector3 startPos = p.tf.position;
            Quaternion startRot = p.tf.rotation;
            Vector3 startScale = p.tf.localScale;
            Quaternion targetRot = Quaternion.Euler(90f, 180f, 0f);
            Vector3 targetScale = startScale * 0.48f;

            p.tf.SetParent(null, true);
            float t = 0f;
            const float dur = 0.36f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / dur), 3f);
                p.tf.position = Vector3.Lerp(startPos, p.slotWorldPos, ease);
                p.tf.rotation = Quaternion.Slerp(startRot, targetRot, ease);
                p.tf.localScale = Vector3.Lerp(startScale, targetScale, ease);
                yield return null;
            }
            p.tf.position = p.slotWorldPos;
            p.tf.rotation = targetRot;
            p.tf.localScale = targetScale;
            p.removed = true;
            permanentHomeSlots[p.tf] = new MatSlotPose { pos = p.slotWorldPos, rot = targetRot, scale = targetScale };
            isMovingPart = false;

            DisassemblyPart nxt = FindNextUnremovedPart();
            if (nxt != null)
                ShowBubble($"Tap {nxt.displayName} to remove!", nxt.tf);
            else
            {
                stepRunner?.MarkStepDone(3);
                EnterPhase(CameraPhase.RepairAndClean);
            }
        }

        private IEnumerator ReinstallPartRoutine(DisassemblyPart p)
        {
            isMovingPart = true;
            p.tf.SetParent(p.origParent, true);
            Vector3 sp = p.tf.localPosition;
            Quaternion sr = p.tf.localRotation;
            Vector3 ss = p.tf.localScale;
            float t = 0f;
            const float dur = 0.36f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / dur), 3f);
                p.tf.localPosition = Vector3.Lerp(sp, p.origLocalPos, ease);
                p.tf.localRotation = Quaternion.Slerp(sr, p.origLocalRot, ease);
                p.tf.localScale = Vector3.Lerp(ss, p.origLocalScale, ease);
                yield return null;
            }
            p.tf.localPosition = p.origLocalPos;
            p.tf.localRotation = p.origLocalRot;
            p.tf.localScale = p.origLocalScale;
            p.removed = false;
            try
            {
                RepairAudioManager.EnsureInstance().PlaySnapClick();
                HapticFeedbackManager.EnsureInstance().PlaySnap();
            }
            catch { }
            nextReinstallIdx--;
            isMovingPart = false;

            if (nextReinstallIdx >= 0)
                ShowBubble($"Tap {parts[nextReinstallIdx].displayName} to fit!", parts[nextReinstallIdx].tf);
            else
                EnterPhase(CameraPhase.ScrewBack);
        }

        private IEnumerator SwapCenteredPartRoutine(Transform incoming)
        {
            if (incoming == null || isAnimatingSwap || incoming == currentCenterPart) yield break;
            isAnimatingSwap = true;
            Transform outgoing = currentCenterPart;

            var outI3d = outgoing != null ? outgoing.GetComponent<CrazyRepair.Repair.Interactable3DObject>() : null;
            if (outI3d != null) outI3d.enabled = false;
            var inI3dBefore = incoming.GetComponent<CrazyRepair.Repair.Interactable3DObject>();
            if (inI3dBefore != null) inI3dBefore.enabled = false;

            MatSlotPose outHome = permanentHomeSlots.TryGetValue(outgoing, out MatSlotPose oh)
                ? oh
                : new MatSlotPose { pos = incoming.position, rot = incoming.rotation, scale = outgoing.localScale * 0.48f };

            Vector3 inStartPos = incoming.position;
            Quaternion inStartRot = incoming.rotation;
            Vector3 inStartScale = incoming.localScale;
            Vector3 inEndScale = (cameraCtrl != null && incoming == cameraCtrl.transform) ? cameraOrigScale : inStartScale * 2.0f;
            Quaternion inEndRot = (cameraCtrl != null && incoming == cameraCtrl.transform) ? mainWorkRot : Quaternion.Euler(78f, 180f, 0f);

            Vector3 outStartPos = outgoing != null ? outgoing.position : Vector3.zero;
            Quaternion outStartRot = outgoing != null ? outgoing.rotation : Quaternion.identity;
            Vector3 outStartScale = outgoing != null ? outgoing.localScale : Vector3.one;

            float t = 0f;
            const float dur = 0.34f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / dur), 3f);
                incoming.position = Vector3.Lerp(inStartPos, mainWorkCenterPos, ease);
                incoming.rotation = Quaternion.Slerp(inStartRot, inEndRot, ease);
                incoming.localScale = Vector3.Lerp(inStartScale, inEndScale, ease);
                if (outgoing != null)
                {
                    outgoing.position = Vector3.Lerp(outStartPos, outHome.pos, ease);
                    outgoing.rotation = Quaternion.Slerp(outStartRot, outHome.rot, ease);
                    outgoing.localScale = Vector3.Lerp(outStartScale, outHome.scale, ease);
                }
                yield return null;
            }
            incoming.position = mainWorkCenterPos;
            incoming.rotation = inEndRot;
            incoming.localScale = inEndScale;
            if (outgoing != null)
            {
                outgoing.position = outHome.pos;
                outgoing.rotation = outHome.rot;
                outgoing.localScale = outHome.scale;
            }

            currentCenterPart = incoming;
            var inI3dAfter = incoming.GetComponent<CrazyRepair.Repair.Interactable3DObject>();
            if (inI3dAfter == null)
            {
                inI3dAfter = incoming.gameObject.AddComponent<CrazyRepair.Repair.Interactable3DObject>();
                inI3dAfter.SetAllowMove(false);
                inI3dAfter.SetFull360Rotation(true);
                inI3dAfter.Mode = CrazyRepair.Repair.Interactable3DObject.InteractionMode.Rotate;
                GameObject stageGo = GameObject.Find("Model3DStage");
                if (stageGo != null) inI3dAfter.SetToolStageToIgnore(stageGo.transform);
            }
            inI3dAfter.enabled = true;
            inI3dAfter.SyncFromCurrentTransform();
            handInput?.SetActiveTarget(incoming, inEndScale);
            isAnimatingSwap = false;
        }

        private Transform FindParkedPartUnderScreenPoint(Camera cam, Vector2 screenPos)
        {
            foreach (var kv in permanentHomeSlots)
            {
                Transform t = kv.Key;
                if (t == null || t == currentCenterPart) continue;
                if (IsRayHitOnTransform(cam, screenPos, t)) return t;
            }
            return null;
        }

        private DisassemblyPart FindNextUnremovedPart()
        {
            for (int i = 0; i < parts.Count; i++) if (!parts[i].removed) return parts[i];
            return null;
        }

        private void ShowNextHint()
        {
            if (currentPhase == CameraPhase.FlashAndUnscrew && aetherFlash != null && !aetherFlash.HasFiredOnce)
            {
                ShowBubble("Tap FLASH to reveal hidden damage!", cameraCtrl != null ? cameraCtrl.FlashUnitGroup : null);
                return;
            }
            if (faultInteractor != null && faultInteractor.TryGetPendingFaultInCenter(out var cf, out Transform ctf))
            {
                ShowBubble(cf.hint, ctf);
                return;
            }
            if (stepRunner != null)
                ShowBubble(stepRunner.GetNextStepLabel(), currentCenterPart);
        }

        private void GrantRewardAndShowComplete()
        {
            int reward = levelData != null ? levelData.rewardCoins : 55;
            float threeStarMax = levelData != null ? levelData.threeStarMaxSeconds : 360f;
            int maxMistakes = levelData != null ? levelData.threeStarMaxMistakes : 2;
            int mistakes = faultTracker != null ? faultTracker.Mistakes : 0;

            int stars = 3;
            if (levelElapsed > threeStarMax || mistakes > maxMistakes) stars = 2;
            if (levelElapsed > threeStarMax * 1.5f || mistakes > maxMistakes * 3) stars = 1;

            int prevStars = PlayerPrefs.GetInt(BestStarsPrefKey, 0);
            if (stars > prevStars) PlayerPrefs.SetInt(BestStarsPrefKey, stars);
            float prevTime = PlayerPrefs.GetFloat(BestTimePrefKey, float.MaxValue);
            if (levelElapsed < prevTime) PlayerPrefs.SetFloat(BestTimePrefKey, levelElapsed);
            PlayerPrefs.Save();

            if (!hasGrantedRunReward && GameManager.Instance != null)
            {
                hasGrantedRunReward = true;
                GameManager.Instance.AddMoney(reward);
            }
            uiManager?.ShowLevelComplete(stars, reward, levelElapsed);
        }

        private static int CountScrewsInState(List<ClockScrewInteractable> list, ClockScrewInteractable.ScrewState state)
        {
            int c = 0;
            for (int i = 0; i < list.Count; i++) if (list[i] != null && list[i].State == state) c++;
            return c;
        }

        private static bool IsRayHitOnTransform(Camera cam, Vector2 screenPos, Transform root)
        {
            if (root == null) return false;
            Ray ray = cam.ScreenPointToRay(screenPos);
            RaycastHit[] hits = Physics.RaycastAll(ray, 10f, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hits.Length; i++)
            {
                Transform ht = hits[i].transform;
                if (ht != null && (ht == root || ht.IsChildOf(root))) return true;
            }
            return false;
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

            // Tight child bounds for empty parent groups (never leaves a 1x1x1m default cube)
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
                    for (int cy = 0; cy < 2; cy++)
                        for (int cz = 0; cz < 2; cz++)
                        {
                            Vector3 pt = tf.InverseTransformPoint(ctf.TransformPoint(new Vector3(cx == 0 ? mn.x : mx.x, cy == 0 ? mn.y : mx.y, cz == 0 ? mn.z : mx.z)));
                            if (!hasBounds) { localBounds = new Bounds(pt, Vector3.zero); hasBounds = true; }
                            else localBounds.Encapsulate(pt);
                        }
            }
            if (hasBounds)
            {
                BoxCollider bc = tf.gameObject.AddComponent<BoxCollider>();
                bc.center = localBounds.center;
                bc.size = localBounds.size + Vector3.one * pad;
            }
        }

        private void EnsureGuidanceUI()
        {
            if (bubbleGo != null && dotRing != null) return;
            GameObject cGo = GameObject.Find("CameraHUDCanvas");
            Canvas canvas = cGo != null ? cGo.GetComponent<Canvas>() : FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            if (bubbleGo == null)
            {
                bubbleGo = new GameObject("CameraBubbleHint", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
                bubbleGo.transform.SetParent(canvas.transform, false);
                Image bg = bubbleGo.GetComponent<Image>();
                bg.color = new Color(1f, 0.96f, 0.88f, 0.96f);
                bg.raycastTarget = false;
                HorizontalLayoutGroup hlg = bubbleGo.GetComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(18, 18, 10, 10);
                ContentSizeFitter csf = bubbleGo.GetComponent<ContentSizeFitter>();
                csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                GameObject txtGo = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                txtGo.transform.SetParent(bubbleGo.transform, false);
                bubbleTmp = txtGo.GetComponent<TextMeshProUGUI>();
                bubbleTmp.fontSize = 22f;
                bubbleTmp.color = new Color(0.24f, 0.14f, 0.06f, 1f);
                bubbleTmp.raycastTarget = false;
                bubbleGo.SetActive(false);
            }

            if (dotRing == null)
            {
                if (cachedDotRing == null) cachedDotRing = CreateCircleSprite(64, 0.70f, 0.96f);
                if (cachedDotCore == null) cachedDotCore = CreateCircleSprite(64, 0f, 0.85f);
                GameObject rGo = new GameObject("CameraTargetDotHUD", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                rGo.transform.SetParent(canvas.transform, false);
                dotRing = rGo.GetComponent<Image>();
                dotRing.sprite = cachedDotRing;
                dotRing.color = new Color(0.10f, 0.90f, 1.0f, 0.88f);
                dotRing.raycastTarget = false;
                dotRing.rectTransform.sizeDelta = new Vector2(28f, 28f);
                dotRing.enabled = false;
                GameObject cr = new GameObject("Core", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                cr.transform.SetParent(rGo.transform, false);
                dotCore = cr.GetComponent<Image>();
                dotCore.sprite = cachedDotCore;
                dotCore.color = new Color(0.25f, 1.0f, 0.95f, 0.95f);
                dotCore.raycastTarget = false;
                dotCore.rectTransform.sizeDelta = new Vector2(12f, 12f);
                dotCore.enabled = false;
            }
        }

        private void ShowBubble(string msg, Transform target)
        {
            EnsureGuidanceUI();
            if (bubbleGo == null || bubbleTmp == null) return;
            bubbleTmp.text = msg;
            bubbleGo.SetActive(true);
            RectTransform rt = bubbleGo.GetComponent<RectTransform>();
            Camera cam = Camera.main;
            if (target != null && cam != null)
            {
                Vector3 sp = cam.WorldToScreenPoint(target.position);
                if (sp.z > 0f)
                {
                    Canvas c = bubbleGo.GetComponentInParent<Canvas>();
                    Camera uiCam = c != null && c.renderMode != RenderMode.ScreenSpaceOverlay ? c.worldCamera : null;
                    if (c != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(c.transform as RectTransform, sp + new Vector3(0f, 70f, 0f), uiCam, out Vector3 worldPt))
                        rt.position = worldPt;
                }
            }
        }

        private void HideBubble() { if (bubbleGo != null) bubbleGo.SetActive(false); }

        private void UpdateDot(Vector3 worldPos)
        {
            EnsureGuidanceUI();
            Camera cam = Camera.main;
            if (dotRing == null || cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z <= 0f) { HideDot(); return; }
            Canvas c = dotRing.canvas;
            Camera uiCam = c != null && c.renderMode != RenderMode.ScreenSpaceOverlay ? c.worldCamera : null;
            if (c != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(c.transform as RectTransform, sp, uiCam, out Vector3 worldPt))
                dotRing.rectTransform.position = worldPt;
            float pulse = 0.88f + 0.18f * Mathf.Sin(Time.unscaledTime * 6f);
            dotRing.rectTransform.localScale = Vector3.one * pulse;
            dotRing.enabled = true;
            if (dotCore != null) dotCore.enabled = true;
        }

        private void HideDot()
        {
            if (dotRing != null) dotRing.enabled = false;
            if (dotCore != null) dotCore.enabled = false;
        }

        private static Sprite CreateCircleSprite(int size, float innerNorm, float outerNorm)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            float inv = 1f / half;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float r = Mathf.Sqrt(((x - half) * inv) * ((x - half) * inv) + ((y - half) * inv) * ((y - half) * inv));
                    float a = (r >= innerNorm && r <= outerNorm) ? Mathf.Clamp01((outerNorm - r) * 14f) : 0f;
                    if (innerNorm > 0f) a = Mathf.Min(a, Mathf.Clamp01((r - innerNorm) * 14f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
