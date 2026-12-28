using System.Collections;
using CrazyRepair.Managers;
using CrazyRepair.UI;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrazyRepair.Workshop
{
    /// <summary>
    /// Controls Screen 1 (Workshop) and switching between Album, Shop, Tools, and Settings subscreens.
    /// </summary>
    public class WorkshopController : MonoBehaviour
    {
        private static readonly Color ActiveTabBg = new Color(1f, 0.78f, 0.18f, 1f);
        private static readonly Color InactiveTabBg = new Color(0.24f, 0.25f, 0.36f, 1f);
        private static readonly Color ActiveTabText = new Color(0.22f, 0.10f, 0.02f, 1f);
        private static readonly Color InactiveTabText = new Color(0.95f, 0.96f, 1f, 1f);

        [Header("Scene Transition")]
        [SerializeField] private string homeSceneName = "HomeScene";
        [SerializeField] private string reassembleSceneName = "ReassembleScene";
        [SerializeField] private string clockSceneName = "ClockGameScene";
        [SerializeField] private string radioSceneName = "RadioGameScene";
        [SerializeField] private string cameraSceneName = "CameraGameScene";
        [SerializeField] private Sprite transitionGearSprite;
        [SerializeField] private CanvasGroup screenFadeGroup;
        [SerializeField] private float fadeDuration = 0.35f;

        [Header("Workshop Main View")]
        [SerializeField] private GameObject workshopMainView;
        [SerializeField] private Button startRepairButton;
        [SerializeField] private Button repairPackageButton;
        [SerializeField] private Button topShopButton;
        [SerializeField] private Button topSettingsButton;

        [Header("Bottom Navigation")]
        [SerializeField] private Button navWorkshopButton;
        [SerializeField] private Button navAlbumButton;
        [SerializeField] private Button navLevelsButton;
        [SerializeField] private Button navToolsButton;
        [SerializeField] private Image navWorkshopBg;
        [SerializeField] private Image navAlbumBg;
        [SerializeField] private Image navLevelsBg;
        [SerializeField] private Image navToolsBg;
        [SerializeField] private TextMeshProUGUI navWorkshopLabel;
        [SerializeField] private TextMeshProUGUI navAlbumLabel;
        [SerializeField] private TextMeshProUGUI navLevelsLabel;
        [SerializeField] private TextMeshProUGUI navToolsLabel;
        [SerializeField] private Image navWorkshopIcon;
        [SerializeField] private Image navAlbumIcon;
        [SerializeField] private Image navLevelsIcon;
        [SerializeField] private Image navToolsIcon;
        [SerializeField] private Sprite navTabActiveSprite;
        [SerializeField] private Sprite navTabInactiveSprite;
        [SerializeField] private Sprite navWorkshopActiveIcon;
        [SerializeField] private Sprite navWorkshopInactiveIcon;
        [SerializeField] private Sprite navAlbumActiveIcon;
        [SerializeField] private Sprite navAlbumInactiveIcon;
        [SerializeField] private Sprite navLevelsActiveIcon;
        [SerializeField] private Sprite navLevelsInactiveIcon;
        [SerializeField] private Sprite navToolsActiveIcon;
        [SerializeField] private Sprite navToolsInactiveIcon;

        [Header("Customer & Parcel")]
        [SerializeField] private Image customerImage;
        [SerializeField] private Animator customerAnimator;
        [SerializeField] private Animator parcelAnimator;
        [SerializeField] private Sprite customerIdleSprite;
        [SerializeField] private Sprite customerHappySprite;
        [SerializeField] private TextMeshProUGUI dialogueText;
        [SerializeField] private GameObject parcelHintBanner;
        [SerializeField] private TextMeshProUGUI parcelHintText;

        [Header("Subscreens")]
        [SerializeField] private GameObject albumSubscreen;
        [SerializeField] private Button albumCloseButton;
        [SerializeField] private TextMeshProUGUI albumStatusText;
        [SerializeField] private Button[] albumItemButtons;

        [SerializeField] private GameObject shopSubscreen;
        [SerializeField] private Button shopCloseButton;
        [SerializeField] private TextMeshProUGUI shopStatusText;
        [SerializeField] private Button[] shopBuyButtons;
        [SerializeField] private TextMeshProUGUI[] shopBuyLabels;
        [SerializeField] private int[] shopItemCosts = { 25, 40, 60, 100 };

        [SerializeField] private GameObject levelsSubscreen;
        [SerializeField] private Button levelsCloseButton;
        [SerializeField] private TextMeshProUGUI levelsRibbonText;
        [SerializeField] private TextMeshProUGUI levelsStatusText;
        [SerializeField] private TextMeshProUGUI levelsDetailTitle;
        [SerializeField] private TextMeshProUGUI levelsDetailDesc;
        [SerializeField] private TextMeshProUGUI levelsRewardText;
        [SerializeField] private CartoonText3DEffect levelsRewardEffect;
        [SerializeField] private Image levelsDetailIcon;
        [SerializeField] private Button levelsPlayButton;
        [SerializeField] private Button[] levelNodeButtons;
        [SerializeField] private Sprite[] levelItemSprites;

        [SerializeField] private GameObject toolsSubscreen;
        [SerializeField] private Button toolsCloseButton;
        [SerializeField] private TextMeshProUGUI toolsStatusText;
        [SerializeField] private Button[] toolCardButtons;

        [Header("Settings & Transition Modals")]
        [SerializeField] private GameObject settingsPopup;
        [SerializeField] private Button settingsCloseButton;
        [SerializeField] private Button soundToggleButton;
        [SerializeField] private Image soundToggleImage;
        [SerializeField] private TextMeshProUGUI soundStatusText;
        [SerializeField] private Button vibrationToggleButton;
        [SerializeField] private Image vibrationToggleImage;
        [SerializeField] private TextMeshProUGUI vibrationStatusText;
        [SerializeField] private Button loopModeToggleButton;
        [SerializeField] private Image loopModeToggleImage;
        [SerializeField] private TextMeshProUGUI loopModeStatusText;
        [SerializeField] private TextMeshProUGUI loopModeDescText;
        [SerializeField] private Button resetProgressButton;
        [SerializeField] private Button returnHomeButton;
        [SerializeField] private TextMeshProUGUI settingsFeedbackText;
        [SerializeField] private Sprite toggleOnSprite;
        [SerializeField] private Sprite toggleOffSprite;

        [SerializeField] private GameObject transitionPopup;
        [SerializeField] private Button transitionCloseButton;
        [SerializeField] private TextMeshProUGUI transitionMessageText;

        private bool isTransitioning;
        private bool[] purchasedShopItems;
        private int selectedLevelIndex;
        private int activeTabIndex;
        private GameObject currentActiveScreen;

        private static readonly string[] LevelTitles =
        {
            "Level 1: Brick Game",
            "Level 2: Alarm Clock",
            "Level 3: Retro Radio",
            "Level 4: Camera",
            "Level 5: Game Console",
            "Level 6: Headphones"
        };

        private static readonly int[] LevelRewards = { 25, 35, 45, 55, 65, 80 };

        private static readonly string[] AlbumItemNames =
        {
            "1. Brick Game — Tap Start Repair on Workshop to fix!",
            "2. Alarm Clock — Unlocks after Brick Game repair.",
            "3. Retro Radio — Unlocks at Level 3.",
            "4. Camera — Unlocks at Level 4.",
            "5. Game Console — Unlocks at Level 5.",
            "6. Headphones — Unlocks at Level 6."
        };

        private static readonly string[] ToolDescriptions =
        {
            "Screwdriver (Lv. 1): Unscrews handheld shells & battery covers.",
            "Cleaning Sponge (Lv. 1): Wipes away dirt, dust & grime.",
            "Magnifying Glass (Lv. 1): Inspects circuit boards & micro-cracks.",
            "Screw Bowl (Lv. 1): Keeps tiny screws safely organized."
        };

        private void Awake()
        {
            purchasedShopItems = new bool[shopItemCosts.Length];
            RegisterListeners();
            ScreenTransitionManager.EnsureInstance();
            SceneTransitionManager.EnsureInstance(transitionGearSprite);

            if (albumSubscreen != null) albumSubscreen.SetActive(false);
            if (shopSubscreen != null) shopSubscreen.SetActive(false);
            if (levelsSubscreen != null) levelsSubscreen.SetActive(false);
            if (toolsSubscreen != null) toolsSubscreen.SetActive(false);
            ApplyHeaderIcon(albumSubscreen, "UI/Photo_Album_Header_HD");
            ApplyHeaderIcon(levelsSubscreen, "UI/Level_Map_Header_HD");
            ApplyHeaderIcon(toolsSubscreen, "UI/Repair_Toolkit_Header_HD");
            FixLevelPlayButtonAndTopBar();
            if (settingsPopup != null) settingsPopup.SetActive(false);
            if (transitionPopup != null) transitionPopup.SetActive(false);
            if (workshopMainView != null) workshopMainView.SetActive(true);
            currentActiveScreen = workshopMainView;
            activeTabIndex = 0;
            SetActiveTab(0);

            if (parcelHintBanner != null)
                parcelHintBanner.SetActive(false);

            if (screenFadeGroup != null)
            {
                screenFadeGroup.alpha = 0f;
                screenFadeGroup.blocksRaycasts = false;
            }
        }

        private void Start()
        {
            RepairAudioManager.EnsureInstance().PlayWorkshopBGM();
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnSoundChanged += UpdateSoundUI;
                GameManager.Instance.OnVibrationChanged += UpdateVibrationUI;
                GameManager.Instance.OnLoopModeChanged += UpdateLoopModeUI;
                GameManager.Instance.OnProgressReset += HandleProgressReset;
                RefreshAllSettingsUI();
            }
        }

        private void OnDestroy()
        {
            UnregisterListeners();
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnSoundChanged -= UpdateSoundUI;
                GameManager.Instance.OnVibrationChanged -= UpdateVibrationUI;
                GameManager.Instance.OnLoopModeChanged -= UpdateLoopModeUI;
                GameManager.Instance.OnProgressReset -= HandleProgressReset;
            }
        }

        private void RegisterListeners()
        {
            if (startRepairButton != null) startRepairButton.onClick.AddListener(OnStartRepairClicked);
            if (repairPackageButton != null) repairPackageButton.onClick.AddListener(OnParcelClicked);
            if (topShopButton != null) topShopButton.onClick.AddListener(OpenShopSubscreen);
            if (topSettingsButton != null) topSettingsButton.onClick.AddListener(OpenSettingsPopup);

            if (navWorkshopButton != null) navWorkshopButton.onClick.AddListener(ShowWorkshop);
            if (navAlbumButton != null) navAlbumButton.onClick.AddListener(OpenAlbumSubscreen);
            if (navLevelsButton != null) navLevelsButton.onClick.AddListener(OpenLevelsSubscreen);
            if (navToolsButton != null) navToolsButton.onClick.AddListener(OpenToolsSubscreen);

            if (albumCloseButton != null) albumCloseButton.onClick.AddListener(ShowWorkshop);
            if (shopCloseButton != null) shopCloseButton.onClick.AddListener(ShowWorkshop);
            if (levelsCloseButton != null) levelsCloseButton.onClick.AddListener(ShowWorkshop);
            if (toolsCloseButton != null) toolsCloseButton.onClick.AddListener(ShowWorkshop);
            if (levelsPlayButton != null) levelsPlayButton.onClick.AddListener(OnPlaySelectedLevelClicked);
            if (settingsCloseButton != null) settingsCloseButton.onClick.AddListener(CloseModals);
            if (transitionCloseButton != null) transitionCloseButton.onClick.AddListener(CloseModals);

            if (soundToggleButton != null) soundToggleButton.onClick.AddListener(OnSoundToggleClicked);
            if (vibrationToggleButton != null) vibrationToggleButton.onClick.AddListener(OnVibrationToggleClicked);
            if (loopModeToggleButton != null) loopModeToggleButton.onClick.AddListener(OnLoopModeToggleClicked);
            if (resetProgressButton != null) resetProgressButton.onClick.AddListener(OnResetProgressClicked);
            if (returnHomeButton != null) returnHomeButton.onClick.AddListener(OnReturnHomeClicked);

            if (albumItemButtons != null)
            {
                for (int i = 0; i < albumItemButtons.Length; i++)
                {
                    int idx = i;
                    if (albumItemButtons[i] != null)
                        albumItemButtons[i].onClick.AddListener(() => OnAlbumItemClicked(idx));
                }
            }

            if (shopBuyButtons != null)
            {
                for (int i = 0; i < shopBuyButtons.Length; i++)
                {
                    int idx = i;
                    if (shopBuyButtons[i] != null)
                        shopBuyButtons[i].onClick.AddListener(() => OnShopBuyClicked(idx));
                }
            }

            if (toolCardButtons != null)
            {
                for (int i = 0; i < toolCardButtons.Length; i++)
                {
                    int idx = i;
                    if (toolCardButtons[i] != null)
                        toolCardButtons[i].onClick.AddListener(() => OnToolCardClicked(idx));
                }
            }

            if (levelNodeButtons != null)
            {
                for (int i = 0; i < levelNodeButtons.Length; i++)
                {
                    int idx = i;
                    if (levelNodeButtons[i] != null)
                        levelNodeButtons[i].onClick.AddListener(() => OnLevelNodeClicked(idx));
                }
            }
        }

        private void UnregisterListeners()
        {
            if (startRepairButton != null) startRepairButton.onClick.RemoveAllListeners();
            if (repairPackageButton != null) repairPackageButton.onClick.RemoveAllListeners();
            if (topShopButton != null) topShopButton.onClick.RemoveAllListeners();
            if (topSettingsButton != null) topSettingsButton.onClick.RemoveAllListeners();

            if (navWorkshopButton != null) navWorkshopButton.onClick.RemoveAllListeners();
            if (navAlbumButton != null) navAlbumButton.onClick.RemoveAllListeners();
            if (navLevelsButton != null) navLevelsButton.onClick.RemoveAllListeners();
            if (navToolsButton != null) navToolsButton.onClick.RemoveAllListeners();

            if (albumCloseButton != null) albumCloseButton.onClick.RemoveAllListeners();
            if (shopCloseButton != null) shopCloseButton.onClick.RemoveAllListeners();
            if (levelsCloseButton != null) levelsCloseButton.onClick.RemoveAllListeners();
            if (toolsCloseButton != null) toolsCloseButton.onClick.RemoveAllListeners();
            if (levelsPlayButton != null) levelsPlayButton.onClick.RemoveAllListeners();
            if (settingsCloseButton != null) settingsCloseButton.onClick.RemoveAllListeners();
            if (transitionCloseButton != null) transitionCloseButton.onClick.RemoveAllListeners();

            if (soundToggleButton != null) soundToggleButton.onClick.RemoveAllListeners();
            if (vibrationToggleButton != null) vibrationToggleButton.onClick.RemoveAllListeners();
            if (loopModeToggleButton != null) loopModeToggleButton.onClick.RemoveAllListeners();
            if (resetProgressButton != null) resetProgressButton.onClick.RemoveAllListeners();
            if (returnHomeButton != null) returnHomeButton.onClick.RemoveAllListeners();
        }

        private bool IsAnyTransitionActive()
        {
            if (isTransitioning) return true;
            if (ScreenTransitionManager.Instance != null && ScreenTransitionManager.Instance.IsTransitioning) return true;
            if (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsTransitioning) return true;
            return false;
        }

        private void SwitchSubscreen(GameObject targetScreen, int newTabIndex, ScreenTransitionManager.TransitionType? explicitType = null)
        {
            if (IsAnyTransitionActive() || targetScreen == null) return;
            if (currentActiveScreen == targetScreen && targetScreen.activeSelf) return;

            if (settingsPopup != null) settingsPopup.SetActive(false);
            if (transitionPopup != null) transitionPopup.SetActive(false);

            ScreenTransitionManager.TransitionType type;
            if (explicitType.HasValue)
            {
                type = explicitType.Value;
            }
            else if (activeTabIndex >= 0 && newTabIndex >= 0)
            {
                type = newTabIndex >= activeTabIndex
                    ? ScreenTransitionManager.TransitionType.SlideLeft
                    : ScreenTransitionManager.TransitionType.SlideRight;
            }
            else
            {
                type = ScreenTransitionManager.TransitionType.SlideLeft;
            }

            GameObject fromScreen = currentActiveScreen != null ? currentActiveScreen : workshopMainView;
            currentActiveScreen = targetScreen;
            activeTabIndex = newTabIndex;
            SetActiveTab(newTabIndex);

            ScreenTransitionManager.EnsureInstance().TransitionScreens(fromScreen, targetScreen, type, 0.30f);
        }

        public void ShowWorkshop()
        {
            if (currentActiveScreen == workshopMainView && workshopMainView != null && workshopMainView.activeSelf)
            {
                CloseModals();
                return;
            }
            if (IsAnyTransitionActive()) return;
            if (settingsPopup != null) settingsPopup.SetActive(false);
            if (transitionPopup != null) transitionPopup.SetActive(false);

            GameObject fromScreen = currentActiveScreen;
            currentActiveScreen = workshopMainView;
            activeTabIndex = 0;
            SetActiveTab(0);
            ScreenTransitionManager.EnsureInstance().ReverseLastSlide(fromScreen, workshopMainView, 0.30f);
        }

        public void OpenAlbumSubscreen()
        {
            SwitchSubscreen(albumSubscreen, 1);
        }

        public void OpenShopSubscreen()
        {
            SwitchSubscreen(shopSubscreen, -1, ScreenTransitionManager.TransitionType.SlideLeft);
        }

        public void OpenLevelsSubscreen()
        {
            int current = GameManager.Instance != null ? GameManager.Instance.CurrentLevelIndex : 0;
            OnLevelNodeClicked(current);
            SwitchSubscreen(levelsSubscreen, 2);
        }

        public void OpenToolsSubscreen()
        {
            SwitchSubscreen(toolsSubscreen, 3);
        }

        public void OpenSettingsPopup()
        {
            if (IsAnyTransitionActive()) return;
            if (transitionPopup != null) transitionPopup.SetActive(false);
            if (settingsFeedbackText != null) settingsFeedbackText.text = "";
            if (settingsPopup != null)
            {
                RefreshAllSettingsUI();
                GameObject card = settingsPopup.transform.Find("SettingsCard")?.gameObject;
                ScreenTransitionManager.EnsureInstance()
                    .ShowPopup(settingsPopup, card, ScreenTransitionManager.TransitionType.Zoom, 0.35f);
            }
        }

        public void CloseModals()
        {
            if (IsAnyTransitionActive()) return;
            if (settingsPopup != null && settingsPopup.activeSelf)
            {
                GameObject card = settingsPopup.transform.Find("SettingsCard")?.gameObject;
                ScreenTransitionManager.EnsureInstance().HidePopup(settingsPopup, card, 0.22f);
            }
            if (transitionPopup != null && transitionPopup.activeSelf)
            {
                GameObject card = transitionPopup.transform.Find("Card")?.gameObject;
                ScreenTransitionManager.EnsureInstance().HidePopup(transitionPopup, card, 0.20f);
            }
        }

        private void SetActiveTab(int index)
        {
            SetTabVisual(navWorkshopBg, navWorkshopIcon, navWorkshopLabel, navWorkshopActiveIcon, navWorkshopInactiveIcon, index == 0);
            SetTabVisual(navAlbumBg, navAlbumIcon, navAlbumLabel, navAlbumActiveIcon, navAlbumInactiveIcon, index == 1);
            SetTabVisual(navLevelsBg, navLevelsIcon, navLevelsLabel, navLevelsActiveIcon, navLevelsInactiveIcon, index == 2);
            SetTabVisual(navToolsBg, navToolsIcon, navToolsLabel, navToolsActiveIcon, navToolsInactiveIcon, index == 3);
        }

        private void SetTabVisual(Image bg, Image icon, TextMeshProUGUI label, Sprite activeIcon, Sprite inactiveIcon, bool active)
        {
            if (bg != null)
            {
                if (navTabActiveSprite != null && navTabInactiveSprite != null)
                {
                    bg.sprite = active ? navTabActiveSprite : navTabInactiveSprite;
                    bg.color = Color.white;
                }
                else
                {
                    bg.color = active ? ActiveTabBg : InactiveTabBg;
                }
            }

            if (icon != null)
            {
                Sprite targetIcon = active ? activeIcon : inactiveIcon;
                if (targetIcon != null) icon.sprite = targetIcon;
            }

            if (label != null)
            {
                label.color = active ? ActiveTabText : InactiveTabText;
                Shadow shadow = label.GetComponent<Shadow>();
                if (shadow != null) shadow.enabled = !active;
            }
        }

        private string GetTargetRepairSceneName()
        {
            if (GameManager.Instance != null)
            {
                if (GameManager.Instance.CurrentLevelIndex == 1 &&
                    !string.IsNullOrEmpty(clockSceneName) && Application.CanStreamedLevelBeLoaded(clockSceneName))
                {
                    return clockSceneName;
                }
                if (GameManager.Instance.CurrentLevelIndex == 2 &&
                    !string.IsNullOrEmpty(radioSceneName) && Application.CanStreamedLevelBeLoaded(radioSceneName))
                {
                    return radioSceneName;
                }
                if (GameManager.Instance.CurrentLevelIndex == 3 &&
                    !string.IsNullOrEmpty(cameraSceneName) && Application.CanStreamedLevelBeLoaded(cameraSceneName))
                {
                    return cameraSceneName;
                }
            }
            return reassembleSceneName;
        }

        public void OnStartRepairClicked()
        {
            if (IsAnyTransitionActive()) return;
            if (settingsPopup != null) settingsPopup.SetActive(false);
            if (transitionPopup != null) transitionPopup.SetActive(false);
            string targetScene = GetTargetRepairSceneName();
            if (!string.IsNullOrEmpty(targetScene) &&
                Application.CanStreamedLevelBeLoaded(targetScene))
            {
                isTransitioning = true;
                SceneTransitionManager.EnsureInstance(transitionGearSprite)
                    .TransitionToScene(targetScene, SceneTransitionManager.SceneTransitionMode.ZoomIn, transitionGearSprite);
                return;
            }
            StartCoroutine(StartRepairTransitionRoutine());
        }

        private IEnumerator StartRepairTransitionRoutine()
        {
            isTransitioning = true;

            if (screenFadeGroup != null)
            {
                screenFadeGroup.blocksRaycasts = true;
                float t = 0f;
                while (t < fadeDuration)
                {
                    t += Time.unscaledDeltaTime;
                    screenFadeGroup.alpha = Mathf.Clamp01(t / fadeDuration);
                    yield return null;
                }
            }

            string targetScene = GetTargetRepairSceneName();
            if (!string.IsNullOrEmpty(targetScene) &&
                Application.CanStreamedLevelBeLoaded(targetScene))
            {
                SceneManager.LoadScene(targetScene);
                yield break;
            }

            if (screenFadeGroup != null)
            {
                float t = 0f;
                while (t < fadeDuration)
                {
                    t += Time.unscaledDeltaTime;
                    screenFadeGroup.alpha = 1f - Mathf.Clamp01(t / fadeDuration);
                    yield return null;
                }
                screenFadeGroup.alpha = 0f;
                screenFadeGroup.blocksRaycasts = false;
            }

            if (transitionPopup != null)
            {
                if (transitionMessageText != null)
                {
                    string modeLabel = (GameManager.Instance != null && GameManager.Instance.IsLoopMode)
                        ? "Loop All Levels (1 -> 6 -> 1)"
                        : "Level-Wise (Sequential)";
                    transitionMessageText.text =
                        "Ready for the next repair phase!\n\n" +
                        "Active Mode: " + modeLabel + "\n" +
                        "Create 'ReassembleScene' and add it to Build Settings to load automatically.";
                }
                transitionPopup.SetActive(true);
            }

            isTransitioning = false;
        }

        public void OnParcelClicked()
        {
            if (customerImage != null && customerHappySprite != null)
                customerImage.sprite = customerHappySprite;

            if (customerAnimator != null)
                customerAnimator.SetTrigger("Happy");

            if (parcelAnimator != null)
                parcelAnimator.SetTrigger("Clicked");

            if (parcelHintBanner != null)
                parcelHintBanner.SetActive(false);
        }

        private void OnAlbumItemClicked(int index)
        {
            if (albumStatusText != null && index >= 0 && index < AlbumItemNames.Length)
                albumStatusText.text = AlbumItemNames[index];
        }

        private void OnShopBuyClicked(int index)
        {
            if (index < 0 || index >= shopItemCosts.Length) return;
            if (purchasedShopItems[index])
            {
                if (shopStatusText != null) shopStatusText.text = "Already owned and equipped!";
                return;
            }

            int cost = shopItemCosts[index];
            if (GameManager.Instance != null && GameManager.Instance.TrySpendMoney(cost))
            {
                purchasedShopItems[index] = true;
                if (shopBuyLabels != null && index < shopBuyLabels.Length && shopBuyLabels[index] != null)
                    shopBuyLabels[index].text = "Owned";
                if (shopStatusText != null)
                    shopStatusText.text = "Purchased upgrade for $" + cost + "!";
            }
            else
            {
                int current = GameManager.Instance != null ? GameManager.Instance.CurrentMoney : 0;
                int needed = Mathf.Max(0, cost - current);
                if (shopStatusText != null)
                    shopStatusText.text = "Need $" + needed + " more! Complete repairs to earn cash.";
            }
        }

        private void OnToolCardClicked(int index)
        {
            if (toolsStatusText != null && index >= 0 && index < ToolDescriptions.Length)
                toolsStatusText.text = ToolDescriptions[index];
        }

        private void OnLevelNodeClicked(int index)
        {
            if (index < 0 || index >= LevelTitles.Length) return;
            selectedLevelIndex = index;

            int current = GameManager.Instance != null ? GameManager.Instance.CurrentLevelIndex : 0;
            int highest = GameManager.Instance != null ? GameManager.Instance.HighestUnlockedLevel : 0;
            bool isLoop = GameManager.Instance != null && GameManager.Instance.IsLoopMode;
            bool isUnlocked = index <= highest;

            if (levelsRibbonText != null)
                levelsRibbonText.text = $"Current: Level {current + 1} / 6  ({(isLoop ? "Loop" : "Level-Wise")})";

            if (levelsDetailTitle != null)
                levelsDetailTitle.text = LevelTitles[index];

            if (levelsRewardEffect != null)
            {
                levelsRewardEffect.SetTextAndPunch("+$" + LevelRewards[index]);
            }
            else if (levelsRewardText != null)
            {
                levelsRewardText.text = "+$" + LevelRewards[index];
            }

            if (levelsDetailIcon != null && levelItemSprites != null && index < levelItemSprites.Length)
                levelsDetailIcon.sprite = levelItemSprites[index];

            if (levelsDetailDesc != null)
            {
                if (index == current)
                    levelsDetailDesc.text = $"Current Level • Reward: ${LevelRewards[index]} — Ready to repair!";
                else if (isUnlocked)
                    levelsDetailDesc.text = $"Unlocked • Reward: ${LevelRewards[index]} — Tap Play to replay!";
                else
                    levelsDetailDesc.text = $"Locked • Complete Level {index} to unlock (Reward: ${LevelRewards[index]}).";
            }

            if (levelsPlayButton != null)
                levelsPlayButton.gameObject.SetActive(isUnlocked);

            if (levelsStatusText != null)
                levelsStatusText.text = isUnlocked ? "Tap Play to enter the repair table!" : "Keep repairing to unlock more levels!";
        }

        private void OnPlaySelectedLevelClicked()
        {
            GameManager.Instance?.SelectLevel(selectedLevelIndex);
            ShowWorkshop();
        }

        private void OnSoundToggleClicked() => GameManager.Instance?.ToggleSound();
        private void OnVibrationToggleClicked() => GameManager.Instance?.ToggleVibration();
        private void OnLoopModeToggleClicked() => GameManager.Instance?.ToggleLoopMode();

        private void OnResetProgressClicked()
        {
            GameManager.Instance?.ResetProgress();
            if (settingsFeedbackText != null)
                settingsFeedbackText.text = "Progress reset to defaults ($12, Level-Wise).";
        }

        private void OnReturnHomeClicked()
        {
            if (IsAnyTransitionActive()) return;
            if (settingsPopup != null) settingsPopup.SetActive(false);
            if (transitionPopup != null) transitionPopup.SetActive(false);
            if (Application.CanStreamedLevelBeLoaded(homeSceneName))
            {
                isTransitioning = true;
                SceneTransitionManager.EnsureInstance(transitionGearSprite)
                    .TransitionToScene(homeSceneName, SceneTransitionManager.SceneTransitionMode.SlideRight, transitionGearSprite);
            }
        }

        private void HandleProgressReset()
        {
            for (int i = 0; i < purchasedShopItems.Length; i++)
            {
                purchasedShopItems[i] = false;
                if (shopBuyLabels != null && i < shopBuyLabels.Length && shopBuyLabels[i] != null)
                    shopBuyLabels[i].text = "$" + shopItemCosts[i];
            }
            if (shopStatusText != null) shopStatusText.text = "Earn cash from repairs to upgrade tools!";
            RefreshAllSettingsUI();
        }

        private void RefreshAllSettingsUI()
        {
            if (GameManager.Instance == null) return;
            UpdateSoundUI(GameManager.Instance.IsSoundEnabled);
            UpdateVibrationUI(GameManager.Instance.IsVibrationEnabled);
            UpdateLoopModeUI(GameManager.Instance.IsLoopMode);
        }

        private void UpdateSoundUI(bool enabled)
        {
            if (soundStatusText != null)
                soundStatusText.text = enabled ? "Sound: ON" : "Sound: OFF";
            if (soundToggleImage != null)
                soundToggleImage.sprite = enabled ? toggleOnSprite : toggleOffSprite;
        }

        private void UpdateVibrationUI(bool enabled)
        {
            if (vibrationStatusText != null)
                vibrationStatusText.text = enabled ? "Vibration: ON" : "Vibration: OFF";
            if (vibrationToggleImage != null)
                vibrationToggleImage.sprite = enabled ? toggleOnSprite : toggleOffSprite;
        }

        private void UpdateLoopModeUI(bool loopEnabled)
        {
            if (loopModeStatusText != null)
                loopModeStatusText.text = loopEnabled ? "Mode: Loop All Levels" : "Mode: Level-Wise";
            if (loopModeDescText != null)
                loopModeDescText.text = loopEnabled
                    ? "Continuously loops through all 6 levels (1 -> 6 -> 1)."
                    : "Plays levels sequentially in order (1 -> 2 -> ... -> 6).";
            if (loopModeToggleImage != null)
                loopModeToggleImage.sprite = loopEnabled ? toggleOnSprite : toggleOffSprite;
        }

        private static void ApplyHeaderIcon(GameObject subscreen, string resourcePath)
        {
            if (subscreen == null) return;

            Transform bgTf = subscreen.transform.Find("HeaderIconBg");
            if (bgTf == null) return;

            if (bgTf is RectTransform bgRt)
            {
                bgRt.anchorMin = new Vector2(0.145f, 0.848f);
                bgRt.anchorMax = new Vector2(0.265f, 0.942f);
                bgRt.offsetMin = Vector2.zero;
                bgRt.offsetMax = Vector2.zero;
            }

            Image bgImg = bgTf.GetComponent<Image>();
            if (bgImg != null) bgImg.enabled = false;

            Transform titleTf = subscreen.transform.Find("TitleText");
            if (titleTf is RectTransform titleRt)
            {
                titleRt.anchorMin = new Vector2(0.285f, 0.848f);
                titleRt.anchorMax = new Vector2(0.85f, 0.942f);
                titleRt.offsetMin = Vector2.zero;
                titleRt.offsetMax = Vector2.zero;
                TextMeshProUGUI titleTmp = titleTf.GetComponent<TextMeshProUGUI>();
                if (titleTmp != null) titleTmp.alignment = TextAlignmentOptions.MidlineLeft;
            }

            Transform iconTf = bgTf.Find("HeaderIcon");
            if (iconTf == null) return;

            Sprite sp = Resources.Load<Sprite>(resourcePath);
            if (sp == null)
            {
                Texture2D tex = Resources.Load<Texture2D>(resourcePath);
                if (tex != null)
                    sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            }

            Image iconImg = iconTf.GetComponent<Image>();
            if (iconImg != null && sp != null)
            {
                iconImg.sprite = sp;
                iconImg.color = Color.white;
                iconImg.preserveAspect = true;
            }

            if (iconTf is RectTransform iconRt)
            {
                iconRt.anchorMin = Vector2.zero;
                iconRt.anchorMax = Vector2.one;
                iconRt.offsetMin = Vector2.zero;
                iconRt.offsetMax = Vector2.zero;
            }
        }

        private void FixLevelPlayButtonAndTopBar()
        {
            if (levelsDetailIcon != null && levelsDetailIcon.transform is RectTransform iconRt)
            {
                iconRt.anchorMin = new Vector2(0.055f, 0.20f);
                iconRt.anchorMax = new Vector2(0.190f, 0.86f);
                iconRt.offsetMin = Vector2.zero;
                iconRt.offsetMax = Vector2.zero;
                levelsDetailIcon.preserveAspect = true;
            }

            if (levelsDetailTitle != null && levelsDetailTitle.transform is RectTransform dtRt)
            {
                dtRt.anchorMin = new Vector2(0.21f, 0.50f);
                dtRt.anchorMax = new Vector2(0.70f, 0.90f);
                dtRt.offsetMin = Vector2.zero;
                dtRt.offsetMax = Vector2.zero;
            }

            if (levelsDetailDesc != null && levelsDetailDesc.transform is RectTransform ddRt)
            {
                ddRt.anchorMin = new Vector2(0.21f, 0.14f);
                ddRt.anchorMax = new Vector2(0.70f, 0.50f);
                ddRt.offsetMin = Vector2.zero;
                ddRt.offsetMax = Vector2.zero;
            }

            if (levelsPlayButton != null && levelsPlayButton.transform is RectTransform playRt)
            {
                playRt.anchorMin = new Vector2(0.72f, 0.15f);
                playRt.anchorMax = new Vector2(0.93f, 0.56f);
                playRt.offsetMin = Vector2.zero;
                playRt.offsetMax = Vector2.zero;

                if (levelsPlayButton.transform.parent != null)
                {
                    Transform rewardTf = levelsPlayButton.transform.parent.Find("DetailRewardText");
                    if (rewardTf is RectTransform rewardRt)
                    {
                        rewardRt.anchorMin = new Vector2(0.72f, 0.60f);
                        rewardRt.anchorMax = new Vector2(0.93f, 0.94f);
                        rewardRt.offsetMin = Vector2.zero;
                        rewardRt.offsetMax = Vector2.zero;
                    }
                }
            }

            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            Transform topBarTf = canvas.transform.Find("TopBar");
            if (topBarTf != null)
            {
                Transform gameLogoTf = topBarTf.Find("GameLogo");
                if (gameLogoTf is RectTransform logoRt)
                {
                    logoRt.anchorMin = new Vector2(0.29f, 0.08f);
                    logoRt.anchorMax = new Vector2(0.71f, 0.98f);
                    logoRt.offsetMin = Vector2.zero;
                    logoRt.offsetMax = Vector2.zero;
                }
            }
        }
    }
}
