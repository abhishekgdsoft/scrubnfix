using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrazyRepair.Clock
{
    /// <summary>
    /// UI controller for the Twin-Bell Alarm Clock level:
    /// Strictly two bottom tool buttons (Screwdriver & Sponge), progress bar,
    /// Blow button during Inspect, and Level Complete popup with 1-3 stars.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        [Header("Two Tool Buttons")]
        [SerializeField] private Button screwdriverButton;
        [SerializeField] private Button spongeButton;
        [SerializeField] private Image screwdriverBg;
        [SerializeField] private Image spongeBg;

        [Header("HUD & Inspect")]
        [SerializeField] private Button backButton;
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private Slider progressBar;
        [SerializeField] private Button blowButton;
        [SerializeField] private Button startRepairButton;

        [Header("Complete Popup")]
        [SerializeField] private GameObject completePopup;
        [SerializeField] private TextMeshProUGUI starsText;
        [SerializeField] private Button replayButton;
        [SerializeField] private Button nextLevelButton;
        [SerializeField] private Button homeButton;
        [SerializeField] private string nextSceneName = "HomeScene";
        [SerializeField] private int nextLevelIndex = -1;

        [Header("Controllers")]
        [SerializeField] private ScrewdriverTool screwdriverTool;
        [SerializeField] private SpongeTool spongeTool;
        [SerializeField] private HandInputController handInput;
        [SerializeField] private ClockGameStateMachine stateMachine;

        private int heldTool = -1; // -1 = none, 0 = screwdriver, 1 = sponge
        public int HeldToolIndex => heldTool;

        public void Configure(
            Button sdBtn, Button spBtn,
            TextMeshProUGUI status, Slider progress,
            Button blowBtn, Button startBtn,
            GameObject popup, TextMeshProUGUI starsLbl, Button replayBtn, Button nextBtn,
            ScrewdriverTool sdTool, SpongeTool spTool,
            HandInputController hand, ClockGameStateMachine sm)
        {
            screwdriverButton = sdBtn;
            spongeButton = spBtn;
            statusText = status;
            progressBar = progress;
            blowButton = blowBtn;
            startRepairButton = startBtn;
            completePopup = popup;
            starsText = starsLbl;
            replayButton = replayBtn;
            nextLevelButton = nextBtn;
            screwdriverTool = sdTool;
            spongeTool = spTool;
            handInput = hand;
            stateMachine = sm;
        }

        public void ConfigureNavigation(string targetNextScene, int targetNextLevelIndex, Button homeBtn = null)
        {
            nextSceneName = string.IsNullOrEmpty(targetNextScene) ? "HomeScene" : targetNextScene;
            nextLevelIndex = targetNextLevelIndex;
            if (homeBtn != null) homeButton = homeBtn;
        }

        private void Awake()
        {
            if (backButton == null)
            {
                GameObject backGo = GameObject.Find("BackButton");
                if (backGo != null) backButton = backGo.GetComponent<Button>();
            }
            if (backButton != null)
            {
                backButton.onClick.RemoveListener(OnBackClicked);
                backButton.onClick.AddListener(OnBackClicked);
            }
            if (screwdriverButton != null) screwdriverButton.onClick.AddListener(() => ToggleTool(0));
            if (spongeButton != null) spongeButton.onClick.AddListener(() => ToggleTool(1));
            if (startRepairButton != null) startRepairButton.onClick.AddListener(() =>
            {
                startRepairButton.gameObject.SetActive(false);
                stateMachine?.StartRepairFromIntro();
            });
            if (blowButton != null)
            {
                blowButton.gameObject.SetActive(false);
                blowButton.onClick.AddListener(() =>
                {
                    blowButton.gameObject.SetActive(false);
                    stateMachine?.TriggerBlowDust();
                });
            }
            if (startRepairButton != null) startRepairButton.gameObject.SetActive(false);
            if (blowButton != null) blowButton.gameObject.SetActive(false);
            if (replayButton != null) replayButton.onClick.AddListener(() => SceneManager.LoadScene(SceneManager.GetActiveScene().name));
            if (homeButton != null) homeButton.onClick.AddListener(() =>
            {
                if (Application.CanStreamedLevelBeLoaded("HomeScene"))
                    SceneManager.LoadScene("HomeScene");
            });
            if (nextLevelButton != null) nextLevelButton.onClick.AddListener(() =>
            {
                if (nextLevelIndex >= 0 && CrazyRepair.Managers.GameManager.Instance != null)
                {
                    CrazyRepair.Managers.GameManager.Instance.SelectLevel(nextLevelIndex);
                }
                string target = string.IsNullOrEmpty(nextSceneName) ? "HomeScene" : nextSceneName;
                if (Application.CanStreamedLevelBeLoaded(target))
                    SceneManager.LoadScene(target);
                else if (Application.CanStreamedLevelBeLoaded("HomeScene"))
                    SceneManager.LoadScene("HomeScene");
            });
            if (completePopup != null) completePopup.SetActive(false);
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

        public void PutDownTool() => ToggleTool(-1);

        public void DeselectAllTools()
        {
            heldTool = -1;
            if (screwdriverTool != null)
            {
                screwdriverTool.IsActiveTool = false;
                screwdriverTool.gameObject.SetActive(false);
            }
            if (spongeTool != null)
            {
                spongeTool.IsActiveTool = false;
                spongeTool.gameObject.SetActive(false);
            }
            if (handInput != null)
            {
                handInput.IsToolHeld = false;
                handInput.IsToolBusy = false;
            }
            if (screwdriverBg != null) screwdriverBg.color = Color.white;
            if (spongeBg != null) spongeBg.color = Color.white;
        }

        public void SetStatus(string msg)
        {
            if (statusText != null)
            {
                statusText.text = msg;
                if (!statusText.enableAutoSizing)
                {
                    statusText.enableAutoSizing = true;
                    statusText.fontSizeMin = 21f;
                    statusText.fontSizeMax = 29f;
                    statusText.fontStyle = FontStyles.Bold;
                }
            }
        }

        public void SetProgress(float value01, string label = null)
        {
            if (progressBar != null) progressBar.value = Mathf.Clamp01(value01);
            if (!string.IsNullOrEmpty(label) && statusText != null) statusText.text = label;
        }

        public void SetBlowButtonVisible(bool visible)
        {
            if (blowButton != null) blowButton.gameObject.SetActive(visible);
        }

        public void OnBackClicked()
        {
            if (CrazyRepair.Managers.SceneTransitionManager.Instance != null && Application.CanStreamedLevelBeLoaded("WorkshopScene"))
            {
                CrazyRepair.Managers.SceneTransitionManager.Instance.TransitionToScene(
                    "WorkshopScene",
                    CrazyRepair.Managers.SceneTransitionManager.SceneTransitionMode.ZoomOut);
                return;
            }
            if (Application.CanStreamedLevelBeLoaded("WorkshopScene"))
                SceneManager.LoadScene("WorkshopScene");
            else if (Application.CanStreamedLevelBeLoaded("HomeScene"))
                SceneManager.LoadScene("HomeScene");
        }

        public void ShowLevelComplete(int stars)
        {
            if (completePopup != null)
            {
                completePopup.SetActive(true);
                completePopup.transform.SetAsLastSibling();
            }
            if (starsText != null) starsText.text = $"Level Complete! {stars}/3 Stars";
        }
    }
}
