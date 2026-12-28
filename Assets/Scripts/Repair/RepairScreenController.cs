using System.Collections;
using CrazyRepair.Managers;
using CrazyRepair.Repair.Cleaning;
using CrazyRepair.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CrazyRepair.Repair
{
    /// <summary>
    /// Controls the UI-only Start Repair (ReassembleScene) screen:
    /// Back navigation, step tabs, tool tray selection, and Settings popup.
    /// Ready for a 3D device prefab to be placed under Model3DStage later.
    /// </summary>
    public class RepairScreenController : MonoBehaviour
    {
        private static readonly string[] LevelTitles =
        {
            "Level 1: Brick Game",
            "Level 2: Alarm Clock",
            "Level 3: Retro Radio",
            "Level 4: Camera",
            "Level 5: Game Console",
            "Level 6: Headphones"
        };

        private static readonly string[] ToolNames =
        {
            "Screwdriver",
            "Cleaning Sponge",
            "Magnifier",
            "Parts Bowl"
        };

        private static readonly string[] PhaseNames =
        {
            "Phase 1: Open & Disassemble",
            "Phase 2: Clean & Repair",
            "Phase 3: Reassemble & Test"
        };

        private static readonly Color ActiveTextColor = new Color(0.22f, 0.10f, 0.02f, 1f);
        private static readonly Color InactiveTextColor = new Color(0.95f, 0.96f, 1f, 1f);

        [Header("Navigation & Transition")]
        [SerializeField] private string workshopSceneName = "WorkshopScene";
        [SerializeField] private string homeSceneName = "HomeScene";
        [SerializeField] private Sprite transitionGearSprite;

        [Header("Top HUD")]
        [SerializeField] private Button backButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private TextMeshProUGUI levelTitleText;
        [SerializeField] private TextMeshProUGUI phaseSubtitleText;
        [SerializeField] private TextMeshProUGUI statusHintText;

        [Header("Soft Guidance Bubble")]
        [SerializeField] private SpeechBubbleHintUI speechBubbleHint;
        [SerializeField] private Sprite screwdriverHintSprite;
        [SerializeField] private Sprite spongeHintSprite;

        [Header("Step Progress Pills (UI Only)")]
        [SerializeField] private Button[] stepButtons;
        [SerializeField] private Image[] stepBackgrounds;
        [SerializeField] private TextMeshProUGUI[] stepLabels;

        [Header("Bottom Tool Tray")]
        [SerializeField] private Button[] toolButtons;
        [SerializeField] private Image[] toolBackgrounds;
        [SerializeField] private TextMeshProUGUI[] toolLabels;
        [SerializeField] private Sprite tabActiveSprite;
        [SerializeField] private Sprite tabInactiveSprite;

        [Header("Settings Modal")]
        [SerializeField] private GameObject settingsPopup;
        [SerializeField] private GameObject settingsCard;
        [SerializeField] private Button settingsCloseButton;
        [SerializeField] private Button soundToggleButton;
        [SerializeField] private Image soundToggleImage;
        [SerializeField] private TextMeshProUGUI soundStatusText;
        [SerializeField] private Button vibrationToggleButton;
        [SerializeField] private Image vibrationToggleImage;
        [SerializeField] private TextMeshProUGUI vibrationStatusText;
        [SerializeField] private Button backToWorkshopButton;
        [SerializeField] private Button returnHomeButton;
        [SerializeField] private Sprite toggleOnSprite;
        [SerializeField] private Sprite toggleOffSprite;

        [Header("Repair Complete Modal")]
        [SerializeField] private GameObject repairCompleteBanner;
        [SerializeField] private GameObject repairCompletePopup;
        [SerializeField] private GameObject repairCompleteCard;
        [SerializeField] private Button repairCompleteCloseButton;
        [SerializeField] private Button nextLevelButton;
        [SerializeField] private Button completeHomeButton;
        [SerializeField] private Button completeReplayButton;
        [SerializeField] private ConfettiBurstUI confettiBurst;

        [Header("3D Tool Stage")]
        [SerializeField] private Transform model3DStage;
        [SerializeField] private Transform device3DStage;
        [SerializeField] private MatPlacementManager matPlacementManager;
        [SerializeField] private GadgetRepairController gadgetRepairController;
        [SerializeField] private Button interactionModeButton;
        [SerializeField] private TextMeshProUGUI interactionModeText;
        [SerializeField] private GameObject[] toolPrefabs;
        [SerializeField] private float toolDisplayScale = 0.78f;

        private ScrewdriverController screwdriverController;

        private bool hasShownReassembleBubble;
        private bool hasGrantedRunReward;
        private const int Level1Reward = 25;
        private Interactable3DObject.InteractionMode currentObjectMode = Interactable3DObject.InteractionMode.Move;

        private GameObject[] spawnedToolInstances;
        private Coroutine toolPopRoutine;
        private int activeStepIndex;
        private int activeToolIndex = -1;
        private bool isToolActive;

        private void OnEnable()
        {
            hasGrantedRunReward = false;
            EnsureInputUnblocked();
            ScreenTransitionManager.EnsureInstance();
            SceneTransitionManager.EnsureInstance(transitionGearSprite);
            try { RepairAudioManager.EnsureInstance().PlayWorkshopBGM(); } catch { }
            RegisterListeners();
            RefreshLevelHeader();
            if (interactionModeText != null)
            {
                interactionModeText.text = currentObjectMode == Interactable3DObject.InteractionMode.Rotate
                    ? "Mode: Rotate (Tap for Move)"
                    : "Mode: Move (Tap for Rotate)";
            }
            if (gadgetRepairController != null && device3DStage != null)
            {
                BrickGameStateController stateCtrl = device3DStage.GetComponent<BrickGameStateController>();
                Transform liveModel = stateCtrl != null && stateCtrl.ActiveModelInstance != null
                    ? stateCtrl.ActiveModelInstance.transform
                    : device3DStage;
                gadgetRepairController.InitializeGadget(
                    liveModel,
                    matPlacementManager,
                    statusHintText,
                    stateCtrl != null ? stateCtrl.CleanAssembledPrefab : null);
                gadgetRepairController.OnDevicePoweredOn -= HandleDevicePoweredOn;
                gadgetRepairController.OnDevicePoweredOn += HandleDevicePoweredOn;
                gadgetRepairController.OnReadyToPowerOn -= HandleReadyToPowerOn;
                gadgetRepairController.OnReadyToPowerOn += HandleReadyToPowerOn;
            }
            SelectStep(0);
            activeToolIndex = -1;
            isToolActive = false;
            UpdateToolButtonVisuals(-1);
            ShowSelectedToolModel(-1);
            if (statusHintText != null)
                statusHintText.text = "Rotate Brick Game to the back, then select Screwdriver!";
            if (speechBubbleHint != null && gadgetRepairController != null &&
                gadgetRepairController.CurrentPhase == GadgetRepairController.RepairPhase.RemoveScrews)
            {
                speechBubbleHint.ShowHint("Rotate Brick Game to the back!", null, device3DStage);
            }
            RefreshSettingsUI();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnSoundChanged += HandleBoolSettingChanged;
                GameManager.Instance.OnVibrationChanged += HandleBoolSettingChanged;
            }
        }

        private void OnDisable()
        {
            UnregisterListeners();
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnSoundChanged -= HandleBoolSettingChanged;
                GameManager.Instance.OnVibrationChanged -= HandleBoolSettingChanged;
            }
        }

        private void HandleReadyToPowerOn(Transform startBtnTf)
        {
            if (speechBubbleHint != null)
            {
                speechBubbleHint.ShowHint("Tap the START button to power on!", null, startBtnTf != null ? startBtnTf : device3DStage);
            }
        }

        private void HandleDevicePoweredOn()
        {
            if (speechBubbleHint != null) speechBubbleHint.HideHint();
            BrickGameStateController stateCtrl = device3DStage != null ? device3DStage.GetComponent<BrickGameStateController>() : null;
            if (stateCtrl != null) stateCtrl.SetState(BrickGameStateController.ConsoleVisualState.CleanAssembled);
            if (!hasGrantedRunReward && GameManager.Instance != null)
            {
                hasGrantedRunReward = true;
                GameManager.Instance.AddMoney(Level1Reward);
            }
            if (Application.isPlaying && gameObject.activeInHierarchy)
            {
                try { RepairAudioManager.EnsureInstance().PlayVictoryFanfare(); } catch { }
                StartCoroutine(CelebrationSequenceRoutine());
            }
            else
                ShowRepairComplete();
        }

        private IEnumerator CelebrationSequenceRoutine()
        {
            if (repairCompleteBanner != null)
            {
                ScreenTransitionManager.EnsureInstance().ShowPopup(
                    repairCompleteBanner, repairCompleteBanner, ScreenTransitionManager.TransitionType.PopAndBounce, 0.25f);
            }
            yield return new WaitForSecondsRealtime(1.5f);
            if (repairCompleteBanner != null) repairCompleteBanner.SetActive(false);
            ShowRepairComplete();
        }

        private void HandleBoolSettingChanged(bool _) => RefreshSettingsUI();

        private void RegisterListeners()
        {
            if (backButton != null) backButton.onClick.AddListener(OnBackClicked);
            if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
            if (settingsCloseButton != null) settingsCloseButton.onClick.AddListener(CloseSettings);
            if (soundToggleButton != null) soundToggleButton.onClick.AddListener(() => GameManager.Instance?.ToggleSound());
            if (vibrationToggleButton != null) vibrationToggleButton.onClick.AddListener(() => GameManager.Instance?.ToggleVibration());
            if (backToWorkshopButton != null) backToWorkshopButton.onClick.AddListener(OnBackClicked);
            if (returnHomeButton != null) returnHomeButton.onClick.AddListener(OnReturnHomeClicked);
            if (nextLevelButton != null) nextLevelButton.onClick.AddListener(OnNextLevelClicked);
            else if (repairCompleteCloseButton != null) repairCompleteCloseButton.onClick.AddListener(CloseRepairComplete);
            if (completeHomeButton != null) completeHomeButton.onClick.AddListener(OnReturnHomeClicked);
            if (completeReplayButton != null) completeReplayButton.onClick.AddListener(OnReplayLevelClicked);
            if (interactionModeButton != null) interactionModeButton.onClick.AddListener(ToggleInteractionMode);

            if (stepButtons != null)
            {
                for (int i = 0; i < stepButtons.Length; i++)
                {
                    int idx = i;
                    if (stepButtons[i] != null)
                        stepButtons[i].onClick.AddListener(() => SelectStep(idx));
                }
            }

            if (toolButtons != null)
            {
                for (int i = 0; i < toolButtons.Length; i++)
                {
                    int idx = i;
                    if (toolButtons[i] != null)
                        toolButtons[i].onClick.AddListener(() => SelectTool(idx));
                }
            }
        }

        private void UnregisterListeners()
        {
            if (backButton != null) backButton.onClick.RemoveAllListeners();
            if (settingsButton != null) settingsButton.onClick.RemoveAllListeners();
            if (settingsCloseButton != null) settingsCloseButton.onClick.RemoveAllListeners();
            if (soundToggleButton != null) soundToggleButton.onClick.RemoveAllListeners();
            if (vibrationToggleButton != null) vibrationToggleButton.onClick.RemoveAllListeners();
            if (backToWorkshopButton != null) backToWorkshopButton.onClick.RemoveAllListeners();
            if (returnHomeButton != null) returnHomeButton.onClick.RemoveAllListeners();
            if (repairCompleteCloseButton != null) repairCompleteCloseButton.onClick.RemoveAllListeners();
            if (nextLevelButton != null) nextLevelButton.onClick.RemoveAllListeners();
            if (completeHomeButton != null) completeHomeButton.onClick.RemoveAllListeners();
            if (completeReplayButton != null) completeReplayButton.onClick.RemoveAllListeners();
            if (interactionModeButton != null) interactionModeButton.onClick.RemoveAllListeners();

            if (stepButtons != null)
            {
                foreach (Button b in stepButtons) b?.onClick.RemoveAllListeners();
            }
            if (toolButtons != null)
            {
                foreach (Button b in toolButtons) b?.onClick.RemoveAllListeners();
            }
        }

        private void RefreshLevelHeader()
        {
            int levelIdx = GameManager.Instance != null ? GameManager.Instance.CurrentLevelIndex : 0;
            levelIdx = Mathf.Clamp(levelIdx, 0, LevelTitles.Length - 1);
            if (levelTitleText != null) levelTitleText.text = LevelTitles[levelIdx];
        }

        public void SelectStep(int index)
        {
            int targetStep = Mathf.Clamp(index, 0, PhaseNames.Length - 1);
            if (targetStep == 2 && gadgetRepairController != null)
            {
                if (!gadgetRepairController.CanBeginReassembly(out string blockReason))
                {
                    if (Application.isPlaying)
                    {
                        try
                        {
                            CrazyRepair.Managers.RepairAudioManager.EnsureInstance().PlayWrongOrderBuzz();
                            CrazyRepair.Managers.HapticFeedbackManager.EnsureInstance().PlayError();
                        }
                        catch { }
                    }
                    if (statusHintText != null) statusHintText.text = blockReason;
                    if (speechBubbleHint != null)
                    {
                        speechBubbleHint.ShowHint(blockReason, null, device3DStage);
                        StartCoroutine(AutoHideBubbleAfter(3.0f));
                    }
                    return;
                }
            }

            activeStepIndex = targetStep;
            if (phaseSubtitleText != null)
                phaseSubtitleText.text = PhaseNames[activeStepIndex];

            if (activeStepIndex == 2 && gadgetRepairController != null)
            {
                gadgetRepairController.BeginReassemblyPhase();
                if (screwdriverController != null) screwdriverController.SetReinstallMode(true);
                if (speechBubbleHint != null && !hasShownReassembleBubble)
                {
                    hasShownReassembleBubble = true;
                    Transform partTarget = gadgetRepairController.Components.Count > 0 && gadgetRepairController.Components[0] != null
                        ? gadgetRepairController.Components[0].transform
                        : device3DStage;
                    speechBubbleHint.ShowHint("Drag parts onto the blue outline to snap!", null, partTarget);
                    StartCoroutine(AutoHideBubbleAfter(3.5f));
                }
            }
            else if (screwdriverController != null)
            {
                screwdriverController.SetReinstallMode(false);
            }

            if (stepBackgrounds != null)
            {
                for (int i = 0; i < stepBackgrounds.Length; i++)
                {
                    bool active = i == activeStepIndex;
                    if (stepBackgrounds[i] != null && tabActiveSprite != null && tabInactiveSprite != null)
                    {
                        stepBackgrounds[i].sprite = active ? tabActiveSprite : tabInactiveSprite;
                        stepBackgrounds[i].color = Color.white;
                    }
                    if (stepLabels != null && i < stepLabels.Length && stepLabels[i] != null)
                    {
                        stepLabels[i].color = active ? ActiveTextColor : InactiveTextColor;
                        Shadow sh = stepLabels[i].GetComponent<Shadow>();
                        if (sh != null) sh.enabled = !active;
                    }
                }
            }
        }

        public void ToggleInteractionMode()
        {
            currentObjectMode = currentObjectMode == Interactable3DObject.InteractionMode.Rotate
                ? Interactable3DObject.InteractionMode.Move
                : Interactable3DObject.InteractionMode.Rotate;

            Interactable3DObject[] objects = FindObjectsByType<Interactable3DObject>(FindObjectsInactive.Include);
            for (int i = 0; i < objects.Length; i++)
                objects[i].Mode = currentObjectMode;

            if (interactionModeText != null)
            {
                interactionModeText.text = currentObjectMode == Interactable3DObject.InteractionMode.Rotate
                    ? "Mode: Rotate (Tap to switch to Move)"
                    : "Mode: Move (Tap to switch to Rotate)";
            }
        }

        public void SelectTool(int index)
        {
            EnsureInputUnblocked();
            int clamped = Mathf.Clamp(index, 0, ToolNames.Length - 1);

            // Tapping the already-active tool toggles it off/on on the mat
            if (clamped == activeToolIndex && isToolActive)
            {
                isToolActive = false;
                UpdateToolButtonVisuals(-1);
                ShowSelectedToolModel(-1);
                if (statusHintText != null)
                    statusHintText.text = "Tool stowed — Tap Screwdriver or Sponge to activate";
                if (Application.isPlaying)
                {
                    try { RepairAudioManager.EnsureInstance().PlayButtonClick(); } catch { }
                }
                return;
            }

            activeToolIndex = clamped;
            isToolActive = true;
            UpdateToolButtonVisuals(activeToolIndex);
            ShowSelectedToolModel(activeToolIndex);
            if (Application.isPlaying)
            {
                try { RepairAudioManager.EnsureInstance().PlayButtonClick(); } catch { }
            }

            if (statusHintText != null)
            {
                if (activeToolIndex == 0 && screwdriverController != null && gadgetRepairController != null)
                {
                    bool reinstall = gadgetRepairController.CurrentPhase == GadgetRepairController.RepairPhase.ReinstallScrews;
                    screwdriverController.SetReinstallMode(reinstall);
                }

                if (activeToolIndex == 1 && gadgetRepairController != null)
                {
                    var cleaningMgr = gadgetRepairController.CleaningManager;
                    if (gadgetRepairController.CurrentPhase == GadgetRepairController.RepairPhase.CleanAndInspect)
                        gadgetRepairController.EnterCleaningStage();

                    Cleaning.CleanableComponent activeCleanable = cleaningMgr != null && cleaningMgr.ActiveComponent != null
                        ? cleaningMgr.ActiveComponent
                        : gadgetRepairController.FrontCasingCleanable;

                    // Bottom status bar already guides cleaning cleanly — skip the oversized sponge speech bubble popup.
                    if (speechBubbleHint != null) speechBubbleHint.HideHint();

                    if (activeCleanable != null)
                    {
                        int pct = activeCleanable.CleanedPercent;
                        statusHintText.text = pct >= 100
                            ? $"{activeCleanable.ComponentDisplayName} Clean! 100%"
                            : $"{activeCleanable.ComponentDisplayName} Cleaning: {pct}% — Rub sponge over surface";
                    }
                }
                else
                {
                    statusHintText.text = $"Selected: {ToolNames[activeToolIndex]} — Drag tool to move, drag mat to rotate";
                }
            }
        }

        private void UpdateToolButtonVisuals(int selectedIndex)
        {
            if (toolBackgrounds == null) return;
            for (int i = 0; i < toolBackgrounds.Length; i++)
            {
                bool active = i == selectedIndex;
                if (toolBackgrounds[i] != null)
                {
                    toolBackgrounds[i].sprite = null;
                    if (i == 0)
                        toolBackgrounds[i].color = active ? new Color(0.22f, 0.78f, 0.96f, 1f) : new Color(0.16f, 0.56f, 0.72f, 1f);
                    else
                        toolBackgrounds[i].color = active ? new Color(1.00f, 0.78f, 0.18f, 1f) : new Color(0.76f, 0.58f, 0.16f, 1f);
                }
                if (toolLabels != null && i < toolLabels.Length && toolLabels[i] != null)
                {
                    toolLabels[i].color = Color.white;
                    Shadow sh = toolLabels[i].GetComponent<Shadow>();
                    if (sh != null) sh.enabled = true;
                }
            }
        }

        private void ShowSelectedToolModel(int index)
        {
            if (model3DStage == null || toolPrefabs == null || toolPrefabs.Length == 0) return;

            if (spawnedToolInstances == null || spawnedToolInstances.Length != toolPrefabs.Length)
                spawnedToolInstances = new GameObject[toolPrefabs.Length];

            for (int i = 0; i < toolPrefabs.Length; i++)
            {
                if (i == index)
                {
                    if (spawnedToolInstances[i] == null && toolPrefabs[i] != null)
                    {
                        GameObject inst = Instantiate(toolPrefabs[i], model3DStage, false);
                        inst.name = toolPrefabs[i].name + "_Instance";
                        inst.transform.localPosition = Vector3.zero;
                        inst.transform.localRotation = Quaternion.identity;
                        inst.transform.localScale = Vector3.one * toolDisplayScale;
                        ScrewdriverTipSensor tipSensor = inst.GetComponentInChildren<ScrewdriverTipSensor>(true);
                        if (tipSensor != null)
                        {
                            tipSensor.SetDeviceStage(device3DStage);
                            if (gadgetRepairController != null)
                            {
                                screwdriverController = inst.GetComponent<ScrewdriverController>();
                                if (screwdriverController == null) screwdriverController = inst.AddComponent<ScrewdriverController>();
                                screwdriverController.Configure(tipSensor, gadgetRepairController.ScrewManager, model3DStage, statusHintText);
                                screwdriverController.SetSpeechBubbleHint(speechBubbleHint, screwdriverHintSprite);
                                screwdriverController.SetReinstallMode(gadgetRepairController.CurrentPhase == GadgetRepairController.RepairPhase.ReinstallScrews);
                            }
                        }
                        if (i == 1 && gadgetRepairController != null)
                        {
                            SpongeController spongeCtrl = inst.GetComponent<SpongeController>();
                            if (spongeCtrl == null) spongeCtrl = inst.AddComponent<SpongeController>();
                            WorkshopToolStageRotator rotatorRef = model3DStage.GetComponent<WorkshopToolStageRotator>();
                            var cleaningMgr = gadgetRepairController.CleaningManager;
                            Cleaning.CleanableComponent targetCleanable = cleaningMgr != null && cleaningMgr.ActiveComponent != null
                                ? cleaningMgr.ActiveComponent
                                : gadgetRepairController.FrontCasingCleanable;

                            spongeCtrl.Configure(targetCleanable, rotatorRef, statusHintText);
                            spongeCtrl.SetCleanGate(
                                () => gadgetRepairController != null &&
                                      gadgetRepairController.CurrentPhase == GadgetRepairController.RepairPhase.CleanAndInspect,
                                cleaningMgr,
                                msg =>
                                {
                                    if (statusHintText != null) statusHintText.text = msg;
                                    if (speechBubbleHint != null)
                                    {
                                        speechBubbleHint.ShowHint(msg, null, device3DStage);
                                        StartCoroutine(AutoHideBubbleAfter(2.5f));
                                    }
                                });
                            if (cleaningMgr != null)
                            {
                                cleaningMgr.ConfigureReferences(Camera.main, rotatorRef, spongeCtrl, statusHintText);
                            }
                        }
                        spawnedToolInstances[i] = inst;
                    }
                    if (spawnedToolInstances[i] != null)
                        spawnedToolInstances[i].SetActive(true);
                }
                else if (spawnedToolInstances[i] != null)
                {
                    spawnedToolInstances[i].SetActive(false);
                }
            }

            WorkshopToolStageRotator rotator = model3DStage.GetComponent<WorkshopToolStageRotator>();
            if (rotator != null) rotator.ResetOrientation();

            if (index >= 0 && index < spawnedToolInstances.Length && spawnedToolInstances[index] != null)
            {
                if (toolPopRoutine != null) StopCoroutine(toolPopRoutine);
                toolPopRoutine = StartCoroutine(PopToolIn(spawnedToolInstances[index].transform));
            }
        }

        private IEnumerator PopToolIn(Transform target)
        {
            float duration = 0.24f;
            float t = 0f;
            Vector3 finalScale = Vector3.one * toolDisplayScale;
            Vector3 startScale = finalScale * 0.65f;
            Vector3 startPos = new Vector3(0f, 0.025f, 0f);
            target.localScale = startScale;
            target.localPosition = startPos;

            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / duration);
                float easeScale = ScreenTransitionManager.EaseOutBackSubtle(p);
                float easePos = ScreenTransitionManager.EaseOutCubic(p);
                target.localScale = Vector3.LerpUnclamped(startScale, finalScale, easeScale);
                target.localPosition = Vector3.Lerp(startPos, Vector3.zero, easePos);
                yield return null;
            }

            target.localScale = finalScale;
            target.localPosition = Vector3.zero;
            toolPopRoutine = null;
        }

        public void OnBackClicked()
        {
            if (IsAnyTransitionActive()) return;
            if (settingsPopup != null) settingsPopup.SetActive(false);
            if (Application.CanStreamedLevelBeLoaded(workshopSceneName))
            {
                SceneTransitionManager.EnsureInstance(transitionGearSprite)
                    .TransitionToScene(workshopSceneName, SceneTransitionManager.SceneTransitionMode.ZoomOut, transitionGearSprite);
            }
        }

        private void OnReturnHomeClicked()
        {
            if (IsAnyTransitionActive()) return;
            if (settingsPopup != null) settingsPopup.SetActive(false);
            if (Application.CanStreamedLevelBeLoaded(homeSceneName))
            {
                SceneTransitionManager.EnsureInstance(transitionGearSprite)
                    .TransitionToScene(homeSceneName, SceneTransitionManager.SceneTransitionMode.SlideRight, transitionGearSprite);
            }
        }

        private void OnNextLevelClicked()
        {
            if (IsAnyTransitionActive()) return;
            if (GameManager.Instance != null) GameManager.Instance.UnlockAndAdvanceNextLevel();
            if (GameManager.Instance != null && GameManager.Instance.CurrentLevelIndex == 1 &&
                Application.CanStreamedLevelBeLoaded("ClockGameScene"))
            {
                SceneTransitionManager.EnsureInstance(transitionGearSprite)
                    .TransitionToScene("ClockGameScene", SceneTransitionManager.SceneTransitionMode.SlideLeft, transitionGearSprite);
                return;
            }
            OnBackClicked();
        }

        private void OnReplayLevelClicked()
        {
            if (IsAnyTransitionActive()) return;
            string current = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (!string.IsNullOrEmpty(current) && Application.CanStreamedLevelBeLoaded(current))
            {
                SceneTransitionManager.EnsureInstance(transitionGearSprite)
                    .TransitionToScene(current, SceneTransitionManager.SceneTransitionMode.Fade, transitionGearSprite);
            }
        }

        private void OpenSettings()
        {
            if (IsAnyTransitionActive()) return;
            if (settingsPopup != null)
            {
                RefreshSettingsUI();
                GameObject card = settingsCard != null ? settingsCard : settingsPopup.transform.Find("SettingsCard")?.gameObject;
                ScreenTransitionManager.EnsureInstance()
                    .ShowPopup(settingsPopup, card, ScreenTransitionManager.TransitionType.Zoom, 0.35f);
            }
        }

        private void CloseSettings()
        {
            if (IsAnyTransitionActive()) return;
            if (settingsPopup != null && settingsPopup.activeSelf)
            {
                GameObject card = settingsCard != null ? settingsCard : settingsPopup.transform.Find("SettingsCard")?.gameObject;
                ScreenTransitionManager.EnsureInstance().HidePopup(settingsPopup, card, 0.22f);
            }
        }

        private static Sprite cachedPillSprite;
        private static Sprite cachedPlayTriangleSprite;
        private static Sprite cachedGoldBorderSprite;
        private static Sprite cachedUnderlineSprite;
        private Coroutine starCelebrateRoutine;
        private Coroutine nextPulseRoutine;

        [ContextMenu("Preview Level Complete Screen")]
        public void ShowRepairComplete()
        {
            if (IsAnyTransitionActive() || repairCompletePopup == null) return;
            GameObject dock = GameObject.Find("BottomToolDock");
            if (dock != null) dock.SetActive(false);
            GameObject hint = GameObject.Find("StatusHintBanner");
            if (hint != null) hint.SetActive(false);
            if (interactionModeButton != null) interactionModeButton.gameObject.SetActive(false);
            if (interactionModeText != null) interactionModeText.gameObject.SetActive(false);

            GameObject card = repairCompleteCard != null ? repairCompleteCard : repairCompletePopup.transform.Find("Card")?.gameObject;
            if (card != null) StyleCompletePopupButtons(card.transform);
            ScreenTransitionManager.EnsureInstance().ShowPopup(
                repairCompletePopup,
                card,
                ScreenTransitionManager.TransitionType.PopAndBounce,
                0.28f,
                () =>
                {
                    if (card != null)
                    {
                        StyleCompletePopupButtons(card.transform);
                        if (confettiBurst != null) confettiBurst.PlayBurst();
                        if (starCelebrateRoutine != null) StopCoroutine(starCelebrateRoutine);
                        starCelebrateRoutine = StartCoroutine(AnimateCompleteStarsRoutine(card.transform));
                        if (nextLevelButton != null)
                        {
                            if (nextPulseRoutine != null) StopCoroutine(nextPulseRoutine);
                            nextPulseRoutine = StartCoroutine(PulseNextButtonRoutine(nextLevelButton.transform));
                        }
                    }
                });
        }

        private void StyleCompletePopupButtons(Transform cardTf)
        {
            TMP_FontAsset normalFont = statusHintText != null ? statusHintText.font : null;
            if (cardTf != null)
            {
                // Tighten CardSlot to fill portrait mat nicely and remove wasted bottom space
                if (cardTf.parent is RectTransform slotRt && slotRt.name == "CardSlot")
                {
                    slotRt.anchorMin = new Vector2(0.03f, 0.11f);
                    slotRt.anchorMax = new Vector2(0.97f, 0.87f);
                    slotRt.offsetMin = Vector2.zero;
                    slotRt.offsetMax = Vector2.zero;
                }
                AspectRatioFitter fitter = cardTf.GetComponent<AspectRatioFitter>();
                if (fitter != null) fitter.aspectRatio = 0.78f;

                TextMeshProUGUI[] tmps = cardTf.GetComponentsInChildren<TextMeshProUGUI>(true);
                for (int i = 0; i < tmps.Length; i++)
                {
                    if (tmps[i] == null) continue;
                    if (tmps[i].gameObject.name.Contains("Reward") || tmps[i].text == "Reward")
                    {
                        if (tmps[i].font != null) normalFont = tmps[i].font;
                        break;
                    }
                }

                // 1. Stars arching cleanly over top edge (clear left spiral rings)
                SetCardChildAnchors(cardTf, "Star1", new Vector2(0.24f, 0.86f), new Vector2(0.415f, 1.01f));
                SetCardChildAnchors(cardTf, "Star2", new Vector2(0.415f, 0.90f), new Vector2(0.645f, 1.08f));
                SetCardChildAnchors(cardTf, "Star3", new Vector2(0.645f, 0.86f), new Vector2(0.82f, 1.01f));

                // 2. Subtle golden underline arc beneath "Level Complete!"
                Image underline = EnsureDecorImage(cardTf, "TitleGoldUnderline", GetUnderlineSprite(), new Color(1f, 0.72f, 0.08f, 0.95f));
                SetRectAnchors(underline.rectTransform, new Vector2(0.28f, 0.715f), new Vector2(0.78f, 0.735f));

                // 3. Larger Polaroid gadget preview clearing left spiral rings
                Transform polaroidTf = cardTf.Find("PolaroidPhoto");
                if (polaroidTf is RectTransform polRt)
                {
                    polRt.anchorMin = new Vector2(0.175f, 0.405f);
                    polRt.anchorMax = new Vector2(0.515f, 0.700f);
                    polRt.offsetMin = Vector2.zero;
                    polRt.offsetMax = Vector2.zero;
                    polRt.localRotation = Quaternion.Euler(0f, 0f, 5f);
                }

                // 4. Soft cream Reward panel, warm-tan Reward pill header, and rounded value pills behind +12 & +3
                Image rewardBox = EnsureDecorImage(cardTf, "RewardPanelBg", GetRoundedPillSprite(24), new Color(0.98f, 0.93f, 0.82f, 0.88f));
                SetRectAnchors(rewardBox.rectTransform, new Vector2(0.530f, 0.405f), new Vector2(0.885f, 0.645f));
                rewardBox.type = Image.Type.Sliced;
                Outline boxOutline = rewardBox.GetComponent<Outline>();
                if (boxOutline == null) boxOutline = rewardBox.gameObject.AddComponent<Outline>();
                boxOutline.effectColor = new Color(0.78f, 0.62f, 0.36f, 0.65f);
                boxOutline.effectDistance = new Vector2(1.5f, -1.5f);

                Image rewardPill = EnsureDecorImage(cardTf, "RewardTitlePill", GetRoundedPillSprite(30), new Color(0.96f, 0.82f, 0.50f, 1f));
                SetRectAnchors(rewardPill.rectTransform, new Vector2(0.595f, 0.612f), new Vector2(0.820f, 0.678f));
                rewardPill.type = Image.Type.Sliced;
                rewardPill.pixelsPerUnitMultiplier = 1.6f;

                Image cashPill = EnsureDecorImage(cardTf, "CashValuePill", GetRoundedPillSprite(24), new Color(1f, 0.98f, 0.92f, 0.96f));
                SetRectAnchors(cashPill.rectTransform, new Vector2(0.548f, 0.422f), new Vector2(0.700f, 0.482f));
                cashPill.type = Image.Type.Sliced;
                cashPill.pixelsPerUnitMultiplier = 1.8f;

                Image starPill = EnsureDecorImage(cardTf, "StarValuePill", GetRoundedPillSprite(24), new Color(1f, 0.98f, 0.92f, 0.96f));
                SetRectAnchors(starPill.rectTransform, new Vector2(0.716f, 0.422f), new Vector2(0.868f, 0.482f));
                starPill.type = Image.Type.Sliced;
                starPill.pixelsPerUnitMultiplier = 1.8f;

                // Ensure Reward decorations render behind text/icons
                EnsureSiblingBefore(rewardBox.transform, cardTf.Find("RewardLabel"));
                EnsureSiblingBefore(rewardPill.transform, cardTf.Find("RewardLabel"));
                EnsureSiblingBefore(cashPill.transform, cardTf.Find("CashAmount"));
                EnsureSiblingBefore(starPill.transform, cardTf.Find("StarAmount"));

                SetCardChildAnchors(cardTf, "RewardLabel", new Vector2(0.595f, 0.612f), new Vector2(0.820f, 0.678f));
                SetCardChildAnchors(cardTf, "CashIcon", new Vector2(0.550f, 0.490f), new Vector2(0.698f, 0.598f));
                SetCardChildAnchors(cardTf, "CashAmount", new Vector2(0.548f, 0.422f), new Vector2(0.700f, 0.482f));
                SetCardChildAnchors(cardTf, "StarIcon", new Vector2(0.718f, 0.490f), new Vector2(0.866f, 0.598f));
                SetCardChildAnchors(cardTf, "StarAmount", new Vector2(0.716f, 0.422f), new Vector2(0.868f, 0.482f));

                // 5. Clean uniform typography across the card
                for (int i = 0; i < tmps.Length; i++)
                {
                    TextMeshProUGUI t = tmps[i];
                    if (t == null) continue;
                    string n = t.gameObject.name;

                    if (t.text.Contains("Level Complete") || n.Contains("Title"))
                    {
                        ApplyCleanFont(t, normalFont, FontStyles.Bold, new Color(0.28f, 0.13f, 0.05f, 1f), 36f, 46f);
                        if (t.transform is RectTransform trt)
                        {
                            trt.anchorMin = new Vector2(0.18f, 0.735f);
                            trt.anchorMax = new Vector2(0.88f, 0.845f);
                            trt.offsetMin = Vector2.zero;
                            trt.offsetMax = Vector2.zero;
                        }
                    }
                    else if (n == "RewardLabel")
                    {
                        ApplyCleanFont(t, normalFont, FontStyles.Normal, new Color(0.32f, 0.16f, 0.04f, 1f), 20f, 25f);
                    }
                    else if (n == "CashAmount")
                    {
                        t.text = "+" + Level1Reward;
                        ApplyCleanFont(t, normalFont, FontStyles.Normal, new Color(0.13f, 0.47f, 0.14f, 1f), 24f, 29f);
                    }
                    else if (n == "StarAmount")
                    {
                        ApplyCleanFont(t, normalFont, FontStyles.Normal, new Color(0.60f, 0.36f, 0.04f, 1f), 24f, 29f);
                    }
                }
            }

            // 6. Primary Next Level Button — centered on cream page (x center 0.513), icon + label grouped cleanly
            if (nextLevelButton != null && nextLevelButton.transform is RectTransform nextRt)
            {
                nextRt.anchorMin = new Vector2(0.160f, 0.215f);
                nextRt.anchorMax = new Vector2(0.866f, 0.345f);
                nextRt.offsetMin = Vector2.zero;
                nextRt.offsetMax = Vector2.zero;

                if (cardTf != null)
                {
                    Image goldBorder = EnsureDecorImage(cardTf, "NextLevelGoldBorder", GetGoldBorderSprite(), Color.white);
                    SetRectAnchors(goldBorder.rectTransform, new Vector2(0.148f, 0.205f), new Vector2(0.878f, 0.355f));
                    goldBorder.type = Image.Type.Sliced;
                    EnsureSiblingBefore(goldBorder.transform, nextLevelButton.transform);
                }

                Transform oldPlayIcon = nextLevelButton.transform.Find("PlayIcon");
                if (oldPlayIcon != null) oldPlayIcon.gameObject.SetActive(false);

                Transform oldContentGroup = nextLevelButton.transform.Find("ContentGroup");
                RectTransform nextContent = EnsureNextLevelContent(nextLevelButton.transform, 22f);

                Transform existingTri = nextContent.Find("CleanPlayTriangle")
                    ?? (oldContentGroup != null ? oldContentGroup.Find("CleanPlayTriangle") : null)
                    ?? nextLevelButton.transform.Find("CleanPlayTriangle");
                Image triIcon;
                if (existingTri != null)
                {
                    existingTri.SetParent(nextContent, false);
                    triIcon = existingTri.GetComponent<Image>();
                    if (triIcon == null) triIcon = existingTri.gameObject.AddComponent<Image>();
                    triIcon.sprite = GetPlayTriangleSprite();
                    triIcon.color = Color.white;
                    triIcon.raycastTarget = false;
                }
                else
                {
                    triIcon = EnsureDecorImage(nextContent, "CleanPlayTriangle", GetPlayTriangleSprite(), Color.white);
                }
                triIcon.preserveAspect = true;
                triIcon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                triIcon.rectTransform.localRotation = Quaternion.identity;
                triIcon.rectTransform.localScale = Vector3.one;
                ContentSizeFitter triCsf = triIcon.GetComponent<ContentSizeFitter>();
                if (triCsf != null) { if (Application.isPlaying) Destroy(triCsf); else DestroyImmediate(triCsf); }
                // Tight 84:96 sprite aspect ratio -> zero invisible side padding
                SetLayoutElement(triIcon.gameObject, 60f, 68f, 60f, 68f, 0f, 0f);
                triIcon.transform.SetAsFirstSibling();
                Shadow triSh = triIcon.GetComponent<Shadow>();
                if (triSh == null) triSh = triIcon.gameObject.AddComponent<Shadow>();
                triSh.effectColor = new Color(0.04f, 0.25f, 0.06f, 0.45f);
                triSh.effectDistance = new Vector2(1.5f, -1.5f);

                TextMeshProUGUI lbl = nextLevelButton.GetComponentInChildren<TextMeshProUGUI>(true);
                if (lbl != null)
                {
                    lbl.transform.SetParent(nextContent, false);
                    lbl.transform.SetSiblingIndex(1);
                    lbl.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    lbl.rectTransform.localRotation = Quaternion.identity;
                    lbl.rectTransform.localScale = Vector3.one;
                    lbl.margin = Vector4.zero;
                    ContentSizeFitter lblCsf = lbl.GetComponent<ContentSizeFitter>();
                    if (lblCsf != null) { if (Application.isPlaying) Destroy(lblCsf); else DestroyImmediate(lblCsf); }
                    lbl.textWrappingMode = TextWrappingModes.NoWrap;
                    ApplyCleanFont(lbl, normalFont, FontStyles.Normal, Color.white, 56f, 68f);
                    // Disable auto-size under ContentSizeFitter so preferred width matches exact 68pt glyph bounds
                    lbl.enableAutoSizing = false;
                    lbl.fontSize = 68f;
                    lbl.alignment = TextAlignmentOptions.MidlineLeft;
                    lbl.raycastTarget = false;
                    lbl.ForceMeshUpdate();
                    float textW = Mathf.Ceil(lbl.GetPreferredValues(lbl.text, float.PositiveInfinity, float.PositiveInfinity).x);
                    float textH = Mathf.Ceil(lbl.GetPreferredValues(lbl.text, float.PositiveInfinity, float.PositiveInfinity).y);
                    SetLayoutElement(lbl.gameObject, textW, textH, textW, textH, 0f, 0f);
                    Shadow sh = lbl.GetComponent<Shadow>();
                    if (sh == null) sh = lbl.gameObject.AddComponent<Shadow>();
                    sh.effectColor = new Color(0.04f, 0.25f, 0.06f, 0.50f);
                    sh.effectDistance = new Vector2(1.5f, -1.5f);
                }

                // Clean up obsolete ContentGroup container if it exists
                if (oldContentGroup != null && oldContentGroup != nextContent)
                {
                    if (Application.isPlaying) Destroy(oldContentGroup.gameObject);
                    else DestroyImmediate(oldContentGroup.gameObject);
                }

                // Exact mathematical centering inside NextLevelButton
                nextContent.anchorMin = new Vector2(0.5f, 0.5f);
                nextContent.anchorMax = new Vector2(0.5f, 0.5f);
                nextContent.pivot = new Vector2(0.5f, 0.5f);
                nextContent.anchoredPosition = Vector2.zero;
                LayoutRebuilder.ForceRebuildLayoutImmediate(nextContent);
                nextContent.anchoredPosition = Vector2.zero;

                // Safety clamp on very narrow screens so NextLevelContent never clips button edges
                float maxUsableW = Mathf.Max(1f, nextRt.rect.width - 64f);
                float contentW = nextContent.rect.width;
                float fitScale = (contentW > maxUsableW && maxUsableW > 1f) ? (maxUsableW / contentW) : 1f;
                nextContent.localScale = Vector3.one * fitScale;
            }

            // 7. Equal-size orange Home & Replay buttons inside a centered HorizontalLayoutGroup row
            if (cardTf != null)
            {
                RectTransform rowRt = EnsureActionButtonRow(cardTf, new Vector2(0.160f, 0.072f), new Vector2(0.866f, 0.172f), 28f);
                StyleCompleteActionButton(completeHomeButton, rowRt, "Home", normalFont);
                StyleCompleteActionButton(completeReplayButton, rowRt, "Replay", normalFont);
                if (completeHomeButton != null) completeHomeButton.transform.SetSiblingIndex(0);
                if (completeReplayButton != null) completeReplayButton.transform.SetSiblingIndex(1);
                LayoutRebuilder.ForceRebuildLayoutImmediate(rowRt);
            }
            else
            {
                StyleCompleteActionButton(completeHomeButton, null, "Home", normalFont);
                StyleCompleteActionButton(completeReplayButton, null, "Replay", normalFont);
            }
        }

        private static RectTransform EnsureNextLevelContent(Transform buttonTf, float spacing)
        {
            Transform existing = buttonTf.Find("NextLevelContent");
            RectTransform rt;
            if (existing is RectTransform ert)
            {
                rt = ert;
            }
            else
            {
                GameObject go = new GameObject("NextLevelContent", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
                go.transform.SetParent(buttonTf, false);
                rt = go.GetComponent<RectTransform>();
            }
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;

            HorizontalLayoutGroup hlg = rt.GetComponent<HorizontalLayoutGroup>();
            if (hlg == null) hlg = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.spacing = spacing;
            hlg.padding = new RectOffset(0, 0, 0, 0);
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            hlg.reverseArrangement = false;

            ContentSizeFitter csf = rt.GetComponent<ContentSizeFitter>();
            if (csf == null) csf = rt.gameObject.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rt;
        }

        private static RectTransform EnsureActionButtonRow(Transform cardTf, Vector2 anchorMin, Vector2 anchorMax, float spacing)
        {
            Transform existing = cardTf.Find("HomeReplayRow");
            RectTransform rowRt;
            if (existing is RectTransform ert)
            {
                rowRt = ert;
            }
            else
            {
                GameObject go = new GameObject("HomeReplayRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                go.transform.SetParent(cardTf, false);
                rowRt = go.GetComponent<RectTransform>();
            }
            SetRectAnchors(rowRt, anchorMin, anchorMax);

            HorizontalLayoutGroup hlg = rowRt.GetComponent<HorizontalLayoutGroup>();
            if (hlg == null) hlg = rowRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.spacing = spacing;
            hlg.padding = new RectOffset(0, 0, 0, 0);
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            hlg.reverseArrangement = false;
            return rowRt;
        }

        private static RectTransform EnsureCenteredContentGroup(Transform buttonTf, float padH, float padV, float spacing)
        {
            Transform existing = buttonTf.Find("ContentGroup");
            RectTransform groupRt;
            if (existing is RectTransform ert)
            {
                groupRt = ert;
            }
            else
            {
                GameObject go = new GameObject("ContentGroup", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                go.transform.SetParent(buttonTf, false);
                groupRt = go.GetComponent<RectTransform>();
            }
            groupRt.anchorMin = Vector2.zero;
            groupRt.anchorMax = Vector2.one;
            groupRt.offsetMin = new Vector2(padH, padV);
            groupRt.offsetMax = new Vector2(-padH, -padV);

            HorizontalLayoutGroup hlg = groupRt.GetComponent<HorizontalLayoutGroup>();
            if (hlg == null) hlg = groupRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.spacing = spacing;
            hlg.padding = new RectOffset(0, 0, 0, 0);
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            hlg.reverseArrangement = false;
            return groupRt;
        }

        private static void SetLayoutElement(GameObject go, float preferredW, float preferredH, float minW, float minH, float flexibleW, float flexibleH)
        {
            LayoutElement le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            le.preferredWidth = preferredW;
            le.preferredHeight = preferredH;
            le.minWidth = minW;
            le.minHeight = minH;
            le.flexibleWidth = flexibleW;
            le.flexibleHeight = flexibleH;
        }

        private static Image EnsureDecorImage(Transform parent, string name, Sprite sprite, Color color)
        {
            Transform existing = parent.Find(name);
            Image img;
            if (existing != null)
            {
                img = existing.GetComponent<Image>() ?? existing.gameObject.AddComponent<Image>();
            }
            else
            {
                GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(parent, false);
                img = go.GetComponent<Image>();
            }
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static void EnsureSiblingBefore(Transform toMove, Transform target)
        {
            if (toMove == null || target == null || toMove.parent != target.parent) return;
            int targetIdx = target.GetSiblingIndex();
            if (toMove.GetSiblingIndex() > targetIdx)
                toMove.SetSiblingIndex(targetIdx);
        }

        private static void SetRectAnchors(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetCardChildAnchors(Transform cardTf, string childName, Vector2 min, Vector2 max)
        {
            Transform tf = cardTf.Find(childName);
            if (tf is RectTransform rt) SetRectAnchors(rt, min, max);
        }

        private static Sprite GetRoundedPillSprite(int radius)
        {
            if (cachedPillSprite != null) return cachedPillSprite;
            int size = 96;
            float r = Mathf.Clamp(radius, 8, 44);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float h = size * 0.5f;
            float b = h - r - 1f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x - h + 0.5f) - b, 0f);
                    float dy = Mathf.Max(Mathf.Abs(y - h + 0.5f) - b, 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - r;
                    float a = Mathf.Clamp01(0.5f - dist);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            cachedPillSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r + 2f, r + 2f, r + 2f, r + 2f));
            return cachedPillSprite;
        }

        private static Sprite GetGoldBorderSprite()
        {
            if (cachedGoldBorderSprite != null) return cachedGoldBorderSprite;
            int size = 96;
            float r = 42f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float h = size * 0.5f;
            float b = h - r - 1f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x - h + 0.5f) - b, 0f);
                    float dy = Mathf.Max(Mathf.Abs(y - h + 0.5f) - b, 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - r;
                    float a = Mathf.Clamp01(0.5f - dist);
                    Color c = Color.Lerp(new Color(0.95f, 0.65f, 0.05f, a), new Color(1.00f, 0.89f, 0.30f, a), (float)y / size);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            cachedGoldBorderSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(44f, 44f, 44f, 44f));
            return cachedGoldBorderSprite;
        }

        private static Sprite GetPlayTriangleSprite()
        {
            if (cachedPlayTriangleSprite != null) return cachedPlayTriangleSprite;
            // Tightly cropped 84x96 play triangle so RectTransform bounds equal visible icon bounds
            int w = 84, h = 96;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                float distMid = Mathf.Abs(ny - 0.5f) * 2f; // 0 at mid, 1 at top/bottom
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / (w - 1);
                    // Tight left edge (0.03) and tip (0.97), top/bottom (0.03..0.97)
                    float rightEdge = 0.97f - distMid * 0.94f;
                    float leftDist = (nx - 0.03f) * w;
                    float rightDist = (rightEdge - nx) * w;
                    float vertDist = (0.97f - distMid) * (h * 0.5f);
                    float edge = Mathf.Min(leftDist, rightDist, vertDist);
                    float a = Mathf.Clamp01(edge + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            cachedPlayTriangleSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            return cachedPlayTriangleSprite;
        }

        private static Sprite GetUnderlineSprite()
        {
            if (cachedUnderlineSprite != null) return cachedUnderlineSprite;
            int w = 256, h = 24;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / (w - 1);
                    float archY = (0.35f + 0.42f * Mathf.Sin(nx * Mathf.PI)) * (h - 1);
                    float halfThick = (1.6f + 2.4f * Mathf.Sin(nx * Mathf.PI));
                    float d = Mathf.Abs(y - archY) - halfThick;
                    float a = Mathf.Clamp01(0.5f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            cachedUnderlineSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            return cachedUnderlineSprite;
        }

        private static void ApplyCleanFont(TextMeshProUGUI t, TMP_FontAsset font, FontStyles style, Color color, float minSize, float maxSize)
        {
            if (t == null) return;
            var fx = t.GetComponent<CrazyRepair.UI.CartoonText3DEffect>();
            if (fx != null)
            {
                fx.enabled = false;
                if (Application.isPlaying) Destroy(fx);
                else DestroyImmediate(fx);
            }
            if (font != null)
            {
                t.font = font;
                if (font.material != null)
                    t.fontSharedMaterial = font.material;
            }
            t.fontStyle = style;
            t.outlineWidth = 0f;
            t.extraPadding = false;
            t.enableVertexGradient = false;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.enableAutoSizing = true;
            t.fontSizeMin = minSize;
            t.fontSizeMax = maxSize;
            t.characterSpacing = 0f;
            t.UpdateMeshPadding();
            t.ForceMeshUpdate();
        }

        private void StyleCompleteActionButton(Button btn, RectTransform rowParent, string labelText, TMP_FontAsset normalFont)
        {
            if (btn == null || !(btn.transform is RectTransform rt)) return;

            if (rowParent != null && rt.parent != rowParent)
                rt.SetParent(rowParent, false);

            // Force strictly equal width & height inside the HorizontalLayoutGroup row
            SetLayoutElement(btn.gameObject, 0f, 0f, 0f, 0f, 1f, 1f);

            Image bg = btn.GetComponent<Image>();
            if (bg != null)
            {
                if (tabActiveSprite != null) bg.sprite = tabActiveSprite;
                bg.color = new Color(1f, 0.58f, 0.10f, 1f);
            }

            RectTransform groupRt = EnsureCenteredContentGroup(btn.transform, 22f, 10f, 12f);

            Transform iconTf = groupRt.Find("Icon") ?? btn.transform.Find("Icon");
            if (iconTf is RectTransform iconRt)
            {
                iconRt.SetParent(groupRt, false);
                iconRt.SetAsFirstSibling();
                Image iconImg = iconTf.GetComponent<Image>();
                if (iconImg != null)
                {
                    iconImg.preserveAspect = true;
                    iconImg.raycastTarget = false;
                }
                SetLayoutElement(iconTf.gameObject, 46f, 46f, 36f, 36f, 0f, 0f);
                Shadow iconSh = iconTf.GetComponent<Shadow>();
                if (iconSh == null) iconSh = iconTf.gameObject.AddComponent<Shadow>();
                iconSh.effectColor = new Color(0.38f, 0.14f, 0.02f, 0.60f);
                iconSh.effectDistance = new Vector2(1f, -1.5f);
            }

            TextMeshProUGUI lbl = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (lbl == null)
            {
                GameObject lblGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                lblGo.transform.SetParent(groupRt, false);
                lbl = lblGo.GetComponent<TextMeshProUGUI>();
            }
            else
            {
                lbl.transform.SetParent(groupRt, false);
            }
            lbl.transform.SetSiblingIndex(iconTf != null ? 1 : 0);
            lbl.textWrappingMode = TextWrappingModes.NoWrap;
            lbl.text = labelText;
            ApplyCleanFont(lbl, normalFont, FontStyles.Normal, Color.white, 24f, 30f);
            lbl.alignment = TextAlignmentOptions.MidlineLeft;
            lbl.raycastTarget = false;
            SetLayoutElement(lbl.gameObject, -1f, -1f, -1f, -1f, 0f, 0f);
            Shadow sh = lbl.GetComponent<Shadow>();
            if (sh == null) sh = lbl.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0.38f, 0.14f, 0.02f, 0.65f);
            sh.effectDistance = new Vector2(1f, -1.5f);

            LayoutRebuilder.ForceRebuildLayoutImmediate(groupRt);
        }

        private System.Collections.IEnumerator AnimateCompleteStarsRoutine(Transform cardTf)
        {
            Transform[] stars = new Transform[3];
            float[] baseZ = { 14f, 0f, -14f };
            for (int i = 0; i < 3; i++)
            {
                int idx = i + 1;
                stars[i] = cardTf.Find("Star" + idx) ?? cardTf.Find("Star_" + idx) ?? cardTf.Find("CompleteStar_" + idx);
                if (stars[i] != null) stars[i].localScale = Vector3.zero;
            }
            for (int i = 0; i < 3; i++)
            {
                if (stars[i] == null) continue;
                float t = 0f;
                float dur = 0.24f;
                while (t < dur)
                {
                    t += Time.unscaledDeltaTime;
                    float p = Mathf.Clamp01(t / dur);
                    float s = 1f + Mathf.Sin(p * Mathf.PI) * 0.25f;
                    stars[i].localScale = Vector3.one * (p * s);
                    yield return null;
                }
                stars[i].localScale = Vector3.one;
                yield return new WaitForSecondsRealtime(0.08f);
            }

            // Gentle idle shimmer/bobbing on the 3 stars while popup stays open
            float phase = 0f;
            while (repairCompletePopup != null && repairCompletePopup.activeInHierarchy)
            {
                phase += Time.unscaledDeltaTime;
                for (int i = 0; i < 3; i++)
                {
                    if (stars[i] == null) continue;
                    float pulse = 1f + Mathf.Sin(phase * 3.0f + i * 0.9f) * 0.045f;
                    stars[i].localScale = Vector3.one * pulse;
                    stars[i].localRotation = Quaternion.Euler(0f, 0f, baseZ[i] + Mathf.Sin(phase * 2.2f + i * 1.1f) * 3f);
                }
                yield return null;
            }
        }

        private System.Collections.IEnumerator PulseNextButtonRoutine(Transform btnTf)
        {
            float t = 0f;
            while (repairCompletePopup != null && repairCompletePopup.activeInHierarchy && btnTf != null)
            {
                t += Time.unscaledDeltaTime;
                float s = 1f + Mathf.Sin(t * 2.8f) * 0.028f;
                btnTf.localScale = Vector3.one * s;
                yield return null;
            }
            if (btnTf != null) btnTf.localScale = Vector3.one;
        }

        public void CloseRepairComplete()
        {
            if (IsAnyTransitionActive() || repairCompletePopup == null || !repairCompletePopup.activeSelf) return;
            if (starCelebrateRoutine != null) { StopCoroutine(starCelebrateRoutine); starCelebrateRoutine = null; }
            if (nextPulseRoutine != null) { StopCoroutine(nextPulseRoutine); nextPulseRoutine = null; }
            if (nextLevelButton != null) nextLevelButton.transform.localScale = Vector3.one;
            GameObject card = repairCompleteCard != null ? repairCompleteCard : repairCompletePopup.transform.Find("Card")?.gameObject;
            ScreenTransitionManager.EnsureInstance().HidePopup(repairCompletePopup, card, 0.20f);
        }

        private static bool IsAnyTransitionActive()
        {
            if (ScreenTransitionManager.Instance != null && ScreenTransitionManager.Instance.IsTransitioning) return true;
            if (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsTransitioning) return true;
            return false;
        }

        private static void EnsureInputUnblocked()
        {
            GameObject shield = GameObject.Find("TransitionInputShield");
            if (shield != null && (ScreenTransitionManager.Instance == null || !ScreenTransitionManager.Instance.IsTransitioning))
            {
                CanvasGroup cg = shield.GetComponent<CanvasGroup>();
                if (cg != null) cg.blocksRaycasts = false;
                shield.SetActive(false);
            }
            if (UnityEngine.EventSystems.EventSystem.current != null && !UnityEngine.EventSystems.EventSystem.current.enabled)
                UnityEngine.EventSystems.EventSystem.current.enabled = true;
        }

        private void RefreshSettingsUI()
        {
            bool soundOn = GameManager.Instance == null || GameManager.Instance.IsSoundEnabled;
            bool vibOn = GameManager.Instance == null || GameManager.Instance.IsVibrationEnabled;

            if (soundStatusText != null) soundStatusText.text = soundOn ? "Sound: ON" : "Sound: OFF";
            if (soundToggleImage != null && toggleOnSprite != null && toggleOffSprite != null)
                soundToggleImage.sprite = soundOn ? toggleOnSprite : toggleOffSprite;

            if (vibrationStatusText != null) vibrationStatusText.text = vibOn ? "Vibration: ON" : "Vibration: OFF";
            if (vibrationToggleImage != null && toggleOnSprite != null && toggleOffSprite != null)
                vibrationToggleImage.sprite = vibOn ? toggleOnSprite : toggleOffSprite;
        }
        private System.Collections.IEnumerator AutoHideBubbleAfter(float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            if (speechBubbleHint != null) speechBubbleHint.HideHint();
        }

        private void Update()
        {
            // Show initial flip / select-screwdriver guidance immediately before any tool is picked
            if (speechBubbleHint != null && !isToolActive && gadgetRepairController != null &&
                gadgetRepairController.CurrentPhase == GadgetRepairController.RepairPhase.RemoveScrews &&
                gadgetRepairController.ScrewManager != null &&
                gadgetRepairController.ScrewManager.RemovedCount == 0 &&
                device3DStage != null && Camera.main != null)
            {
                Transform holeTf = gadgetRepairController.ScrewManager.FindFirstPendingHoleTransform(false);
                bool backFacing = false;
                if (holeTf != null)
                {
                    Vector3 toCam = (Camera.main.transform.position - holeTf.position).normalized;
                    backFacing = Vector3.Dot(-holeTf.forward, toCam) >= 0.15f;
                }
                if (backFacing)
                    speechBubbleHint.ShowHint("Select Screwdriver to remove screws!", null, holeTf != null ? holeTf : device3DStage);
                else
                    speechBubbleHint.ShowHint("Rotate Brick Game to the back!", null, device3DStage);
            }

#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Keyboard.current != null &&
                UnityEngine.InputSystem.Keyboard.current.f9Key.wasPressedThisFrame)
            {
                ShowRepairComplete();
            }
#endif
        }
    }
}
