using System;
using System.Collections.Generic;
using CrazyRepair.Home;
using CrazyRepair.Managers;
using CrazyRepair.UI;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrazyRepair.Editor
{
    /// <summary>
    /// Builds Assets/Scenes/HomeScene.unity (Startup Home Page) with Full HD assets and smooth animations.
    /// </summary>
    public static class CrazyRepairHomeBuilder
    {
        private const string HomeScenePath = "Assets/Scenes/HomeScene.unity";
        private const string WorkshopScenePath = "Assets/Scenes/WorkshopScene.unity";
        private const string AnimDir = "Assets/Animations/";

        [MenuItem("Crazy Repair/Build Home Scene")]
        public static void BuildHomeScene()
        {
            EnsureSpritesConfigured();
            CrazyRepairFontAndTextPresets.EnsureAll(
                out TMP_FontAsset displayFont,
                out TMP_FontAsset cleanFont,
                out Material yellowMat,
                out Material greenMat,
                out Material orangeMat,
                out Material whiteMat,
                out Material subDarkMat,
                out Material subLightMat);

            AnimatorController logoSwayCtrl = CreateLogoSwayAnimator();
            AnimatorController charCtrl = CreateHomeCharAnimator();
            AnimatorController cardPopCtrl = CreateCardPopAnimator();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Camera
            GameObject camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            Camera cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.10f, 0.14f, 1f);

            // EventSystem
            GameObject esGo = new GameObject("EventSystem", typeof(EventSystem));
            Type inputModuleType = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (inputModuleType != null) esGo.AddComponent(inputModuleType);
            else esGo.AddComponent<StandaloneInputModule>();

            // HomeCanvas (1080x1920 Portrait)
            GameObject canvasGo = new GameObject("HomeCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Reusable SceneTransitionRoot
            GameObject transitionRootGo = new GameObject("HomeTransitionRoot", typeof(CrazyRepair.Managers.SceneTransitionRoot));
            transitionRootGo.GetComponent<CrazyRepair.Managers.SceneTransitionRoot>().Configure(
                canvasGo.GetComponent<RectTransform>(),
                canvasGo.GetComponent<CanvasGroup>(),
                null,
                cam);

            // 1. Background + Glow + Vignette
            Image background = CreateImage("Background", canvasGo.transform, LoadSprite("Assets/Art/Backgrounds/Workshop_Main_Background_HD.png"), Color.white);
            StretchFull(background.gameObject);
            background.raycastTarget = false;

            Image lampGlow = CreateImage("LampGlow", background.transform, LoadSprite("Assets/Art/Effects/Lamp_Glow_HD.png"), new Color(1f, 0.92f, 0.72f, 0.75f));
            SetAnchors(lampGlow.rectTransform, new Vector2(0.05f, 0.52f), new Vector2(0.75f, 0.92f));
            lampGlow.raycastTarget = false;
            lampGlow.gameObject.AddComponent<AmbientPulse>();

            Image vignette = CreateImage("EdgeVignette", background.transform, LoadSprite("Assets/Art/Effects/Edge_Vignette_HD.png"), new Color(1f, 1f, 1f, 0.55f));
            StretchFull(vignette.gameObject);
            vignette.raycastTarget = false;

            // 2. TopBar & Hanging Logo (exact Image 2 layout)
            GameObject topBar = CreateContainer("TopBar", canvasGo.transform);
            SetAnchors(topBar.GetComponent<RectTransform>(), new Vector2(0f, 0.78f), new Vector2(1f, 1f));

            Image moneyImg = CreateImage("MoneyDisplay", topBar.transform, LoadSprite("Assets/Art/UI/Money_Display_HD.png"), Color.white);
            SetAnchors(moneyImg.rectTransform, new Vector2(0.02f, 0.65f), new Vector2(0.24f, 0.93f));
            moneyImg.preserveAspect = true;
            moneyImg.raycastTarget = false;
            moneyImg.gameObject.AddComponent<MoneyCounterUI>();

            Button moneyPlusBtn = CreateSpriteButton("MoneyPlusButton", topBar.transform, LoadSprite("Assets/Art/UI/Money_Plus_HD.png"));
            SetAnchors(moneyPlusBtn.GetComponent<RectTransform>(), new Vector2(0.215f, 0.67f), new Vector2(0.275f, 0.91f));
            moneyPlusBtn.gameObject.AddComponent<UIButtonPressEffect>();

            Button topShopBtn = CreateSpriteButton("ShopButton", topBar.transform, LoadSprite("Assets/Art/UI/Shop_Icon_HD.png"));
            SetAnchors(topShopBtn.GetComponent<RectTransform>(), new Vector2(0.29f, 0.65f), new Vector2(0.38f, 0.94f));
            topShopBtn.gameObject.AddComponent<UIButtonPressEffect>();

            Button topSettingsBtn = CreateSpriteButton("SettingsButton", topBar.transform, LoadSprite("Assets/Art/UI/Settings_Icon_HD.png"));
            SetAnchors(topSettingsBtn.GetComponent<RectTransform>(), new Vector2(0.86f, 0.65f), new Vector2(0.98f, 0.94f));
            topSettingsBtn.gameObject.AddComponent<UIButtonPressEffect>();

            // Hanging Wooden Sign Logo (centered on screen, flush with top edge)
            Image homeLogo = CreateImage("HomeLogo", topBar.transform, LoadSprite("Assets/Art/UI/Home_Logo_Banner_HD.png"), Color.white);
            SetAnchors(homeLogo.rectTransform, new Vector2(0.28f, 0.38f), new Vector2(0.72f, 1f));
            homeLogo.rectTransform.pivot = new Vector2(0.5f, 1f);
            homeLogo.preserveAspect = false;
            homeLogo.raycastTarget = false;
            homeLogo.gameObject.AddComponent<Animator>().runtimeAnimatorController = logoSwayCtrl;

            TextMeshProUGUI logoTxt = CreateTMP("LogoText", homeLogo.transform, displayFont, "ScrubNFix", 42f, Color.white, TextAlignmentOptions.Center, FontStyles.Normal);
            SetAnchors(logoTxt.rectTransform, new Vector2(0.12f, 0.14f), new Vector2(0.75f, 0.68f));
            logoTxt.enableAutoSizing = true;
            logoTxt.fontSizeMin = 26f;
            logoTxt.fontSizeMax = 44f;
            logoTxt.characterSpacing = 3.5f;
            logoTxt.lineSpacing = -10f;
            logoTxt.raycastTarget = false;
            CrazyRepairFontAndTextPresets.AttachCartoonEffect(logoTxt, CartoonText3DEffect.ThemePreset.Yellow, yellowMat);

            Image logoScrewdriver = CreateImage("LogoScrewdriver", homeLogo.transform, LoadSprite("Assets/Art/Tools/Screwdriver_HD.png"), Color.white);
            SetAnchors(logoScrewdriver.rectTransform, new Vector2(0.75f, 0.06f), new Vector2(0.98f, 0.72f));
            logoScrewdriver.preserveAspect = true;
            logoScrewdriver.raycastTarget = false;

            // 3. MainArea (Character on Left, 3 Mode Cards on Right, Workbench in Front)
            GameObject mainArea = CreateContainer("MainArea", canvasGo.transform);
            StretchFull(mainArea);

            Image homeChar = CreateImage("HomeCharacter", mainArea.transform, LoadSprite("Assets/Art/Characters/Home_Character_HD.png"), Color.white);
            SetAnchors(homeChar.rectTransform, new Vector2(-0.04f, 0.16f), new Vector2(0.46f, 0.76f));
            homeChar.rectTransform.pivot = new Vector2(0.5f, 0f);
            homeChar.preserveAspect = true;
            homeChar.raycastTarget = false;
            homeChar.gameObject.AddComponent<Animator>().runtimeAnimatorController = charCtrl;

            // 3 Glossy 3D Mode Cards on the Right (exact equal dimensions & spacing)
            Sprite playOrangeSprite = LoadSprite("Assets/Art/UI/Play_Circle_Orange_HD.png");
            Sprite playGreenSprite = LoadSprite("Assets/Art/UI/Play_Circle_Green_HD.png");
            Sprite playPurpleSprite = LoadSprite("Assets/Art/UI/Play_Circle_Purple_HD.png");
            Sprite settingsSprite = LoadSprite("Assets/Art/UI/Settings_Icon_HD.png");
            Sprite cardGearSprite = LoadSprite("Assets/Art/UI/Settings_Gear_3D_HD.png");

            Button levelModeBtn = CreateModeCard(
                "LevelModeButton",
                mainArea.transform,
                LoadSprite("Assets/Art/UI/Mode_Card_Yellow_HD.png"),
                LoadSprite("Assets/Art/Items/Brick_Game_Card_HD.png"),
                playOrangeSprite,
                displayFont,
                cleanFont,
                whiteMat,
                subDarkMat,
                "Level Mode",
                "Play structured\nrepair challenges",
                new Color(0.15f, 0.08f, 0.02f, 1f),
                new Vector2(0.395f, 0.595f),
                new Vector2(0.970f, 0.730f),
                0.06f
            );
            Image crown = CreateImage("CrownBadge", levelModeBtn.transform, LoadSprite("Assets/Art/UI/Crown_Icon_HD.png"), Color.white);
            SetAnchors(crown.rectTransform, new Vector2(0.818f, 0.79f), new Vector2(0.968f, 1.15f));
            crown.preserveAspect = true;
            crown.raycastTarget = false;

            Button endlessModeBtn = CreateModeCard(
                "EndlessModeButton",
                mainArea.transform,
                LoadSprite("Assets/Art/UI/Mode_Card_Green_HD.png"),
                LoadSprite("Assets/Art/UI/Infinity_Icon_HD.png"),
                playGreenSprite,
                displayFont,
                cleanFont,
                whiteMat,
                subLightMat,
                "Endless Mode",
                "Keep repairing\nwithout limits",
                Color.white,
                new Vector2(0.395f, 0.435f),
                new Vector2(0.970f, 0.570f),
                0.15f
            );

            Button settingsCardBtn = CreateModeCard(
                "SettingsCardButton",
                mainArea.transform,
                LoadSprite("Assets/Art/UI/Mode_Card_Purple_HD.png"),
                cardGearSprite,
                playPurpleSprite,
                displayFont,
                cleanFont,
                whiteMat,
                subLightMat,
                "Settings",
                "Sound, controls\nand game options",
                Color.white,
                new Vector2(0.395f, 0.275f),
                new Vector2(0.970f, 0.410f),
                0.24f
            );

            // Foreground Workbench (tucks character waist cleanly behind table; tools placed cleanly outside blue mat)
            Image workbench = CreateImage("Workbench", mainArea.transform, LoadSprite("Assets/Art/Backgrounds/Workbench_Counter_HD.png"), Color.white);
            SetAnchors(workbench.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.24f));
            workbench.preserveAspect = false;
            workbench.raycastTarget = false;

            Image tableWrench = CreateImage("TableWrench", workbench.transform, LoadSprite("Assets/Art/Tools/Table_Wrench_HD.png"), Color.white);
            SetAnchors(tableWrench.rectTransform, new Vector2(0.01f, 0.12f), new Vector2(0.185f, 0.44f));
            tableWrench.preserveAspect = true;
            tableWrench.raycastTarget = false;

            Image tableTool = CreateImage("TableScrewdriver", workbench.transform, LoadSprite("Assets/Art/Tools/Table_Screwdriver_HD.png"), Color.white);
            SetAnchors(tableTool.rectTransform, new Vector2(0.80f, 0.14f), new Vector2(0.985f, 0.46f));
            tableTool.preserveAspect = true;
            tableTool.raycastTarget = false;

            // 4. Settings Modal Popup
            GameObject popupContainer = CreateContainer("PopupContainer", canvasGo.transform);
            StretchFull(popupContainer);

            Sprite notebookSprite = LoadSprite("Assets/Art/UI/Notebook_BG_HD.png");
            Sprite ribbonSprite = LoadSprite("Assets/Art/UI/Ribbon_Banner_HD.png");
            Sprite closeHdSprite = LoadSprite("Assets/Art/UI/Close_Button_HD.png");
            Sprite toggleOnSprite = LoadSprite("Assets/Art/UI/Toggle_On_HD.png");
            Sprite toggleOffSprite = LoadSprite("Assets/Art/UI/Toggle_Off_HD.png");
            Sprite navBgSprite = LoadSprite("Assets/Art/UI/Nav_Button_Bg.png");

            GameObject settingsPopup = CreateModalOverlay("SettingsPopup", popupContainer.transform);
            settingsPopup.AddComponent<CanvasGroup>();
            GameObject settingsCard = CreateNotebookPanel("SettingsCard", settingsPopup.transform, notebookSprite, ribbonSprite, closeHdSprite, settingsSprite, displayFont, cleanFont, orangeMat, "Settings", "Game Preferences", out Button settingsCloseBtn, out TextMeshProUGUI settingsFeedbackTxt);
            SetAnchors(settingsCard.GetComponent<RectTransform>(), new Vector2(0.05f, 0.18f), new Vector2(0.95f, 0.82f));

            Button soundToggleBtn = CreateSettingsRow("SoundRow", settingsCard.transform, navBgSprite, cleanFont, "Sound: ON", toggleOnSprite, 0.60f, 0.72f, out TextMeshProUGUI soundStatusTxt, out Image soundToggleImg);
            Button vibToggleBtn = CreateSettingsRow("VibrationRow", settingsCard.transform, navBgSprite, cleanFont, "Vibration: ON", toggleOnSprite, 0.46f, 0.58f, out TextMeshProUGUI vibStatusTxt, out Image vibToggleImg);
            Button loopToggleBtn = CreateSettingsRow("LoopModeRow", settingsCard.transform, navBgSprite, cleanFont, "Mode: Level-Wise", toggleOffSprite, 0.32f, 0.44f, out TextMeshProUGUI loopStatusTxt, out Image loopToggleImg);

            TextMeshProUGUI loopDescTxt = CreateTMP("LoopDescText", settingsCard.transform, cleanFont, "Plays levels sequentially in order (1 -> 2 -> ... -> 6).", 20f, new Color(0.38f, 0.22f, 0.12f, 1f), TextAlignmentOptions.Center, FontStyles.Normal);
            SetAnchors(loopDescTxt.rectTransform, new Vector2(0.12f, 0.23f), new Vector2(0.90f, 0.31f));

            Button resetBtn = CreateSpriteButton("ResetProgressButton", settingsCard.transform, navBgSprite);
            resetBtn.GetComponent<Image>().color = new Color(0.86f, 0.28f, 0.22f, 1f);
            resetBtn.GetComponent<Image>().preserveAspect = false;
            SetAnchors(resetBtn.GetComponent<RectTransform>(), new Vector2(0.28f, 0.12f), new Vector2(0.74f, 0.21f));
            resetBtn.gameObject.AddComponent<UIButtonPressEffect>();
            TextMeshProUGUI resetLbl = CreateTMP("ResetLabel", resetBtn.transform, cleanFont, "Reset Progress", 24f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            StretchFull(resetLbl.gameObject);
            resetLbl.raycastTarget = false;

            settingsFeedbackTxt.text = "";
            settingsPopup.SetActive(false);

            // HomeController (transitions handled smoothly by SceneTransitionManager)
            GameObject controllerGo = new GameObject("HomeController");
            controllerGo.AddComponent<GameManager>();
            HomeController controller = controllerGo.AddComponent<HomeController>();

            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("transitionGearSprite").objectReferenceValue = settingsSprite;
            so.FindProperty("levelModeButton").objectReferenceValue = levelModeBtn;
            so.FindProperty("endlessModeButton").objectReferenceValue = endlessModeBtn;
            so.FindProperty("settingsCardButton").objectReferenceValue = settingsCardBtn;
            so.FindProperty("topSettingsButton").objectReferenceValue = topSettingsBtn;
            so.FindProperty("topShopButton").objectReferenceValue = topShopBtn;
            so.FindProperty("settingsPopup").objectReferenceValue = settingsPopup;
            so.FindProperty("settingsCard").objectReferenceValue = settingsCard;
            so.FindProperty("settingsCloseButton").objectReferenceValue = settingsCloseBtn;
            so.FindProperty("soundToggleButton").objectReferenceValue = soundToggleBtn;
            so.FindProperty("soundToggleImage").objectReferenceValue = soundToggleImg;
            so.FindProperty("soundStatusText").objectReferenceValue = soundStatusTxt;
            so.FindProperty("vibrationToggleButton").objectReferenceValue = vibToggleBtn;
            so.FindProperty("vibrationToggleImage").objectReferenceValue = vibToggleImg;
            so.FindProperty("vibrationStatusText").objectReferenceValue = vibStatusTxt;
            so.FindProperty("loopModeToggleButton").objectReferenceValue = loopToggleBtn;
            so.FindProperty("loopModeToggleImage").objectReferenceValue = loopToggleImg;
            so.FindProperty("loopModeStatusText").objectReferenceValue = loopStatusTxt;
            so.FindProperty("loopModeDescText").objectReferenceValue = loopDescTxt;
            so.FindProperty("resetProgressButton").objectReferenceValue = resetBtn;
            so.FindProperty("settingsFeedbackText").objectReferenceValue = settingsFeedbackTxt;
            so.FindProperty("toggleOnSprite").objectReferenceValue = toggleOnSprite;
            so.FindProperty("toggleOffSprite").objectReferenceValue = toggleOffSprite;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, HomeScenePath);
            ConfigureBuildOrder();
            AssetDatabase.SaveAssets();
            Debug.Log("[CrazyRepair] Built and saved " + HomeScenePath);
        }

        private static void EnsureSpritesConfigured()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art" });
            bool changed = false;
            Vector4 modeCardBorder = new Vector4(120f, 120f, 120f, 110f);
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                bool isModeCard = path.StartsWith("Assets/Art/UI/Mode_Card_");
                bool needsBorder = isModeCard && Vector4.Distance(importer.spriteBorder, modeCardBorder) > 0.5f;

                if (importer.textureType != TextureImporterType.Sprite ||
                    importer.spriteImportMode != SpriteImportMode.Single ||
                    importer.mipmapEnabled ||
                    importer.filterMode != FilterMode.Bilinear ||
                    importer.maxTextureSize < 2048 ||
                    importer.textureCompression != TextureImporterCompression.Uncompressed ||
                    needsBorder)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.spritePixelsPerUnit = 100f;
                    importer.mipmapEnabled = false;
                    importer.alphaIsTransparency = true;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.maxTextureSize = 2048;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    if (isModeCard) importer.spriteBorder = modeCardBorder;
                    importer.SaveAndReimport();
                    changed = true;
                }
            }
            if (changed) AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        private static void ConfigureBuildOrder()
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(HomeScenePath, true),
                new EditorBuildSettingsScene(WorkshopScenePath, true),
                new EditorBuildSettingsScene(CrazyRepairReassembleBuilder.ReassembleScenePath, true)
            };
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static AnimatorController CreateLogoSwayAnimator()
        {
            AnimationClip sway = CreateLoopingClip("HomeLogo_Sway");
            AnimationCurve rotZ = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(0.8f, 1.8f),
                new Keyframe(1.6f, 0f),
                new Keyframe(2.4f, -1.8f),
                new Keyframe(3.2f, 0f)
            );
            sway.SetCurve("", typeof(RectTransform), "localEulerAnglesRaw.z", rotZ);
            AssetDatabase.CreateAsset(sway, AnimDir + "HomeLogo_Sway.anim");

            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(AnimDir + "HomeLogoAnimator.controller");
            AnimatorState state = ctrl.layers[0].stateMachine.AddState(sway.name);
            state.motion = sway;
            ctrl.layers[0].stateMachine.defaultState = state;
            return ctrl;
        }

        private static AnimatorController CreateHomeCharAnimator()
        {
            AnimationClip entrance = new AnimationClip { name = "HomeChar_Entrance" };
            entrance.SetCurve("", typeof(RectTransform), "m_AnchoredPosition.x", AnimationCurve.EaseInOut(0f, -240f, 0.5f, 0f));
            AssetDatabase.CreateAsset(entrance, AnimDir + "HomeChar_Entrance.anim");

            AnimationClip idle = CreateLoopingClip("HomeChar_Idle");
            AnimationCurve breath = new AnimationCurve(
                new Keyframe(0f, 1.0f),
                new Keyframe(1.3f, 1.02f),
                new Keyframe(2.6f, 1.0f)
            );
            idle.SetCurve("", typeof(RectTransform), "m_LocalScale.y", breath);
            AssetDatabase.CreateAsset(idle, AnimDir + "HomeChar_Idle.anim");

            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(AnimDir + "HomeCharAnimator.controller");
            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState s1 = sm.AddState(entrance.name); s1.motion = entrance;
            AnimatorState s2 = sm.AddState(idle.name); s2.motion = idle;
            sm.defaultState = s1;
            AnimatorStateTransition t = s1.AddTransition(s2);
            t.hasExitTime = true; t.exitTime = 1f; t.duration = 0.08f;
            return ctrl;
        }

        private static AnimatorController CreateCardPopAnimator()
        {
            AnimationClip pop = new AnimationClip { name = "HomeCard_PopIn" };
            AnimationCurve scale = new AnimationCurve(
                new Keyframe(0f, 0.75f),
                new Keyframe(0.28f, 1.05f),
                new Keyframe(0.42f, 1.0f)
            );
            pop.SetCurve("", typeof(RectTransform), "m_LocalScale.x", scale);
            pop.SetCurve("", typeof(RectTransform), "m_LocalScale.y", scale);
            AssetDatabase.CreateAsset(pop, AnimDir + "HomeCard_PopIn.anim");

            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(AnimDir + "HomeCardAnimator.controller");
            AnimatorState state = ctrl.layers[0].stateMachine.AddState(pop.name);
            state.motion = pop;
            ctrl.layers[0].stateMachine.defaultState = state;
            return ctrl;
        }

        private static AnimationClip CreateLoopingClip(string clipName)
        {
            AnimationClip clip = new AnimationClip { name = clipName };
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            return clip;
        }

        private static Button CreateModeCard(
            string name,
            Transform parent,
            Sprite bgSprite,
            Sprite leftIconSprite,
            Sprite playCircleSprite,
            TMP_FontAsset displayFont,
            TMP_FontAsset cleanFont,
            Material titleMat,
            Material subMat,
            string title,
            string subtitle,
            Color subtitleColor,
            Vector2 minAnchor,
            Vector2 maxAnchor,
            float popDelay)
        {
            Button btn = CreateSpriteButton(name, parent, bgSprite);
            Image btnImg = btn.GetComponent<Image>();
            btnImg.preserveAspect = false;
            btnImg.type = Image.Type.Sliced;
            btnImg.pixelsPerUnitMultiplier = 2f;
            SetAnchors(btn.GetComponent<RectTransform>(), minAnchor, maxAnchor);
            btn.gameObject.AddComponent<UIButtonPressEffect>();
            btn.gameObject.AddComponent<CanvasGroup>();
            HomeCardPopIn pop = btn.gameObject.AddComponent<HomeCardPopIn>();
            SerializedObject popSo = new SerializedObject(pop);
            popSo.FindProperty("delay").floatValue = popDelay;
            popSo.ApplyModifiedPropertiesWithoutUndo();

            // Left Icon centered in visual button face (y: 0.09..0.97 -> mid = 0.53)
            Image icon = CreateImage("Icon", btn.transform, leftIconSprite, Color.white);
            SetAnchors(icon.rectTransform, new Vector2(0.038f, 0.16f), new Vector2(0.244f, 0.90f));
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            // Hairline vertical divider centered in visual button face
            Image divider = CreateImage("Divider", btn.transform, null, new Color(1f, 1f, 1f, 0.40f));
            SetAnchors(divider.rectTransform, new Vector2(0.256f, 0.18f), new Vector2(0.259f, 0.88f));
            divider.raycastTarget = false;

            // Vertically centered TextGroup inside visual face
            GameObject textGroup = CreateContainer("TextGroup", btn.transform);
            SetAnchors(textGroup.GetComponent<RectTransform>(), new Vector2(0.280f, 0.15f), new Vector2(0.790f, 0.91f));

            TextMeshProUGUI titleTxt = CreateTMP("Title", textGroup.transform, displayFont, title, 39f, Color.white, TextAlignmentOptions.BottomLeft, FontStyles.Normal);
            SetAnchors(titleTxt.rectTransform, new Vector2(0f, 0.51f), new Vector2(1f, 0.98f));
            titleTxt.textWrappingMode = TextWrappingModes.NoWrap;
            titleTxt.enableAutoSizing = true;
            titleTxt.fontSizeMin = 22f;
            titleTxt.fontSizeMax = 39f;
            titleTxt.characterSpacing = 4.5f;
            titleTxt.raycastTarget = false;
            CrazyRepairFontAndTextPresets.AttachCartoonEffect(titleTxt, CartoonText3DEffect.ThemePreset.White, titleMat);

            TextMeshProUGUI subTxt = CreateTMP("Subtitle", textGroup.transform, cleanFont, subtitle, 23f, subtitleColor, TextAlignmentOptions.TopLeft, FontStyles.Normal);
            SetAnchors(subTxt.rectTransform, new Vector2(0f, 0.04f), new Vector2(1f, 0.48f));
            subTxt.enableAutoSizing = false;
            subTxt.lineSpacing = -6f;
            subTxt.raycastTarget = false;
            if (subMat != null) subTxt.fontSharedMaterial = subMat;

            // Solid 3D PlayCircle centered in visual button face
            Image play = CreateImage("PlayCircle", btn.transform, playCircleSprite, Color.white);
            SetAnchors(play.rectTransform, new Vector2(0.798f, 0.19f), new Vector2(0.955f, 0.88f));
            play.preserveAspect = true;
            play.raycastTarget = false;

            return btn;
        }

        private static GameObject CreateNotebookPanel(string name, Transform parent, Sprite notebookSprite, Sprite ribbonSprite, Sprite closeSprite, Sprite headerIconSprite, TMP_FontAsset displayFont, TMP_FontAsset cleanFont, Material titleMat, string title, string ribbonText, out Button closeBtn, out TextMeshProUGUI statusTxt)
        {
            GameObject root = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup), typeof(SubscreenPopIn));
            root.transform.SetParent(parent, false);
            Image bg = root.GetComponent<Image>();
            bg.sprite = notebookSprite;
            bg.preserveAspect = false;
            StretchFull(root);

            closeBtn = CreateSpriteButton("CloseButton", root.transform, closeSprite);
            SetAnchors(closeBtn.GetComponent<RectTransform>(), new Vector2(0.86f, 0.89f), new Vector2(0.99f, 0.99f));
            closeBtn.gameObject.AddComponent<UIButtonPressEffect>();

            Image headerIcon = CreateImage("HeaderIcon", root.transform, headerIconSprite, Color.white);
            SetAnchors(headerIcon.rectTransform, new Vector2(0.14f, 0.85f), new Vector2(0.27f, 0.94f));
            headerIcon.preserveAspect = true;
            headerIcon.raycastTarget = false;

            TextMeshProUGUI titleTxt = CreateTMP("TitleText", root.transform, displayFont, title, 46f, Color.white, TextAlignmentOptions.Left, FontStyles.Normal);
            SetAnchors(titleTxt.rectTransform, new Vector2(0.29f, 0.85f), new Vector2(0.84f, 0.94f));
            titleTxt.raycastTarget = false;
            CrazyRepairFontAndTextPresets.AttachCartoonEffect(titleTxt, CartoonText3DEffect.ThemePreset.Orange, titleMat);

            Image ribbon = CreateImage("RibbonBanner", root.transform, ribbonSprite, Color.white);
            SetAnchors(ribbon.rectTransform, new Vector2(0.16f, 0.76f), new Vector2(0.86f, 0.84f));
            ribbon.preserveAspect = false;
            ribbon.raycastTarget = false;

            TextMeshProUGUI ribbonTxt = CreateTMP("RibbonText", ribbon.transform, cleanFont, ribbonText, 26f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            SetAnchors(ribbonTxt.rectTransform, new Vector2(0.10f, 0.10f), new Vector2(0.90f, 0.90f));
            ribbonTxt.raycastTarget = false;

            statusTxt = CreateTMP("StatusText", root.transform, cleanFont, "", 22f, new Color(0.28f, 0.16f, 0.08f, 1f), TextAlignmentOptions.Center, FontStyles.Bold);
            SetAnchors(statusTxt.rectTransform, new Vector2(0.12f, 0.05f), new Vector2(0.90f, 0.13f));
            statusTxt.raycastTarget = false;
            return root;
        }

        private static GameObject CreateModalOverlay(string name, Transform parent)
        {
            GameObject overlay = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            overlay.transform.SetParent(parent, false);
            overlay.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.68f);
            StretchFull(overlay);
            return overlay;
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
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        private static void SetAnchors(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min; rt.anchorMax = max;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }
    }
}
