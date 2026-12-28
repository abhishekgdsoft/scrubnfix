using System;
using System.Collections;
using System.Collections.Generic;
using CrazyRepair.Clock;
using CrazyRepair.Managers;
using CrazyRepair.Repair;
using CrazyRepair.Repair.Cleaning;
using CrazyRepair.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrazyRepair.BrickGameV2
{
    /// <summary>
    /// Replicates ClockGameStateMachine's exact mechanism, staging layout, tap-to-center cleaning,
    /// circular screw loading, and guided reassembly for the Brick Game in a standalone clone scene.
    /// </summary>
    public class BrickGameClockCloneStateMachine : MonoBehaviour
    {
        public enum ClonePhase
        {
            FlipAndUnscrew,
            Open,
            Clean,
            Reassemble,
            ScrewBack,
            PowerOn,
            Completed
        }

        public const string NodeFrontCasing = "FrontCasing_Module";
        public const string NodeRearCasing = "RearCasing_Module";
        public const string NodeMotherboard = "Motherboard_Module";
        public const string NodeButtonPanel = "ButtonPanel_Module";
        public const string NodeLcd = "LCD_Module";

        [Header("Core References")]
        [SerializeField] private Transform deviceRoot;
        [SerializeField] private GameObject cleanReferencePrefab;
        [SerializeField] private PartMover partMover;
        [SerializeField] private HandInputController handInput;
        [SerializeField] private ScrewdriverTool screwdriverTool;
        [SerializeField] private SpongeTool spongeTool;
        [SerializeField] private InspectHints inspectHints;
        [SerializeField] private UIManager uiManager;
        [SerializeField] private Button backButton;

        [Header("Clock V2 Position Alignment")]
        [SerializeField] private float topRowScale = 0.62f;
        [SerializeField] private Vector3 workCenter = new Vector3(0f, 0.045f, -0.090f);
        [SerializeField] private float workScale = 1.48f;

        private readonly Dictionary<string, Transform> moduleMap = new Dictionary<string, Transform>();
        private readonly Dictionary<string, CleanableComponent> cleanableByModule = new Dictionary<string, CleanableComponent>();
        private readonly Dictionary<string, int> dismantledSlotByPart = new Dictionary<string, int>();
        private readonly List<ClockScrewInteractable> screws = new List<ClockScrewInteractable>();
        private readonly List<CleanableComponent> allCleanables = new List<CleanableComponent>();

        private readonly string[] manualDismantleOrder = { NodeRearCasing, NodeMotherboard, NodeButtonPanel, NodeLcd };
        private readonly string[] reassembleOrder = { NodeFrontCasing, NodeLcd, NodeButtonPanel, NodeMotherboard, NodeRearCasing };
        private readonly string[] stageGroupNames = { NodeFrontCasing, NodeRearCasing, NodeMotherboard, NodeButtonPanel, NodeLcd };

        private ConnectorInteractable connector;
        private Transform powerButtonTransform;
        private string centeredPartName = NodeFrontCasing;
        private int dismantleIndex;
        private int reassembleIndex;
        private ClonePhase currentPhase = ClonePhase.FlipAndUnscrew;
        private float levelElapsed;
        private int mistakes;
        private bool poweredOn;
        private bool dismissedUnscrewBubble;
        private bool dismissedScrewBackBubble;
        private ClockScrewdriverController cachedScrewdriverCtrl;
        private SpeechBubbleHintUI bubbleHint;

        public ClonePhase CurrentPhase => currentPhase;
        public string CenteredPartName => centeredPartName;

        public void Configure(
            Transform brickRoot,
            GameObject cleanPrefab,
            PartMover mover,
            HandInputController hand,
            ScrewdriverTool sd,
            SpongeTool sp,
            InspectHints hints,
            UIManager ui,
            Button backBtn)
        {
            deviceRoot = brickRoot;
            cleanReferencePrefab = cleanPrefab;
            partMover = mover;
            handInput = hand;
            screwdriverTool = sd;
            spongeTool = sp;
            inspectHints = hints;
            uiManager = ui;
            backButton = backBtn;
        }

        private void Start()
        {
            Application.targetFrameRate = 60;
            RepairAudioManager.EnsureInstance().PlayWorkshopBGM();

            if (backButton != null)
            {
                backButton.onClick.RemoveAllListeners();
                backButton.onClick.AddListener(() =>
                {
                    if (Application.CanStreamedLevelBeLoaded("WorkshopScene"))
                        SceneManager.LoadScene("WorkshopScene");
                    else if (Application.CanStreamedLevelBeLoaded("HomeScene"))
                        SceneManager.LoadScene("HomeScene");
                });
            }

            if (deviceRoot != null)
            {
                deviceRoot.position = workCenter;
                deviceRoot.localScale = Vector3.one * workScale;
                deviceRoot.localRotation = Quaternion.Euler(14f, 0f, 0f);
                handInput?.SetActiveTarget(deviceRoot, deviceRoot.localScale);

                SetupModuleGroups();
                SetupScrews();
                SetupConnectorAndStartButton();
                SetupCleanables();
            }

            if (handInput != null)
                handInput.OnSwipeGesture += HandleSwipeGesture;

            EnterPhase(ClonePhase.FlipAndUnscrew);
        }

        private void Update()
        {
            if (currentPhase != ClonePhase.Completed)
                levelElapsed += Time.unscaledDeltaTime;

            if (currentPhase == ClonePhase.FlipAndUnscrew || currentPhase == ClonePhase.ScrewBack)
            {
                UpdateScrewGuidanceBubble();
            }
            else if (currentPhase == ClonePhase.Open)
            {
                if (Pointer.current != null &&
                    Pointer.current.press.wasPressedThisFrame &&
                    (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
                {
                    TryDismantleTappedPart(Pointer.current.position.ReadValue());
                }
            }
            else if (currentPhase == ClonePhase.Clean)
            {
                if (Pointer.current != null &&
                    Pointer.current.press.wasPressedThisFrame &&
                    (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
                {
                    TryCenterTappedTopPart(Pointer.current.position.ReadValue());
                }
            }
            else if (currentPhase == ClonePhase.PowerOn)
            {
                if (!poweredOn &&
                    Pointer.current != null &&
                    Pointer.current.press.wasPressedThisFrame &&
                    (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
                {
                    TryTapPowerButton(Pointer.current.position.ReadValue());
                }
            }
        }

        private void SetupModuleGroups()
        {
            moduleMap.Clear();
            moduleMap[NodeFrontCasing] = BuildGroup(NodeFrontCasing, new[] { "Front_Casing_Shell", "Front_Label_Decal" });
            moduleMap[NodeRearCasing] = BuildGroup(NodeRearCasing, new[] { "Rear_Casing_Shell" });
            moduleMap[NodeLcd] = BuildGroup(NodeLcd, new[] { "LCD_Bezel", "LCD_Glass" });
            moduleMap[NodeButtonPanel] = BuildGroup(NodeButtonPanel, new[] { "Button_Panel_Base", "Btn_" });
            moduleMap[NodeMotherboard] = BuildGroup(NodeMotherboard, new[] { "Motherboard_PCB", "PCB_" });
        }

        private Transform BuildGroup(string groupName, string[] namePrefixes)
        {
            Transform existing = deviceRoot.Find(groupName);
            if (existing != null) return existing;

            GameObject groupGo = new GameObject(groupName);
            groupGo.transform.SetParent(deviceRoot, false);
            groupGo.transform.localPosition = Vector3.zero;
            groupGo.transform.localRotation = Quaternion.identity;
            groupGo.transform.localScale = Vector3.one;

            var toMove = new List<Transform>();
            Transform[] all = deviceRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform c = all[i];
                if (c == deviceRoot || c == groupGo.transform) continue;
                for (int p = 0; p < namePrefixes.Length; p++)
                {
                    if (c.name.Contains(namePrefixes[p]))
                    {
                        toMove.Add(c);
                        break;
                    }
                }
            }

            for (int i = 0; i < toMove.Count; i++)
            {
                if (toMove[i].parent == deviceRoot || !HasAncestorInList(toMove[i], toMove))
                    toMove[i].SetParent(groupGo.transform, true);

                MeshRenderer mr = toMove[i].GetComponent<MeshRenderer>();
                if (mr != null && toMove[i].GetComponent<Collider>() == null)
                    toMove[i].gameObject.AddComponent<MeshCollider>();
            }

            return groupGo.transform;
        }

        private static bool HasAncestorInList(Transform t, List<Transform> list)
        {
            Transform p = t.parent;
            while (p != null)
            {
                if (list.Contains(p)) return true;
                p = p.parent;
            }
            return false;
        }

        private void SetupScrews()
        {
            screws.Clear();
            moduleMap.TryGetValue(NodeRearCasing, out Transform rearCover);

            for (int i = 1; i <= 4; i++)
            {
                Transform sTf = FindChildContains(deviceRoot, "Screw_" + i);
                if (sTf == null) continue;

                sTf.localScale *= 1.35f;
                SphereCollider sc = sTf.GetComponent<SphereCollider>() ?? sTf.gameObject.AddComponent<SphereCollider>();
                sc.isTrigger = true;
                sc.radius = Mathf.Max(sc.radius, 0.018f);

                ScrewInteractionZone zone = sTf.GetComponent<ScrewInteractionZone>() ?? sTf.gameObject.AddComponent<ScrewInteractionZone>();
                zone.Configure("Screw_" + i, sTf.GetComponentInChildren<MeshRenderer>(true));

                ClockScrewInteractable s = sTf.GetComponent<ClockScrewInteractable>() ?? sTf.gameObject.AddComponent<ClockScrewInteractable>();
                s.Initialize(rusty: true, rearCoverParent: rearCover);
                s.OnUnscrewed += _ => CheckAllScrewsRemoved();
                s.OnReinstalled += _ => CheckAllScrewsReinstalled();
                screws.Add(s);
            }
        }

        private void SetupConnectorAndStartButton()
        {
            Transform fpc = FindChildContains(deviceRoot, "PCB_FPC_8");
            if (fpc != null)
            {
                connector = fpc.GetComponent<ConnectorInteractable>() ?? fpc.gameObject.AddComponent<ConnectorInteractable>();
                connector.Initialize();
                connector.OnConnected += HandleConnectorConnected;
            }

            powerButtonTransform = FindChildContains(deviceRoot, "Btn_Start");
            if (powerButtonTransform != null && powerButtonTransform.GetComponent<Collider>() == null)
            {
                BoxCollider bc = powerButtonTransform.gameObject.AddComponent<BoxCollider>();
                MeshFilter mf = powerButtonTransform.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    bc.center = mf.sharedMesh.bounds.center;
                    bc.size = mf.sharedMesh.bounds.size + new Vector3(0.015f, 0.015f, 0.015f);
                }
            }
        }

        private void SetupCleanables()
        {
            allCleanables.Clear();
            cleanableByModule.Clear();

            RegisterCleanable(NodeFrontCasing, "Front_Casing_Shell", "Front Casing");
            RegisterCleanable(NodeMotherboard, "Motherboard_PCB", "Motherboard");
            RegisterCleanable(NodeLcd, "LCD_Glass", "LCD Screen");
            RegisterCleanable(NodeButtonPanel, "Button_Panel_Base", "Button Panel");
            RegisterCleanable(NodeRearCasing, "Rear_Casing_Shell", "Rear Casing");
        }

        private void RegisterCleanable(string moduleName, string meshPartName, string displayName)
        {
            Transform meshTf = FindChildContains(deviceRoot, meshPartName);
            if (meshTf == null) return;

            Color cleanColor = Color.white;
            Texture2D cleanTex = null;
            float dirtySmooth = 0.28f;
            float cleanSmooth = 0.62f;
            float metallic = 0f;

            if (cleanReferencePrefab != null)
            {
                Transform cleanTf = FindChildContains(cleanReferencePrefab.transform, meshPartName);
                MeshRenderer cleanMr = cleanTf != null ? cleanTf.GetComponent<MeshRenderer>() : null;
                if (cleanMr != null && cleanMr.sharedMaterial != null)
                {
                    Material cm = cleanMr.sharedMaterial;
                    if (cm.HasProperty("_BaseColor")) cleanColor = cm.GetColor("_BaseColor");
                    else if (cm.HasProperty("_Color")) cleanColor = cm.color;
                    if (cm.HasProperty("_BaseMap")) cleanTex = cm.GetTexture("_BaseMap") as Texture2D;
                    else cleanTex = cm.mainTexture as Texture2D;
                    if (cm.HasProperty("_Smoothness")) cleanSmooth = cm.GetFloat("_Smoothness");
                    if (cm.HasProperty("_Metallic")) metallic = cm.GetFloat("_Metallic");
                }
            }

            CleanableComponent comp = meshTf.GetComponent<CleanableComponent>() ?? meshTf.gameObject.AddComponent<CleanableComponent>();
            comp.Initialize(displayName, cleanColor, cleanTex, dirtySmooth, cleanSmooth, metallic);
            comp.OnCleaningCompleted += _ =>
            {
                inspectHints?.HideDot("clean_" + moduleName);
                CheckAllCleaned();
            };

            cleanableByModule[moduleName] = comp;
            allCleanables.Add(comp);
            inspectHints?.CreateDotForClean(moduleName, meshTf);
        }

        public CleanableComponent GetCenteredCleanable()
        {
            return cleanableByModule.TryGetValue(centeredPartName, out CleanableComponent comp) ? comp : null;
        }

        public void EnterPhase(ClonePhase phase)
        {
            currentPhase = phase;
            switch (phase)
            {
                case ClonePhase.FlipAndUnscrew:
                    dismissedUnscrewBubble = false;
                    if (screwdriverTool != null) screwdriverTool.IsReinstallMode = false;
                    var sdcOff = FindFirstObjectByType<ClockScrewdriverController>(FindObjectsInactive.Include);
                    if (sdcOff != null) sdcOff.IsReinstallMode = false;
                    uiManager?.SetBlowButtonVisible(false);
                    uiManager?.DeselectAllTools();
                    uiManager?.SetProgress(0f, $"Flip Brick Game & remove screws (0/{screws.Count})");
                    break;

                case ClonePhase.Open:
                    dismantleIndex = 0;
                    dismantledSlotByPart.Clear();
                    centeredPartName = NodeFrontCasing;
                    uiManager?.DeselectAllTools();
                    if (deviceRoot != null)
                        deviceRoot.localRotation = Quaternion.Euler(14f, 180f, 0f);
                    uiManager?.SetProgress(0f, $"Tap parts to dismantle (0/{manualDismantleOrder.Length}): Rear Casing");
                    ShowRoundBubble("Tap parts on back to dismantle!", deviceRoot);
                    break;

                case ClonePhase.Clean:
                    HideRoundBubble();
                    uiManager?.DeselectAllTools();
                    inspectHints?.SetCleanDotsVisible(true);
                    if (moduleMap.TryGetValue(centeredPartName, out Transform frontTf) && frontTf != null)
                    {
                        frontTf.SetParent(null, true);
                        Vector3 boundsOffset = ComputeHierarchyBoundsCenter(frontTf) - frontTf.position;
                        Vector3 targetPos = workCenter - boundsOffset;
                        partMover?.MoveWorld(frontTf, targetPos, Quaternion.Euler(14f, 0f, 0f), Vector3.one * workScale, 0.35f);
                        handInput?.SetActiveTarget(frontTf, Vector3.one * workScale);
                    }
                    UpdateCleanProgressUI();
                    ShowRoundBubble("Select Sponge & tap top parts to clean!", moduleMap.ContainsKey(centeredPartName) ? moduleMap[centeredPartName] : deviceRoot);
                    break;

                case ClonePhase.Reassemble:
                    HideRoundBubble();
                    inspectHints?.SetCleanDotsVisible(false);
                    StartGuidedReassemble();
                    break;

                case ClonePhase.ScrewBack:
                    dismissedScrewBackBubble = false;
                    if (deviceRoot != null)
                    {
                        deviceRoot.position = workCenter;
                        deviceRoot.localScale = Vector3.one * workScale;
                        deviceRoot.localRotation = Quaternion.Euler(14f, 180f, 0f);
                        handInput?.SetActiveTarget(deviceRoot, deviceRoot.localScale);
                    }
                    if (screwdriverTool != null) screwdriverTool.IsReinstallMode = true;
                    var sdcOn = FindFirstObjectByType<ClockScrewdriverController>(FindObjectsInactive.Include);
                    if (sdcOn != null) sdcOn.IsReinstallMode = true;
                    uiManager?.SetProgress(0f, $"Tighten screws clockwise (0/{screws.Count})");
                    ShowRoundBubble("Hold screwdriver on each screw hole!", deviceRoot);
                    break;

                case ClonePhase.PowerOn:
                    HideRoundBubble();
                    uiManager?.DeselectAllTools();
                    if (deviceRoot != null)
                    {
                        deviceRoot.position = workCenter;
                        deviceRoot.localScale = Vector3.one * workScale;
                        partMover?.MoveLocal(deviceRoot, deviceRoot.localPosition, Quaternion.Euler(14f, 0f, 0f), 0.45f);
                        handInput?.SetActiveTarget(deviceRoot, deviceRoot.localScale);
                    }
                    inspectHints?.CreateDotForKnob("start_btn", powerButtonTransform);
                    uiManager?.SetProgress(1f, "Tap START button to power on Brick Game!");
                    ShowRoundBubble("Tap START button to power on!", powerButtonTransform ?? deviceRoot);
                    break;

                case ClonePhase.Completed:
                    HideRoundBubble();
                    inspectHints?.HideDot("start_btn");
                    uiManager?.DeselectAllTools();
                    int stars = ComputeStars();
                    SaveSystem.SaveStars(0, stars);
                    SaveSystem.UnlockLevel(1);
                    uiManager?.ShowLevelComplete(stars);
                    break;
            }
        }

        private void HandleSwipeGesture(Vector2 _)
        {
            if (currentPhase == ClonePhase.FlipAndUnscrew || currentPhase == ClonePhase.ScrewBack)
                UpdateScrewGuidanceBubble();
            else if (currentPhase == ClonePhase.Open && dismantleIndex < manualDismantleOrder.Length)
                DismantleSpecificPart(dismantleIndex);
        }

        private void TryDismantleTappedPart(Vector2 screenPos)
        {
            if (currentPhase != ClonePhase.Open || deviceRoot == null) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            Ray ray = cam.ScreenPointToRay(screenPos);
            RaycastHit[] hits = Physics.RaycastAll(ray, 10f);
            for (int i = 0; i < hits.Length; i++)
            {
                Transform hitTf = hits[i].transform;
                for (int j = dismantleIndex; j < manualDismantleOrder.Length; j++)
                {
                    if (moduleMap.TryGetValue(manualDismantleOrder[j], out Transform candidate) &&
                        candidate != null && (hitTf == candidate || hitTf.IsChildOf(candidate)))
                    {
                        DismantleSpecificPart(j);
                        return;
                    }
                }
            }
            if (dismantleIndex < manualDismantleOrder.Length)
                DismantleSpecificPart(dismantleIndex);
        }

        private void DismantleSpecificPart(int orderIndex)
        {
            string nodeName = manualDismantleOrder[orderIndex];
            if (orderIndex != dismantleIndex)
            {
                string tmp = manualDismantleOrder[dismantleIndex];
                manualDismantleOrder[dismantleIndex] = nodeName;
                manualDismantleOrder[orderIndex] = tmp;
            }

            moduleMap.TryGetValue(nodeName, out Transform part);
            int slotIndex = dismantleIndex;
            dismantledSlotByPart[nodeName] = slotIndex;
            Vector3 worldSlot = GetSlotWorld(slotIndex);
            Quaternion uprightMatRot = Quaternion.Euler(14f, 0f, 0f);
            Vector3 compactScale = Vector3.one * topRowScale;

            dismantleIndex++;
            if (part != null)
            {
                part.SetParent(null, true);
                float ratio = part.localScale.x > 0.001f ? topRowScale / part.localScale.x : topRowScale;
                Vector3 boundsOffset = (ComputeHierarchyBoundsCenter(part) - part.position) * ratio;
                Vector3 centeredTarget = worldSlot - boundsOffset;

                RepairAudioManager.EnsureInstance().PlayPartDetach();
                HapticFeedbackManager.EnsureInstance().PlaySnap();
                partMover?.MoveWorld(part, centeredTarget, uprightMatRot, compactScale, 0.42f, () =>
                {
                    if (dismantleIndex >= manualDismantleOrder.Length)
                        EnterPhase(ClonePhase.Clean);
                    else
                        uiManager?.SetProgress((float)dismantleIndex / manualDismantleOrder.Length,
                            $"Tap parts to dismantle ({dismantleIndex}/{manualDismantleOrder.Length}): {FormatName(manualDismantleOrder[dismantleIndex])}");
                });
            }
            else if (dismantleIndex >= manualDismantleOrder.Length)
            {
                EnterPhase(ClonePhase.Clean);
            }
        }

        private void TryCenterTappedTopPart(Vector2 screenPos)
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            Ray ray = cam.ScreenPointToRay(screenPos);
            RaycastHit[] hits = Physics.RaycastAll(ray, 10f);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            moduleMap.TryGetValue(centeredPartName, out Transform centeredRoot);
            for (int i = 0; i < hits.Length; i++)
            {
                Transform hitTf = hits[i].transform;
                if (centeredRoot != null && (hitTf == centeredRoot || hitTf.IsChildOf(centeredRoot)))
                    return;

                for (int g = 0; g < stageGroupNames.Length; g++)
                {
                    string groupName = stageGroupNames[g];
                    if (groupName == centeredPartName) continue;
                    if (moduleMap.TryGetValue(groupName, out Transform candidate) &&
                        candidate != null && (hitTf == candidate || hitTf.IsChildOf(candidate)))
                    {
                        CenterComponentForWork(groupName);
                        return;
                    }
                }
            }
        }

        public void CenterComponentForWork(string targetGroup)
        {
            if (string.IsNullOrEmpty(targetGroup) || targetGroup == centeredPartName) return;
            if (!dismantledSlotByPart.TryGetValue(targetGroup, out int slotIndex)) return;

            string outgoingGroup = centeredPartName;
            moduleMap.TryGetValue(targetGroup, out Transform incoming);
            moduleMap.TryGetValue(outgoingGroup, out Transform outgoing);

            Quaternion uprightMatRot = Quaternion.Euler(14f, 0f, 0f);
            Vector3 compactScale = Vector3.one * topRowScale;
            Vector3 worldSlot = GetSlotWorld(slotIndex);

            dismantledSlotByPart.Remove(targetGroup);
            dismantledSlotByPart[outgoingGroup] = slotIndex;
            centeredPartName = targetGroup;

            if (outgoing != null)
            {
                if (outgoing.parent != null) outgoing.SetParent(null, true);
                float outRatio = outgoing.localScale.x > 0.001f ? topRowScale / outgoing.localScale.x : topRowScale;
                Vector3 outOffset = (ComputeHierarchyBoundsCenter(outgoing) - outgoing.position) * outRatio;
                partMover?.MoveWorld(outgoing, worldSlot - outOffset, uprightMatRot, compactScale, 0.32f);
            }

            if (incoming != null)
            {
                Vector3 targetScale = Vector3.one * workScale;
                float inRatio = incoming.localScale.x > 0.001f ? workScale / incoming.localScale.x : 1f;
                Vector3 inOffset = (ComputeHierarchyBoundsCenter(incoming) - incoming.position) * inRatio;
                inOffset = Vector3.ClampMagnitude(inOffset, 0.045f);
                partMover?.MoveWorld(incoming, workCenter - inOffset, uprightMatRot, targetScale, 0.32f);
                handInput?.SetActiveTarget(incoming, targetScale);
            }

            if (Application.isPlaying)
                HapticFeedbackManager.EnsureInstance().PlaySnap();
            UpdateCleanProgressUI();
        }

        private void StartGuidedReassemble()
        {
            if (deviceRoot == null) return;

            deviceRoot.position = workCenter;
            deviceRoot.localScale = Vector3.one * workScale;
            // Face the inside cavity of Front Casing toward the player for clean assembly
            deviceRoot.localRotation = Quaternion.Euler(14f, 180f, 0f);
            handInput?.SetActiveTarget(deviceRoot, deviceRoot.localScale);

            if (moduleMap.TryGetValue(NodeFrontCasing, out Transform frontTf) && frontTf != null)
            {
                if (frontTf.parent != deviceRoot) frontTf.SetParent(deviceRoot, true);
                frontTf.localScale = Vector3.one;
                partMover?.MoveLocal(frontTf, Vector3.zero, Quaternion.identity, 0.35f);
            }

            Quaternion topRot = Quaternion.Euler(14f, 0f, 0f);
            for (int i = 1; i < reassembleOrder.Length; i++)
            {
                if (!moduleMap.TryGetValue(reassembleOrder[i], out Transform p) || p == null) continue;
                if (p.parent != null) p.SetParent(null, true);
                Vector3 slot = GetSlotWorld(i - 1);
                float ratio = p.localScale.x > 0.001f ? topRowScale / p.localScale.x : topRowScale;
                Vector3 boundsOffset = (ComputeHierarchyBoundsCenter(p) - p.position) * ratio;
                partMover?.MoveWorld(p, slot - boundsOffset, topRot, Vector3.one * topRowScale, 0.32f);
            }

            reassembleIndex = 1;
            UpdateReassembleGuidance();
            ShowRoundBubble("Tap or drag glowing part onto Front Casing!", deviceRoot);
        }

        public bool TryHandleReassembleTap(Transform hitTf)
        {
            if (currentPhase != ClonePhase.Reassemble) return false;
            if (connector != null &&
                connector.State == ConnectorInteractable.ConnectorState.ReadyToConnect &&
                (hitTf == connector.transform || hitTf.IsChildOf(connector.transform)))
            {
                connector.SeatConnector();
                return true;
            }
            return false;
        }

        public bool TrySnapReassemblePart(string nodeName)
        {
            if (currentPhase != ClonePhase.Reassemble || reassembleIndex >= reassembleOrder.Length) return false;

            if (connector != null && connector.State == ConnectorInteractable.ConnectorState.ReadyToConnect)
            {
                uiManager?.SetStatus("Tap the glowing ribbon connector (PCB_FPC_8) first!");
                return false;
            }

            if (nodeName != reassembleOrder[reassembleIndex])
            {
                mistakes++;
                if (moduleMap.TryGetValue(nodeName, out Transform wrongTf))
                    partMover?.Jiggle(wrongTf);
                HapticFeedbackManager.EnsureInstance().PlayError();
                uiManager?.SetStatus($"Install {FormatName(reassembleOrder[reassembleIndex])} first!");
                return false;
            }

            if (moduleMap.TryGetValue(nodeName, out Transform part) && part != null)
            {
                if (part.parent != deviceRoot) part.SetParent(deviceRoot, true);
                part.localScale = Vector3.one;
                partMover?.MoveLocal(part, Vector3.zero, Quaternion.identity, 0.35f);
            }

            RepairAudioManager.EnsureInstance().PlaySnapClick();
            HapticFeedbackManager.EnsureInstance().PlaySnap();
            reassembleIndex++;

            if (reassembleIndex == 4 && connector != null && connector.State != ConnectorInteractable.ConnectorState.Connected)
            {
                // Motherboard just installed; unlock PCB_FPC_8 ribbon connector before Rear Casing
                connector.UnlockForConnection();
                inspectHints?.HighlightReassembleTarget(connector.transform);
                uiManager?.SetProgress(0.75f, "Tap glowing ribbon connector (PCB_FPC_8) to seat!");
                ShowRoundBubble("Tap glowing ribbon connector!", connector.transform);
                return true;
            }

            if (reassembleIndex >= reassembleOrder.Length)
            {
                inspectHints?.HideReassembleHighlight();
                EnterPhase(ClonePhase.ScrewBack);
            }
            else
            {
                UpdateReassembleGuidance();
            }
            return true;
        }

        private void HandleConnectorConnected(ConnectorInteractable _)
        {
            RepairAudioManager.EnsureInstance().PlaySnapClick();
            HapticFeedbackManager.EnsureInstance().PlaySnap();
            UpdateReassembleGuidance();
        }

        private void UpdateReassembleGuidance()
        {
            if (reassembleIndex >= reassembleOrder.Length) return;
            string nextNode = reassembleOrder[reassembleIndex];
            Transform targetTf = moduleMap.TryGetValue(nextNode, out Transform mod) ? mod : deviceRoot;
            inspectHints?.HighlightReassembleTarget(targetTf);
            int total = reassembleOrder.Length - 1;
            uiManager?.SetProgress((float)(reassembleIndex - 1) / Mathf.Max(1, total),
                $"Tap or drag {FormatName(nextNode)} into Brick Game ({reassembleIndex}/{total})");
        }

        private void TryTapPowerButton(Vector2 screenPos)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Ray ray = cam.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out RaycastHit hit, 10f))
            {
                if (powerButtonTransform != null &&
                    (hit.transform == powerButtonTransform || hit.transform.IsChildOf(powerButtonTransform)))
                {
                    StartCoroutine(PowerOnRoutine());
                }
            }
        }

        private IEnumerator PowerOnRoutine()
        {
            poweredOn = true;
            HideRoundBubble();
            inspectHints?.HideDot("start_btn");
            RepairAudioManager.EnsureInstance().PlayPowerOnChime();
            HapticFeedbackManager.EnsureInstance().PlaySnap();

            Transform lcdTf = FindChildContains(deviceRoot, "LCD_Glass");
            if (lcdTf != null && cleanReferencePrefab != null)
            {
                MeshRenderer mr = lcdTf.GetComponent<MeshRenderer>();
                Transform cleanLcd = FindChildContains(cleanReferencePrefab.transform, "LCD_Glass");
                MeshRenderer cleanMr = cleanLcd != null ? cleanLcd.GetComponent<MeshRenderer>() : null;
                if (mr != null && cleanMr != null && cleanMr.sharedMaterial != null)
                {
                    Material litMat = new Material(cleanMr.sharedMaterial);
                    if (litMat.HasProperty("_EmissionColor"))
                    {
                        litMat.EnableKeyword("_EMISSION");
                        litMat.SetColor("_EmissionColor", new Color(0.55f, 0.78f, 0.45f, 1f) * 0.45f);
                    }
                    mr.sharedMaterial = litMat;
                }
            }

            uiManager?.SetStatus("Brick Game Powered On — Repair Complete!");
            yield return new WaitForSecondsRealtime(1.0f);
            EnterPhase(ClonePhase.Completed);
        }

        private void CheckAllScrewsRemoved()
        {
            dismissedUnscrewBubble = true;
            HideRoundBubble();
            int removed = 0;
            for (int i = 0; i < screws.Count; i++)
                if (screws[i].State == ClockScrewInteractable.ScrewState.RemovedInTray) removed++;
            uiManager?.SetProgress((float)removed / Mathf.Max(1, screws.Count), $"Screws removed: {removed}/{screws.Count}");
            if (removed == screws.Count) EnterPhase(ClonePhase.Open);
        }

        private void CheckAllScrewsReinstalled()
        {
            dismissedScrewBackBubble = true;
            HideRoundBubble();
            int installed = 0;
            for (int i = 0; i < screws.Count; i++)
                if (screws[i].State == ClockScrewInteractable.ScrewState.Installed) installed++;
            uiManager?.SetProgress((float)installed / Mathf.Max(1, screws.Count), $"Screws tightened: {installed}/{screws.Count}");
            if (installed == screws.Count) EnterPhase(ClonePhase.PowerOn);
        }

        private void CheckAllCleaned()
        {
            UpdateCleanProgressUI();
            for (int i = 0; i < allCleanables.Count; i++)
                if (!allCleanables[i].IsCleanComplete) return;
            EnterPhase(ClonePhase.Reassemble);
        }

        private void UpdateCleanProgressUI()
        {
            int done = 0;
            CleanableComponent nextDirty = null;
            for (int i = 0; i < allCleanables.Count; i++)
            {
                if (allCleanables[i].IsCleanComplete) done++;
                else if (nextDirty == null) nextDirty = allCleanables[i];
            }
            CleanableComponent current = GetCenteredCleanable();
            string label = current != null && !current.IsCleanComplete
                ? $"Clean {current.ComponentDisplayName} ({current.CleanedPercent}%) — {done}/{allCleanables.Count} done"
                : (nextDirty != null
                    ? $"{FormatName(centeredPartName)} Clean! Tap {nextDirty.ComponentDisplayName} ({done}/{allCleanables.Count})"
                    : $"All Parts Clean! ({done}/{allCleanables.Count})");
            uiManager?.SetProgress(allCleanables.Count > 0 ? (float)done / allCleanables.Count : 1f, label);
        }

        private void UpdateScrewGuidanceBubble()
        {
            if (cachedScrewdriverCtrl == null)
                cachedScrewdriverCtrl = FindFirstObjectByType<ClockScrewdriverController>(FindObjectsInactive.Include);

            bool engaged = cachedScrewdriverCtrl != null && (cachedScrewdriverCtrl.IsEngaged || cachedScrewdriverCtrl.IsAnimatingSpin);
            if (currentPhase == ClonePhase.FlipAndUnscrew)
            {
                if (engaged || dismissedUnscrewBubble)
                {
                    dismissedUnscrewBubble = true;
                    HideRoundBubble();
                    return;
                }
                if (deviceRoot != null && Camera.main != null)
                {
                    Vector3 toCam = (Camera.main.transform.position - deviceRoot.position).normalized;
                    float backFacing = Vector3.Dot(-deviceRoot.forward, toCam);
                    if (backFacing < 0.15f)
                        ShowRoundBubble("Flip Brick Game to the back!", deviceRoot);
                    else
                        ShowRoundBubble("Hold screwdriver on each screw!", screws.Count > 0 ? screws[0].transform : deviceRoot);
                }
            }
            else if (currentPhase == ClonePhase.ScrewBack)
            {
                if (engaged || dismissedScrewBackBubble)
                {
                    dismissedScrewBackBubble = true;
                    HideRoundBubble();
                }
            }
        }

        private Vector3 GetSlotWorld(int index)
        {
            // Clock V2 top-row grid strictly inside the blue repair mat (reserving top-right for 4 screws)
            Vector3[] slots =
            {
                new Vector3(-0.125f, 0.045f, 0.255f),
                new Vector3(-0.025f, 0.045f, 0.255f),
                new Vector3(-0.125f, 0.045f, 0.155f),
                new Vector3(-0.025f, 0.045f, 0.155f)
            };
            return slots[Mathf.Clamp(index, 0, slots.Length - 1)];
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

        private static Transform FindChildContains(Transform root, string part)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform c = all[i];
                if (c != root && c.name.Contains(part)) return c;
            }
            return null;
        }

        private static string FormatName(string nodeName)
        {
            return nodeName.Replace("_Module", "").Replace('_', ' ');
        }

        private void EnsureSpeechBubble()
        {
            if (bubbleHint != null) return;
            bubbleHint = FindFirstObjectByType<SpeechBubbleHintUI>(FindObjectsInactive.Include);
            if (bubbleHint != null) return;

            Canvas canvas = GameObject.Find("ClockHUDCanvas")?.GetComponent<Canvas>() ?? FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            var go = new GameObject("BrickCloneSpeechBubble", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
            go.transform.SetParent(canvas.transform, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(460f, 84f);

            var bg = go.GetComponent<Image>();
            bg.color = new Color(1.0f, 0.96f, 0.86f, 0.97f);
            bg.raycastTarget = false;

            var cg = go.GetComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;

            var txtGo = new GameObject("MessageText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TMPro.TextMeshProUGUI));
            txtGo.transform.SetParent(go.transform, false);
            RectTransform trt = txtGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.08f, 0.12f);
            trt.anchorMax = new Vector2(0.92f, 0.88f);
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            var tmp = txtGo.GetComponent<TMPro.TextMeshProUGUI>();
            tmp.fontSize = 23f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 17f;
            tmp.fontSizeMax = 24f;
            tmp.fontStyle = TMPro.FontStyles.Bold;
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            tmp.color = new Color(0.18f, 0.13f, 0.10f, 1f);
            tmp.raycastTarget = false;

            bubbleHint = go.AddComponent<SpeechBubbleHintUI>();
            bubbleHint.Configure(rt, cg, null, tmp, Camera.main);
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

        private int ComputeStars()
        {
            if (levelElapsed <= 85f && mistakes <= 1) return 3;
            if (levelElapsed <= 140f && mistakes <= 4) return 2;
            return 1;
        }
    }
}
