#if UNITY_EDITOR
using System.Collections.Generic;
using CrazyRepair.CameraLevel;
using CrazyRepair.Clock;
using CrazyRepair.Radio;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrazyRepair.EditorTools
{
    /// <summary>
    /// One-click builder for Level 4: Retro 35mm "SNAPFIX 35" Camera.
    /// Clones RadioGameScene's proven mat, lighting, HUD, and Overlay Camera rig (layer 6),
    /// swaps Radio_Root for camera_broken.glb, creates CameraLevelData & 10 CameraFaultData assets,
    /// wires Flash/Hint/Pause/LevelComplete UI, and registers CameraGameScene.unity in Build Settings.
    /// </summary>
    public static class CameraSceneSetup
    {
        private const string SourceScenePath = "Assets/Scenes/RadioGameScene.unity";
        private const string OutputScenePath = "Assets/Scenes/CameraGameScene.unity";
        private const string ModelsDir = "Assets/Models/Camera";
        private const string DataDir = "Assets/Data/Camera";

        [MenuItem("Tools/ScrubNFix/Build Level 4 Camera Scene")]
        public static void BuildCameraScene()
        {
            AssetDatabase.Refresh();
            EnsureFolder("Assets/Data");
            EnsureFolder(DataDir);

            GameObject brokenModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/camera_broken.glb");
            GameObject correctModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/camera_correct.glb");
            GameObject brokenExploded = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/camera_broken_exploded.glb");
            GameObject correctExploded = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/camera_correct_exploded.glb");
            Texture2D bodyDirt = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ModelsDir}/camera_dirt_overlay_body.png");

            if (brokenModel == null || correctModel == null)
            {
                EditorUtility.DisplayDialog(
                    "Camera GLB Missing",
                    "Could not load camera_broken.glb or camera_correct.glb from Assets/Models/Camera/.\nPlease wait for glTFast import to finish, then run this menu item again.",
                    "OK");
                return;
            }

            CameraLevelData levelData = CreateOrUpdateLevelData(brokenModel, correctModel, brokenExploded, correctExploded, bodyDirt);

            Scene scene = EditorSceneManager.OpenScene(SourceScenePath, OpenSceneMode.Single);
            if (!EditorSceneManager.SaveScene(scene, OutputScenePath))
            {
                Debug.LogError("[CameraSceneSetup] Failed to save " + OutputScenePath);
                return;
            }

            // 1. Rename HUD Canvas & Overlay Camera cleanly
            GameObject canvasGo = GameObject.Find("RadioHUDCanvas");
            if (canvasGo != null) canvasGo.name = "CameraHUDCanvas";
            GameObject overlayCam = GameObject.Find("RadioToolOverlayCamera");
            if (overlayCam != null) overlayCam.name = "CameraToolOverlayCamera";

            // 2. Replace Radio_Root with camera_broken.glb
            GameObject oldRadio = GameObject.Find("Radio_Root");
            Vector3 spawnPos = oldRadio != null ? oldRadio.transform.position : new Vector3(0f, 0.045f, -0.095f);
            Quaternion spawnRot = oldRadio != null ? oldRadio.transform.rotation : Quaternion.Euler(14f, 0f, 0f);
            if (oldRadio != null) Object.DestroyImmediate(oldRadio);

            GameObject camRoot = (GameObject)PrefabUtility.InstantiatePrefab(brokenModel);
            camRoot.name = "Camera_Root";
            camRoot.transform.position = spawnPos;
            camRoot.transform.rotation = spawnRot;
            camRoot.transform.localScale = Vector3.one * 0.92f;
            CameraController camCtrl = camRoot.AddComponent<CameraController>();
            camCtrl.CorrectReferencePrefab = correctModel;
            camCtrl.CacheAllNodes();
            int missingCount = camCtrl.ValidateRequiredNodes(out List<string> missingNodes);
            if (missingCount > 0)
                Debug.LogWarning("[CameraSceneSetup] Missing Camera nodes: " + string.Join(", ", missingNodes));

            // 3. Reuse existing tools on layer 6
            GameObject sdGo = GameObject.Find("ClockScrewdriver");
            GameObject spGo = GameObject.Find("ClockSponge");
            if (sdGo != null)
            {
                RemoveIfExists<ScrewdriverTool>(sdGo);
                RemoveIfExists<ClockScrewdriverController>(sdGo);
                RemoveIfExists<RadioToolClearance>(sdGo);
                sdGo.SetActive(false);
            }
            if (spGo != null)
            {
                RemoveIfExists<SpongeTool>(spGo);
                RemoveIfExists<RadioToolClearance>(spGo);
                spGo.SetActive(false);
            }

            // 4. Replace RadioGameManager scripts with isolated Camera scripts
            GameObject mgrGo = GameObject.Find("RadioGameManager");
            if (mgrGo == null) mgrGo = new GameObject("CameraGameManager");
            mgrGo.name = "CameraGameManager";

            HandInputController hand = mgrGo.GetComponent<HandInputController>();
            if (hand != null)
            {
                SerializedObject hSo = new SerializedObject(hand);
                SerializedProperty rootProp = hSo.FindProperty("clockRoot");
                if (rootProp != null) rootProp.objectReferenceValue = camRoot.transform;
                hSo.ApplyModifiedPropertiesWithoutUndo();
                hand.RequireHitTargetToRotate = true;
            }

            RemoveIfExists<RadioGameStateMachine>(mgrGo);
            RemoveIfExists<RadioUIManager>(mgrGo);
            RemoveIfExists<RadioFaultInteractor>(mgrGo);
            RemoveIfExists<RadioLevelCompleteUI>(mgrGo);
            RemoveIfExists<RadioToolDragController>(mgrGo);
            RemoveIfExists<ClockDefectInteractor>(mgrGo);
            RemoveIfExists<InspectHints>(mgrGo);

            CameraAetherFlash flash = mgrGo.AddComponent<CameraAetherFlash>();
            CameraFaultTracker tracker = mgrGo.AddComponent<CameraFaultTracker>();
            CameraFaultInteractor interactor = mgrGo.AddComponent<CameraFaultInteractor>();
            CameraLevelStepRunner stepRunner = mgrGo.AddComponent<CameraLevelStepRunner>();
            CameraPowerSequence powerSeq = mgrGo.AddComponent<CameraPowerSequence>();
            CameraLevelCompleteUI completeUI = mgrGo.AddComponent<CameraLevelCompleteUI>();
            CameraUIManager uiMgr = mgrGo.AddComponent<CameraUIManager>();
            CameraGameStateMachine sm = mgrGo.AddComponent<CameraGameStateMachine>();

            // 5. Wire existing HD sprites onto CameraLevelCompleteUI
            completeUI.SetSprites(
                LoadSprite("Assets/Art/UI/Notebook_BG_HD.png"),
                LoadSprite("Assets/Art/UI/Gold_Star.png"),
                LoadSprite("Assets/Art/UI/Polaroid_Card_HD.png"),
                LoadSprite("Assets/Art/Items/Camera_HD.png"),
                LoadSprite("Assets/Art/UI/Cash_Stack_Icon_HD.png"),
                LoadSprite("Assets/Art/UI/Home_Icon_White_HD.png"),
                LoadSprite("Assets/Art/UI/Replay_Icon_HD.png"));

            // 6. Update HUD title, add round FLASH button, Hint button, Pause button & Pause popup
            Canvas hudCanvas = canvasGo != null ? canvasGo.GetComponent<Canvas>() : Object.FindFirstObjectByType<Canvas>();
            TMP_FontAsset sharedFont = null;
            TextMeshProUGUI[] allTmps = hudCanvas != null ? hudCanvas.GetComponentsInChildren<TextMeshProUGUI>(true) : new TextMeshProUGUI[0];
            for (int i = 0; i < allTmps.Length; i++)
            {
                if (sharedFont == null && allTmps[i].font != null) sharedFont = allTmps[i].font;
                if (allTmps[i].text != null && allTmps[i].text.Contains("Radio"))
                    allTmps[i].text = "Level 4: Camera";
            }

            Button backBtn = FindButton("BackButton");
            Button sdBtn = FindButton("ScrewdriverButton");
            Button spBtn = FindButton("SpongeButton");
            Image sdBg = sdBtn != null ? sdBtn.GetComponent<Image>() : null;
            Image spBg = spBtn != null ? spBtn.GetComponent<Image>() : null;
            if (sdBtn != null) sdBtn.onClick = new Button.ButtonClickedEvent();
            if (spBtn != null) spBtn.onClick = new Button.ButtonClickedEvent();
            if (backBtn != null) backBtn.onClick = new Button.ButtonClickedEvent();

            Slider progress = Object.FindFirstObjectByType<Slider>(FindObjectsInactive.Include);
            GameObject bannerGo = GameObject.Find("StatusHintBanner");
            TextMeshProUGUI statusTxt = bannerGo != null ? bannerGo.GetComponentInChildren<TextMeshProUGUI>(true) : null;
            GameObject oldComplete = GameObject.Find("CompletePopup");
            if (oldComplete != null) oldComplete.SetActive(false);

            // Round Aether FLASH button (right side above tool dock)
            Button flashBtn = CreateRoundHudButton(hudCanvas.transform, "FlashButton", "FLASH", sharedFont,
                new Vector2(0.81f, 0.21f), new Vector2(0.955f, 0.305f), new Color(0.10f, 0.78f, 0.96f, 1f),
                out Image flashFill, out TextMeshProUGUI flashTxt);

            // Hint button (left side above tool dock)
            Button hintBtn = CreateRoundHudButton(hudCanvas.transform, "HintButton", "HINT", sharedFont,
                new Vector2(0.045f, 0.21f), new Vector2(0.17f, 0.285f), new Color(0.96f, 0.72f, 0.16f, 1f),
                out _, out _);

            // Pause button (top-right beside money pill) & lightweight Pause modal
            Button pauseBtn = CreateRoundHudButton(hudCanvas.transform, "PauseButton", "II", sharedFont,
                new Vector2(0.675f, 0.915f), new Vector2(0.750f, 0.965f), new Color(0.24f, 0.30f, 0.45f, 0.95f),
                out _, out _);

            GameObject pausePopup = CreatePausePopup(hudCanvas.transform, sharedFont, out Button resumeBtn, out Button pauseHomeBtn);
            TextMeshProUGUI stepLabel = CreateStepLabel(hudCanvas.transform, sharedFont);

            // Screw tray slots (reuse RadioScrewTraySlots renamed)
            GameObject trayGo = GameObject.Find("RadioScrewTraySlots");
            if (trayGo != null) trayGo.name = "CameraScrewTraySlots";
            Transform[] traySlots = new Transform[4];
            if (trayGo != null)
            {
                for (int i = 0; i < 4 && i < trayGo.transform.childCount; i++)
                    traySlots[i] = trayGo.transform.GetChild(i);
            }

            uiMgr.Configure(
                backBtn, sdBtn, spBtn, sdBg, spBg,
                flashBtn, flashFill, flashTxt,
                hintBtn, pauseBtn, pausePopup, resumeBtn, pauseHomeBtn,
                statusTxt, stepLabel, null, progress,
                completeUI, sdGo, spGo, hand);

            sm.Configure(
                levelData, camCtrl, flash, tracker, interactor, stepRunner, powerSeq,
                uiMgr, hand,
                sdGo != null ? sdGo.transform : null,
                spGo != null ? spGo.transform : null,
                traySlots);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, OutputScenePath);
            AddSceneToBuildSettings(OutputScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[CameraSceneSetup] Successfully built " + OutputScenePath + " (missing nodes: " + missingCount + ")");
        }

        private static CameraLevelData CreateOrUpdateLevelData(
            GameObject broken, GameObject correct, GameObject brokenExp, GameObject correctExp, Texture2D dirt)
        {
            string path = $"{DataDir}/CameraLevelData.asset";
            CameraLevelData data = AssetDatabase.LoadAssetAtPath<CameraLevelData>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<CameraLevelData>();
                AssetDatabase.CreateAsset(data, path);
            }
            data.brokenModel = broken;
            data.correctModel = correct;
            data.brokenExplodedModel = brokenExp;
            data.correctExplodedModel = correctExp;
            data.bodyDirtOverlayTexture = dirt;
            data.rewardCoins = 55;
            data.threeStarMaxSeconds = 360f;
            data.threeStarMaxMistakes = 2;
            data.faults.Clear();

            (string id, string label, string node, CameraFixType fix, bool flash, string hint)[] specs =
            {
                ("lens_glass", "Lens Glass", "Lens_Glass_Front", CameraFixType.Replace, true, "Hold cracked Lens Glass to replace!"),
                ("lens_screw_3", "Lens Screw 3", "Lens_Screw_3", CameraFixType.Reattach, false, "Use Screwdriver on popped Lens Screw 3!"),
                ("shutter_blade_b", "Shutter Blade B", "Shutter_Blade_B", CameraFixType.Reset, false, "Hold Shutter Blade B to align!"),
                ("shutter_spring", "Shutter Spring", "Shutter_Spring", CameraFixType.Replace, true, "Hold snapped Shutter Spring to replace!"),
                ("advance_gear_2", "Advance Gear 2", "Advance_Gear_2", CameraFixType.Replace, true, "Hold damaged Advance Gear 2 to replace!"),
                ("advance_lever", "Advance Lever", "Advance_Lever", CameraFixType.Straighten, false, "Hold bent Advance Lever to straighten!"),
                ("mirror", "Reflex Mirror", "Mirror", CameraFixType.Reset, false, "Hold stuck Mirror to lower to 45\u00B0!"),
                ("flash_bulb", "Flash Bulb", "Flash_Bulb", CameraFixType.Replace, false, "Hold burnt Flash Bulb to replace!"),
                ("film_strip", "Film Cartridge & Strip", "Film_Strip", CameraFixType.Reseat, false, "Hold Film Strip to reseat & thread!"),
                ("back_door", "Back Door & Latch", "Door_Latch", CameraFixType.CloseAndLatch, false, "Hold Door Latch to close & lock!")
            };

            for (int i = 0; i < specs.Length; i++)
            {
                string fPath = $"{DataDir}/Fault_{specs[i].id}.asset";
                CameraFaultData fd = AssetDatabase.LoadAssetAtPath<CameraFaultData>(fPath);
                if (fd == null)
                {
                    fd = ScriptableObject.CreateInstance<CameraFaultData>();
                    AssetDatabase.CreateAsset(fd, fPath);
                }
                fd.id = specs[i].id;
                fd.displayName = specs[i].label;
                fd.brokenNodeName = specs[i].node;
                fd.correctNodeName = specs[i].node;
                fd.fixType = specs[i].fix;
                fd.requiresFlashReveal = specs[i].flash;
                fd.hint = specs[i].hint;
                fd.holdDuration = 0.75f;
                EditorUtility.SetDirty(fd);
                data.faults.Add(fd);
            }

            EditorUtility.SetDirty(data);
            return data;
        }

        private static Button CreateRoundHudButton(Transform parent, string name, string label, TMP_FontAsset font, Vector2 min, Vector2 max, Color color, out Image fillImg, out TextMeshProUGUI lbl)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(Outline));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Image img = go.GetComponent<Image>();
            img.color = color;
            img.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            img.preserveAspect = true;
            Outline ol = go.GetComponent<Outline>();
            ol.effectColor = Color.white;
            ol.effectDistance = new Vector2(2f, -2f);

            GameObject fillGo = new GameObject("CooldownFill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fillGo.transform.SetParent(go.transform, false);
            RectTransform frt = fillGo.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
            fillImg = fillGo.GetComponent<Image>();
            fillImg.sprite = img.sprite;
            fillImg.color = new Color(0f, 0f, 0f, 0.55f);
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Radial360;
            fillImg.fillAmount = 0f;
            fillImg.raycastTarget = false;

            GameObject txtGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(go.transform, false);
            RectTransform trt = txtGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            lbl = txtGo.GetComponent<TextMeshProUGUI>();
            if (font != null) lbl.font = font;
            lbl.text = label;
            lbl.alignment = TextAlignmentOptions.Center;
            lbl.fontSize = 20f;
            lbl.fontStyle = FontStyles.Bold;
            lbl.color = Color.white;
            lbl.raycastTarget = false;

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            return btn;
        }

        private static GameObject CreatePausePopup(Transform parent, TMP_FontAsset font, out Button resumeBtn, out Button homeBtn)
        {
            GameObject overlay = new GameObject("PausePopup", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            overlay.transform.SetParent(parent, false);
            RectTransform ort = overlay.GetComponent<RectTransform>();
            ort.anchorMin = Vector2.zero; ort.anchorMax = Vector2.one;
            ort.offsetMin = Vector2.zero; ort.offsetMax = Vector2.zero;
            overlay.GetComponent<Image>().color = new Color(0.05f, 0.06f, 0.12f, 0.72f);

            GameObject card = new GameObject("Card", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            card.transform.SetParent(overlay.transform, false);
            RectTransform crt = card.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.18f, 0.34f); crt.anchorMax = new Vector2(0.82f, 0.66f);
            crt.offsetMin = Vector2.zero; crt.offsetMax = Vector2.zero;
            card.GetComponent<Image>().color = new Color(0.98f, 0.94f, 0.85f, 1f);

            GameObject tGo = new GameObject("Title", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            tGo.transform.SetParent(card.transform, false);
            RectTransform trt = tGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.1f, 0.65f); trt.anchorMax = new Vector2(0.9f, 0.90f);
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            TextMeshProUGUI t = tGo.GetComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = "Paused"; t.fontSize = 36f; t.fontStyle = FontStyles.Bold;
            t.color = new Color(0.26f, 0.14f, 0.04f, 1f); t.alignment = TextAlignmentOptions.Center;

            resumeBtn = CreateSimpleBtn(card.transform, "ResumeButton", "Resume", font, new Vector2(0.15f, 0.36f), new Vector2(0.85f, 0.56f), new Color(0.18f, 0.72f, 0.24f, 1f));
            homeBtn = CreateSimpleBtn(card.transform, "WorkshopButton", "Workshop", font, new Vector2(0.15f, 0.12f), new Vector2(0.85f, 0.30f), new Color(0.92f, 0.52f, 0.12f, 1f));
            overlay.SetActive(false);
            return overlay;
        }

        private static Button CreateSimpleBtn(Transform parent, string name, string label, TMP_FontAsset font, Vector2 min, Vector2 max, Color col)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = min; rt.anchorMax = max;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            Image img = go.GetComponent<Image>(); img.color = col;
            GameObject lGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            lGo.transform.SetParent(go.transform, false);
            RectTransform lrt = lGo.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;
            TextMeshProUGUI l = lGo.GetComponent<TextMeshProUGUI>();
            if (font != null) l.font = font;
            l.text = label; l.fontSize = 26f; l.color = Color.white; l.alignment = TextAlignmentOptions.Center;
            l.raycastTarget = false;
            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            return btn;
        }

        private static TextMeshProUGUI CreateStepLabel(Transform parent, TMP_FontAsset font)
        {
            GameObject go = new GameObject("StepSummaryText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.08f, 0.818f); rt.anchorMax = new Vector2(0.92f, 0.854f);
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = "1. Tap Flash to reveal hidden damage";
            tmp.fontSize = 20f;
            tmp.color = new Color(1f, 0.96f, 0.85f, 1f);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button FindButton(string goName)
        {
            GameObject go = GameObject.Find(goName);
            return go != null ? go.GetComponent<Button>() : null;
        }

        private static Sprite LoadSprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        private static void RemoveIfExists<T>(GameObject go) where T : Component
        {
            T[] comps = go.GetComponents<T>();
            for (int i = 0; i < comps.Length; i++) Object.DestroyImmediate(comps[i]);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int idx = path.LastIndexOf('/');
            string parent = path.Substring(0, idx);
            string name = path.Substring(idx + 1);
            AssetDatabase.CreateFolder(parent, name);
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == scenePath)
                {
                    scenes[i].enabled = true;
                    EditorBuildSettings.scenes = scenes.ToArray();
                    return;
                }
            }
            scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
#endif
