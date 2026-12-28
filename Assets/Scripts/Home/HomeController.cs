using System.Collections;
using CrazyRepair.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrazyRepair.Home
{
    /// <summary>
    /// Controls the Startup Home Page (HomeScene.unity): Level Mode, Endless Mode, and Settings.
    /// </summary>
    public class HomeController : MonoBehaviour
    {
        [Header("Scene Navigation")]
        [SerializeField] private string workshopSceneName = "WorkshopScene";
        [SerializeField] private Sprite transitionGearSprite;

        [Header("Home Buttons")]
        [SerializeField] private Button levelModeButton;
        [SerializeField] private Button endlessModeButton;
        [SerializeField] private Button settingsCardButton;
        [SerializeField] private Button topSettingsButton;
        [SerializeField] private Button topShopButton;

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
        [SerializeField] private Button loopModeToggleButton;
        [SerializeField] private Image loopModeToggleImage;
        [SerializeField] private TextMeshProUGUI loopModeStatusText;
        [SerializeField] private TextMeshProUGUI loopModeDescText;
        [SerializeField] private Button resetProgressButton;
        [SerializeField] private TextMeshProUGUI settingsFeedbackText;
        [SerializeField] private Sprite toggleOnSprite;
        [SerializeField] private Sprite toggleOffSprite;

        private bool isTransitioning;

        private void Awake()
        {
            RegisterListeners();
            AlignTopBarAndLogo();
            if (settingsPopup != null) settingsPopup.SetActive(false);
            SceneTransitionManager.EnsureInstance(transitionGearSprite);
            ScreenTransitionManager.EnsureInstance();
        }

        private void AlignTopBarAndLogo()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            Transform bgTf = canvas.transform.Find("Background");
            if (bgTf is RectTransform bgRt)
            {
                bgRt.anchorMin = Vector2.zero;
                bgRt.anchorMax = Vector2.one;
                bgRt.offsetMin = new Vector2(-4f, -4f);
                bgRt.offsetMax = new Vector2(4f, 4f);
                Image bgImg = bgTf.GetComponent<Image>();
                if (bgImg != null) bgImg.preserveAspect = false;
            }

            Transform topBarTf = canvas.transform.Find("TopBar");
            if (topBarTf is RectTransform topBarRt)
            {
                topBarRt.anchorMin = new Vector2(0f, 0.78f);
                topBarRt.anchorMax = new Vector2(1f, 1f);
                topBarRt.offsetMin = Vector2.zero;
                topBarRt.offsetMax = Vector2.zero;

                Transform moneyTf = topBarTf.Find("MoneyDisplay");
                if (moneyTf != null)
                    moneyTf.gameObject.SetActive(false);

                Transform plusTf = topBarTf.Find("MoneyPlusButton");
                if (plusTf != null)
                    plusTf.gameObject.SetActive(false);

                Transform homeLogoTf = topBarTf.Find("HomeLogo");
                if (homeLogoTf is RectTransform logoRt)
                {
                    logoRt.anchorMin = new Vector2(0.28f, 0.38f);
                    logoRt.anchorMax = new Vector2(0.72f, 1f);
                    logoRt.offsetMin = Vector2.zero;
                    logoRt.offsetMax = Vector2.zero;
                }
            }

            // Restore full card width (0.395..0.970) and prevent vertical stretching / title wrapping on tall phones
            RectTransform[] cardRts =
            {
                levelModeButton != null ? levelModeButton.GetComponent<RectTransform>() : null,
                endlessModeButton != null ? endlessModeButton.GetComponent<RectTransform>() : null,
                settingsCardButton != null ? settingsCardButton.GetComponent<RectTransform>() : null
            };

            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : (9f / 16f);
            float heightScale = Mathf.Clamp(aspect / (9f / 16f), 0.78f, 1f);
            float[] midYs = { 0.6625f, 0.5025f, 0.3425f };
            float halfH = 0.0675f * heightScale;

            for (int i = 0; i < cardRts.Length; i++)
            {
                if (cardRts[i] == null) continue;
                cardRts[i].anchorMin = new Vector2(0.395f, midYs[i] - halfH);
                cardRts[i].anchorMax = new Vector2(0.970f, midYs[i] + halfH);
                cardRts[i].offsetMin = Vector2.zero;
                cardRts[i].offsetMax = Vector2.zero;

                Transform titleTf = cardRts[i].Find("TextGroup/Title");
                TextMeshProUGUI titleTmp = titleTf != null ? titleTf.GetComponent<TextMeshProUGUI>() : null;
                if (titleTmp != null)
                {
                    titleTmp.textWrappingMode = TextWrappingModes.NoWrap;
                    titleTmp.enableAutoSizing = true;
                    titleTmp.fontSizeMin = 22f;
                    titleTmp.fontSizeMax = 39f;
                }

                Transform subTf = cardRts[i].Find("TextGroup/Subtitle");
                TextMeshProUGUI subTmp = subTf != null ? subTf.GetComponent<TextMeshProUGUI>() : null;
                if (subTmp != null)
                {
                    subTmp.enableAutoSizing = true;
                    subTmp.fontSizeMin = 15f;
                    subTmp.fontSizeMax = 23f;
                }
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
                RefreshSettingsUI();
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
            }
        }

        private void RegisterListeners()
        {
            if (levelModeButton != null) levelModeButton.onClick.AddListener(OnLevelModeClicked);
            if (endlessModeButton != null) endlessModeButton.onClick.AddListener(OnEndlessModeClicked);
            if (settingsCardButton != null) settingsCardButton.onClick.AddListener(OpenSettings);
            if (topSettingsButton != null) topSettingsButton.onClick.AddListener(OpenSettings);
            if (topShopButton != null) topShopButton.onClick.AddListener(OnLevelModeClicked);

            if (settingsCloseButton != null) settingsCloseButton.onClick.AddListener(CloseSettings);
            if (soundToggleButton != null) soundToggleButton.onClick.AddListener(() => GameManager.Instance?.ToggleSound());
            if (vibrationToggleButton != null) vibrationToggleButton.onClick.AddListener(() => GameManager.Instance?.ToggleVibration());
            if (loopModeToggleButton != null) loopModeToggleButton.onClick.AddListener(() => GameManager.Instance?.ToggleLoopMode());
            if (resetProgressButton != null) resetProgressButton.onClick.AddListener(OnResetProgressClicked);
        }

        private void UnregisterListeners()
        {
            if (levelModeButton != null) levelModeButton.onClick.RemoveAllListeners();
            if (endlessModeButton != null) endlessModeButton.onClick.RemoveAllListeners();
            if (settingsCardButton != null) settingsCardButton.onClick.RemoveAllListeners();
            if (topSettingsButton != null) topSettingsButton.onClick.RemoveAllListeners();
            if (topShopButton != null) topShopButton.onClick.RemoveAllListeners();

            if (settingsCloseButton != null) settingsCloseButton.onClick.RemoveAllListeners();
            if (soundToggleButton != null) soundToggleButton.onClick.RemoveAllListeners();
            if (vibrationToggleButton != null) vibrationToggleButton.onClick.RemoveAllListeners();
            if (loopModeToggleButton != null) loopModeToggleButton.onClick.RemoveAllListeners();
            if (resetProgressButton != null) resetProgressButton.onClick.RemoveAllListeners();
        }

        public void OnLevelModeClicked()
        {
            if (IsAnyTransitionActive()) return;
            RepairAudioManager.EnsureInstance().PlayButtonClick();
            isTransitioning = true;
            GameManager.Instance?.SetLoopMode(false);
            SceneTransitionManager.EnsureInstance(transitionGearSprite)
                .TransitionToScene(workshopSceneName, SceneTransitionManager.SceneTransitionMode.SlideLeft, transitionGearSprite);
        }

        public void OnEndlessModeClicked()
        {
            if (IsAnyTransitionActive()) return;
            RepairAudioManager.EnsureInstance().PlayButtonClick();
            isTransitioning = true;
            GameManager.Instance?.SetLoopMode(true);
            SceneTransitionManager.EnsureInstance(transitionGearSprite)
                .TransitionToScene(workshopSceneName, SceneTransitionManager.SceneTransitionMode.SlideLeft, transitionGearSprite);
        }

        public void OpenSettings()
        {
            if (IsAnyTransitionActive()) return;
            RepairAudioManager.EnsureInstance().PlayButtonClick();
            if (settingsFeedbackText != null) settingsFeedbackText.text = "";
            if (settingsPopup != null)
            {
                RefreshSettingsUI();
                GameObject card = settingsCard != null ? settingsCard : settingsPopup.transform.Find("SettingsCard")?.gameObject;
                ScreenTransitionManager.EnsureInstance()
                    .ShowPopup(settingsPopup, card, ScreenTransitionManager.TransitionType.Zoom, 0.35f);
            }
        }

        public void CloseSettings()
        {
            if (IsAnyTransitionActive()) return;
            if (settingsPopup != null && settingsPopup.activeSelf)
            {
                GameObject card = settingsCard != null ? settingsCard : settingsPopup.transform.Find("SettingsCard")?.gameObject;
                ScreenTransitionManager.EnsureInstance().HidePopup(settingsPopup, card, 0.22f);
            }
        }

        private bool IsAnyTransitionActive()
        {
            if (isTransitioning) return true;
            if (ScreenTransitionManager.Instance != null && ScreenTransitionManager.Instance.IsTransitioning) return true;
            if (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsTransitioning) return true;
            return false;
        }

        private void OnResetProgressClicked()
        {
            GameManager.Instance?.ResetProgress();
            if (settingsFeedbackText != null)
                settingsFeedbackText.text = "Progress reset to defaults ($12, Level-Wise).";
        }

        // Transition handled seamlessly by SceneTransitionManager (zero black blink)

        private void RefreshSettingsUI()
        {
            if (GameManager.Instance == null) return;
            UpdateSoundUI(GameManager.Instance.IsSoundEnabled);
            UpdateVibrationUI(GameManager.Instance.IsVibrationEnabled);
            UpdateLoopModeUI(GameManager.Instance.IsLoopMode);
        }

        private void UpdateSoundUI(bool enabled)
        {
            if (soundStatusText != null) soundStatusText.text = enabled ? "Sound: ON" : "Sound: OFF";
            if (soundToggleImage != null) soundToggleImage.sprite = enabled ? toggleOnSprite : toggleOffSprite;
        }

        private void UpdateVibrationUI(bool enabled)
        {
            if (vibrationStatusText != null) vibrationStatusText.text = enabled ? "Vibration: ON" : "Vibration: OFF";
            if (vibrationToggleImage != null) vibrationToggleImage.sprite = enabled ? toggleOnSprite : toggleOffSprite;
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
    }
}
