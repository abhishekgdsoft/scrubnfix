using System.IO;
using CrazyRepair.UI;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrazyRepair.Editor.Clock
{
    /// <summary>
    /// Unified UI & Font Polish tool for ScrubNFix:
    /// 1) Global LilitaOne SDF font & larger mobile-readable sizing across all 4 scenes (atlas-safe)
    /// 2) Clean wooden Logo_Plaque_HD signboard + HomeLogoAnimator hanging sway on both HomeScene & WorkshopScene
    /// 3) Larger Bottom Navigation icons & labels (Workshop, Album, Levels, Tools)
    /// 4) Settings cleanup: transparent Gear_Icon.png (no box bg), hide LoopDescText, larger Reset Progress & Home Page buttons
    /// 5) LevelDetailCard PlayButton tucked 100% inside the card
    /// 6) Clean tabletop placement for TableWrench & TableScrewdriver beside the blue mat
    /// </summary>
    public static class ScrubNFixFontPolish
    {
        private const string BackupDir = "Assets/Scenes/Backups";
        private const string LilitaSdfPath = "Assets/Fonts/LilitaOne SDF.asset";

        private static readonly string[] AllScenes =
        {
            "Assets/Scenes/HomeScene.unity",
            "Assets/Scenes/WorkshopScene.unity",
            "Assets/Scenes/ReassembleScene.unity",
            "Assets/Scenes/ClockGameScene.unity"
        };

        [MenuItem("Tools/ScrubNFix/Fix Settings Card & TopBar (No Shop Icon)")]
        public static void FixSettingsCardOnly()
        {
            TMP_FontAsset lilita = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(LilitaSdfPath);
            TMP_FontAsset cleanSans = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/CrazyRepairSans SDF.asset") ?? lilita;
            if (lilita == null) return;

            string prevScene = SceneManager.GetActiveScene().path;
            string[] targetScenes = { "Assets/Scenes/HomeScene.unity", "Assets/Scenes/WorkshopScene.unity" };
            foreach (string path in targetScenes)
            {
                if (!File.Exists(path)) continue;
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                PolishTopBarResponsive();
                PolishSettingsCard(cleanSans);
                RemoveHeaderIconBg(FindSceneObject("ToolsSubscreen"));
                RemoveHeaderIconBg(FindSceneObject("LevelsSubscreen"));
                RemoveHeaderIconBg(FindSceneObject("AlbumSubscreen"));
                RemoveHeaderIconBg(FindSceneObject("ShopSubscreen"));
                EditorSceneManager.SaveScene(scene, path);
            }
            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene))
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            Debug.Log("[ScrubNFixFontPolish] Updated TopBar (removed Shop) & SettingsCard in HomeScene & WorkshopScene.");
        }

        private static void RemoveHeaderIconBg(GameObject root)
        {
            if (root == null) return;
            Transform headerBg = root.transform.Find("HeaderIconBg");
            if (headerBg == null) return;
            if (headerBg.TryGetComponent(out Image bgImg))
                bgImg.enabled = false;
            Transform headerIcon = headerBg.Find("HeaderIcon");
            if (headerIcon != null && headerIcon.TryGetComponent(out Image iconImg))
            {
                iconImg.preserveAspect = true;
                iconImg.color = Color.white;
                iconImg.rectTransform.anchorMin = Vector2.zero;
                iconImg.rectTransform.anchorMax = Vector2.one;
            }
        }

        private static void PolishTopBarResponsive()
        {
            GameObject topBar = FindSceneObject("TopBar");
            if (topBar == null) return;

            Transform shopTf = topBar.transform.Find("ShopButton");
            if (shopTf != null) shopTf.gameObject.SetActive(false);

            Transform plusTf = topBar.transform.Find("MoneyPlusButton");
            bool isHomeTopBar = plusTf != null;

            Transform moneyTf = topBar.transform.Find("MoneyDisplay");
            if (moneyTf != null && moneyTf is RectTransform mRt)
            {
                mRt.anchorMin = isHomeTopBar ? new Vector2(0.03f, 0.65f) : new Vector2(0.03f, 0.16f);
                mRt.anchorMax = isHomeTopBar ? new Vector2(0.25f, 0.93f) : new Vector2(0.27f, 0.84f);
                mRt.offsetMin = Vector2.zero;
                mRt.offsetMax = Vector2.zero;
            }

            if (plusTf != null && plusTf is RectTransform pRt)
            {
                pRt.anchorMin = new Vector2(0.225f, 0.67f);
                pRt.anchorMax = new Vector2(0.285f, 0.91f);
                pRt.offsetMin = Vector2.zero;
                pRt.offsetMax = Vector2.zero;
            }

            Transform logoTf = topBar.transform.Find("HomeLogo") ?? topBar.transform.Find("GameLogo");
            if (logoTf != null && logoTf is RectTransform lRt)
            {
                lRt.anchorMin = isHomeTopBar ? new Vector2(0.36f, 0.36f) : new Vector2(0.31f, 0.12f);
                lRt.anchorMax = isHomeTopBar ? new Vector2(0.84f, 0.98f) : new Vector2(0.79f, 0.94f);
                lRt.pivot = new Vector2(0.5f, 1f);
                lRt.offsetMin = Vector2.zero;
                lRt.offsetMax = Vector2.zero;
            }

            Transform setTf = topBar.transform.Find("SettingsButton");
            if (setTf != null && setTf is RectTransform sRt)
            {
                sRt.anchorMin = isHomeTopBar ? new Vector2(0.86f, 0.65f) : new Vector2(0.84f, 0.16f);
                sRt.anchorMax = isHomeTopBar ? new Vector2(0.98f, 0.94f) : new Vector2(0.97f, 0.86f);
                sRt.offsetMin = Vector2.zero;
                sRt.offsetMax = Vector2.zero;
            }
        }

        [MenuItem("Tools/ScrubNFix/Apply All UI & Font Polish")]
        public static void ApplyAllPolish()
        {
            TMP_FontAsset lilita = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(LilitaSdfPath);
            if (lilita == null)
            {
                Debug.LogError("[ScrubNFixFontPolish] Missing font: " + LilitaSdfPath);
                return;
            }

            if (!Directory.Exists(BackupDir)) Directory.CreateDirectory(BackupDir);
            string prevScene = SceneManager.GetActiveScene().path;

            for (int i = 0; i < AllScenes.Length; i++)
            {
                string path = AllScenes[i];
                if (!File.Exists(path)) continue;

                string bakPath = Path.Combine(BackupDir, Path.GetFileNameWithoutExtension(path) + "_AllPolishBackup.unity");
                if (!File.Exists(bakPath))
                    File.Copy(path, bakPath, false);

                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                ApplyFontToOpenScene(lilita);

                if (path.EndsWith("HomeScene.unity"))
                    PolishHomeScene(lilita);
                else if (path.EndsWith("WorkshopScene.unity"))
                    PolishWorkshopScene(lilita);

                EditorSceneManager.SaveScene(scene, path);
            }

            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene))
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);

            AssetDatabase.SaveAssets();
            Debug.Log("[ScrubNFixFontPolish] Applied complete UI & LilitaOne SDF font polish across all scenes.");
        }

        [MenuItem("Tools/ScrubNFix/Restore All UI Polish Backups")]
        public static void RestoreAllBackups()
        {
            string prevScene = SceneManager.GetActiveScene().path;
            for (int i = 0; i < AllScenes.Length; i++)
            {
                string path = AllScenes[i];
                string bakPath = Path.Combine(BackupDir, Path.GetFileNameWithoutExtension(path) + "_AllPolishBackup.unity");
                if (File.Exists(bakPath))
                    File.Copy(bakPath, path, true);
            }
            AssetDatabase.Refresh();
            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene))
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
            Debug.Log("[ScrubNFixFontPolish] Restored scenes from AllPolish backups.");
        }

        private static void ApplyFontToOpenScene(TMP_FontAsset lilita)
        {
            TextMeshProUGUI[] texts = Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (TextMeshProUGUI tmp in texts)
            {
                if (tmp == null) continue;

                // Atlas-safe font assignment
                tmp.font = lilita;
                CartoonText3DEffect fx = tmp.GetComponent<CartoonText3DEffect>();
                if (fx == null && tmp.fontSharedMaterial != lilita.material)
                    tmp.fontSharedMaterial = lilita.material;

                string n = tmp.gameObject.name;
                if (n.Contains("Now") || n.Contains("Badge") || n == "BackArrow")
                    continue;

                if (tmp.enableAutoSizing)
                {
                    tmp.fontSizeMin = Mathf.Max(tmp.fontSizeMin, 17f);
                    tmp.fontSizeMax = Mathf.Clamp(tmp.fontSizeMax + 4f, 24f, 48f);
                }
                else
                {
                    float target = Mathf.Clamp(tmp.fontSize + 4f, 22f, 46f);
                    tmp.enableAutoSizing = true;
                    tmp.fontSizeMin = Mathf.Min(18f, target - 4f);
                    tmp.fontSizeMax = target;
                    tmp.fontSize = target;
                }
            }
        }

        private static GameObject FindSceneObject(string objName)
        {
            Transform[] all = Resources.FindObjectsOfTypeAll<Transform>();
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null || t.name != objName) continue;
                if (EditorUtility.IsPersistent(t.gameObject) || !t.gameObject.scene.IsValid()) continue;
                return t.gameObject;
            }
            return null;
        }

        private static void PolishHomeScene(TMP_FontAsset lilita)
        {
            ApplyCleanWoodenBoard(FindSceneObject("HomeLogo"), lilita);
            PolishSettingsCard(lilita);
            RepositionWorkbenchTools();
        }

        private static void PolishWorkshopScene(TMP_FontAsset lilita)
        {
            // 1. Clean wooden Logo_Plaque_HD signboard + HomeLogoAnimator hanging sway
            ApplyCleanWoodenBoard(FindSceneObject("GameLogo") ?? FindSceneObject("HomeLogo"), lilita);

            // 2. Bottom Navigation Tabs: larger icons & bold centered labels
            string[] navBtnNames = { "WorkshopButton", "AlbumButton", "LevelsButton", "ToolsButton" };
            foreach (string btnName in navBtnNames)
            {
                GameObject btnGo = FindSceneObject(btnName);
                if (btnGo == null) continue;

                Transform iconTf = btnGo.transform.Find("Icon");
                if (iconTf != null && iconTf is RectTransform iconRt)
                {
                    iconRt.anchorMin = new Vector2(0.14f, 0.34f);
                    iconRt.anchorMax = new Vector2(0.86f, 0.94f);
                }

                TextMeshProUGUI lbl = btnGo.GetComponentInChildren<TextMeshProUGUI>(true);
                if (lbl != null)
                {
                    lbl.font = lilita;
                    lbl.enableAutoSizing = true;
                    lbl.fontSizeMin = 18f;
                    lbl.fontSizeMax = 24f;
                    lbl.alignment = TextAlignmentOptions.Center;
                    lbl.rectTransform.anchorMin = new Vector2(0.04f, 0.04f);
                    lbl.rectTransform.anchorMax = new Vector2(0.96f, 0.34f);
                }
            }

            // 3. Settings Screen: transparent PNG gear (no box bg), hide LoopDescText, larger Reset & Home Page buttons
            PolishSettingsCard(lilita);

            // 4. Level Map Play Button: tucked 100% inside LevelDetailCard
            GameObject detailCard = FindSceneObject("LevelDetailCard");
            if (detailCard != null)
            {
                Button playBtn = detailCard.GetComponentInChildren<Button>(true);
                if (playBtn != null)
                {
                    RectTransform pRt = playBtn.GetComponent<RectTransform>();
                    pRt.anchorMin = new Vector2(0.68f, 0.14f);
                    pRt.anchorMax = new Vector2(0.96f, 0.54f);
                    pRt.offsetMin = Vector2.zero;
                    pRt.offsetMax = Vector2.zero;
                    BoostButtonLabel(playBtn.transform, lilita, 24f, 30f);
                }

                Transform rewardTf = detailCard.transform.Find("DetailRewardText");
                if (rewardTf != null && rewardTf is RectTransform rRt)
                {
                    rRt.anchorMin = new Vector2(0.68f, 0.56f);
                    rRt.anchorMax = new Vector2(0.96f, 0.90f);
                }

                Transform titleTf = detailCard.transform.Find("DetailTitle");
                if (titleTf != null && titleTf is RectTransform tRt)
                {
                    tRt.anchorMin = new Vector2(0.21f, 0.50f);
                    tRt.anchorMax = new Vector2(0.67f, 0.92f);
                }

                Transform descTf = detailCard.transform.Find("DetailDesc");
                if (descTf != null && descTf is RectTransform dRt)
                {
                    dRt.anchorMin = new Vector2(0.21f, 0.08f);
                    dRt.anchorMax = new Vector2(0.67f, 0.50f);
                }
            }

            RepositionWorkbenchTools();
        }

        private static void PolishSettingsCard(TMP_FontAsset cleanFont)
        {
            GameObject settingsCard = FindSceneObject("SettingsCard");
            if (settingsCard == null) return;

            Transform headerBg = settingsCard.transform.Find("HeaderIconBg");
            if (headerBg != null)
            {
                if (headerBg.TryGetComponent(out Image bgImg))
                    bgImg.enabled = false;

                Transform headerIcon = headerBg.Find("HeaderIcon");
                if (headerIcon != null && headerIcon.TryGetComponent(out Image iconImg))
                {
                    Sprite gearPng = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Icons/Gear_Icon.png");
                    if (gearPng != null) iconImg.sprite = gearPng;
                    iconImg.preserveAspect = true;
                    iconImg.color = Color.white;
                    iconImg.rectTransform.anchorMin = Vector2.zero;
                    iconImg.rectTransform.anchorMax = Vector2.one;
                }
            }

            Transform loopDesc = settingsCard.transform.Find("LoopDescText");
            if (loopDesc != null) loopDesc.gameObject.SetActive(false);

            TextMeshProUGUI[] allTexts = settingsCard.GetComponentsInChildren<TextMeshProUGUI>(true);
            foreach (TextMeshProUGUI t in allTexts)
            {
                if (t == null) continue;
                if (t.text.Contains("sequentially") || t.text.Contains("Continuously loops"))
                {
                    t.gameObject.SetActive(false);
                    continue;
                }
                if (t.GetComponent<CartoonText3DEffect>() == null)
                {
                    t.font = cleanFont;
                    t.fontSharedMaterial = cleanFont.material;
                    t.fontStyle = FontStyles.Bold;
                }
            }

            BoostButtonLabel(settingsCard.transform.Find("ResetProgressButton"), cleanFont, 22f, 27f);
            BoostButtonLabel(settingsCard.transform.Find("ReturnHomeButton"), cleanFont, 22f, 27f);
        }

        private static void ApplyCleanWoodenBoard(GameObject boardGo, TMP_FontAsset lilita)
        {
            if (boardGo == null) return;
            Sprite plaqueSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/Logo_Plaque_HD.png");
            AnimatorController swayCtrl = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animations/HomeLogoAnimator.controller");

            if (plaqueSpr != null && boardGo.TryGetComponent(out Image img))
            {
                img.sprite = plaqueSpr;
                img.preserveAspect = true;
                img.color = Color.white;
            }
            if (boardGo.TryGetComponent(out RectTransform rt))
                rt.pivot = new Vector2(0.5f, 1f);

            if (swayCtrl != null)
            {
                Animator anim = boardGo.GetComponent<Animator>() ?? boardGo.AddComponent<Animator>();
                anim.runtimeAnimatorController = swayCtrl;
            }

            Transform txtTf = boardGo.transform.Find("LogoText");
            if (txtTf != null && txtTf.TryGetComponent(out TextMeshProUGUI tmp))
            {
                tmp.font = lilita;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 24f;
                tmp.fontSizeMax = 42f;
                if (tmp.TryGetComponent(out RectTransform trt))
                {
                    trt.anchorMin = new Vector2(0.14f, 0.14f);
                    trt.anchorMax = new Vector2(0.71f, 0.86f);
                }
            }

            Transform sdTf = boardGo.transform.Find("LogoScrewdriver");
            if (sdTf != null)
            {
                sdTf.gameObject.SetActive(true);
                if (sdTf is RectTransform srt)
                {
                    srt.anchorMin = new Vector2(0.72f, 0.08f);
                    srt.anchorMax = new Vector2(0.96f, 0.86f);
                }
            }
        }

        private static void BoostButtonLabel(Transform btnTf, TMP_FontAsset lilita, float minSize, float maxSize)
        {
            if (btnTf == null) return;
            TextMeshProUGUI tmp = btnTf.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp == null) return;
            tmp.font = lilita;
            if (tmp.GetComponent<CartoonText3DEffect>() == null)
                tmp.fontSharedMaterial = lilita.material;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = minSize;
            tmp.fontSizeMax = maxSize;
            tmp.fontSize = maxSize;
            tmp.characterSpacing = 1.2f;
            if (tmp.TryGetComponent(out RectTransform trt))
            {
                trt.anchorMin = new Vector2(0.06f, 0.08f);
                trt.anchorMax = new Vector2(0.94f, 0.92f);
                trt.offsetMin = Vector2.zero;
                trt.offsetMax = Vector2.zero;
            }
        }

        private static void RepositionWorkbenchTools()
        {
            GameObject wrench = FindSceneObject("TableWrench");
            if (wrench != null && wrench.TryGetComponent(out RectTransform wRt))
            {
                wRt.anchorMin = new Vector2(0.03f, 0.44f);
                wRt.anchorMax = new Vector2(0.20f, 0.74f);
                wRt.offsetMin = Vector2.zero;
                wRt.offsetMax = Vector2.zero;
                wRt.localRotation = Quaternion.Euler(0f, 0f, -12f);
            }

            GameObject sd = FindSceneObject("TableScrewdriver");
            if (sd != null && sd.TryGetComponent(out RectTransform sRt))
            {
                sRt.anchorMin = new Vector2(0.79f, 0.44f);
                sRt.anchorMax = new Vector2(0.96f, 0.74f);
                sRt.offsetMin = Vector2.zero;
                sRt.offsetMax = Vector2.zero;
                sRt.localRotation = Quaternion.Euler(0f, 0f, 10f);
            }
        }
    }
}
