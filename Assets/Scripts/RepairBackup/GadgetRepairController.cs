using System.Collections;
using System.Collections.Generic;
using CrazyRepair.RepairBackup.Cleaning;
using UnityEngine;

namespace CrazyRepair.RepairBackup
{
    /// <summary>
    /// Reusable orchestrator for full gadget disassembly, cleaning, and ordered reassembly.
    /// Automatically groups real GLB meshes (Motherboard, ButtonPanel, LCDScreen, BackCover, Screws)
    /// without hardcoding to a single device.
    /// </summary>
    public class GadgetRepairController : MonoBehaviour
    {
        public enum RepairPhase
        {
            RemoveScrews,
            OpenBackCover,
            RemoveInternals,
            CleanAndInspect,
            ReassembleInternals,
            CloseBackCover,
            ReinstallScrews,
            ReadyToPowerOn,
            Completed
        }

        [SerializeField] private MatPlacementManager placementManager;
        [SerializeField] private ScrewInteractionManager screwManager;
        [SerializeField] private TMPro.TextMeshProUGUI statusText;
        [SerializeField] private float initialStageOffsetZ = 0.065f;

        private bool hasAppliedInitialOffset;

        private GadgetCoverController coverController;
        private ConnectorInteractable connector;
        private readonly List<RemovableComponent> components = new List<RemovableComponent>();
        private RepairPhase currentPhase = RepairPhase.RemoveScrews;
        private Transform frontCasingGroup;
        private CleanableComponent frontCasingCleanable;
        private CleaningStageManager cleaningStageManager;
        private Transform powerButtonTransform;
        private bool powerButtonArmed;
        private bool hasAutoExploded;

        public RepairPhase CurrentPhase => currentPhase;
        public ScrewInteractionManager ScrewManager => screwManager;
        public GadgetCoverController CoverController => coverController;
        public ConnectorInteractable Connector => connector;
        public CleanableComponent FrontCasingCleanable => frontCasingCleanable;
        public CleaningStageManager CleaningManager => cleaningStageManager;
        public IReadOnlyList<RemovableComponent> Components => components;
        public bool HasAutoExploded => hasAutoExploded;
        public Transform PowerButtonTransform => powerButtonTransform;
        public event System.Action OnDevicePoweredOn;
        public event System.Action OnAutoExploded;
        public event System.Action<Transform> OnReadyToPowerOn;

        public int InstalledAssemblyCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < components.Count; i++)
                    if (components[i].State == RemovableComponent.ComponentState.Reassembled ||
                        components[i].State == RemovableComponent.ComponentState.Installed) c++;
                if (connector == null || connector.State == ConnectorInteractable.ConnectorState.Connected) c++;
                if (coverController != null && coverController.State == GadgetCoverController.CoverState.Closed) c++;
                if (screwManager != null && screwManager.AllScrewsReinstalled) c++;
                return c;
            }
        }
        public int TotalAssemblySteps => components.Count + (connector != null ? 1 : 0) + (coverController != null ? 1 : 0) + (screwManager != null && screwManager.TotalScrews > 0 ? 1 : 0);

        public void InitializeGadget(
            Transform gadgetRoot,
            MatPlacementManager matMgr,
            TMPro.TextMeshProUGUI hintLabel = null,
            GameObject cleanReferencePrefab = null)
        {
            float targetZ = transform.localPosition.z;
            if (!hasAppliedInitialOffset)
            {
                targetZ += initialStageOffsetZ;
                hasAppliedInitialOffset = true;
            }
            transform.localPosition = new Vector3(0f, transform.localPosition.y, targetZ);
            Interactable3DObject rootI3d = GetComponentInParent<Interactable3DObject>();
            if (rootI3d != null) rootI3d.SyncFromCurrentTransform();

            placementManager = matMgr;
            statusText = hintLabel;
            if (screwManager == null)
            {
                screwManager = gameObject.GetComponent<ScrewInteractionManager>();
                if (screwManager == null) screwManager = gameObject.AddComponent<ScrewInteractionManager>();
            }

            // 1. Register individual screws
            screwManager.RegisterScrewsFromHierarchy(gadgetRoot, placementManager);
            screwManager.OnScrewRemovedProgress += HandleScrewRemovedProgress;
            screwManager.OnAllScrewsRemoved += HandleAllScrewsRemoved;
            screwManager.OnScrewReinstalledProgress += HandleScrewReinstalledProgress;
            screwManager.OnAllScrewsReinstalled += HandleAllScrewsReinstalled;

            // 2. Group real GLB meshes into logical removable assemblies (supports any GLB nesting depth)
            SetupBackCover(gadgetRoot);
            SetupInternalAssemblies(gadgetRoot);
            SetupConnectorAndPowerButton(gadgetRoot);
            SetupAllCleanableComponents(gadgetRoot, cleanReferencePrefab);

            currentPhase = RepairPhase.RemoveScrews;
            UpdateStatus($"Screws: 0/{screwManager.TotalScrews} — Hold screwdriver on a screw for 2s");
        }

        private void SetupBackCover(Transform modelRoot)
        {
            Transform rear = FindChildContains(modelRoot, "Rear_Casing_Shell");
            if (rear == null) return;

            GameObject snapGo = new GameObject("BackCover_SnapPoint");
            snapGo.transform.SetParent(rear.parent, false);
            snapGo.transform.localPosition = rear.localPosition;
            snapGo.transform.localRotation = rear.localRotation;
            AssemblySnapPoint snap = snapGo.AddComponent<AssemblySnapPoint>();
            snap.Configure("BackCover", 99);

            coverController = rear.gameObject.AddComponent<GadgetCoverController>();
            coverController.Initialize(
                placementManager,
                snap,
                () => AllInternalsReassembled() && (connector == null || connector.State == ConnectorInteractable.ConnectorState.Connected),
                () => !AllInternalsReassembled()
                    ? "Install LCD, Button Panel, and Motherboard before closing Rear Casing!"
                    : "Tap the glowing ribbon connector (PCB_FPC_8) on the motherboard first!");
            coverController.OnCoverOpened += HandleCoverOpened;
            coverController.OnCoverReinstalled += HandleCoverReinstalled;
        }

        private void SetupInternalAssemblies(Transform modelRoot)
        {
            components.Clear();

            // Group Front_Casing_Shell + Front_Label_Decal so front casing animates cleanly in exploded view
            RemovableComponent front = BuildGroupComponent(
                modelRoot, "FrontCasing_Module", "Front Casing", 4,
                MatPlacementManager.SlotRole.ExtraPart,
                new[] { "Front_Casing_Shell", "Front_Label_Decal" });
            frontCasingGroup = front != null ? front.transform : null;

            RemovableComponent lcd = BuildGroupComponent(
                modelRoot, "LCD_Module", "LCD Screen", 1,
                MatPlacementManager.SlotRole.DisplayScreen,
                new[] { "LCD_Bezel", "LCD_Glass" });
            if (lcd != null) components.Add(lcd);

            RemovableComponent btns = BuildGroupComponent(
                modelRoot, "ButtonPanel_Module", "Button Panel", 2,
                MatPlacementManager.SlotRole.ButtonPanel,
                new[] { "Button_Panel_Base", "Btn_" });
            if (btns != null) components.Add(btns);

            RemovableComponent pcb = BuildGroupComponent(
                modelRoot, "Motherboard_Module", "Motherboard", 3,
                MatPlacementManager.SlotRole.Motherboard,
                new[] { "Motherboard_PCB", "PCB_" });
            if (pcb != null) components.Add(pcb);
        }

        private RemovableComponent BuildGroupComponent(
            Transform searchRoot,
            string groupName,
            string displayName,
            int order,
            MatPlacementManager.SlotRole slotRole,
            string[] namePrefixes)
        {
            List<Transform> matched = new List<Transform>();
            Transform[] all = searchRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform c = all[i];
                if (c == searchRoot) continue;
                for (int p = 0; p < namePrefixes.Length; p++)
                {
                    if (c.name.Contains(namePrefixes[p]))
                    {
                        matched.Add(c);
                        break;
                    }
                }
            }
            if (matched.Count == 0) return null;

            Transform parentContainer = matched[0].parent != null ? matched[0].parent : searchRoot;
            GameObject groupGo = new GameObject(groupName);
            groupGo.transform.SetParent(parentContainer, false);
            groupGo.transform.localPosition = Vector3.zero;
            groupGo.transform.localRotation = Quaternion.identity;

            for (int i = 0; i < matched.Count; i++)
                matched[i].SetParent(groupGo.transform, true);

            // Ensure group has a collider for tap/drag detection
            if (groupGo.GetComponentInChildren<Collider>(true) == null)
            {
                MeshFilter mf = groupGo.GetComponentInChildren<MeshFilter>(true);
                BoxCollider bc = groupGo.AddComponent<BoxCollider>();
                if (mf != null && mf.sharedMesh != null)
                {
                    bc.center = mf.sharedMesh.bounds.center;
                    bc.size = mf.sharedMesh.bounds.size;
                }
                else
                {
                    bc.size = new Vector3(0.05f, 0.05f, 0.01f);
                }
            }

            GameObject snapGo = new GameObject(groupName + "_SnapPoint");
            snapGo.transform.SetParent(parentContainer, false);
            snapGo.transform.localPosition = groupGo.transform.localPosition;
            snapGo.transform.localRotation = groupGo.transform.localRotation;
            AssemblySnapPoint snap = snapGo.AddComponent<AssemblySnapPoint>();
            snap.Configure(groupName, order);

            RemovableComponent rc = groupGo.AddComponent<RemovableComponent>();
            rc.Configure(displayName, order, slotRole, placementManager, snap, CanReassembleOrder);
            rc.OnDetached += HandleComponentDetached;
            rc.OnReassembled += HandleComponentReassembled;
            rc.OnWrongOrder += (_, msg) => UpdateStatus(msg);
            return rc;
        }

        private void SetupAllCleanableComponents(Transform gadgetRoot, GameObject cleanReferencePrefab)
        {
            cleaningStageManager = gameObject.GetComponent<CleaningStageManager>();
            if (cleaningStageManager == null)
                cleaningStageManager = gameObject.AddComponent<CleaningStageManager>();
            cleaningStageManager.ClearRegistrations();
            cleaningStageManager.OnAllCleanablesCompleted -= HandleAllCleanablesCompleted;
            cleaningStageManager.OnAllCleanablesCompleted += HandleAllCleanablesCompleted;

            frontCasingCleanable = RegisterCleanablePart(
                gadgetRoot, cleanReferencePrefab,
                "Front_Casing_Shell", "Front Casing",
                new Color(0.981f, 0.769f, 0.050f, 1f),
                frontCasingGroup);

            // Front_Label_Decal has verified matching UVs and 1024x128 dirty/clean textures; link it to Front Casing
            if (frontCasingCleanable != null)
            {
                CleanableComponent labelCleanable = RegisterCleanablePart(
                    gadgetRoot, cleanReferencePrefab,
                    "Front_Label_Decal", "Front Label",
                    Color.white,
                    null,
                    registerWithStageManager: false);
                frontCasingCleanable.AddLinkedCleanable(labelCleanable);
            }

            RegisterCleanablePart(
                gadgetRoot, cleanReferencePrefab,
                "Motherboard_PCB", "Motherboard",
                new Color(0.12f, 0.52f, 0.24f, 1f),
                FindChildContains(gadgetRoot, "Motherboard_Module"));

            RegisterCleanablePart(
                gadgetRoot, cleanReferencePrefab,
                "LCD_Glass", "LCD Screen",
                new Color(0.65f, 0.74f, 0.56f, 1f),
                FindChildContains(gadgetRoot, "LCD_Module"));

            Transform buttonPanelModule = FindChildContains(gadgetRoot, "ButtonPanel_Module");
            CleanableComponent buttonPanelCleanable = RegisterCleanablePart(
                gadgetRoot, cleanReferencePrefab,
                "Button_Panel_Base", "Button Panel",
                new Color(0.18f, 0.20f, 0.24f, 1f),
                buttonPanelModule);

            // Link child button cap meshes inside ButtonPanel_Module so scrubbing visibly cleans buttons too
            if (buttonPanelCleanable != null && buttonPanelModule != null)
            {
                MeshRenderer[] childMrs = buttonPanelModule.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < childMrs.Length; i++)
                {
                    MeshRenderer cmr = childMrs[i];
                    if (cmr == null || cmr.name.Contains("Button_Panel_Base")) continue;
                    if (!cmr.name.Contains("Btn_") && !cmr.name.Contains("Dpad") && !cmr.name.Contains("Button")) continue;
                    Color capFallback = cmr.sharedMaterial != null && cmr.sharedMaterial.HasProperty("_BaseColor")
                        ? cmr.sharedMaterial.GetColor("_BaseColor")
                        : Color.white;
                    CleanableComponent capClean = RegisterCleanablePart(
                        gadgetRoot, cleanReferencePrefab,
                        cmr.name, "Button Cap",
                        capFallback,
                        null,
                        registerWithStageManager: false);
                    buttonPanelCleanable.AddLinkedCleanable(capClean);
                }
            }

            RegisterCleanablePart(
                gadgetRoot, cleanReferencePrefab,
                "Rear_Casing_Shell", "Rear Casing",
                new Color(0.981f, 0.769f, 0.050f, 1f),
                FindChildContains(gadgetRoot, "Rear_Casing_Shell"));
        }

        private CleanableComponent RegisterCleanablePart(
            Transform gadgetRoot,
            GameObject cleanReferencePrefab,
            string meshNodeContains,
            string displayName,
            Color fallbackCleanColor,
            Transform moveRootOverride,
            bool registerWithStageManager = true)
        {
            Transform meshTf = FindChildContains(gadgetRoot, meshNodeContains);
            if (meshTf == null) return null;

            float dirtySmooth = 0.28f;
            MeshRenderer dirtyMr = meshTf.GetComponent<MeshRenderer>();
            if (dirtyMr != null && dirtyMr.sharedMaterial != null && dirtyMr.sharedMaterial.HasProperty("_Smoothness"))
                dirtySmooth = dirtyMr.sharedMaterial.GetFloat("_Smoothness");

            Texture2D cleanTex = null;
            Color cleanColor = fallbackCleanColor;
            float cleanSmooth = 0.62f;
            float metallic = 0.0f;
            if (cleanReferencePrefab != null)
            {
                Transform cleanTf = FindChildContains(cleanReferencePrefab.transform, meshNodeContains);
                if (cleanTf != null)
                {
                    MeshRenderer cleanMr = cleanTf.GetComponent<MeshRenderer>();
                    if (cleanMr != null && cleanMr.sharedMaterial != null)
                    {
                        if (cleanMr.sharedMaterial.HasProperty("_BaseMap"))
                            cleanTex = cleanMr.sharedMaterial.GetTexture("_BaseMap") as Texture2D;
                        if (cleanMr.sharedMaterial.HasProperty("_BaseColor"))
                            cleanColor = cleanMr.sharedMaterial.GetColor("_BaseColor");
                        if (cleanMr.sharedMaterial.HasProperty("_Smoothness"))
                            cleanSmooth = cleanMr.sharedMaterial.GetFloat("_Smoothness");
                        if (cleanMr.sharedMaterial.HasProperty("_Metallic"))
                            metallic = cleanMr.sharedMaterial.GetFloat("_Metallic");
                    }
                }
            }

            CleanableComponent comp = meshTf.GetComponent<CleanableComponent>();
            if (comp == null) comp = meshTf.gameObject.AddComponent<CleanableComponent>();
            comp.Initialize(displayName, cleanColor, cleanTex, dirtySmooth, cleanSmooth, metallic);

            if (registerWithStageManager)
            {
                Transform moveRoot = moveRootOverride != null ? moveRootOverride : meshTf;
                cleaningStageManager.RegisterCleanable(comp, moveRoot);
            }
            return comp;
        }

        private void HandleAllCleanablesCompleted()
        {
            BeginReassemblyPhase();
            if (Application.isPlaying && gameObject.activeInHierarchy)
                StartCoroutine(SetStatusNextFrame("All components clean! Drag LCD Screen onto the green/cyan outline."));
            else
                UpdateStatus("All components clean! Drag LCD Screen onto the green/cyan outline.");
        }

        private IEnumerator SetStatusNextFrame(string msg)
        {
            yield return null;
            UpdateStatus(msg);
        }

        public void EnterCleaningStage()
        {
            currentPhase = RepairPhase.CleanAndInspect;
            Interactable3DObject rootInteractable = GetComponentInParent<Interactable3DObject>();
            if (rootInteractable != null) rootInteractable.enabled = false;
            if (cleaningStageManager != null)
                cleaningStageManager.TransitionIntoCleaningLayout(0.48f);
        }

        private void SetupConnectorAndPowerButton(Transform gadgetRoot)
        {
            Transform fpc = FindChildContains(gadgetRoot, "PCB_FPC_8");
            if (fpc != null)
            {
                connector = fpc.GetComponent<ConnectorInteractable>();
                if (connector == null) connector = fpc.gameObject.AddComponent<ConnectorInteractable>();
                connector.Initialize();
                connector.OnConnected += HandleConnectorConnected;
            }

            powerButtonTransform = FindChildContains(gadgetRoot, "Btn_Start");
            if (powerButtonTransform != null && powerButtonTransform.GetComponent<Collider>() == null)
            {
                BoxCollider bc = powerButtonTransform.gameObject.AddComponent<BoxCollider>();
                MeshFilter mf = powerButtonTransform.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    bc.center = mf.sharedMesh.bounds.center;
                    bc.size = mf.sharedMesh.bounds.size + new Vector3(0.016f, 0.016f, 0.016f);
                }
            }
        }

        private void HandleConnectorConnected(ConnectorInteractable _)
        {
            currentPhase = RepairPhase.CloseBackCover;
            if (coverController != null) coverController.SetReassemblyMode(true);
            UpdateStatus($"Assembly: {InstalledAssemblyCount}/{TotalAssemblySteps} — Close back cover");
        }

        private void Update()
        {
            if (!powerButtonArmed || powerButtonTransform == null) return;

            bool pressed = false;
            Vector2 pos = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Pointer.current != null)
            {
                pressed = UnityEngine.InputSystem.Pointer.current.press.wasPressedThisFrame;
                pos = UnityEngine.InputSystem.Pointer.current.position.ReadValue();
            }
#else
            pressed = Input.GetMouseButtonDown(0);
            pos = Input.mousePosition;
#endif
            if (!pressed) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            Ray ray = cam.ScreenPointToRay(pos);
            RaycastHit[] hits = Physics.RaycastAll(ray, 10f);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].transform == powerButtonTransform)
                {
                    TriggerPowerOn();
                    break;
                }
            }
        }

        public void TriggerPowerOn()
        {
            if (currentPhase != RepairPhase.ReadyToPowerOn && currentPhase != RepairPhase.Completed) return;
            powerButtonArmed = false;
            currentPhase = RepairPhase.Completed;
            UpdateStatus("Brick Game Powered On — Repair Complete!");
            if (Application.isPlaying && gameObject.activeInHierarchy)
                StartCoroutine(PowerOnShowcaseRoutine());
            OnDevicePoweredOn?.Invoke();
        }

        private IEnumerator PowerOnShowcaseRoutine()
        {
            // Light up LCD_Glass emission and play retro chime
            Transform lcdTf = FindChildContains(transform, "LCD_Glass");
            if (lcdTf != null)
            {
                MeshRenderer lcdMr = lcdTf.GetComponent<MeshRenderer>();
                if (lcdMr != null && lcdMr.material != null)
                {
                    lcdMr.material.EnableKeyword("_EMISSION");
                    lcdMr.material.SetColor("_EmissionColor", new Color(0.55f, 0.85f, 0.45f, 1f) * 0.65f);
                }
            }
            PlayPowerOnChime();
            SpawnCelebrationConfetti();

            Vector3 baseScale = transform.localScale;
            Quaternion startRot = transform.localRotation;
            Quaternion heroRot = Quaternion.Euler(14f, 180f, 0f);
            float dur = 0.75f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / dur);
                float pop = 1f + Mathf.Sin(p * Mathf.PI) * 0.08f;
                transform.localScale = baseScale * pop;
                transform.localRotation = Quaternion.Slerp(startRot, heroRot, p);
                yield return null;
            }
            transform.localScale = baseScale;
            transform.localRotation = heroRot;
        }

        private void SpawnCelebrationConfetti()
        {
            GameObject psGo = new GameObject("PowerOnConfetti");
            psGo.transform.SetParent(transform, false);
            psGo.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            ParticleSystem ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1.2f;
            main.startLifetime = 1.1f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.015f);
            main.gravityModifier = 0.15f;
            main.maxParticles = 32;
            var emission = ps.emission;
            emission.enabled = true;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 28) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.04f;
            ps.Play();
            Destroy(psGo, 2.5f);
        }

        private void PlayPowerOnChime()
        {
            if (Application.isPlaying)
            {
                CrazyRepair.Managers.RepairAudioManager.EnsureInstance().PlayPowerOnChime();
                CrazyRepair.Managers.HapticFeedbackManager.EnsureInstance().PlayScrewPop();
            }
        }

        private bool CanReassembleOrder(int order)
        {
            for (int i = 0; i < components.Count; i++)
            {
                if (components[i].AssemblyOrder < order && components[i].State != RemovableComponent.ComponentState.Reassembled)
                    return false;
            }
            return true;
        }

        private bool AllInternalsReassembled()
        {
            for (int i = 0; i < components.Count; i++)
                if (components[i].State != RemovableComponent.ComponentState.Reassembled)
                    return false;
            return true;
        }

        private void HandleScrewRemovedProgress(int removed, int total)
        {
            UpdateStatus($"Screws: {removed}/{total} — Remove remaining screws");
        }

        private void HandleAllScrewsRemoved()
        {
            currentPhase = RepairPhase.OpenBackCover;
            if (coverController != null) coverController.UnlockForOpening();
            UpdateStatus($"Screws: {screwManager.TotalScrews}/{screwManager.TotalScrews} — Tap back cover to open");
        }

        public void TriggerAutoExplode()
        {
            if (hasAutoExploded) return;
            hasAutoExploded = true;
            currentPhase = RepairPhase.CleanAndInspect;
            StartCoroutine(AutoExplodeRoutine());
        }

        private IEnumerator AutoExplodeRoutine()
        {
            UpdateStatus($"Screws: {screwManager.TotalScrews}/{screwManager.TotalScrews} — Disassembling components...");

            // Exact Z-offsets matching game_console_dirty_exploded.glb
            Dictionary<Transform, Vector3> targets = new Dictionary<Transform, Vector3>();
            if (frontCasingGroup != null) targets[frontCasingGroup] = new Vector3(0f, 0f, 0.064f);
            for (int i = 0; i < components.Count; i++)
            {
                RemovableComponent c = components[i];
                float zOff = c.AssemblyOrder == 1 ? 0.024f : (c.AssemblyOrder == 2 ? 0.000f : -0.028f);
                targets[c.transform] = new Vector3(0f, 0f, zOff);
            }
            if (coverController != null) targets[coverController.transform] = new Vector3(0f, 0f, -0.064f);

            Dictionary<Transform, Vector3> starts = new Dictionary<Transform, Vector3>();
            foreach (Transform tf in targets.Keys) starts[tf] = tf.localPosition;

            Quaternion startRot = transform.localRotation;
            Quaternion explodedViewRot = Quaternion.Euler(18f, 142f, 0f);

            float dur = 0.75f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / dur);
                float ease = 1f - Mathf.Pow(1f - p, 3f);

                transform.localRotation = Quaternion.Slerp(startRot, explodedViewRot, ease);
                foreach (var kvp in targets)
                    kvp.Key.localPosition = Vector3.Lerp(starts[kvp.Key], kvp.Value, ease);

                yield return null;
            }

            transform.localRotation = explodedViewRot;
            foreach (var kvp in targets)
                kvp.Key.localPosition = kvp.Value;

            // Enable independent pick, move, and rotate for each exploded component
            Vector2 bounds = placementManager != null ? placementManager.MatHalfExtents : new Vector2(0.21f, 0.29f);
            for (int i = 0; i < components.Count; i++)
                components[i].EnableExplodedInspection(bounds);
            if (coverController != null)
                coverController.EnableExplodedInspection(bounds);

            UpdateStatus("Exploded view ready — Pick, inspect, or drag parts to reassemble!");
            OnAutoExploded?.Invoke();
        }

        private void HandleCoverOpened()
        {
            currentPhase = RepairPhase.RemoveInternals;
            for (int i = 0; i < components.Count; i++)
                components[i].UnlockForRemoval();
            UpdateStatus("Back cover open — Tap internal parts to remove onto mat");
        }

        private void HandleComponentDetached(RemovableComponent comp)
        {
            for (int i = 0; i < components.Count; i++)
            {
                if (components[i].State != RemovableComponent.ComponentState.RemovedOnMat)
                {
                    UpdateStatus($"Removed {comp.ComponentName} — Tap remaining internal parts");
                    return;
                }
            }
            EnterCleaningStage();
            UpdateStatus("All parts removed — Use Sponge to clean components, then reassemble!");
        }

        public bool CanBeginReassembly(out string blockReason)
        {
            blockReason = null;
            if (screwManager != null && screwManager.TotalScrews > 0 && screwManager.RemovedCount < screwManager.TotalScrews)
            {
                blockReason = $"Remove all screws first ({screwManager.RemovedCount}/{screwManager.TotalScrews})!";
                return false;
            }
            if (coverController != null && coverController.State == GadgetCoverController.CoverState.Locked ||
                (coverController != null && coverController.State == GadgetCoverController.CoverState.ReadyToOpen))
            {
                blockReason = "Open the Rear Casing and remove internal parts first!";
                return false;
            }
            for (int i = 0; i < components.Count; i++)
            {
                if (components[i] != null &&
                    (components[i].State == RemovableComponent.ComponentState.Installed ||
                     components[i].State == RemovableComponent.ComponentState.UnlockedForRemoval))
                {
                    blockReason = $"Remove {components[i].ComponentName} before reassembling!";
                    return false;
                }
            }
            if (cleaningStageManager != null && !cleaningStageManager.AllCleanablesComplete)
            {
                string dirtyName = "all dirty parts";
                for (int i = 0; i < cleaningStageManager.Entries.Count; i++)
                {
                    var entry = cleaningStageManager.Entries[i];
                    if (entry != null && entry.cleanable != null && !entry.cleanable.IsCleanComplete)
                    {
                        dirtyName = $"{entry.cleanable.ComponentDisplayName} ({entry.cleanable.CleanedPercent}%)";
                        break;
                    }
                }
                blockReason = $"Clean {dirtyName} before reassembling!";
                return false;
            }
            return true;
        }

        public void BeginReassemblyPhase()
        {
            currentPhase = RepairPhase.ReassembleInternals;

            // Preserve existing mat positions of all removed parts before resetting the base casing
            var savedPositions = new List<Vector3>(components.Count);
            for (int i = 0; i < components.Count; i++)
                savedPositions.Add(components[i] != null ? components[i].transform.position : Vector3.zero);
            Vector3 savedCoverPos = coverController != null ? coverController.transform.position : Vector3.zero;

            if (cleaningStageManager != null)
            {
                cleaningStageManager.PrepareForReassembly(frontCasingGroup);
                for (int i = 0; i < components.Count; i++)
                    savedPositions[i] = components[i] != null ? components[i].transform.position : Vector3.zero;
                if (coverController != null)
                    savedCoverPos = coverController.transform.position;
                cleaningStageManager.DeactivateCleaningLayout();
            }

            Interactable3DObject rootInteractable = GetComponentInParent<Interactable3DObject>();
            if (rootInteractable != null) rootInteractable.enabled = false;

            if (frontCasingGroup != null)
            {
                frontCasingGroup.localPosition = Vector3.zero;
                frontCasingGroup.localRotation = Quaternion.identity;
                frontCasingGroup.localScale = Vector3.one;
            }

            for (int i = 0; i < components.Count; i++)
            {
                if (components[i] != null && components[i].State == RemovableComponent.ComponentState.RemovedOnMat)
                    components[i].transform.position = savedPositions[i];
            }
            if (coverController != null && coverController.State == GadgetCoverController.CoverState.RemovedOnMat)
                coverController.transform.position = savedCoverPos;

            for (int i = 0; i < components.Count; i++)
                components[i].SetReassemblyMode(true);
            if (coverController != null)
            {
                coverController.OnWrongOrderAttempt -= UpdateStatus;
                coverController.OnWrongOrderAttempt += UpdateStatus;
                coverController.SetReassemblyMode(true);
            }
            UpdateStatus("Assemble internals in order: LCD -> Buttons -> Motherboard");
        }

        private void HandleComponentReassembled(RemovableComponent comp)
        {
            if (AllInternalsReassembled())
            {
                if (connector != null && connector.State != ConnectorInteractable.ConnectorState.Connected)
                {
                    connector.UnlockForConnection();
                    UpdateStatus($"Assembly: {InstalledAssemblyCount}/{TotalAssemblySteps} — Tap ribbon connector (PCB_FPC_8) to seat");
                }
                else
                {
                    currentPhase = RepairPhase.CloseBackCover;
                    if (coverController != null) coverController.SetReassemblyMode(true);
                    UpdateStatus($"Assembly: {InstalledAssemblyCount}/{TotalAssemblySteps} — Close the back cover");
                }
            }
            else
            {
                for (int i = 0; i < components.Count; i++)
                    components[i].SetReassemblyMode(true);
                UpdateStatus($"Assembly: {InstalledAssemblyCount}/{TotalAssemblySteps} — Installed {comp.ComponentName}");
            }
        }

        private void HandleCoverReinstalled()
        {
            currentPhase = RepairPhase.ReinstallScrews;
            ScrewdriverController sc = FindFirstObjectByType<ScrewdriverController>();
            if (sc != null) sc.SetReinstallMode(true);
            UpdateStatus($"Assembly: {InstalledAssemblyCount}/{TotalAssemblySteps} — Reinstall screws 0/{screwManager.TotalScrews}");
        }

        private void HandleScrewReinstalledProgress(int installed, int total)
        {
            UpdateStatus($"Assembly: {InstalledAssemblyCount}/{TotalAssemblySteps} — Screws: {installed}/{total}");
        }

        private void HandleAllScrewsReinstalled()
        {
            currentPhase = RepairPhase.ReadyToPowerOn;
            powerButtonArmed = true;
            Interactable3DObject rootInteractable = GetComponentInParent<Interactable3DObject>();
            if (rootInteractable != null)
            {
                rootInteractable.enabled = true;
                rootInteractable.SetAllowMove(false);
                rootInteractable.Mode = Interactable3DObject.InteractionMode.Rotate;
                rootInteractable.SyncFromCurrentTransform();
            }
            UpdateStatus($"Assembly: {InstalledAssemblyCount}/{TotalAssemblySteps} — Press START button to power on!");
            OnReadyToPowerOn?.Invoke(powerButtonTransform);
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

        private void UpdateStatus(string msg)
        {
            if (statusText != null) statusText.text = msg;
        }
    }
}
