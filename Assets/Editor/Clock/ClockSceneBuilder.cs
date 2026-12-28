using System.Collections.Generic;
using CrazyRepair.Clock;
using CrazyRepair.Managers;
using CrazyRepair.Repair;
using CrazyRepair.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrazyRepair.Editor.Clock
{
    /// <summary>
    /// Builds Assets/Scenes/ClockGameScene.unity (portrait 9:16, matching Level 1
    /// Workshop background & blue repair mat, centered Twin-Bell Alarm Clock, and two tool buttons).
    /// </summary>
    public static class ClockSceneBuilder
    {
        public const string ClockScenePath = "Assets/Scenes/ClockGameScene.unity";

        [MenuItem("Crazy Repair/Clock/Build & Verify Clock Level")]
        public static void BuildAndVerifyClockLevel()
        {
            ClockAssetImporter.ImportAndVerifyClockAssets();
            BuildClockScene();
            bool ok = ClockAssetImporter.VerifyAllClockPrefabs();
            Debug.Log($"[ClockSceneBuilder] Verification result: {(ok ? "PASS" : "FAIL")}");
        }

        public static void BuildClockScene()
        {
            CrazyRepairFontAndTextPresets.EnsureAll(
                out TMP_FontAsset displayFont,
                out TMP_FontAsset cleanFont,
                out Material yellowMat,
                out Material greenMat,
                out Material _,
                out Material _,
                out Material _,
                out Material _);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Camera (matching ReassembleScene framing)
            GameObject camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            Camera cam = camGo.GetComponent<Camera>();
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 30f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.10f, 0.18f, 1f);
            camGo.transform.position = new Vector3(0f, 0.52f, -0.74f);
            camGo.transform.LookAt(new Vector3(0f, 0.04f, 0f));

            // 2. Single Directional Light (60 FPS mobile budget)
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.76f, 0.80f, 0.90f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.58f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.38f, 0.30f, 0.25f);

            GameObject lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.65f;
            dirLight.color = new Color(1f, 0.96f, 0.88f);
            lightGo.transform.rotation = Quaternion.Euler(50f, -32f, 0f);

            // 3. EventSystem
            GameObject esGo = new GameObject("EventSystem", typeof(EventSystem));
            System.Type inputMod = System.Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (inputMod != null) esGo.AddComponent(inputMod);
            else esGo.AddComponent<StandaloneInputModule>();

            // 4. Matching BackgroundCanvas (Workshop + Wood Workbench + Blue Repair Mat)
            GameObject bgCanvasGo = new GameObject("BackgroundCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            Canvas bgCanvas = bgCanvasGo.GetComponent<Canvas>();
            bgCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            bgCanvas.worldCamera = cam;
            bgCanvas.planeDistance = 10f;
            bgCanvas.sortingOrder = -1;
            CanvasScaler bgScaler = bgCanvasGo.GetComponent<CanvasScaler>();
            bgScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            bgScaler.referenceResolution = new Vector2(1080f, 1920f);
            bgScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            bgScaler.matchWidthOrHeight = 0.5f;

            Image background = CreateImage("Background", bgCanvasGo.transform, LoadSprite("Assets/Art/Backgrounds/Workshop_Main_Background_HD.png"), new Color(0.84f, 0.80f, 0.88f, 1f));
            SetAnchors(background.rectTransform, new Vector2(0f, 0.12f), new Vector2(1f, 1f));

            Image lampGlow = CreateImage("LampGlow", background.transform, LoadSprite("Assets/Art/Effects/Lamp_Glow_HD.png"), new Color(1f, 0.92f, 0.72f, 0.65f));
            SetAnchors(lampGlow.rectTransform, new Vector2(0.12f, 0.50f), new Vector2(0.88f, 0.92f));

            Image vignette = CreateImage("EdgeVignette", background.transform, LoadSprite("Assets/Art/Effects/Edge_Vignette_HD.png"), new Color(1f, 1f, 1f, 0.55f));
            SetAnchors(vignette.rectTransform, Vector2.zero, Vector2.one);

            Image workbench = CreateImage("WorkbenchStage", bgCanvasGo.transform, LoadSprite(BrickGameAndMatImporter.WoodBenchPath), Color.white);
            SetAnchors(workbench.rectTransform, new Vector2(0f, 0.125f), new Vector2(1f, 0.895f));

            Image largeMat = CreateImage("LargeRepairMat", workbench.transform, LoadSprite(BrickGameAndMatImporter.LargeMatPath), Color.white);
            SetAnchors(largeMat.rectTransform, new Vector2(0.035f, 0.055f), new Vector2(0.965f, 0.945f));

            // 5. Centered Medium-Sized Clock Root + Top-Left Mat Screw Tray Slots
            LevelData levelData = AssetDatabase.LoadAssetAtPath<LevelData>(ClockAssetImporter.LevelDataPath);
            GameObject brokenPf = AssetDatabase.LoadAssetAtPath<GameObject>(ClockAssetImporter.BrokenPrefabPath);
            GameObject clockInst = brokenPf != null ? (GameObject)PrefabUtility.InstantiatePrefab(brokenPf) : new GameObject("Clock_Broken");
            clockInst.transform.position = new Vector3(-0.02f, 0.035f, 0f);
            clockInst.transform.localRotation = Quaternion.Euler(14f, 180f, 0f);
            clockInst.transform.localScale = Vector3.one * 1.38f;
            ClockController clockCtrl = clockInst.GetComponent<ClockController>();
            if (clockCtrl == null) clockCtrl = clockInst.AddComponent<ClockController>();

            GameObject modelStage = new GameObject("Model3DStage");
            modelStage.transform.position = Vector3.zero;
            WorkshopToolStageRotator toolRotator = modelStage.AddComponent<WorkshopToolStageRotator>();
            SerializedObject rotSo = new SerializedObject(toolRotator);
            rotSo.FindProperty("deviceStage").objectReferenceValue = clockInst.transform;
            rotSo.ApplyModifiedPropertiesWithoutUndo();

            Interactable3DObject clockInteractable = clockInst.AddComponent<Interactable3DObject>();
            clockInteractable.SetToolStageToIgnore(modelStage.transform);
            clockInteractable.SetAllowMove(false);

            Transform[] traySlots = new Transform[4];
            GameObject trayGo = new GameObject("ScrewTraySlots");
            for (int i = 0; i < 4; i++)
            {
                GameObject slot = new GameObject("TraySlot_" + (i + 1));
                slot.transform.SetParent(trayGo.transform, false);
                slot.transform.position = new Vector3(-0.125f + (i % 2) * 0.022f, 0.035f, 0.175f - (i / 2) * 0.022f);
                traySlots[i] = slot.transform;
            }

            // 6. Two Tools Only inside Model3DStage (Brick-Game-style smooth 3D movement & alignment)
            GameObject sdPf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Tools/Screwdriver_Prefab.prefab");
            GameObject sdGo = sdPf != null ? (GameObject)PrefabUtility.InstantiatePrefab(sdPf, modelStage.transform) : new GameObject("ScrewdriverTool");
            sdGo.name = "ClockScrewdriver";
            sdGo.transform.localPosition = Vector3.zero;
            sdGo.transform.localRotation = Quaternion.identity;
            sdGo.transform.localScale = Vector3.one * 0.72f;
            ScrewdriverTipSensor tipSensor = sdGo.GetComponentInChildren<ScrewdriverTipSensor>(true);
            if (tipSensor != null) tipSensor.SetDeviceStage(clockInst.transform);
            ClockScrewdriverController sdCtrl = sdGo.AddComponent<ClockScrewdriverController>();
            ScrewdriverTool sdTool = sdGo.AddComponent<ScrewdriverTool>();
            sdTool.enabled = false; // ClockScrewdriverController + WorkshopToolStageRotator drive Brick-Game-style movement
            sdGo.SetActive(false);

            GameObject spPf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Tools/CleaningSponge_Prefab.prefab");
            GameObject spGo = spPf != null ? (GameObject)PrefabUtility.InstantiatePrefab(spPf, modelStage.transform) : new GameObject("SpongeTool");
            spGo.name = "ClockSponge";
            spGo.transform.localPosition = Vector3.zero;
            spGo.transform.localRotation = Quaternion.identity;
            spGo.transform.localScale = Vector3.one * 0.28f;
            SpongeTool spTool = spGo.AddComponent<SpongeTool>();
            spGo.SetActive(false);

            // 7. Portrait 9:16 HUD (Matching Level 1 TopBar + Two Tool Buttons in Bottom Dock)
            GameObject canvasGo = new GameObject("ClockHUDCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            // TopBar
            GameObject topBar = new GameObject("TopBar", typeof(RectTransform));
            topBar.transform.SetParent(canvasGo.transform, false);
            SetAnchors(topBar.GetComponent<RectTransform>(), new Vector2(0f, 0.898f), new Vector2(1f, 0.992f));
            CreateImage("TopBarBackdrop", topBar.transform, null, new Color(0.10f, 0.06f, 0.16f, 0.58f));

            Sprite navTabInactive = LoadSprite("Assets/Art/UI/Nav_Tab_Inactive_HD.png");
            Sprite navTabActive = LoadSprite("Assets/Art/UI/Nav_Tab_Active_HD.png");
            Button backBtn = CreateSpriteButton("BackButton", topBar.transform, navTabInactive, new Vector2(0.025f, 0.16f), new Vector2(0.135f, 0.84f));
            backBtn.onClick.AddListener(() => SceneManager.LoadScene("WorkshopScene"));
            TextMeshProUGUI backLbl = CreateText("BackArrow", backBtn.transform, Vector2.zero, Vector2.one, "<", 34f, displayFont);
            backLbl.raycastTarget = false;

            TextMeshProUGUI levelTitle = CreateText("LevelTitleText", topBar.transform, new Vector2(0.155f, 0.18f), new Vector2(0.66f, 0.84f), "Level 2: Alarm Clock", 32f, displayFont, TextAlignmentOptions.Left);
            CrazyRepairFontAndTextPresets.AttachCartoonEffect(levelTitle, CartoonText3DEffect.ThemePreset.Yellow, yellowMat);

            Image moneyImg = CreateImage("MoneyDisplay", topBar.transform, LoadSprite("Assets/Art/UI/Money_Display_HD.png"), Color.white);
            SetAnchors(moneyImg.rectTransform, new Vector2(0.67f, 0.20f), new Vector2(0.88f, 0.80f));
            moneyImg.preserveAspect = true;
            moneyImg.gameObject.AddComponent<MoneyCounterUI>();

            // Status Banner above dock
            Image statusBanner = CreateImage("StatusHintBanner", canvasGo.transform, LoadSprite("Assets/Art/UI/Nav_Button_Bg.png"), new Color(0.16f, 0.14f, 0.25f, 0.86f));
            SetAnchors(statusBanner.rectTransform, new Vector2(0.08f, 0.130f), new Vector2(0.92f, 0.170f));
            TextMeshProUGUI statusTxt = CreateText("StatusText", statusBanner.transform, Vector2.zero, Vector2.one, "Twin-Bell Alarm Clock — Tap Start!", 20f, cleanFont);

            GameObject sliderGo = new GameObject("ProgressBar", typeof(RectTransform), typeof(Image), typeof(Slider));
            sliderGo.transform.SetParent(canvasGo.transform, false);
            SetAnchors(sliderGo.GetComponent<RectTransform>(), new Vector2(0.16f, 0.858f), new Vector2(0.84f, 0.876f));
            Image sliderBg = sliderGo.GetComponent<Image>();
            sliderBg.color = new Color(0.12f, 0.10f, 0.20f, 0.78f);
            sliderBg.raycastTarget = false;
            GameObject fillArea = new GameObject("FillArea", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            SetAnchors(fillArea.GetComponent<RectTransform>(), new Vector2(0.01f, 0.15f), new Vector2(0.99f, 0.85f));
            Image fillImg = CreateImage("Fill", fillArea.transform, null, new Color(0.28f, 0.86f, 0.42f, 1f));
            SetAnchors(fillImg.rectTransform, Vector2.zero, Vector2.one);
            Slider progress = sliderGo.GetComponent<Slider>();
            progress.fillRect = fillImg.rectTransform;
            progress.interactable = false;
            progress.value = 0f;

            Button startBtn = CreateSpriteButton("StartRepairButton", canvasGo.transform, LoadSprite("Assets/Art/UI/Mode_Card_Green_HD.png"), new Vector2(0.24f, 0.19f), new Vector2(0.76f, 0.26f));
            TextMeshProUGUI startLbl = CreateText("Label", startBtn.transform, Vector2.zero, Vector2.one, "Start Repair", 32f, displayFont);
            CrazyRepairFontAndTextPresets.AttachCartoonEffect(startLbl, CartoonText3DEffect.ThemePreset.Green, greenMat);

            Button blowBtn = CreateSpriteButton("BlowButton", canvasGo.transform, navTabActive, new Vector2(0.32f, 0.19f), new Vector2(0.68f, 0.25f));
            CreateText("Label", blowBtn.transform, Vector2.zero, Vector2.one, "Blow Dust", 24f, cleanFont);

            // Bottom Tool Dock (Strictly Two Buttons: Screwdriver & Sponge)
            Image dockContainer = CreateImage("BottomToolDock", canvasGo.transform, null, new Color(0.11f, 0.11f, 0.19f, 1f));
            SetAnchors(dockContainer.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.125f));
            Image dockTray = CreateImage("ToolDockTray", dockContainer.transform, LoadSprite("Assets/Art/UI/Nav_Dock_Bg_HD.png"), Color.white);
            dockTray.type = Image.Type.Sliced;
            SetAnchors(dockTray.rectTransform, new Vector2(0.012f, 0.05f), new Vector2(0.988f, 0.96f));

            Button sdBtn = CreateToolButton("ScrewdriverButton", dockTray.transform, navTabInactive, LoadSprite("Assets/Art/Tools/Screwdriver_HD.png"), "Screwdriver", cleanFont, new Vector2(0.12f, 0.08f), new Vector2(0.46f, 0.92f));
            Button spBtn = CreateToolButton("SpongeButton", dockTray.transform, navTabInactive, LoadSprite("Assets/Art/Tools/Cleaning_Sponge_HD.png"), "Sponge", cleanFont, new Vector2(0.54f, 0.08f), new Vector2(0.88f, 0.92f));

            // Complete Popup
            GameObject popupGo = new GameObject("CompletePopup", typeof(RectTransform), typeof(Image));
            popupGo.transform.SetParent(canvasGo.transform, false);
            popupGo.GetComponent<Image>().color = new Color(0.08f, 0.06f, 0.14f, 0.92f);
            SetAnchors(popupGo.GetComponent<RectTransform>(), new Vector2(0.10f, 0.28f), new Vector2(0.90f, 0.72f));
            TextMeshProUGUI starsTxt = CreateText("StarsText", popupGo.transform, new Vector2(0.1f, 0.55f), new Vector2(0.9f, 0.85f), "Level Complete!", 42f, displayFont);
            Button replayBtn = CreateSpriteButton("ReplayButton", popupGo.transform, navTabInactive, new Vector2(0.12f, 0.12f), new Vector2(0.46f, 0.28f));
            CreateText("Label", replayBtn.transform, Vector2.zero, Vector2.one, "Replay", 26f, cleanFont);
            Button nextBtn = CreateSpriteButton("NextLevelButton", popupGo.transform, navTabActive, new Vector2(0.54f, 0.12f), new Vector2(0.88f, 0.28f));
            CreateText("Label", nextBtn.transform, Vector2.zero, Vector2.one, "Next Level", 26f, cleanFont);

            // 8. Managers & State Machine
            GameObject mgrGo = new GameObject("ClockGameManager",
                typeof(GameManager), typeof(PartMover), typeof(HandInputController),
                typeof(GearTrain), typeof(KnobController), typeof(InspectHints),
                typeof(UIManager), typeof(ClockGameStateMachine),
                typeof(ClockDefectInteractor), typeof(PartDragger));

            PartMover mover = mgrGo.GetComponent<PartMover>();
            HandInputController hand = mgrGo.GetComponent<HandInputController>();
            GearTrain gears = mgrGo.GetComponent<GearTrain>();
            KnobController knobs = mgrGo.GetComponent<KnobController>();
            InspectHints hints = mgrGo.GetComponent<InspectHints>();
            UIManager ui = mgrGo.GetComponent<UIManager>();
            ClockGameStateMachine sm = mgrGo.GetComponent<ClockGameStateMachine>();
            ClockDefectInteractor defectInteractor = mgrGo.GetComponent<ClockDefectInteractor>();
            PartDragger partDragger = mgrGo.GetComponent<PartDragger>();

            SerializedObject handSo = new SerializedObject(hand);
            handSo.FindProperty("clockRoot").objectReferenceValue = clockInst.transform;
            handSo.FindProperty("targetCamera").objectReferenceValue = cam;
            handSo.FindProperty("toolRotator").objectReferenceValue = toolRotator;
            handSo.ApplyModifiedPropertiesWithoutUndo();

            sdCtrl.Configure(tipSensor, modelStage.transform, traySlots, statusTxt);
            sdTool.Configure(cam, mover, traySlots, msg => ui.SetStatus(msg), hand);
            spTool.Configure(cam, mover, msg => ui.SetStatus(msg), hand);
            ui.Configure(sdBtn, spBtn, statusTxt, progress, blowBtn, startBtn, popupGo, starsTxt, replayBtn, nextBtn, sdTool, spTool, hand, sm);
            sm.Configure(levelData, clockCtrl, mover, hand, sdTool, spTool, gears, knobs, hints, ui);
            defectInteractor.Configure(cam, sm, clockCtrl, knobs, hand);
            partDragger.Configure(cam, sm, clockCtrl, hand);

            EditorSceneManager.SaveScene(scene, ClockScenePath);
            AddSceneToBuildSettings(ClockScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[ClockSceneBuilder] Built and saved " + ClockScenePath);
        }

        private static void AddSceneToBuildSettings(string path)
        {
            List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < list.Count; i++)
                if (list[i].path == path) return;
            list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        private static Sprite LoadSprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        private static Image CreateImage(string name, Transform parent, Sprite sprite, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, Vector2 min, Vector2 max, string txt, float size, TMP_FontAsset font, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            SetAnchors(go.GetComponent<RectTransform>(), min, max);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.text = txt;
            tmp.fontSize = size;
            tmp.alignment = align;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button CreateSpriteButton(string name, Transform parent, Sprite sprite, Vector2 min, Vector2 max)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            SetAnchors(go.GetComponent<RectTransform>(), min, max);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            return go.GetComponent<Button>();
        }

        private static Button CreateToolButton(string name, Transform parent, Sprite bgSprite, Sprite iconSprite, string label, TMP_FontAsset font, Vector2 min, Vector2 max)
        {
            Button btn = CreateSpriteButton(name, parent, bgSprite, min, max);
            Image icon = CreateImage("Icon", btn.transform, iconSprite, Color.white);
            SetAnchors(icon.rectTransform, new Vector2(0.18f, 0.30f), new Vector2(0.82f, 0.90f));
            icon.preserveAspect = true;
            CreateText("Label", btn.transform, new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.32f), label, 20f, font);
            return btn;
        }

        private static void SetAnchors(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
