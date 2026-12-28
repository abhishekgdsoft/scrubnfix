using CrazyRepair.Clock;
using CrazyRepair.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrazyRepair.Radio
{
    /// <summary>
    /// Level 3 Retro Radio UI controller:
    /// Strictly two bottom tool buttons (Screwdriver & Sponge), working Back button,
    /// progress bar, status banner, and Level Complete popup.
    /// </summary>
    public class RadioUIManager : MonoBehaviour
    {
        [Header("Navigation")]
        [SerializeField] private Button backButton;
        [SerializeField] private string workshopSceneName = "WorkshopScene";
        [SerializeField] private string homeSceneName = "HomeScene";
        [SerializeField] private string nextSceneName = "ClockGameScene";

        [Header("Two Tool Buttons")]
        [SerializeField] private Button screwdriverButton;
        [SerializeField] private Button spongeButton;
        [SerializeField] private Image screwdriverBg;
        [SerializeField] private Image spongeBg;

        [Header("HUD")]
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private Slider progressBar;

        [Header("Complete Popup")]
        [SerializeField] private GameObject completePopup;
        [SerializeField] private RadioLevelCompleteUI builtCompleteUI;
        [SerializeField] private TextMeshProUGUI starsText;
        [SerializeField] private Button replayButton;
        [SerializeField] private Button homeButton;
        [SerializeField] private Button nextLevelButton;

        [Header("Tool Controllers")]
        [SerializeField] private ScrewdriverTool screwdriverTool;
        [SerializeField] private SpongeTool spongeTool;
        [SerializeField] private HandInputController handInput;

        private int heldTool = -1;
        public int HeldToolIndex => heldTool;

        public void Configure(
            Button backBtn,
            Button sdBtn, Button spBtn,
            Image sdBg, Image spBg,
            TextMeshProUGUI status, Slider progress,
            GameObject popup, TextMeshProUGUI starsLbl,
            Button replayBtn, Button homeBtn, Button nextBtn,
            ScrewdriverTool sdTool, SpongeTool spTool,
            HandInputController hand)
        {
            backButton = backBtn;
            screwdriverButton = sdBtn;
            spongeButton = spBtn;
            screwdriverBg = sdBg;
            spongeBg = spBg;
            statusText = status;
            progressBar = progress;
            completePopup = popup;
            starsText = starsLbl;
            replayButton = replayBtn;
            homeButton = homeBtn;
            nextLevelButton = nextBtn;
            screwdriverTool = sdTool;
            spongeTool = spTool;
            handInput = hand;
        }

        private void Awake()
        {
            if (backButton == null)
            {
                GameObject bg = GameObject.Find("BackButton");
                if (bg != null) backButton = bg.GetComponent<Button>();
            }
            if (backButton != null)
            {
                backButton.onClick.RemoveListener(OnBackClicked);
                backButton.onClick.AddListener(OnBackClicked);
            }
            if (screwdriverButton != null) screwdriverButton.onClick.AddListener(() => ToggleTool(0));
            if (spongeButton != null) spongeButton.onClick.AddListener(() => ToggleTool(1));
            if (replayButton != null) replayButton.onClick.AddListener(() => SceneManager.LoadScene(SceneManager.GetActiveScene().name));
            if (homeButton != null) homeButton.onClick.AddListener(() =>
            {
                if (Application.CanStreamedLevelBeLoaded(homeSceneName))
                    SceneManager.LoadScene(homeSceneName);
            });
            if (nextLevelButton != null) nextLevelButton.onClick.AddListener(OnNextLevelClicked);
            if (completePopup != null) completePopup.SetActive(false);
        }

        public void OnBackClicked()
        {
            if (SceneTransitionManager.Instance != null && Application.CanStreamedLevelBeLoaded(workshopSceneName))
            {
                SceneTransitionManager.Instance.TransitionToScene(
                    workshopSceneName,
                    SceneTransitionManager.SceneTransitionMode.ZoomOut);
                return;
            }
            if (Application.CanStreamedLevelBeLoaded(workshopSceneName))
                SceneManager.LoadScene(workshopSceneName);
            else if (Application.CanStreamedLevelBeLoaded(homeSceneName))
                SceneManager.LoadScene(homeSceneName);
        }

        private void OnNextLevelClicked()
        {
            if (GameManager.Instance != null)
                GameManager.Instance.UnlockAndAdvanceNextLevel(6);
            if (Application.CanStreamedLevelBeLoaded(workshopSceneName))
                SceneManager.LoadScene(workshopSceneName);
            else if (Application.CanStreamedLevelBeLoaded(nextSceneName))
                SceneManager.LoadScene(nextSceneName);
            else if (Application.CanStreamedLevelBeLoaded(homeSceneName))
                SceneManager.LoadScene(homeSceneName);
        }

        public void ToggleTool(int index)
        {
            heldTool = (heldTool == index) ? -1 : index;
            bool sdActive = heldTool == 0;
            bool spActive = heldTool == 1;

            if (screwdriverTool != null)
            {
                screwdriverTool.IsActiveTool = sdActive;
                screwdriverTool.gameObject.SetActive(sdActive);
            }
            if (spongeTool != null)
            {
                spongeTool.IsActiveTool = spActive;
                spongeTool.gameObject.SetActive(spActive);
            }
            if (handInput != null)
            {
                handInput.IsToolHeld = heldTool != -1;
                if (heldTool == -1) handInput.IsToolBusy = false;
            }

            if (screwdriverBg != null) screwdriverBg.color = sdActive ? new Color(1f, 0.85f, 0.35f) : Color.white;
            if (spongeBg != null) spongeBg.color = spActive ? new Color(1f, 0.85f, 0.35f) : Color.white;
        }

        public void DeselectAllTools() => ToggleTool(-1);

        public void SetStatus(string msg)
        {
            if (statusText == null) return;
            statusText.text = msg;
            if (!statusText.enableAutoSizing)
            {
                statusText.enableAutoSizing = true;
                statusText.fontSizeMin = 21f;
                statusText.fontSizeMax = 29f;
                statusText.fontStyle = FontStyles.Bold;
            }
        }

        public void SetProgress(float value01, string label = null)
        {
            if (progressBar != null) progressBar.value = Mathf.Clamp01(value01);
            if (!string.IsNullOrEmpty(label)) SetStatus(label);
        }

        public void ShowLevelComplete(int stars, int reward = 45)
        {
            if (builtCompleteUI == null)
                builtCompleteUI = GetComponent<RadioLevelCompleteUI>();
            if (builtCompleteUI == null)
                builtCompleteUI = FindFirstObjectByType<RadioLevelCompleteUI>(FindObjectsInactive.Include);

            if (builtCompleteUI != null)
            {
                if (completePopup != null) completePopup.SetActive(false);
                GameObject dock = GameObject.Find("BottomToolDock");
                if (dock != null) dock.SetActive(false);
                GameObject tray = GameObject.Find("ToolDockTray");
                if (tray != null) tray.SetActive(false);
                if (statusText != null && statusText.transform.parent != null)
                    statusText.transform.parent.gameObject.SetActive(false);

                TMP_FontAsset font = statusText != null ? statusText.font : null;
                builtCompleteUI.Show(
                    stars,
                    reward,
                    font,
                    OnNextLevelClicked,
                    () =>
                    {
                        if (Application.CanStreamedLevelBeLoaded(homeSceneName))
                            SceneManager.LoadScene(homeSceneName);
                    },
                    () => SceneManager.LoadScene(SceneManager.GetActiveScene().name));
                try { RepairAudioManager.EnsureInstance().PlayVictoryFanfare(); } catch { }
                return;
            }

            if (completePopup != null)
            {
                completePopup.SetActive(true);
                completePopup.transform.SetAsLastSibling();
            }
            if (starsText != null)
            {
                starsText.text = $"Level Complete! {stars}/3 Stars\nReward: +${reward}";
                starsText.color = Color.white;
            }
            if (nextLevelButton != null)
            {
                TextMeshProUGUI lbl = nextLevelButton.GetComponentInChildren<TextMeshProUGUI>(true);
                if (lbl != null)
                {
                    lbl.color = new Color(0.24f, 0.12f, 0.03f, 1f);
                    lbl.fontStyle = FontStyles.Normal;
                }
            }
            if (replayButton != null)
            {
                TextMeshProUGUI rLbl = replayButton.GetComponentInChildren<TextMeshProUGUI>(true);
                if (rLbl != null)
                {
                    rLbl.color = Color.white;
                    rLbl.fontStyle = FontStyles.Normal;
                }
            }
            try { RepairAudioManager.EnsureInstance().PlayVictoryFanfare(); } catch { }
        }
    }
}
