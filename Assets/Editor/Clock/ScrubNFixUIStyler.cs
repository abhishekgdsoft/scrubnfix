using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrazyRepair.Editor.Clock
{
    /// <summary>
    /// UI-only styler for both Level 1 (ReassembleScene.unity) and Level 2 (ClockGameScene.unity).
    /// Creates full scene backups in Assets/Scenes/Backups/ before applying the V2 HUD sprites,
    /// and never touches any gameplay or 3D mechanics scripts.
    /// </summary>
    public static class ScrubNFixUIStyler
    {
        private const string BrickScene = "Assets/Scenes/ReassembleScene.unity";
        private const string ClockScene = "Assets/Scenes/ClockGameScene.unity";
        private const string BackupDir = "Assets/Scenes/Backups";
        private const string ArtDir = "Assets/Art/UI_ClockV2";

        [MenuItem("Tools/ScrubNFix/Apply V2 UI To Both Levels (With Backup)")]
        public static void ApplyV2UIToBothLevels()
        {
            if (AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/V2_BtnCyan.png") == null)
                ClockPreviewSceneBuilder.GenerateV2Sprites();

            if (!Directory.Exists(BackupDir)) Directory.CreateDirectory(BackupDir);

            BackupSceneIfExists(BrickScene, BackupDir + "/ReassembleScene_Backup.unity");
            BackupSceneIfExists(ClockScene, BackupDir + "/ClockGameScene_Backup.unity");

            string activeScenePath = SceneManager.GetActiveScene().path;

            ApplyStyleToScene(BrickScene);
            ApplyStyleToScene(ClockScene);

            if (!string.IsNullOrEmpty(activeScenePath) && File.Exists(activeScenePath))
                EditorSceneManager.OpenScene(activeScenePath, OpenSceneMode.Single);

            AssetDatabase.SaveAssets();
            Debug.Log("[ScrubNFixUIStyler] Applied V2 UI to both Brick Game and Alarm Clock (backups saved in Assets/Scenes/Backups/).");
        }

        [MenuItem("Tools/ScrubNFix/Restore UI Backups")]
        public static void RestoreBackups()
        {
            string brickBak = BackupDir + "/ReassembleScene_Backup.unity";
            string clockBak = BackupDir + "/ClockGameScene_Backup.unity";
            string activeScenePath = SceneManager.GetActiveScene().path;

            if (File.Exists(brickBak)) File.Copy(brickBak, BrickScene, true);
            if (File.Exists(clockBak)) File.Copy(clockBak, ClockScene, true);
            AssetDatabase.Refresh();

            if (!string.IsNullOrEmpty(activeScenePath) && File.Exists(activeScenePath))
                EditorSceneManager.OpenScene(activeScenePath, OpenSceneMode.Single);

            Debug.Log("[ScrubNFixUIStyler] Restored Brick Game and Alarm Clock scenes from Assets/Scenes/Backups/.");
        }

        private static void BackupSceneIfExists(string src, string dst)
        {
            if (File.Exists(src))
            {
                File.Copy(src, dst, true);
            }
        }

        private static void ApplyStyleToScene(string scenePath)
        {
            if (!File.Exists(scenePath))
            {
                Debug.LogWarning("[ScrubNFixUIStyler] Scene not found: " + scenePath);
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            Sprite backSpr = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/V2_BackCircle.png");
            Sprite trackSpr = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/V2_ProgressTrack.png");
            Sprite fillSpr = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/V2_ProgressFill.png");
            Sprite statusSpr = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/V2_StatusPill.png");
            Sprite cyanSpr = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/V2_BtnCyan.png");
            Sprite goldSpr = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/V2_BtnGold.png");

            GameObject topBarBackdrop = GameObject.Find("TopBarBackdrop");
            if (topBarBackdrop != null && topBarBackdrop.TryGetComponent(out Image topBg))
                topBg.color = new Color(0.18f, 0.13f, 0.10f, 0.25f);

            GameObject backBtn = GameObject.Find("BackButton");
            if (backBtn != null && backBtn.TryGetComponent(out Image backImg) && backSpr != null)
            {
                backImg.sprite = backSpr;
                backImg.type = Image.Type.Simple;
                backImg.preserveAspect = true;
                backImg.color = Color.white;
            }

            GameObject levelTitle = GameObject.Find("LevelTitleText");
            if (levelTitle != null)
            {
                if (levelTitle.TryGetComponent(out TextMeshProUGUI tmp))
                    tmp.alignment = TextAlignmentOptions.Center;
            }

            GameObject progressGo = GameObject.Find("ProgressBar");
            if (progressGo != null && trackSpr != null && fillSpr != null)
            {
                if (progressGo.TryGetComponent(out Image bg))
                {
                    bg.sprite = trackSpr;
                    bg.type = Image.Type.Sliced;
                    bg.color = Color.white;
                }
                Transform fill = progressGo.transform.Find("FillArea/Fill");
                if (fill != null && fill.TryGetComponent(out Image fillImg))
                {
                    fillImg.sprite = fillSpr;
                    fillImg.type = Image.Type.Sliced;
                    fillImg.color = Color.white;
                }
            }

            GameObject statusBanner = GameObject.Find("StatusHintBanner");
            if (statusBanner != null && statusSpr != null && statusBanner.TryGetComponent(out Image statusImg))
            {
                RectTransform srt = statusBanner.GetComponent<RectTransform>();
                srt.anchorMin = new Vector2(0.06f, 0.120f);
                srt.anchorMax = new Vector2(0.94f, 0.174f);
                statusImg.sprite = statusSpr;
                statusImg.type = Image.Type.Sliced;
                statusImg.color = Color.white;
                TextMeshProUGUI sTxt = statusBanner.GetComponentInChildren<TextMeshProUGUI>(true);
                if (sTxt != null)
                {
                    sTxt.enableAutoSizing = true;
                    sTxt.fontSizeMin = 21f;
                    sTxt.fontSizeMax = 29f;
                    sTxt.fontSize = 27f;
                    sTxt.fontStyle = FontStyles.Bold;
                }
            }

            GameObject dockContainer = GameObject.Find("BottomToolDock");
            if (dockContainer != null && dockContainer.TryGetComponent(out Image dockImg))
                dockImg.color = new Color(0.14f, 0.10f, 0.08f, 0.35f);

            GameObject dockTray = GameObject.Find("ToolDockTray");
            if (dockTray != null)
            {
                if (dockTray.TryGetComponent(out Image trayImg))
                    trayImg.color = new Color(1f, 1f, 1f, 0.08f);

                // Hide Magnifier & Parts Bowl in Brick Game dock; style ONLY Screwdriver (cyan) & Sponge (gold)
                Button[] dockButtons = dockTray.GetComponentsInChildren<Button>(true);
                foreach (Button b in dockButtons)
                {
                    TextMeshProUGUI lbl = b.GetComponentInChildren<TextMeshProUGUI>(true);
                    string key = (b.gameObject.name + " " + (lbl != null ? lbl.text : "")).ToLowerInvariant();
                    if (key.Contains("magnifier") || key.Contains("bowl") || key.Contains("parts"))
                    {
                        b.gameObject.SetActive(false);
                    }
                    else if (key.Contains("screwdriver") && cyanSpr != null)
                    {
                        b.gameObject.SetActive(true);
                        StyleToolButton(b.gameObject, cyanSpr, new Vector2(0.05f, 0.12f), new Vector2(0.48f, 0.88f));
                    }
                    else if (key.Contains("sponge") && goldSpr != null)
                    {
                        b.gameObject.SetActive(true);
                        StyleToolButton(b.gameObject, goldSpr, new Vector2(0.52f, 0.12f), new Vector2(0.95f, 0.88f));
                    }
                }
            }

            // Hide cluttered Start Repair / Blow Dust / CompletePopup in Clock scene
            GameObject startBtn = GameObject.Find("StartRepairButton");
            if (startBtn != null) startBtn.SetActive(false);
            GameObject blowBtn = GameObject.Find("BlowButton");
            if (blowBtn != null) blowBtn.SetActive(false);
            GameObject completePopup = GameObject.Find("CompletePopup");
            if (completePopup != null) completePopup.SetActive(false);

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        private static void StyleToolButton(GameObject btn, Sprite bgSprite, Vector2 aMin, Vector2 aMax)
        {
            if (btn == null) return;
            RectTransform rt = btn.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;

            if (btn.TryGetComponent(out Image img))
            {
                img.sprite = bgSprite;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
            }

            TextMeshProUGUI lbl = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (lbl != null)
            {
                lbl.fontSize = 28f;
                lbl.fontStyle = FontStyles.Bold;
                lbl.color = Color.white;
            }
        }
    }
}
