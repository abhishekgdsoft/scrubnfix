using CrazyRepair.Clock;
using CrazyRepair.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrazyRepair.CameraLevel
{
    /// <summary>
    /// Level 4 Camera HUD controller:
    /// Strictly two bottom tool buttons (Screwdriver & Sponge), round Aether Flash button
    /// with cooldown readout, Hint button, Pause menu, top bar (< Back & $), and Level Complete UI.
    /// </summary>
    public class CameraUIManager : MonoBehaviour
    {
        [Header("Navigation")]
        [SerializeField] private Button backButton;
        [SerializeField] private string workshopSceneName = "WorkshopScene";
        [SerializeField] private string homeSceneName = "HomeScene";

        [Header("Two Tool Buttons")]
        [SerializeField] private Button screwdriverButton;
        [SerializeField] private Button spongeButton;
        [SerializeField] private Image screwdriverBg;
        [SerializeField] private Image spongeBg;

        [Header("Aether Flash & Helpers")]
        [SerializeField] private Button flashButton;
        [SerializeField] private Image flashCooldownFill;
        [SerializeField] private TextMeshProUGUI flashCooldownText;
        [SerializeField] private Button hintButton;
        [SerializeField] private Button pauseButton;
        [SerializeField] private GameObject pausePopup;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button pauseHomeButton;

        [Header("HUD")]
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private TextMeshProUGUI stepSummaryText;
        [SerializeField] private TextMeshProUGUI moneyText;
        [SerializeField] private Slider progressBar;
        [SerializeField] private CameraLevelCompleteUI completeUI;

        [Header("Tool GameObjects")]
        [SerializeField] private GameObject screwdriverObject;
        [SerializeField] private GameObject spongeObject;
        [SerializeField] private HandInputController handInput;

        private int heldTool = -1;
        public int HeldToolIndex => heldTool;
        public Button FlashButton => flashButton;
        public Image FlashCooldownFill => flashCooldownFill;
        public TextMeshProUGUI FlashCooldownText => flashCooldownText;
        public event System.Action OnHintRequested;

        public void Configure(
            Button backBtn, Button sdBtn, Button spBtn, Image sdBg, Image spBg,
            Button flBtn, Image flFill, TextMeshProUGUI flTxt,
            Button hntBtn, Button pBtn, GameObject pPopup, Button resBtn, Button pHomeBtn,
            TextMeshProUGUI status, TextMeshProUGUI stepTxt, TextMeshProUGUI cashTxt, Slider progress,
            CameraLevelCompleteUI lvlComplete, GameObject sdGo, GameObject spGo, HandInputController hand)
        {
            backButton = backBtn;
            screwdriverButton = sdBtn;
            spongeButton = spBtn;
            screwdriverBg = sdBg;
            spongeBg = spBg;
            flashButton = flBtn;
            flashCooldownFill = flFill;
            flashCooldownText = flTxt;
            hintButton = hntBtn;
            pauseButton = pBtn;
            pausePopup = pPopup;
            resumeButton = resBtn;
            pauseHomeButton = pHomeBtn;
            statusText = status;
            stepSummaryText = stepTxt;
            moneyText = cashTxt;
            progressBar = progress;
            completeUI = lvlComplete;
            screwdriverObject = sdGo;
            spongeObject = spGo;
            handInput = hand;
        }

        private void Awake()
        {
            if (backButton != null)
            {
                backButton.onClick.RemoveListener(OnBackClicked);
                backButton.onClick.AddListener(OnBackClicked);
            }
            if (screwdriverButton != null) screwdriverButton.onClick.AddListener(() => ToggleTool(0));
            if (spongeButton != null) spongeButton.onClick.AddListener(() => ToggleTool(1));
            if (hintButton != null) hintButton.onClick.AddListener(() => OnHintRequested?.Invoke());
            if (pauseButton != null) pauseButton.onClick.AddListener(TogglePause);
            if (resumeButton != null) resumeButton.onClick.AddListener(() => SetPaused(false));
            if (pauseHomeButton != null) pauseHomeButton.onClick.AddListener(OnBackClicked);
            if (pausePopup != null) pausePopup.SetActive(false);
            RefreshMoney();
        }

        private void Start()
        {
            ToggleTool(-1);
            RefreshMoney();
        }

        public void RefreshMoney()
        {
            if (moneyText != null && GameManager.Instance != null)
                moneyText.text = $"${GameManager.Instance.CurrentMoney}";
        }

        public void OnBackClicked()
        {
            Time.timeScale = 1f;
            if (SceneTransitionManager.Instance != null && Application.CanStreamedLevelBeLoaded(workshopSceneName))
            {
                SceneTransitionManager.Instance.TransitionToScene(workshopSceneName, SceneTransitionManager.SceneTransitionMode.ZoomOut);
                return;
            }
            if (Application.CanStreamedLevelBeLoaded(workshopSceneName))
                SceneManager.LoadScene(workshopSceneName);
            else if (Application.CanStreamedLevelBeLoaded(homeSceneName))
                SceneManager.LoadScene(homeSceneName);
        }

        public void TogglePause()
        {
            bool next = pausePopup == null || !pausePopup.activeSelf;
            SetPaused(next);
        }

        public void SetPaused(bool paused)
        {
            if (pausePopup != null)
            {
                pausePopup.SetActive(paused);
                if (paused) pausePopup.transform.SetAsLastSibling();
            }
            Time.timeScale = paused ? 0f : 1f;
        }

        public void ToggleTool(int index)
        {
            heldTool = (heldTool == index) ? -1 : index;
            bool sdActive = heldTool == 0;
            bool spActive = heldTool == 1;

            if (screwdriverObject != null) screwdriverObject.SetActive(sdActive);
            if (spongeObject != null) spongeObject.SetActive(spActive);
            if (handInput != null)
            {
                handInput.IsToolHeld = heldTool != -1;
                if (heldTool == -1) handInput.IsToolBusy = false;
            }
            if (screwdriverBg != null) screwdriverBg.color = sdActive ? new Color(1f, 0.85f, 0.35f) : Color.white;
            if (spongeBg != null) spongeBg.color = spActive ? new Color(1f, 0.85f, 0.35f) : Color.white;
            if (Application.isPlaying)
            {
                try { RepairAudioManager.EnsureInstance().PlayButtonClick(); } catch { }
            }
        }

        public void DeselectAllTools() => ToggleTool(-1);

        public void SetStatus(string msg)
        {
            if (statusText == null) return;
            statusText.text = msg;
            if (!statusText.enableAutoSizing)
            {
                statusText.enableAutoSizing = true;
                statusText.fontSizeMin = 20f;
                statusText.fontSizeMax = 28f;
                statusText.fontStyle = FontStyles.Bold;
            }
        }

        public void SetStepLabel(string msg)
        {
            if (stepSummaryText != null) stepSummaryText.text = msg;
        }

        public void SetProgress(float value01, string label = null)
        {
            if (progressBar != null) progressBar.value = Mathf.Clamp01(value01);
            if (!string.IsNullOrEmpty(label)) SetStatus(label);
        }

        public void ShowLevelComplete(int stars, int reward, float elapsedSeconds)
        {
            Time.timeScale = 1f;
            if (completeUI == null) completeUI = GetComponent<CameraLevelCompleteUI>();
            if (completeUI == null) completeUI = FindFirstObjectByType<CameraLevelCompleteUI>(FindObjectsInactive.Include);
            RefreshMoney();

            GameObject dock = GameObject.Find("BottomToolDock");
            if (dock != null) dock.SetActive(false);
            if (flashButton != null) flashButton.gameObject.SetActive(false);
            if (hintButton != null) hintButton.gameObject.SetActive(false);
            if (statusText != null && statusText.transform.parent != null)
                statusText.transform.parent.gameObject.SetActive(false);

            TMP_FontAsset font = statusText != null ? statusText.font : null;
            if (completeUI != null)
            {
                completeUI.Show(
                    stars, reward, elapsedSeconds, font,
                    () =>
                    {
                        if (GameManager.Instance != null) GameManager.Instance.UnlockAndAdvanceNextLevel(6);
                        if (Application.CanStreamedLevelBeLoaded(workshopSceneName))
                            SceneManager.LoadScene(workshopSceneName);
                        else if (Application.CanStreamedLevelBeLoaded(homeSceneName))
                            SceneManager.LoadScene(homeSceneName);
                    },
                    () =>
                    {
                        if (Application.CanStreamedLevelBeLoaded(homeSceneName))
                            SceneManager.LoadScene(homeSceneName);
                    },
                    () => SceneManager.LoadScene(SceneManager.GetActiveScene().name));
            }
            try { RepairAudioManager.EnsureInstance().PlayVictoryFanfare(); } catch { }
        }
    }
}
