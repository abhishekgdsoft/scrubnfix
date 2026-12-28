using System;
using System.Collections.Generic;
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

namespace CrazyRepair.Editor
{
    /// <summary>
    /// Builds Assets/Scenes/ReassembleScene.unity (UI-only Start Repair workbench screen)
    /// with a clean central Model3DStage anchor reserved for the user's future 3D device models.
    /// </summary>
    public static class CrazyRepairReassembleBuilder
    {
        public const string ReassembleScenePath = "Assets/Scenes/ReassembleScene.unity";
        private const string HomeScenePath = "Assets/Scenes/HomeScene.unity";
        private const string WorkshopScenePath = "Assets/Scenes/WorkshopScene.unity";

        [MenuItem("Crazy Repair/Build Reassemble UI Scene")]
        public static void BuildReassembleScene()
        {
            BrickGameAndMatImporter.EnsureMatAndDevicesReady();
            CrazyRepairFontAndTextPresets.EnsureAll(
                out TMP_FontAsset displayFont,
                out TMP_FontAsset cleanFont,
                out Material yellowMat,
                out Material greenMat,
                out Material orangeMat,
                out Material whiteMat,
                out Material subDarkMat,
                out Material subLightMat);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Camera (3D stage over BackgroundCanvas, under RepairCanvas HUD)
            GameObject camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            Camera cam = camGo.GetComponent<Camera>();
            cam.orthographic = false;
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 30f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.10f, 0.18f, 1f);
            camGo.transform.position = new Vector3(0f, 0.52f, -0.74f);
            camGo.transform.LookAt(new Vector3(0f, 0.04f, 0f));

            // Lighting for 3D Workshop Tools
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.76f, 0.80f, 0.90f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.58f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.38f, 0.30f, 0.25f);

            GameObject keyLightGo = new GameObject("Key Directional Light");
            Light keyLight = keyLightGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(1.0f, 0.96f, 0.88f);
            keyLight.intensity = 1.65f;
            keyLight.shadows = LightShadows.Soft;
            keyLight.shadowStrength = 0.65f;
            keyLightGo.transform.rotation = Quaternion.Euler(50f, -32f, 0f);

            GameObject fillLightGo = new GameObject("Fill Light");
            Light fillLight = fillLightGo.AddComponent<Light>();
            fillLight.type = LightType.Directional;
            fillLight.color = new Color(0.80f, 0.88f, 1.0f);
            fillLight.intensity = 0.55f;
            fillLight.shadows = LightShadows.None;
            fillLightGo.transform.rotation = Quaternion.Euler(35f, 145f, 0f);

            // 3D Stage Anchor for active tools & Brick Game device
            GameObject modelStage = new GameObject("Model3DStage");
            modelStage.transform.position = Vector3.zero;
            WorkshopToolStageRotator toolRotator = modelStage.AddComponent<WorkshopToolStageRotator>();

            GameObject deviceStage = new GameObject("Device3DStage");
            deviceStage.transform.position = new Vector3(-0.045f, 0.012f, 0f);
            deviceStage.transform.localRotation = Quaternion.Euler(14f, 180f, 0f);
            deviceStage.transform.localScale = Vector3.one * 1.56f;

            GameObject placementGo = new GameObject("MatPlacementManager");
            MatPlacementManager matMgr = placementGo.AddComponent<MatPlacementManager>();
            GameObject bowlAnchor = new GameObject("ScrewBowlAnchor");
            bowlAnchor.transform.SetParent(placementGo.transform, false);
            bowlAnchor.transform.position = new Vector3(-0.045f, 0.014f, 0.215f);
            matMgr.Configure(new Vector2(0.21f, 0.29f), 0.012f, bowlAnchor.transform);

            GadgetRepairController repairCtrl = deviceStage.AddComponent<GadgetRepairController>();

            SerializedObject rotatorSo = new SerializedObject(toolRotator);
            rotatorSo.FindProperty("deviceStage").objectReferenceValue = deviceStage.transform;
            rotatorSo.ApplyModifiedPropertiesWithoutUndo();

            BrickGameStateController stateCtrl = deviceStage.AddComponent<BrickGameStateController>();
            SerializedObject stateSo = new SerializedObject(stateCtrl);
            GameObject dirtyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BrickGameAndMatImporter.DirtyConsolePrefabPath);
            stateSo.FindProperty("dirtyAssembledPrefab").objectReferenceValue = dirtyPrefab;
            stateSo.FindProperty("dirtyExplodedPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(BrickGameAndMatImporter.DirtyExplodedPrefabPath);
            stateSo.FindProperty("cleanExplodedPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(BrickGameAndMatImporter.CleanExplodedPrefabPath);
            stateSo.FindProperty("cleanAssembledPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(BrickGameAndMatImporter.CleanConsolePrefabPath);
            stateSo.ApplyModifiedPropertiesWithoutUndo();

            Interactable3DObject interactable = deviceStage.AddComponent<Interactable3DObject>();
            interactable.SetToolStageToIgnore(modelStage.transform);
            interactable.SetAllowMove(false);

            // EditMode preview child (BrickGameStateController.Awake replaces with exclusive managed instances at Play Mode)
            if (dirtyPrefab != null)
            {
                GameObject brickInst = (GameObject)PrefabUtility.InstantiatePrefab(dirtyPrefab, deviceStage.transform);
                brickInst.name = "BrickGame_DirtyPreview";
                brickInst.transform.localPosition = Vector3.zero;
                brickInst.transform.localRotation = Quaternion.identity;
                brickInst.transform.localScale = Vector3.one;
            }

            // EventSystem
            GameObject esGo = new GameObject("EventSystem", typeof(EventSystem));
            Type inputModuleType = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (inputModuleType != null) esGo.AddComponent(inputModuleType);
            else esGo.AddComponent<StandaloneInputModule>();

            // BackgroundCanvas (ScreenSpaceCamera behind Model3DStage so 3D tools render on top of the workbench mat)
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

            // RepairCanvas (1080x1920 Portrait HUD Overlay)
            GameObject canvasGo = new GameObject("RepairCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            Canvas repairCanvas = canvasGo.GetComponent<Canvas>();
            repairCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            repairCanvas.sortingOrder = 10;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Reusable SceneTransitionRoot (handles both RepairCanvas UI and Model3DStage/Main Camera)
            GameObject transitionRootGo = new GameObject("ReassembleTransitionRoot", typeof(CrazyRepair.Managers.SceneTransitionRoot));
            transitionRootGo.GetComponent<CrazyRepair.Managers.SceneTransitionRoot>().Configure(
                canvasGo.GetComponent<RectTransform>(),
                canvasGo.GetComponent<CanvasGroup>(),
                modelStage.transform,
                cam);

            // A. Workshop Background + Warm Glow + Vignette (on BackgroundCanvas behind 3D stage)
            Image background = CreateImage("Background", bgCanvasGo.transform, LoadSprite("Assets/Art/Backgrounds/Workshop_Main_Background_HD.png"), new Color(0.84f, 0.80f, 0.88f, 1f));
            SetAnchors(background.rectTransform, new Vector2(0f, 0.12f), new Vector2(1f, 1f));
            background.preserveAspect = false;
            background.raycastTarget = false;

            Image lampGlow = CreateImage("LampGlow", background.transform, LoadSprite("Assets/Art/Effects/Lamp_Glow_HD.png"), new Color(1f, 0.92f, 0.72f, 0.65f));
            SetAnchors(lampGlow.rectTransform, new Vector2(0.12f, 0.50f), new Vector2(0.88f, 0.92f));
            lampGlow.raycastTarget = false;

            Image vignette = CreateImage("EdgeVignette", background.transform, LoadSprite("Assets/Art/Effects/Edge_Vignette_HD.png"), new Color(1f, 1f, 1f, 0.55f));
            StretchFull(vignette.gameObject);
            vignette.raycastTarget = false;

            // B. Full-Area Wooden Workbench + Expanded Blue Cutting Mat (extending up to TopBar)
            Image workbench = CreateImage("WorkbenchStage", bgCanvasGo.transform, LoadSprite(BrickGameAndMatImporter.WoodBenchPath), Color.white);
            SetAnchors(workbench.rectTransform, new Vector2(0f, 0.125f), new Vector2(1f, 0.895f));
            workbench.preserveAspect = false;
            workbench.raycastTarget = false;

            Image largeMat = CreateImage("LargeRepairMat", workbench.transform, LoadSprite(BrickGameAndMatImporter.LargeMatPath), Color.white);
            SetAnchors(largeMat.rectTransform, new Vector2(0.035f, 0.055f), new Vector2(0.965f, 0.945f));
            largeMat.preserveAspect = false;
            largeMat.raycastTarget = false;

            // Compact clickable mode pill tucked cleanly right below TopBar
            Sprite navBgSprite = LoadSprite("Assets/Art/UI/Nav_Button_Bg.png");
            Button stageModeBtn = CreateSpriteButton("ModelStageHint", canvasGo.transform, navBgSprite);
            stageModeBtn.GetComponent<Image>().color = new Color(0.16f, 0.14f, 0.26f, 0.86f);
            SetAnchors(stageModeBtn.GetComponent<RectTransform>(), new Vector2(0.14f, 0.858f), new Vector2(0.86f, 0.892f));
            stageModeBtn.gameObject.AddComponent<UIButtonPressEffect>();
            TextMeshProUGUI stageHintTxt = CreateTMP("StageHintText", stageModeBtn.transform, cleanFont, "Brick Game — Drag to rotate & inspect", 19f, new Color(0.96f, 0.94f, 1f, 0.96f), TextAlignmentOptions.Center, FontStyles.Bold);
            StretchFull(stageHintTxt.gameObject);
            stageHintTxt.raycastTarget = false;

            // C. TopBar HUD (~10% top header: Back Button, Level Title, Money, Settings)
            GameObject topBar = CreateContainer("TopBar", canvasGo.transform);
            SetAnchors(topBar.GetComponent<RectTransform>(), new Vector2(0f, 0.898f), new Vector2(1f, 0.992f));

            Image topBarBg = CreateImage("TopBarBackdrop", topBar.transform, null, new Color(0.10f, 0.06f, 0.16f, 0.58f));
            SetAnchors(topBarBg.rectTransform, new Vector2(0f, -0.05f), new Vector2(1f, 1.15f));
            topBarBg.raycastTarget = false;

            Sprite navTabActiveSprite = LoadSprite("Assets/Art/UI/Nav_Tab_Active_HD.png");
            Sprite navTabInactiveSprite = LoadSprite("Assets/Art/UI/Nav_Tab_Inactive_HD.png");

            Button backBtn = CreateSpriteButton("BackButton", topBar.transform, navTabInactiveSprite);
            Image backImg = backBtn.GetComponent<Image>();
            backImg.type = Image.Type.Sliced;
            backImg.pixelsPerUnitMultiplier = 2.5f;
            backImg.preserveAspect = false;
            SetAnchors(backBtn.GetComponent<RectTransform>(), new Vector2(0.025f, 0.16f), new Vector2(0.135f, 0.84f));
            backBtn.gameObject.AddComponent<UIButtonPressEffect>();
            TextMeshProUGUI backLbl = CreateTMP("BackArrow", backBtn.transform, displayFont, "<", 34f, Color.white, TextAlignmentOptions.Center, FontStyles.Normal);
            SetAnchors(backLbl.rectTransform, new Vector2(0f, 0.08f), new Vector2(1f, 0.96f));
            backLbl.raycastTarget = false;

            TextMeshProUGUI levelTitleTxt = CreateTMP("LevelTitleText", topBar.transform, displayFont, "Level 1: Brick Game", 34f, Color.white, TextAlignmentOptions.Left, FontStyles.Normal);
            SetAnchors(levelTitleTxt.rectTransform, new Vector2(0.155f, 0.18f), new Vector2(0.64f, 0.84f));
            levelTitleTxt.enableAutoSizing = true;
            levelTitleTxt.fontSizeMin = 20f;
            levelTitleTxt.fontSizeMax = 34f;
            levelTitleTxt.characterSpacing = 2.5f;
            levelTitleTxt.raycastTarget = false;
            CrazyRepairFontAndTextPresets.AttachCartoonEffect(levelTitleTxt, CartoonText3DEffect.ThemePreset.Yellow, yellowMat);

            TextMeshProUGUI phaseSubTxt = null;

            Image moneyImg = CreateImage("MoneyDisplay", topBar.transform, LoadSprite("Assets/Art/UI/Money_Display_HD.png"), Color.white);
            SetAnchors(moneyImg.rectTransform, new Vector2(0.65f, 0.20f), new Vector2(0.86f, 0.80f));
            moneyImg.preserveAspect = true;
            moneyImg.raycastTarget = false;
            moneyImg.gameObject.AddComponent<MoneyCounterUI>();

            Sprite settingsSprite = LoadSprite("Assets/Art/UI/Settings_Icon_HD.png");
            Button settingsBtn = CreateSpriteButton("SettingsButton", topBar.transform, settingsSprite);
            SetAnchors(settingsBtn.GetComponent<RectTransform>(), new Vector2(0.875f, 0.18f), new Vector2(0.975f, 0.82f));
            settingsBtn.gameObject.AddComponent<UIButtonPressEffect>();

            // Second top phase/progress bar removed per layout spec — full space given to Blue Repair Mat
            Button[] stepBtns = new Button[0];
            Image[] stepBgs = new Image[0];
            TextMeshProUGUI[] stepLbls = new TextMeshProUGUI[0];

            // E. Status Hint Banner above Tool Tray
            Image statusBanner = CreateImage("StatusHintBanner", canvasGo.transform, navBgSprite, new Color(0.16f, 0.14f, 0.25f, 0.86f));
            SetAnchors(statusBanner.rectTransform, new Vector2(0.08f, 0.130f), new Vector2(0.92f, 0.170f));
            statusBanner.raycastTarget = false;
            TextMeshProUGUI statusHintTxt = CreateTMP("StatusHintText", statusBanner.transform, cleanFont, "Selected: Screwdriver — Ready for 3D model interaction", 20f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            StretchFull(statusHintTxt.gameObject);
            statusHintTxt.enableAutoSizing = true;
            statusHintTxt.fontSizeMin = 14f;
            statusHintTxt.fontSizeMax = 21f;
            statusHintTxt.raycastTarget = false;

            // E2. Soft Cartoon Speech-Bubble Guidance (Non-blocking, responsive 9-slice)
            GameObject bubbleGo = new GameObject("SpeechBubbleHint", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter), typeof(SpeechBubbleHintUI));
            bubbleGo.transform.SetParent(canvasGo.transform, false);
            RectTransform bubbleRt = bubbleGo.GetComponent<RectTransform>();
            bubbleRt.anchorMin = new Vector2(0.5f, 0.5f);
            bubbleRt.anchorMax = new Vector2(0.5f, 0.5f);
            bubbleRt.pivot = new Vector2(0.5f, 0.5f);
            bubbleRt.anchoredPosition = new Vector2(0f, 360f);

            Image bubbleBg = bubbleGo.GetComponent<Image>();
            bubbleBg.sprite = LoadSprite("Assets/Art/UI/Speech_Bubble_HD.png");
            bubbleBg.type = Image.Type.Sliced;
            bubbleBg.pixelsPerUnitMultiplier = 1.6f;
            bubbleBg.color = new Color(1f, 0.985f, 0.94f, 0.98f);
            bubbleBg.raycastTarget = false;
            Shadow bubbleShadow = bubbleGo.AddComponent<Shadow>();
            bubbleShadow.effectColor = new Color(0.12f, 0.06f, 0.02f, 0.28f);
            bubbleShadow.effectDistance = new Vector2(0f, -5f);

            HorizontalLayoutGroup hlg = bubbleGo.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(62, 62, 22, 28);
            hlg.spacing = 14f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            ContentSizeFitter csf = bubbleGo.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Image bubbleIcon = CreateImage("BubbleIcon", bubbleGo.transform, LoadSprite("Assets/Art/Tools/Screwdriver_HD.png"), Color.white);
            bubbleIcon.rectTransform.sizeDelta = new Vector2(56f, 56f);
            bubbleIcon.preserveAspect = true;
            bubbleIcon.raycastTarget = false;

            TextMeshProUGUI bubbleTxt = CreateTMP("BubbleText", bubbleGo.transform, cleanFont, "Hold screwdriver tip on the pulsing screw (2s)!", 22f, new Color(0.24f, 0.14f, 0.08f, 1f), TextAlignmentOptions.Center, FontStyles.Bold);
            bubbleTxt.textWrappingMode = TextWrappingModes.Normal;
            bubbleTxt.rectTransform.sizeDelta = new Vector2(290f, 72f);
            var bubbleTxtLe = bubbleTxt.gameObject.AddComponent<LayoutElement>();
            bubbleTxtLe.preferredWidth = 290f;
            bubbleTxtLe.minWidth = 140f;
            bubbleTxt.enableAutoSizing = true;
            bubbleTxt.fontSizeMin = 17f;
            bubbleTxt.fontSizeMax = 22f;
            bubbleTxt.raycastTarget = false;

            SpeechBubbleHintUI speechBubbleHint = bubbleGo.GetComponent<SpeechBubbleHintUI>();
            speechBubbleHint.Configure(bubbleRt, bubbleGo.GetComponent<CanvasGroup>(), bubbleIcon, bubbleTxt, cam);

            // F. Bottom Tool Tray Dock (3D Glossy Dock + 4 Tool Buttons)
            Image toolTrayContainer = CreateImage("BottomToolDock", canvasGo.transform, null, new Color(0.11f, 0.11f, 0.19f, 1f));
            SetAnchors(toolTrayContainer.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.125f));
            toolTrayContainer.raycastTarget = false;

            Image toolDockTray = CreateImage("ToolDockTray", toolTrayContainer.transform, LoadSprite("Assets/Art/UI/Nav_Dock_Bg_HD.png"), Color.white);
            toolDockTray.type = Image.Type.Sliced;
            toolDockTray.pixelsPerUnitMultiplier = 2f;
            SetAnchors(toolDockTray.rectTransform, new Vector2(0.012f, 0.05f), new Vector2(0.988f, 0.96f));
            toolDockTray.raycastTarget = false;

            string[] toolNames = { "Screwdriver", "Sponge", "Magnifier", "Parts Bowl" };
            Sprite[] toolSprites = {
                LoadSprite("Assets/Art/Tools/Screwdriver_HD.png"),
                LoadSprite("Assets/Art/Tools/Cleaning_Sponge_HD.png"),
                LoadSprite("Assets/Art/Tools/Magnifying_Glass_HD.png"),
                LoadSprite("Assets/Art/Tools/Screw_Bowl_HD.png")
            };
            Button[] toolBtns = new Button[4];
            Image[] toolBgs = new Image[4];
            TextMeshProUGUI[] toolLbls = new TextMeshProUGUI[4];
            for (int i = 0; i < 4; i++)
            {
                bool active = i == 0;
                float minX = 0.025f + i * 0.240f;
                float maxX = minX + 0.220f;

                Button tb = CreateSpriteButton("ToolTab_" + (i + 1), toolDockTray.transform, active ? navTabActiveSprite : navTabInactiveSprite);
                Image tbImg = tb.GetComponent<Image>();
                tbImg.type = Image.Type.Sliced;
                tbImg.pixelsPerUnitMultiplier = 2.2f;
                tbImg.preserveAspect = false;
                tbImg.color = Color.white;
                SetAnchors(tb.GetComponent<RectTransform>(), new Vector2(minX, 0.08f), new Vector2(maxX, 0.92f));
                tb.gameObject.AddComponent<UIButtonPressEffect>();

                Image tIcon = CreateImage("Icon", tb.transform, toolSprites[i], Color.white);
                SetAnchors(tIcon.rectTransform, new Vector2(0.14f, 0.31f), new Vector2(0.86f, 0.90f));
                tIcon.preserveAspect = true;
                tIcon.raycastTarget = false;

                TextMeshProUGUI tLbl = CreateTMP("Label", tb.transform, cleanFont, toolNames[i], 22f,
                    active ? new Color(0.22f, 0.10f, 0.02f, 1f) : new Color(0.95f, 0.96f, 1f, 1f),
                    TextAlignmentOptions.Center, FontStyles.Bold);
                SetAnchors(tLbl.rectTransform, new Vector2(0.04f, 0.145f), new Vector2(0.96f, 0.365f));
                tLbl.enableAutoSizing = true;
                tLbl.fontSizeMin = 13f;
                tLbl.fontSizeMax = 21f;
                tLbl.raycastTarget = false;
                Shadow tSh = tLbl.gameObject.AddComponent<Shadow>();
                tSh.effectColor = new Color(0f, 0f, 0f, 0.45f);
                tSh.effectDistance = new Vector2(0f, -2f);
                tSh.enabled = !active;

                toolBtns[i] = tb;
                toolBgs[i] = tbImg;
                toolLbls[i] = tLbl;
            }

            // G. Settings Modal Popup
            GameObject popupContainer = CreateContainer("PopupContainer", canvasGo.transform);
            StretchFull(popupContainer);

            Sprite notebookSprite = LoadSprite("Assets/Art/UI/Notebook_BG_HD.png");
            Sprite ribbonSprite = LoadSprite("Assets/Art/UI/Ribbon_Banner_HD.png");
            Sprite closeHdSprite = LoadSprite("Assets/Art/UI/Close_Button_HD.png");
            Sprite toggleOnSprite = LoadSprite("Assets/Art/UI/Toggle_On_HD.png");
            Sprite toggleOffSprite = LoadSprite("Assets/Art/UI/Toggle_Off_HD.png");

            GameObject settingsPopup = new GameObject("SettingsPopup", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
            settingsPopup.transform.SetParent(popupContainer.transform, false);
            settingsPopup.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.68f);
            StretchFull(settingsPopup);

            GameObject settingsCard = new GameObject("SettingsCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup), typeof(SubscreenPopIn));
            settingsCard.transform.SetParent(settingsPopup.transform, false);
            Image cardBg = settingsCard.GetComponent<Image>();
            cardBg.sprite = notebookSprite;
            cardBg.preserveAspect = false;
            SetAnchors(settingsCard.GetComponent<RectTransform>(), new Vector2(0.05f, 0.22f), new Vector2(0.95f, 0.78f));

            Button settingsCloseBtn = CreateSpriteButton("CloseButton", settingsCard.transform, closeHdSprite);
            SetAnchors(settingsCloseBtn.GetComponent<RectTransform>(), new Vector2(0.86f, 0.89f), new Vector2(0.99f, 0.99f));
            settingsCloseBtn.gameObject.AddComponent<UIButtonPressEffect>();

            Image hdrBadge = CreateImage("HeaderIconBg", settingsCard.transform, navBgSprite, new Color(0.26f, 0.18f, 0.34f, 0.94f));
            SetAnchors(hdrBadge.rectTransform, new Vector2(0.14f, 0.85f), new Vector2(0.265f, 0.94f));
            hdrBadge.raycastTarget = false;
            Image hdrIcon = CreateImage("HeaderIcon", hdrBadge.transform, settingsSprite, Color.white);
            SetAnchors(hdrIcon.rectTransform, new Vector2(0.14f, 0.14f), new Vector2(0.86f, 0.86f));
            hdrIcon.preserveAspect = true;
            hdrIcon.raycastTarget = false;

            TextMeshProUGUI sTitleTxt = CreateTMP("TitleText", settingsCard.transform, displayFont, "Settings", 46f, Color.white, TextAlignmentOptions.Left, FontStyles.Normal);
            SetAnchors(sTitleTxt.rectTransform, new Vector2(0.29f, 0.85f), new Vector2(0.84f, 0.94f));
            sTitleTxt.raycastTarget = false;
            CrazyRepairFontAndTextPresets.AttachCartoonEffect(sTitleTxt, CartoonText3DEffect.ThemePreset.Orange, orangeMat);

            Image ribbon = CreateImage("RibbonBanner", settingsCard.transform, ribbonSprite, Color.white);
            SetAnchors(ribbon.rectTransform, new Vector2(0.16f, 0.75f), new Vector2(0.86f, 0.83f));
            ribbon.preserveAspect = false;
            ribbon.raycastTarget = false;
            TextMeshProUGUI ribbonTxt = CreateTMP("RibbonText", ribbon.transform, cleanFont, "Repair Options", 24f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            StretchFull(ribbonTxt.gameObject);
            ribbonTxt.raycastTarget = false;

            Button soundBtn = CreateSettingsRow("SoundRow", settingsCard.transform, navBgSprite, cleanFont, "Sound: ON", toggleOnSprite, 0.56f, 0.69f, out TextMeshProUGUI soundTxt, out Image soundImg);
            Button vibBtn = CreateSettingsRow("VibrationRow", settingsCard.transform, navBgSprite, cleanFont, "Vibration: ON", toggleOnSprite, 0.40f, 0.53f, out TextMeshProUGUI vibTxt, out Image vibImg);

            Button backWorkshopBtn = CreateSpriteButton("BackToWorkshopButton", settingsCard.transform, navBgSprite);
            backWorkshopBtn.GetComponent<Image>().color = new Color(0.20f, 0.56f, 0.88f, 1f);
            backWorkshopBtn.GetComponent<Image>().preserveAspect = false;
            SetAnchors(backWorkshopBtn.GetComponent<RectTransform>(), new Vector2(0.12f, 0.18f), new Vector2(0.49f, 0.28f));
            backWorkshopBtn.gameObject.AddComponent<UIButtonPressEffect>();
            TextMeshProUGUI bwLbl = CreateTMP("Label", backWorkshopBtn.transform, cleanFont, "Workshop", 22f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            StretchFull(bwLbl.gameObject);
            bwLbl.raycastTarget = false;

            Button returnHomeBtn = CreateSpriteButton("ReturnHomeButton", settingsCard.transform, navBgSprite);
            returnHomeBtn.GetComponent<Image>().color = new Color(0.86f, 0.46f, 0.16f, 1f);
            returnHomeBtn.GetComponent<Image>().preserveAspect = false;
            SetAnchors(returnHomeBtn.GetComponent<RectTransform>(), new Vector2(0.53f, 0.18f), new Vector2(0.90f, 0.28f));
            returnHomeBtn.gameObject.AddComponent<UIButtonPressEffect>();
            TextMeshProUGUI rhLbl = CreateTMP("Label", returnHomeBtn.transform, cleanFont, "Home Page", 22f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            StretchFull(rhLbl.gameObject);
            rhLbl.raycastTarget = false;

            settingsPopup.SetActive(false);

            // G1b. Repair Complete Top Ribbon Banner (Beat 1 Showcase, hidden by default)
            Sprite ribbonBannerSprite = LoadSprite("Assets/Art/UI/Ribbon_Banner_HD.png");
            Sprite checkBadgeSprite = LoadSprite("Assets/Art/UI/Check_Badge_HD.png");
            Sprite starSprite = LoadSprite("Assets/Art/UI/Gold_Star.png");
            Sprite polaroidSprite = LoadSprite("Assets/Art/UI/Polaroid_Card_HD.png");
            Sprite brickHdSprite = LoadSprite("Assets/Art/Items/Brick_Game_HD.png");
            Sprite moneyIconSprite = LoadSprite("Assets/Art/UI/Cash_Stack_Icon_HD.png");
            Sprite greenBtnSprite = LoadSprite("Assets/Art/UI/Mode_Card_Green_HD.png");
            Sprite playTriSprite = LoadSprite("Assets/Art/UI/Play_Button.png");
            Sprite homeIconSprite = LoadSprite("Assets/Art/UI/Home_Icon_White_HD.png");
            Sprite replayIconSprite = LoadSprite("Assets/Art/UI/Replay_Icon_HD.png");

            GameObject repairBanner = new GameObject("RepairCompleteBanner", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
            repairBanner.transform.SetParent(popupContainer.transform, false);
            Image rbImg = repairBanner.GetComponent<Image>();
            rbImg.sprite = ribbonBannerSprite;
            rbImg.color = new Color(0.24f, 0.80f, 0.30f, 1f);
            rbImg.preserveAspect = true;
            SetAnchors(repairBanner.GetComponent<RectTransform>(), new Vector2(0.10f, 0.72f), new Vector2(0.90f, 0.87f));

            Image checkBadge = CreateImage("CheckBadge", repairBanner.transform, checkBadgeSprite, Color.white);
            SetAnchors(checkBadge.rectTransform, new Vector2(0.41f, 0.72f), new Vector2(0.59f, 1.12f));
            checkBadge.preserveAspect = true;
            checkBadge.raycastTarget = false;

            TextMeshProUGUI bannerTxt = CreateTMP("BannerText", repairBanner.transform, displayFont, "Repair Complete!", 34f, Color.white, TextAlignmentOptions.Center, FontStyles.Normal);
            SetAnchors(bannerTxt.rectTransform, new Vector2(0.12f, 0.22f), new Vector2(0.88f, 0.74f));
            bannerTxt.raycastTarget = false;
            CrazyRepairFontAndTextPresets.AttachCartoonEffect(bannerTxt, CartoonText3DEffect.ThemePreset.Green, greenMat);
            repairBanner.SetActive(false);

            // G2. Level Complete Modal (Beat 2 Reward Card, Pop & Bounce + ConfettiBurstUI, hidden by default)
            GameObject completePopup = new GameObject("RepairCompletePopup", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
            completePopup.transform.SetParent(popupContainer.transform, false);
            completePopup.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.68f);
            StretchFull(completePopup);

            GameObject cardSlot = CreateContainer("CardSlot", completePopup.transform);
            SetAnchors(cardSlot.GetComponent<RectTransform>(), new Vector2(0.03f, 0.11f), new Vector2(0.97f, 0.87f));

            GameObject completeCard = new GameObject("Card", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
            completeCard.transform.SetParent(cardSlot.transform, false);
            Image completeCardBg = completeCard.GetComponent<Image>();
            completeCardBg.sprite = notebookSprite;
            completeCardBg.preserveAspect = false;
            StretchFull(completeCard);
            AspectRatioFitter cardFitter = completeCard.AddComponent<AspectRatioFitter>();
            cardFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            cardFitter.aspectRatio = 0.78f;

            // 3 Arched Gold Stars at Top
            Image starLeft = CreateImage("Star1", completeCard.transform, starSprite, Color.white);
            SetAnchors(starLeft.rectTransform, new Vector2(0.24f, 0.86f), new Vector2(0.415f, 1.01f));
            starLeft.preserveAspect = true;
            starLeft.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 14f);

            Image starCenter = CreateImage("Star2", completeCard.transform, starSprite, Color.white);
            SetAnchors(starCenter.rectTransform, new Vector2(0.415f, 0.90f), new Vector2(0.645f, 1.08f));
            starCenter.preserveAspect = true;

            Image starRight = CreateImage("Star3", completeCard.transform, starSprite, Color.white);
            SetAnchors(starRight.rectTransform, new Vector2(0.645f, 0.86f), new Vector2(0.82f, 1.01f));
            starRight.preserveAspect = true;
            starRight.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -14f);

            GameObject confettiGo = CreateContainer("ConfettiBurst", completeCard.transform);
            SetAnchors(confettiGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.72f));
            ConfettiBurstUI confettiUi = confettiGo.AddComponent<ConfettiBurstUI>();

            TextMeshProUGUI completeTitle = CreateTMP("TitleText", completeCard.transform, cleanFont, "Level Complete!", 44f, new Color(0.28f, 0.13f, 0.05f, 1f), TextAlignmentOptions.Center, FontStyles.Bold);
            SetAnchors(completeTitle.rectTransform, new Vector2(0.18f, 0.735f), new Vector2(0.88f, 0.845f));
            completeTitle.enableAutoSizing = true;
            completeTitle.fontSizeMin = 36f;
            completeTitle.fontSizeMax = 46f;
            completeTitle.raycastTarget = false;

            // Left: Tilted Polaroid Photo of Repaired Brick Game (clears left spiral rings)
            Image polaroid = CreateImage("PolaroidPhoto", completeCard.transform, polaroidSprite, Color.white);
            SetAnchors(polaroid.rectTransform, new Vector2(0.175f, 0.405f), new Vector2(0.515f, 0.700f));
            polaroid.preserveAspect = true;
            polaroid.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 5f);
            Image polaroidDevice = CreateImage("DevicePreview", polaroid.transform, brickHdSprite, Color.white);
            SetAnchors(polaroidDevice.rectTransform, new Vector2(0.16f, 0.24f), new Vector2(0.84f, 0.84f));
            polaroidDevice.preserveAspect = true;

            // Right: Reward Section (+12 Cash & +3 Stars — rounded panel/pills styled at runtime too)
            TextMeshProUGUI rewardLbl = CreateTMP("RewardLabel", completeCard.transform, cleanFont, "Reward", 24f, new Color(0.32f, 0.16f, 0.04f, 1f), TextAlignmentOptions.Center, FontStyles.Normal);
            SetAnchors(rewardLbl.rectTransform, new Vector2(0.595f, 0.612f), new Vector2(0.820f, 0.678f));
            rewardLbl.enableAutoSizing = true;
            rewardLbl.fontSizeMin = 20f;
            rewardLbl.fontSizeMax = 25f;
            rewardLbl.raycastTarget = false;

            Image cashRewardImg = CreateImage("CashIcon", completeCard.transform, moneyIconSprite, Color.white);
            SetAnchors(cashRewardImg.rectTransform, new Vector2(0.550f, 0.490f), new Vector2(0.698f, 0.598f));
            cashRewardImg.preserveAspect = true;
            TextMeshProUGUI cashTxt = CreateTMP("CashAmount", completeCard.transform, cleanFont, "+12", 28f, new Color(0.13f, 0.47f, 0.14f, 1f), TextAlignmentOptions.Center, FontStyles.Normal);
            SetAnchors(cashTxt.rectTransform, new Vector2(0.548f, 0.422f), new Vector2(0.700f, 0.482f));
            cashTxt.enableAutoSizing = true;
            cashTxt.fontSizeMin = 24f;
            cashTxt.fontSizeMax = 29f;

            Image starRewardImg = CreateImage("StarIcon", completeCard.transform, starSprite, Color.white);
            SetAnchors(starRewardImg.rectTransform, new Vector2(0.718f, 0.490f), new Vector2(0.866f, 0.598f));
            starRewardImg.preserveAspect = true;
            TextMeshProUGUI starTxt = CreateTMP("StarAmount", completeCard.transform, cleanFont, "+3", 28f, new Color(0.60f, 0.36f, 0.04f, 1f), TextAlignmentOptions.Center, FontStyles.Normal);
            SetAnchors(starTxt.rectTransform, new Vector2(0.716f, 0.422f), new Vector2(0.868f, 0.482f));
            starTxt.enableAutoSizing = true;
            starTxt.fontSizeMin = 24f;
            starTxt.fontSizeMax = 29f;

            // Green Next Level Button (centered on cream page x=0.513; golden border & centered play triangle added at runtime too)
            Button nextLevelBtn = CreateSpriteButton("NextLevelButton", completeCard.transform, greenBtnSprite != null ? greenBtnSprite : navTabActiveSprite);
            Image nlImg = nextLevelBtn.GetComponent<Image>();
            nlImg.type = Image.Type.Sliced;
            nlImg.pixelsPerUnitMultiplier = 1.6f;
            nlImg.preserveAspect = false;
            SetAnchors(nextLevelBtn.GetComponent<RectTransform>(), new Vector2(0.160f, 0.215f), new Vector2(0.866f, 0.345f));
            nextLevelBtn.gameObject.AddComponent<UIButtonPressEffect>();
            GameObject nlGroup = new GameObject("NextLevelContent", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            nlGroup.transform.SetParent(nextLevelBtn.transform, false);
            RectTransform nlGroupRt = nlGroup.GetComponent<RectTransform>();
            nlGroupRt.anchorMin = new Vector2(0.5f, 0.5f);
            nlGroupRt.anchorMax = new Vector2(0.5f, 0.5f);
            nlGroupRt.pivot = new Vector2(0.5f, 0.5f);
            nlGroupRt.anchoredPosition = Vector2.zero;
            HorizontalLayoutGroup nlHlg = nlGroup.GetComponent<HorizontalLayoutGroup>();
            nlHlg.childAlignment = TextAnchor.MiddleCenter;
            nlHlg.spacing = 22f;
            nlHlg.padding = new RectOffset(0, 0, 0, 0);
            nlHlg.childControlWidth = true;
            nlHlg.childControlHeight = true;
            nlHlg.childForceExpandWidth = false;
            nlHlg.childForceExpandHeight = false;
            ContentSizeFitter nlCsf = nlGroup.GetComponent<ContentSizeFitter>();
            nlCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            nlCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            TextMeshProUGUI nlLbl = CreateTMP("Label", nlGroup.transform, cleanFont, "Next Level", 68f, Color.white, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            nlLbl.margin = Vector4.zero;
            nlLbl.textWrappingMode = TextWrappingModes.NoWrap;
            nlLbl.enableAutoSizing = false;
            nlLbl.fontSize = 68f;
            nlLbl.raycastTarget = false;
            Shadow nlSh = nlLbl.gameObject.AddComponent<Shadow>();
            nlSh.effectColor = new Color(0.04f, 0.25f, 0.06f, 0.50f);
            nlSh.effectDistance = new Vector2(1.5f, -1.5f);

            // Bottom Equal-Size Orange Buttons: Home & Replay inside centered HorizontalLayoutGroup row
            GameObject actionRow = new GameObject("HomeReplayRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            actionRow.transform.SetParent(completeCard.transform, false);
            SetAnchors(actionRow.GetComponent<RectTransform>(), new Vector2(0.160f, 0.072f), new Vector2(0.866f, 0.172f));
            HorizontalLayoutGroup rowHlg = actionRow.GetComponent<HorizontalLayoutGroup>();
            rowHlg.childAlignment = TextAnchor.MiddleCenter;
            rowHlg.spacing = 28f;
            rowHlg.childControlWidth = true;
            rowHlg.childControlHeight = true;
            rowHlg.childForceExpandWidth = true;
            rowHlg.childForceExpandHeight = true;

            Button completeHomeBtn = CreateSpriteButton("HomeButton", actionRow.transform, navTabActiveSprite);
            Image chImg = completeHomeBtn.GetComponent<Image>();
            chImg.type = Image.Type.Sliced;
            chImg.pixelsPerUnitMultiplier = 2.0f;
            chImg.preserveAspect = false;
            chImg.color = new Color(1f, 0.58f, 0.10f, 1f);
            LayoutElement chLe = completeHomeBtn.gameObject.AddComponent<LayoutElement>();
            chLe.preferredWidth = 0f; chLe.preferredHeight = 0f; chLe.minWidth = 0f; chLe.minHeight = 0f; chLe.flexibleWidth = 1f; chLe.flexibleHeight = 1f;
            completeHomeBtn.gameObject.AddComponent<UIButtonPressEffect>();
            GameObject chGroup = new GameObject("ContentGroup", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            chGroup.transform.SetParent(completeHomeBtn.transform, false);
            RectTransform chGroupRt = chGroup.GetComponent<RectTransform>();
            chGroupRt.anchorMin = Vector2.zero; chGroupRt.anchorMax = Vector2.one;
            chGroupRt.offsetMin = new Vector2(22f, 10f); chGroupRt.offsetMax = new Vector2(-22f, -10f);
            HorizontalLayoutGroup chHlg = chGroup.GetComponent<HorizontalLayoutGroup>();
            chHlg.childAlignment = TextAnchor.MiddleCenter; chHlg.spacing = 12f;
            chHlg.childControlWidth = true; chHlg.childControlHeight = true;
            chHlg.childForceExpandWidth = false; chHlg.childForceExpandHeight = false;
            Image chIcon = CreateImage("Icon", chGroup.transform, homeIconSprite, Color.white);
            chIcon.preserveAspect = true;
            chIcon.raycastTarget = false;
            LayoutElement chIconLe = chIcon.gameObject.AddComponent<LayoutElement>();
            chIconLe.preferredWidth = 46f; chIconLe.preferredHeight = 46f; chIconLe.minWidth = 36f; chIconLe.minHeight = 36f;
            TextMeshProUGUI chLbl = CreateTMP("Label", chGroup.transform, cleanFont, "Home", 28f, Color.white, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            chLbl.textWrappingMode = TextWrappingModes.NoWrap;
            chLbl.enableAutoSizing = true;
            chLbl.fontSizeMin = 24f;
            chLbl.fontSizeMax = 30f;
            chLbl.raycastTarget = false;

            Button completeReplayBtn = CreateSpriteButton("ReplayButton", actionRow.transform, navTabActiveSprite);
            Image crImg = completeReplayBtn.GetComponent<Image>();
            crImg.type = Image.Type.Sliced;
            crImg.pixelsPerUnitMultiplier = 2.0f;
            crImg.preserveAspect = false;
            crImg.color = new Color(1f, 0.58f, 0.10f, 1f);
            LayoutElement crLe = completeReplayBtn.gameObject.AddComponent<LayoutElement>();
            crLe.preferredWidth = 0f; crLe.preferredHeight = 0f; crLe.minWidth = 0f; crLe.minHeight = 0f; crLe.flexibleWidth = 1f; crLe.flexibleHeight = 1f;
            completeReplayBtn.gameObject.AddComponent<UIButtonPressEffect>();
            GameObject crGroup = new GameObject("ContentGroup", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            crGroup.transform.SetParent(completeReplayBtn.transform, false);
            RectTransform crGroupRt = crGroup.GetComponent<RectTransform>();
            crGroupRt.anchorMin = Vector2.zero; crGroupRt.anchorMax = Vector2.one;
            crGroupRt.offsetMin = new Vector2(22f, 10f); crGroupRt.offsetMax = new Vector2(-22f, -10f);
            HorizontalLayoutGroup crHlg = crGroup.GetComponent<HorizontalLayoutGroup>();
            crHlg.childAlignment = TextAnchor.MiddleCenter; crHlg.spacing = 12f;
            crHlg.childControlWidth = true; crHlg.childControlHeight = true;
            crHlg.childForceExpandWidth = false; crHlg.childForceExpandHeight = false;
            if (replayIconSprite != null)
            {
                Image crIcon = CreateImage("Icon", crGroup.transform, replayIconSprite, Color.white);
                crIcon.preserveAspect = true;
                crIcon.raycastTarget = false;
                LayoutElement crIconLe = crIcon.gameObject.AddComponent<LayoutElement>();
                crIconLe.preferredWidth = 46f; crIconLe.preferredHeight = 46f; crIconLe.minWidth = 36f; crIconLe.minHeight = 36f;
            }
            TextMeshProUGUI crLbl = CreateTMP("Label", crGroup.transform, cleanFont, "Replay", 28f, Color.white, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            crLbl.textWrappingMode = TextWrappingModes.NoWrap;
            crLbl.enableAutoSizing = true;
            crLbl.fontSizeMin = 24f;
            crLbl.fontSizeMax = 30f;
            crLbl.raycastTarget = false;

            completePopup.SetActive(false);

            // H. RepairScreenController
            GameObject controllerGo = new GameObject("RepairScreenController");
            controllerGo.AddComponent<GameManager>();
            RepairScreenController controller = controllerGo.AddComponent<RepairScreenController>();

            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("transitionGearSprite").objectReferenceValue = settingsSprite;
            so.FindProperty("backButton").objectReferenceValue = backBtn;
            so.FindProperty("settingsButton").objectReferenceValue = settingsBtn;
            so.FindProperty("levelTitleText").objectReferenceValue = levelTitleTxt;
            so.FindProperty("phaseSubtitleText").objectReferenceValue = phaseSubTxt;
            so.FindProperty("statusHintText").objectReferenceValue = statusHintTxt;
            SetObjectArray(so.FindProperty("stepButtons"), stepBtns);
            SetObjectArray(so.FindProperty("stepBackgrounds"), stepBgs);
            SetObjectArray(so.FindProperty("stepLabels"), stepLbls);
            SetObjectArray(so.FindProperty("toolButtons"), toolBtns);
            SetObjectArray(so.FindProperty("toolBackgrounds"), toolBgs);
            SetObjectArray(so.FindProperty("toolLabels"), toolLbls);
            so.FindProperty("tabActiveSprite").objectReferenceValue = navTabActiveSprite;
            so.FindProperty("tabInactiveSprite").objectReferenceValue = navTabInactiveSprite;
            so.FindProperty("settingsPopup").objectReferenceValue = settingsPopup;
            so.FindProperty("settingsCard").objectReferenceValue = settingsCard;
            so.FindProperty("settingsCloseButton").objectReferenceValue = settingsCloseBtn;
            so.FindProperty("soundToggleButton").objectReferenceValue = soundBtn;
            so.FindProperty("soundToggleImage").objectReferenceValue = soundImg;
            so.FindProperty("soundStatusText").objectReferenceValue = soundTxt;
            so.FindProperty("vibrationToggleButton").objectReferenceValue = vibBtn;
            so.FindProperty("vibrationToggleImage").objectReferenceValue = vibImg;
            so.FindProperty("vibrationStatusText").objectReferenceValue = vibTxt;
            so.FindProperty("backToWorkshopButton").objectReferenceValue = backWorkshopBtn;
            so.FindProperty("returnHomeButton").objectReferenceValue = returnHomeBtn;
            so.FindProperty("toggleOnSprite").objectReferenceValue = toggleOnSprite;
            so.FindProperty("toggleOffSprite").objectReferenceValue = toggleOffSprite;
            so.FindProperty("repairCompleteBanner").objectReferenceValue = repairBanner;
            so.FindProperty("repairCompletePopup").objectReferenceValue = completePopup;
            so.FindProperty("repairCompleteCard").objectReferenceValue = completeCard;
            so.FindProperty("repairCompleteCloseButton").objectReferenceValue = nextLevelBtn;
            so.FindProperty("nextLevelButton").objectReferenceValue = nextLevelBtn;
            so.FindProperty("completeHomeButton").objectReferenceValue = completeHomeBtn;
            so.FindProperty("completeReplayButton").objectReferenceValue = completeReplayBtn;
            so.FindProperty("confettiBurst").objectReferenceValue = confettiUi;
            so.FindProperty("model3DStage").objectReferenceValue = modelStage.transform;
            so.FindProperty("device3DStage").objectReferenceValue = deviceStage.transform;
            so.FindProperty("matPlacementManager").objectReferenceValue = matMgr;
            so.FindProperty("gadgetRepairController").objectReferenceValue = repairCtrl;
            so.FindProperty("interactionModeButton").objectReferenceValue = stageModeBtn;
            so.FindProperty("interactionModeText").objectReferenceValue = stageHintTxt;
            so.FindProperty("speechBubbleHint").objectReferenceValue = speechBubbleHint;
            so.FindProperty("screwdriverHintSprite").objectReferenceValue = toolSprites[0];
            so.FindProperty("spongeHintSprite").objectReferenceValue = toolSprites[1];
            so.FindProperty("toolDisplayScale").floatValue = 0.78f;
            GameObject[] toolPrefabAssets =
            {
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Tools/Screwdriver_Prefab.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Tools/CleaningSponge_Prefab.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Tools/MagnifyingGlass_Prefab.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Tools/ScrewBowl_Prefab.prefab")
            };
            SetObjectArray(so.FindProperty("toolPrefabs"), toolPrefabAssets);
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ReassembleScenePath);
            EnsureAllScenesInBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[CrazyRepair] Built and saved " + ReassembleScenePath);
        }

        private static void EnsureAllScenesInBuildSettings()
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(HomeScenePath, true),
                new EditorBuildSettingsScene(WorkshopScenePath, true),
                new EditorBuildSettingsScene(ReassembleScenePath, true)
            };
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static Button CreateSettingsRow(string name, Transform parent, Sprite pillSprite, TMP_FontAsset font, string labelText, Sprite toggleSprite, float minY, float maxY, out TextMeshProUGUI statusTxt, out Image toggleImg)
        {
            Image rowBg = CreateImage(name, parent, pillSprite, new Color(1f, 0.98f, 0.92f, 0.96f));
            SetAnchors(rowBg.rectTransform, new Vector2(0.11f, minY), new Vector2(0.91f, maxY));

            statusTxt = CreateTMP("Label", rowBg.transform, font, labelText, 26f, new Color(0.22f, 0.12f, 0.08f, 1f), TextAlignmentOptions.Left, FontStyles.Bold);
            SetAnchors(statusTxt.rectTransform, new Vector2(0.06f, 0.12f), new Vector2(0.64f, 0.88f));
            statusTxt.raycastTarget = false;

            Button toggleBtn = CreateSpriteButton("ToggleButton", rowBg.transform, toggleSprite);
            SetAnchors(toggleBtn.GetComponent<RectTransform>(), new Vector2(0.66f, 0.14f), new Vector2(0.95f, 0.86f));
            toggleBtn.gameObject.AddComponent<UIButtonPressEffect>();
            toggleImg = toggleBtn.GetComponent<Image>();
            return toggleBtn;
        }

        private static void SetObjectArray(SerializedProperty prop, UnityEngine.Object[] items)
        {
            if (prop == null || items == null) return;
            prop.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
        }

        private static GameObject CreateContainer(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static Image CreateImage(string name, Transform parent, Sprite sprite, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            return img;
        }

        private static Button CreateSpriteButton(string name, Transform parent, Sprite sprite)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            return btn;
        }

        private static TextMeshProUGUI CreateTMP(string name, Transform parent, TMP_FontAsset font, string text, float size, Color color, TextAlignmentOptions align, FontStyles style)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.fontStyle = style;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return tmp;
        }

        private static Sprite LoadSprite(string path)
        {
            Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (s == null) Debug.LogWarning("[CrazyRepair] Missing sprite: " + path);
            return s;
        }

        private static void StretchFull(GameObject go)
        {
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetAnchors(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        [MenuItem("Crazy Repair/Preview/Show Level Complete Screen (Play Mode)")]
        public static void PreviewLevelCompleteScreen()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[CrazyRepair] Enter Play Mode in ReassembleScene first, then click this menu item (or press F9).");
                return;
            }

            var ctrl = UnityEngine.Object.FindFirstObjectByType<RepairScreenController>(FindObjectsInactive.Include);
            if (ctrl != null) ctrl.ShowRepairComplete();
        }
    }
}
