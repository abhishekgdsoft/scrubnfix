using System;
using System.Collections.Generic;
using System.IO;
using CrazyRepair.Managers;
using CrazyRepair.UI;
using CrazyRepair.Workshop;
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
    /// Imports TMP resources, generates Animation Clips & Animator Controllers,
    /// and builds Assets/Scenes/WorkshopScene.unity matching the Crazy Repair reference.
    /// </summary>
    public static class CrazyRepairProjectSetup
    {
        private const string ScenePath = "Assets/Scenes/WorkshopScene.unity";
        private const string AnimDir = "Assets/Animations/";
        private const string BoldTtfPath = "Assets/Fonts/CrazyRepairSans.ttf";
        private const string BoldTmpFontPath = "Assets/Fonts/CrazyRepairSans SDF.asset";
        private const string TmpFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        [MenuItem("Crazy Repair/Build Complete Workshop Project")]
        public static void BuildAll()
        {
            ConfigureProjectSettings();
            EnsureTMPEssentialsImported();
            EnsureAllSpritesConfigured();
            CrazyRepairFontAndTextPresets.EnsureAll(
                out TMP_FontAsset displayFont,
                out TMP_FontAsset cleanFont,
                out Material yellowMat,
                out Material greenMat,
                out Material orangeMat,
                out Material whiteMat,
                out Material subDarkMat,
                out Material subLightMat);

            AnimatorController customerCtrl = CreateCustomerAnimator();
            AnimatorController dialogueCtrl = CreateDialogueAnimator();
            AnimatorController parcelCtrl = CreateParcelAnimator();
            AnimatorController startBtnCtrl = CreateStartRepairAnimator();
            AnimatorController topBarCtrl = CreateSlideController("TopBarAnimator", "TopBar_Entrance", 140f);
            AnimatorController bottomNavCtrl = CreateSlideController("BottomNavAnimator", "BottomNav_Entrance", -140f);
            AnimatorController brickWiggleCtrl = CreateBrickWiggleAnimator();
            AnimatorController attentionCtrl = CreatePulseController("AttentionPulseAnimator", "Attention_Pulse", 1.12f, 1.1f);
            AnimatorController logoIdleCtrl = CreatePulseController("LogoIdleAnimator", "Logo_Idle", 1.025f, 2.6f);
            AnimatorController workshopTabCtrl = CreatePulseController("WorkshopTabAnimator", "WorkshopTab_Pulse", 1.035f, 1.8f);

            BuildWorkshopScene(cleanFont, displayFont, yellowMat, greenMat, orangeMat, customerCtrl, dialogueCtrl, parcelCtrl, startBtnCtrl, topBarCtrl, bottomNavCtrl, brickWiggleCtrl, attentionCtrl, logoIdleCtrl, workshopTabCtrl);
        }

        private static void ConfigureProjectSettings()
        {
            PlayerSettings.productName = "CrazyRepairGame";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        }

        private static void EnsureTMPEssentialsImported()
        {
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpFontPath) != null)
                return;

            string packageCache = Path.GetFullPath("Library/PackageCache");
            if (!Directory.Exists(packageCache))
                return;

            string[] pkgs = Directory.GetFiles(packageCache, "TMP Essential Resources.unitypackage", SearchOption.AllDirectories);
            if (pkgs.Length > 0)
            {
                AssetDatabase.ImportPackage(pkgs[0], false);
                AssetDatabase.Refresh();
            }
        }

        private static TMP_FontAsset EnsureBoldTMPFont()
        {
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldTmpFontPath);
            if (existing != null)
                return existing;

            Font ttf = AssetDatabase.LoadAssetAtPath<Font>(BoldTtfPath);
            if (ttf != null)
            {
                TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(ttf);
                if (fontAsset != null)
                {
                    fontAsset.name = "CrazyRepairSans SDF";
                    AssetDatabase.CreateAsset(fontAsset, BoldTmpFontPath);
                    if (fontAsset.atlasTexture != null)
                    {
                        fontAsset.atlasTexture.name = "CrazyRepairSans SDF Atlas";
                        AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
                    }
                    if (fontAsset.material != null)
                    {
                        fontAsset.material.name = "CrazyRepairSans SDF Material";
                        AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
                    }
                    AssetDatabase.SaveAssets();
                    return fontAsset;
                }
            }

            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpFontPath);
        }

        private static void EnsureAllSpritesConfigured()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art" });
            bool changed = false;
            Vector4 navDockBorder = new Vector4(84f, 80f, 84f, 80f);
            Vector4 navTabBorder = new Vector4(92f, 92f, 92f, 92f);

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                bool isDock = path == "Assets/Art/UI/Nav_Dock_Bg_HD.png";
                bool isTab = path.StartsWith("Assets/Art/UI/Nav_Tab_");
                bool needsBorder = (isDock && Vector4.Distance(importer.spriteBorder, navDockBorder) > 0.5f) ||
                                   (isTab && Vector4.Distance(importer.spriteBorder, navTabBorder) > 0.5f);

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
                    if (isDock) importer.spriteBorder = navDockBorder;
                    if (isTab) importer.spriteBorder = navTabBorder;
                    importer.SaveAndReimport();
                    changed = true;
                }
            }

            if (changed) AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        #region Animation Clips & Animator Controllers

        private static AnimatorController CreateCustomerAnimator()
        {
            AnimationClip entrance = new AnimationClip { name = "Customer_Entrance" };
            AnimationCurve slideX = AnimationCurve.EaseInOut(0f, -260f, 0.5f, 0f);
            AnimationCurve scaleIn = new AnimationCurve(
                new Keyframe(0f, 0.94f),
                new Keyframe(0.5f, 1.0f)
            );
            entrance.SetCurve("", typeof(RectTransform), "m_AnchoredPosition.x", slideX);
            entrance.SetCurve("", typeof(RectTransform), "m_LocalScale.x", scaleIn);
            entrance.SetCurve("", typeof(RectTransform), "m_LocalScale.y", scaleIn);
            AssetDatabase.CreateAsset(entrance, AnimDir + "Customer_Entrance.anim");

            AnimationClip idle = CreateLoopingClip("Customer_Idle");
            AnimationCurve breathY = new AnimationCurve(
                new Keyframe(0f, 1.0f),
                new Keyframe(1.2f, 1.02f),
                new Keyframe(2.4f, 1.0f)
            );
            idle.SetCurve("", typeof(RectTransform), "m_LocalScale.y", breathY);
            AssetDatabase.CreateAsset(idle, AnimDir + "Customer_Idle.anim");

            AnimationClip happyBounce = new AnimationClip { name = "Customer_HappyBounce" };
            AnimationCurve bounceScale = new AnimationCurve(
                new Keyframe(0f, 1.0f),
                new Keyframe(0.14f, 1.08f),
                new Keyframe(0.28f, 0.97f),
                new Keyframe(0.40f, 1.0f)
            );
            happyBounce.SetCurve("", typeof(RectTransform), "m_LocalScale.x", bounceScale);
            happyBounce.SetCurve("", typeof(RectTransform), "m_LocalScale.y", bounceScale);
            AssetDatabase.CreateAsset(happyBounce, AnimDir + "Customer_HappyBounce.anim");

            AnimatorController ctrl = CreateTwoStateController("CustomerAnimator", entrance, idle);
            ctrl.AddParameter("Happy", AnimatorControllerParameterType.Trigger);
            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState idleState = sm.states[1].state;
            AnimatorState happyState = sm.AddState(happyBounce.name);
            happyState.motion = happyBounce;

            AnimatorStateTransition toHappy = sm.AddAnyStateTransition(happyState);
            toHappy.AddCondition(AnimatorConditionMode.If, 0f, "Happy");
            toHappy.duration = 0.05f;
            toHappy.hasExitTime = false;

            AnimatorStateTransition backToIdle = happyState.AddTransition(idleState);
            backToIdle.hasExitTime = true;
            backToIdle.exitTime = 1f;
            backToIdle.duration = 0.08f;
            return ctrl;
        }

        private static AnimatorController CreateDialogueAnimator()
        {
            AnimationClip popup = new AnimationClip { name = "Dialogue_PopUp" };
            AnimationCurve popScale = new AnimationCurve(
                new Keyframe(0f, 0.05f),
                new Keyframe(0.28f, 1.08f),
                new Keyframe(0.42f, 1.0f)
            );
            popup.SetCurve("", typeof(RectTransform), "m_LocalScale.x", popScale);
            popup.SetCurve("", typeof(RectTransform), "m_LocalScale.y", popScale);
            AssetDatabase.CreateAsset(popup, AnimDir + "Dialogue_PopUp.anim");

            AnimationClip floatIdle = CreateLoopingClip("Dialogue_Float");
            AnimationCurve floatY = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(1.4f, 8f),
                new Keyframe(2.8f, 0f)
            );
            floatIdle.SetCurve("", typeof(RectTransform), "m_AnchoredPosition.y", floatY);
            AssetDatabase.CreateAsset(floatIdle, AnimDir + "Dialogue_Float.anim");

            return CreateTwoStateController("DialogueAnimator", popup, floatIdle);
        }

        private static AnimatorController CreateParcelAnimator()
        {
            AnimationClip entrance = new AnimationClip { name = "Parcel_Entrance" };
            AnimationCurve dropY = new AnimationCurve(
                new Keyframe(0f, 140f),
                new Keyframe(0.26f, 0f),
                new Keyframe(0.36f, 18f),
                new Keyframe(0.46f, 0f)
            );
            AnimationCurve bounceY = new AnimationCurve(
                new Keyframe(0f, 1.05f),
                new Keyframe(0.26f, 0.88f),
                new Keyframe(0.38f, 1.04f),
                new Keyframe(0.48f, 1.0f)
            );
            entrance.SetCurve("", typeof(RectTransform), "m_AnchoredPosition.y", dropY);
            entrance.SetCurve("", typeof(RectTransform), "m_LocalScale.y", bounceY);
            AssetDatabase.CreateAsset(entrance, AnimDir + "Parcel_Entrance.anim");

            AnimationClip idle = CreateLoopingClip("Parcel_Idle");
            AnimationCurve pulse = new AnimationCurve(
                new Keyframe(0f, 1.0f),
                new Keyframe(1.1f, 1.028f),
                new Keyframe(2.2f, 1.0f)
            );
            idle.SetCurve("", typeof(RectTransform), "m_LocalScale.x", pulse);
            idle.SetCurve("", typeof(RectTransform), "m_LocalScale.y", pulse);
            AssetDatabase.CreateAsset(idle, AnimDir + "Parcel_Idle.anim");

            AnimationClip clickBounce = new AnimationClip { name = "Parcel_ClickBounce" };
            AnimationCurve squashX = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.12f, 1.12f),
                new Keyframe(0.24f, 0.95f),
                new Keyframe(0.36f, 1f)
            );
            AnimationCurve squashY = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.12f, 0.88f),
                new Keyframe(0.24f, 1.08f),
                new Keyframe(0.36f, 1f)
            );
            clickBounce.SetCurve("", typeof(RectTransform), "m_LocalScale.x", squashX);
            clickBounce.SetCurve("", typeof(RectTransform), "m_LocalScale.y", squashY);
            AssetDatabase.CreateAsset(clickBounce, AnimDir + "Parcel_ClickBounce.anim");

            AnimatorController ctrl = CreateTwoStateController("ParcelAnimator", entrance, idle);
            ctrl.AddParameter("Clicked", AnimatorControllerParameterType.Trigger);
            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState idleState = sm.states[1].state;
            AnimatorState clickState = sm.AddState(clickBounce.name);
            clickState.motion = clickBounce;

            AnimatorStateTransition toClick = sm.AddAnyStateTransition(clickState);
            toClick.AddCondition(AnimatorConditionMode.If, 0f, "Clicked");
            toClick.duration = 0.04f;
            toClick.hasExitTime = false;

            AnimatorStateTransition backToIdle = clickState.AddTransition(idleState);
            backToIdle.hasExitTime = true;
            backToIdle.exitTime = 1f;
            backToIdle.duration = 0.08f;
            return ctrl;
        }

        private static AnimatorController CreateSlideController(string controllerName, string clipName, float startOffsetY)
        {
            AnimationClip slide = new AnimationClip { name = clipName };
            AnimationCurve yCurve = AnimationCurve.EaseInOut(0f, startOffsetY, 0.45f, 0f);
            slide.SetCurve("", typeof(RectTransform), "m_AnchoredPosition.y", yCurve);
            AssetDatabase.CreateAsset(slide, AnimDir + clipName + ".anim");

            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(AnimDir + controllerName + ".controller");
            AnimatorState state = ctrl.layers[0].stateMachine.AddState(clipName);
            state.motion = slide;
            ctrl.layers[0].stateMachine.defaultState = state;
            return ctrl;
        }

        private static AnimatorController CreateBrickWiggleAnimator()
        {
            AnimationClip wiggle = CreateLoopingClip("BrickGame_Wiggle");
            AnimationCurve rotZ = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(0.6f, 4.5f),
                new Keyframe(1.2f, 0f),
                new Keyframe(1.8f, -4.5f),
                new Keyframe(2.4f, 0f)
            );
            wiggle.SetCurve("", typeof(RectTransform), "localEulerAnglesRaw.z", rotZ);
            AssetDatabase.CreateAsset(wiggle, AnimDir + "BrickGame_Wiggle.anim");

            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(AnimDir + "BrickGameWiggleAnimator.controller");
            AnimatorState state = ctrl.layers[0].stateMachine.AddState(wiggle.name);
            state.motion = wiggle;
            ctrl.layers[0].stateMachine.defaultState = state;
            return ctrl;
        }

        private static AnimatorController CreatePulseController(string controllerName, string clipName, float peakScale, float duration)
        {
            AnimationClip pulse = CreateLoopingClip(clipName);
            AnimationCurve scaleCurve = new AnimationCurve(
                new Keyframe(0f, 1.0f),
                new Keyframe(duration * 0.5f, peakScale),
                new Keyframe(duration, 1.0f)
            );
            pulse.SetCurve("", typeof(RectTransform), "m_LocalScale.x", scaleCurve);
            pulse.SetCurve("", typeof(RectTransform), "m_LocalScale.y", scaleCurve);
            AssetDatabase.CreateAsset(pulse, AnimDir + clipName + ".anim");

            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(AnimDir + controllerName + ".controller");
            AnimatorState state = ctrl.layers[0].stateMachine.AddState(clipName);
            state.motion = pulse;
            ctrl.layers[0].stateMachine.defaultState = state;
            return ctrl;
        }

        private static AnimatorController CreateStartRepairAnimator()
        {
            AnimationClip pulse = CreateLoopingClip("StartRepair_Pulse");
            AnimationCurve scaleCurve = new AnimationCurve(
                new Keyframe(0f, 1.0f),
                new Keyframe(0.8f, 1.045f),
                new Keyframe(1.6f, 1.0f)
            );
            pulse.SetCurve("", typeof(RectTransform), "m_LocalScale.x", scaleCurve);
            pulse.SetCurve("", typeof(RectTransform), "m_LocalScale.y", scaleCurve);
            AssetDatabase.CreateAsset(pulse, AnimDir + "StartRepair_Pulse.anim");

            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(AnimDir + "StartRepairAnimator.controller");
            AnimatorState state = ctrl.layers[0].stateMachine.AddState(pulse.name);
            state.motion = pulse;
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

        private static AnimatorController CreateTwoStateController(string controllerName, AnimationClip entryClip, AnimationClip idleClip)
        {
            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(AnimDir + controllerName + ".controller");
            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState entryState = sm.AddState(entryClip.name);
            entryState.motion = entryClip;
            AnimatorState idleState = sm.AddState(idleClip.name);
            idleState.motion = idleClip;
            sm.defaultState = entryState;

            AnimatorStateTransition t = entryState.AddTransition(idleState);
            t.hasExitTime = true;
            t.exitTime = 1f;
            t.duration = 0.08f;
            return ctrl;
        }

        #endregion

        #region Scene Builder

        private static void BuildWorkshopScene(
            TMP_FontAsset font,
            TMP_FontAsset displayFont,
            Material yellowMat,
            Material greenMat,
            Material orangeMat,
            AnimatorController customerCtrl,
            AnimatorController dialogueCtrl,
            AnimatorController parcelCtrl,
            AnimatorController startBtnCtrl,
            AnimatorController topBarCtrl,
            AnimatorController bottomNavCtrl,
            AnimatorController brickWiggleCtrl,
            AnimatorController attentionCtrl,
            AnimatorController logoIdleCtrl,
            AnimatorController workshopTabCtrl)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Main Camera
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

            // WorkshopCanvas (1080x1920 Portrait)
            GameObject canvasGo = new GameObject("WorkshopCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));

            // Reusable SceneTransitionRoot
            GameObject transitionRootGo = new GameObject("WorkshopTransitionRoot", typeof(CrazyRepair.Managers.SceneTransitionRoot));
            transitionRootGo.GetComponent<CrazyRepair.Managers.SceneTransitionRoot>().Configure(
                canvasGo.GetComponent<RectTransform>(),
                canvasGo.GetComponent<CanvasGroup>(),
                null,
                cam);
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // A. Background (Full-screen HD workshop interior + ambient lamp glow + subtle vignette)
            Sprite workshopBgSprite = LoadSprite("Assets/Art/Backgrounds/Workshop_Main_Background_HD.png");
            Image background = CreateImage("Background", canvasGo.transform, workshopBgSprite, Color.white);
            SetAnchors(background.rectTransform, new Vector2(0f, 0.12f), new Vector2(1f, 1f));
            background.preserveAspect = false;
            background.raycastTarget = false;

            Sprite lampGlowSprite = LoadSprite("Assets/Art/Effects/Lamp_Glow_HD.png");
            Image lampGlow = CreateImage("LampGlow", background.transform, lampGlowSprite, new Color(1f, 0.92f, 0.72f, 0.75f));
            SetAnchors(lampGlow.rectTransform, new Vector2(0.14f, 0.50f), new Vector2(0.86f, 0.92f));
            lampGlow.raycastTarget = false;
            lampGlow.gameObject.AddComponent<AmbientPulse>();

            Sprite vignetteSprite = LoadSprite("Assets/Art/Effects/Edge_Vignette_HD.png");
            Image edgeVignette = CreateImage("EdgeVignette", background.transform, vignetteSprite, new Color(1f, 1f, 1f, 0.55f));
            StretchFull(edgeVignette.gameObject);
            edgeVignette.raycastTarget = false;

            // B. TopBar (Money, Shop, Wooden GameLogo, Settings)
            GameObject topBar = CreateContainer("TopBar", canvasGo.transform);
            SetAnchors(topBar.GetComponent<RectTransform>(), new Vector2(0f, 0.89f), new Vector2(1f, 0.99f));
            Animator topBarAnim = topBar.AddComponent<Animator>();
            topBarAnim.runtimeAnimatorController = topBarCtrl;

            Image topBarBg = CreateImage("TopBarBackdrop", topBar.transform, null, new Color(0.10f, 0.05f, 0.15f, 0.45f));
            SetAnchors(topBarBg.rectTransform, new Vector2(0f, -0.05f), new Vector2(1f, 1.15f));
            topBarBg.raycastTarget = false;

            // MoneyDisplay (Top-Left)
            Sprite moneySprite = LoadSprite("Assets/Art/UI/Money_Display_HD.png");
            Image moneyImg = CreateImage("MoneyDisplay", topBar.transform, moneySprite, Color.white);
            SetAnchors(moneyImg.rectTransform, new Vector2(0.03f, 0.18f), new Vector2(0.28f, 0.82f));
            moneyImg.preserveAspect = true;
            moneyImg.raycastTarget = false;
            moneyImg.gameObject.AddComponent<MoneyCounterUI>();

            // Top ShopButton
            Sprite shopSprite = LoadSprite("Assets/Art/UI/Shop_Icon_HD.png");
            Button topShopBtn = CreateSpriteButton("ShopButton", topBar.transform, shopSprite);
            SetAnchors(topShopBtn.GetComponent<RectTransform>(), new Vector2(0.29f, 0.18f), new Vector2(0.40f, 0.82f));
            topShopBtn.gameObject.AddComponent<UIButtonPressEffect>();

            // GameLogo (Center-Right wooden badge with screwdriver)
            Sprite woodenPlaque = LoadSprite("Assets/Art/UI/Logo_Plaque_HD.png");
            Image gameLogo = CreateImage("GameLogo", topBar.transform, woodenPlaque, Color.white);
            SetAnchors(gameLogo.rectTransform, new Vector2(0.41f, 0.08f), new Vector2(0.84f, 0.92f));
            gameLogo.preserveAspect = true;
            gameLogo.raycastTarget = false;
            Shadow logoShadow = gameLogo.gameObject.AddComponent<Shadow>();
            logoShadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
            logoShadow.effectDistance = new Vector2(3f, -5f);
            Animator logoAnim = gameLogo.gameObject.AddComponent<Animator>();
            logoAnim.runtimeAnimatorController = logoIdleCtrl;

            TextMeshProUGUI logoTxt = CreateTMP("LogoText", gameLogo.transform, displayFont, "ScrubNFix", 34f, Color.white, TextAlignmentOptions.Center, FontStyles.Normal);
            SetAnchors(logoTxt.rectTransform, new Vector2(0.14f, 0.14f), new Vector2(0.71f, 0.86f));
            logoTxt.enableAutoSizing = true;
            logoTxt.fontSizeMin = 20f;
            logoTxt.fontSizeMax = 34f;
            logoTxt.characterSpacing = 3.5f;
            logoTxt.lineSpacing = -8f;
            logoTxt.raycastTarget = false;
            CrazyRepairFontAndTextPresets.AttachCartoonEffect(logoTxt, CartoonText3DEffect.ThemePreset.Yellow, yellowMat);

            // Top SettingsButton
            Sprite settingsSprite = LoadSprite("Assets/Art/UI/Settings_Icon_HD.png");
            Button topSettingsBtn = CreateSpriteButton("SettingsButton", topBar.transform, settingsSprite);
            SetAnchors(topSettingsBtn.GetComponent<RectTransform>(), new Vector2(0.86f, 0.18f), new Vector2(0.97f, 0.82f));
            topSettingsBtn.gameObject.AddComponent<UIButtonPressEffect>();

            // C, D, E. WorkshopMainView (wraps MainArea + StartRepairButton so subscreens switch cleanly)
            GameObject workshopMainView = CreateContainer("WorkshopMainView", canvasGo.transform);
            workshopMainView.AddComponent<CanvasGroup>();
            StretchFull(workshopMainView);

            GameObject mainArea = CreateContainer("MainArea", workshopMainView.transform);
            StretchFull(mainArea);

            // Customer (Left side, waist-up standing BEHIND the wooden workbench)
            Sprite customerIdleSprite = LoadSprite("Assets/Art/Characters/Customer_Idle_HD.png");
            Sprite customerHappySprite = LoadSprite("Assets/Art/Characters/Customer_Happy_HD.png");
            Image customerImg = CreateImage("Customer", mainArea.transform, customerIdleSprite, Color.white);
            SetAnchors(customerImg.rectTransform, new Vector2(0.01f, 0.34f), new Vector2(0.55f, 0.85f));
            customerImg.rectTransform.pivot = new Vector2(0.5f, 0f);
            customerImg.preserveAspect = true;
            customerImg.raycastTarget = false;
            Animator customerAnim = customerImg.gameObject.AddComponent<Animator>();
            customerAnim.runtimeAnimatorController = customerCtrl;

            // DialogueSlot (Right side of customer) + AspectRatioFitter so DialoguePanel never overflows on tall/wide screens
            GameObject dialogueSlot = CreateContainer("DialogueSlot", mainArea.transform);
            SetAnchors(dialogueSlot.GetComponent<RectTransform>(), new Vector2(0.45f, 0.50f), new Vector2(0.97f, 0.84f));

            Sprite bubbleSprite = LoadSprite("Assets/Art/UI/Speech_Bubble_HD.png");
            Image dialoguePanel = CreateImage("DialoguePanel", dialogueSlot.transform, bubbleSprite, Color.white);
            StretchFull(dialoguePanel.gameObject);
            dialoguePanel.preserveAspect = false;
            dialoguePanel.raycastTarget = false;
            AspectRatioFitter bubbleFitter = dialoguePanel.gameObject.AddComponent<AspectRatioFitter>();
            bubbleFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            if (bubbleSprite != null && bubbleSprite.rect.height > 0f)
                bubbleFitter.aspectRatio = bubbleSprite.rect.width / bubbleSprite.rect.height;
            Animator dialogueAnim = dialoguePanel.gameObject.AddComponent<Animator>();
            dialogueAnim.runtimeAnimatorController = dialogueCtrl;

            TextMeshProUGUI dialogueTxt = CreateTMP(
                "DialogueText",
                dialoguePanel.transform,
                font,
                "Can you repair my\n<color=#D45E10>Brick Game</color>?\nIt's not working!",
                40f,
                new Color(0.14f, 0.07f, 0.04f, 1f),
                TextAlignmentOptions.Center,
                FontStyles.Bold
            );
            SetAnchors(dialogueTxt.rectTransform, new Vector2(0.19f, 0.45f), new Vector2(0.87f, 0.84f));
            dialogueTxt.enableAutoSizing = true;
            dialogueTxt.fontSizeMin = 24f;
            dialogueTxt.fontSizeMax = 42f;
            dialogueTxt.raycastTarget = false;
            dialogueTxt.gameObject.AddComponent<TypewriterText>();

            Sprite brickGameHdSprite = LoadSprite("Assets/Art/Items/Brick_Game_HD.png");
            Image bubbleBrick = CreateImage("DialogueBrickGame", dialoguePanel.transform, brickGameHdSprite, Color.white);
            SetAnchors(bubbleBrick.rectTransform, new Vector2(0.36f, 0.19f), new Vector2(0.66f, 0.44f));
            bubbleBrick.preserveAspect = true;
            bubbleBrick.raycastTarget = false;
            Animator brickWiggleAnim = bubbleBrick.gameObject.AddComponent<Animator>();
            brickWiggleAnim.runtimeAnimatorController = brickWiggleCtrl;

            Sprite sparkleSprite = LoadSprite("Assets/Art/Icons/Sparkle_Icon.png");
            Image bubbleSparkle = CreateImage("DialogueSparkle", dialoguePanel.transform, sparkleSprite, new Color(1f, 0.90f, 0.40f, 0.9f));
            SetAnchors(bubbleSparkle.rectTransform, new Vector2(0.66f, 0.30f), new Vector2(0.78f, 0.42f));
            bubbleSparkle.preserveAspect = true;
            bubbleSparkle.raycastTarget = false;
            bubbleSparkle.gameObject.AddComponent<AmbientPulse>();

            // Foreground Workbench (rendered IN FRONT of Customer so his waist tucks cleanly behind the table)
            Sprite workbenchSprite = LoadSprite("Assets/Art/Backgrounds/Workbench_Counter_HD.png");
            Image workbench = CreateImage("Workbench", mainArea.transform, workbenchSprite, Color.white);
            SetAnchors(workbench.rectTransform, new Vector2(0f, 0.125f), new Vector2(1f, 0.445f));
            workbench.preserveAspect = false;
            workbench.raycastTarget = false;

            // Soft contact shadow under the parcel on the blue mat
            Sprite contactShadowSprite = LoadSprite("Assets/Art/UI/Contact_Shadow_HD.png");
            Image parcelContactShadow = CreateImage("ParcelContactShadow", mainArea.transform, contactShadowSprite, Color.white);
            SetAnchors(parcelContactShadow.rectTransform, new Vector2(0.30f, 0.24f), new Vector2(0.70f, 0.30f));
            parcelContactShadow.preserveAspect = false;
            parcelContactShadow.raycastTarget = false;

            // RepairPackage (HD cardboard parcel grounded directly on the blue mat above Start Repair)
            Sprite parcelSprite = LoadSprite("Assets/Art/Icons/Parcel_Box_HD.png");
            Button repairPkgBtn = CreateSpriteButton("RepairPackage", mainArea.transform, parcelSprite);
            SetAnchors(repairPkgBtn.GetComponent<RectTransform>(), new Vector2(0.29f, 0.25f), new Vector2(0.71f, 0.46f));
            repairPkgBtn.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            Animator parcelAnim = repairPkgBtn.gameObject.AddComponent<Animator>();
            parcelAnim.runtimeAnimatorController = parcelCtrl;
            repairPkgBtn.gameObject.AddComponent<UIButtonPressEffect>();

            Sprite attentionSprite = LoadSprite("Assets/Art/Icons/Attention_Marks_HD.png");
            Image parcelAttention = CreateImage("ParcelAttention", repairPkgBtn.transform, attentionSprite, Color.white);
            SetAnchors(parcelAttention.rectTransform, new Vector2(0.92f, 0.88f), new Vector2(1.16f, 1.14f));
            parcelAttention.preserveAspect = true;
            parcelAttention.raycastTarget = false;
            Animator attentionAnim = parcelAttention.gameObject.AddComponent<Animator>();
            attentionAnim.runtimeAnimatorController = attentionCtrl;

            // Small hint banner shown when parcel is clicked (hidden by default)
            Sprite squarePanelSprite = LoadSprite("Assets/Art/UI/Square_Panel.png");
            Image parcelHintBanner = CreateImage("ParcelHintBanner", mainArea.transform, squarePanelSprite, new Color(1f, 0.95f, 0.82f, 0.96f));
            SetAnchors(parcelHintBanner.rectTransform, new Vector2(0.10f, 0.47f), new Vector2(0.90f, 0.53f));
            parcelHintBanner.raycastTarget = false;
            TextMeshProUGUI parcelHintTxt = CreateTMP("ParcelHintText", parcelHintBanner.transform, font, "Broken Brick Game parcel! Tap Start Repair below.", 24f, new Color(0.22f, 0.12f, 0.08f, 1f), TextAlignmentOptions.Center, FontStyles.Bold);
            SetAnchors(parcelHintTxt.rectTransform, new Vector2(0.05f, 0.10f), new Vector2(0.95f, 0.90f));
            parcelHintTxt.raycastTarget = false;
            parcelHintBanner.gameObject.SetActive(false);

            // F. StartRepairButton (Large green glossy button below parcel)
            Sprite startBtnSprite = LoadSprite("Assets/Art/UI/Start_Repair_Button_HD.png");
            Button startRepairBtn = CreateSpriteButton("StartRepairButton", workshopMainView.transform, startBtnSprite);
            SetAnchors(startRepairBtn.GetComponent<RectTransform>(), new Vector2(0.14f, 0.145f), new Vector2(0.86f, 0.255f));
            Shadow startShadow = startRepairBtn.gameObject.AddComponent<Shadow>();
            startShadow.effectColor = new Color(0f, 0f, 0f, 0.40f);
            startShadow.effectDistance = new Vector2(0f, -6f);
            Animator startAnim = startRepairBtn.gameObject.AddComponent<Animator>();
            startAnim.runtimeAnimatorController = startBtnCtrl;
            startRepairBtn.gameObject.AddComponent<UIButtonPressEffect>();

            // G. BottomNavigation (3D Bevelled Capsule Dock Bar + 4 3D Glossy Tabs)
            Image bottomNav = CreateImage("BottomNavigation", canvasGo.transform, null, new Color(0.11f, 0.11f, 0.19f, 1f));
            SetAnchors(bottomNav.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.125f));
            bottomNav.raycastTarget = false;
            Animator bottomNavAnim = bottomNav.gameObject.AddComponent<Animator>();
            bottomNavAnim.runtimeAnimatorController = bottomNavCtrl;

            Image navDockTray = CreateImage("NavDockTray", bottomNav.transform, LoadSprite("Assets/Art/UI/Nav_Dock_Bg_HD.png"), Color.white);
            navDockTray.type = Image.Type.Sliced;
            navDockTray.pixelsPerUnitMultiplier = 2f;
            SetAnchors(navDockTray.rectTransform, new Vector2(0.012f, 0.05f), new Vector2(0.988f, 0.96f));
            navDockTray.raycastTarget = false;

            Sprite navTabActiveSprite = LoadSprite("Assets/Art/UI/Nav_Tab_Active_HD.png");
            Sprite navTabInactiveSprite = LoadSprite("Assets/Art/UI/Nav_Tab_Inactive_HD.png");
            Sprite workshopActiveIcon = LoadSprite("Assets/Art/UI/Nav_Workshop_Active_HD.png");
            Sprite workshopInactiveIcon = LoadSprite("Assets/Art/UI/Nav_Workshop_Inactive_HD.png");
            Sprite albumActiveIcon = LoadSprite("Assets/Art/UI/Nav_Album_Active_HD.png");
            Sprite albumSprite = LoadSprite("Assets/Art/UI/Nav_Album_Inactive_HD.png");
            Sprite levelsActiveIcon = LoadSprite("Assets/Art/UI/Nav_Levels_Active_HD.png");
            Sprite navLevelsSprite = LoadSprite("Assets/Art/UI/Nav_Levels_Inactive_HD.png");
            Sprite toolsActiveIcon = LoadSprite("Assets/Art/UI/Nav_Tools_Active_HD.png");
            Sprite toolsSprite = LoadSprite("Assets/Art/UI/Nav_Tools_Inactive_HD.png");

            Button navWorkshopBtn = CreateNavButton("WorkshopButton", navDockTray.transform, navTabActiveSprite, navTabInactiveSprite, workshopActiveIcon, workshopInactiveIcon, "Workshop", true, font, 0.025f, 0.245f);
            Animator workshopTabAnim = navWorkshopBtn.gameObject.AddComponent<Animator>();
            workshopTabAnim.runtimeAnimatorController = workshopTabCtrl;
            Button navAlbumBtn = CreateNavButton("AlbumButton", navDockTray.transform, navTabActiveSprite, navTabInactiveSprite, albumActiveIcon, albumSprite, "Album", false, font, 0.265f, 0.485f);
            Button navLevelsBtn = CreateNavButton("LevelsButton", navDockTray.transform, navTabActiveSprite, navTabInactiveSprite, levelsActiveIcon, navLevelsSprite, "Levels", false, font, 0.505f, 0.725f);
            Button navToolsBtn = CreateNavButton("ToolsButton", navDockTray.transform, navTabActiveSprite, navTabInactiveSprite, toolsActiveIcon, toolsSprite, "Tools", false, font, 0.745f, 0.975f);

            // SubscreenContainer (Full HD Spiral Notebook Subscreens between TopBar and BottomNavigation)
            GameObject subscreenContainer = CreateContainer("SubscreenContainer", canvasGo.transform);
            SetAnchors(subscreenContainer.GetComponent<RectTransform>(), new Vector2(0.02f, 0.13f), new Vector2(0.98f, 0.885f));

            Sprite notebookSprite = LoadSprite("Assets/Art/UI/Notebook_BG_HD.png");
            Sprite ribbonSprite = LoadSprite("Assets/Art/UI/Ribbon_Banner_HD.png");
            Sprite closeHdSprite = LoadSprite("Assets/Art/UI/Close_Button_HD.png");
            Sprite polaroidSprite = LoadSprite("Assets/Art/UI/Polaroid_Card_HD.png");
            Sprite lockBadgeSprite = LoadSprite("Assets/Art/UI/Lock_Badge_HD.png");
            Sprite toggleOnSprite = LoadSprite("Assets/Art/UI/Toggle_On_HD.png");
            Sprite toggleOffSprite = LoadSprite("Assets/Art/UI/Toggle_Off_HD.png");

            // 1. Photo Album Subscreen (modeled after Crazy Repair Game Photo Album.png)
            Sprite albumHeaderSprite = LoadSprite("Assets/Art/UI/Photo_Album_Header_HD.png") ?? albumSprite;
            GameObject albumSub = CreateNotebookSubscreen("AlbumSubscreen", subscreenContainer.transform, notebookSprite, ribbonSprite, closeHdSprite, albumHeaderSprite, displayFont, font, orangeMat, "Photo Album", "Repaired Items (0/6)", out Button albumCloseBtn, out TextMeshProUGUI albumStatusTxt);
            string[] albumTitles = { "1. Brick Game", "2. Alarm Clock", "3. Radio", "4. Camera", "5. Game Console", "6. Headphones" };
            Sprite[] albumSprites = {
                LoadSprite("Assets/Art/Items/Brick_Game_HD.png"),
                LoadSprite("Assets/Art/Items/Alarm_Clock_HD.png"),
                LoadSprite("Assets/Art/Items/Retro_Radio_HD.png"),
                LoadSprite("Assets/Art/Items/Camera_HD.png"),
                LoadSprite("Assets/Art/Items/Handheld_Console.png"),
                LoadSprite("Assets/Art/Items/Headphones_HD.png")
            };
            Button[] albumItemBtns = new Button[6];
            for (int i = 0; i < 6; i++)
            {
                int col = i % 3;
                int row = i / 3;
                float minX = 0.11f + col * 0.285f;
                float maxX = minX + 0.255f;
                float maxY = 0.72f - row * 0.28f;
                float minY = maxY - 0.255f;

                Button cardBtn = CreateSpriteButton("AlbumCard_" + (i + 1), albumSub.transform, polaroidSprite);
                SetAnchors(cardBtn.GetComponent<RectTransform>(), new Vector2(minX, minY), new Vector2(maxX, maxY));
                cardBtn.GetComponent<Image>().preserveAspect = false;
                cardBtn.gameObject.AddComponent<UIButtonPressEffect>();

                Image itemImg = CreateImage("ItemIcon", cardBtn.transform, albumSprites[i], new Color(0.85f, 0.85f, 0.88f, 0.85f));
                SetAnchors(itemImg.rectTransform, new Vector2(0.14f, 0.26f), new Vector2(0.86f, 0.88f));
                itemImg.preserveAspect = true;
                itemImg.raycastTarget = false;

                Image lockImg = CreateImage("LockBadge", cardBtn.transform, lockBadgeSprite, Color.white);
                SetAnchors(lockImg.rectTransform, new Vector2(0.32f, 0.40f), new Vector2(0.68f, 0.74f));
                lockImg.preserveAspect = true;
                lockImg.raycastTarget = false;

                TextMeshProUGUI cardLbl = CreateTMP("Label", cardBtn.transform, font, albumTitles[i], 20f, new Color(0.20f, 0.12f, 0.08f, 1f), TextAlignmentOptions.Center, FontStyles.Bold);
                SetAnchors(cardLbl.rectTransform, new Vector2(0.05f, 0.03f), new Vector2(0.95f, 0.23f));
                cardLbl.enableAutoSizing = true;
                cardLbl.fontSizeMin = 13f;
                cardLbl.fontSizeMax = 20f;
                cardLbl.raycastTarget = false;
                albumItemBtns[i] = cardBtn;
            }
            albumStatusTxt.text = "Tap any item to preview its unlock level!";
            albumSub.SetActive(false);

            // 2. Shop Subscreen
            GameObject shopSub = CreateNotebookSubscreen("ShopSubscreen", subscreenContainer.transform, notebookSprite, ribbonSprite, closeHdSprite, shopSprite, displayFont, font, orangeMat, "Workshop Shop", "Upgrade Your Gear", out Button shopCloseBtn, out TextMeshProUGUI shopStatusTxt);
            string[] shopNames = { "Speed Screwdriver", "Turbo Sponge", "Pro Magnifier", "Golden Parts Bowl" };
            int[] shopCosts = { 25, 40, 60, 100 };
            Sprite[] shopIcons = {
                LoadSprite("Assets/Art/Tools/Screwdriver_HD.png"),
                LoadSprite("Assets/Art/Tools/Cleaning_Sponge_HD.png"),
                LoadSprite("Assets/Art/Tools/Magnifying_Glass_HD.png"),
                LoadSprite("Assets/Art/Tools/Screw_Bowl_HD.png")
            };
            Button[] shopBuyBtns = new Button[4];
            TextMeshProUGUI[] shopBuyLbls = new TextMeshProUGUI[4];
            Sprite navBgSprite = LoadSprite("Assets/Art/UI/Nav_Button_Bg.png");
            for (int i = 0; i < 4; i++)
            {
                float maxY = 0.72f - i * 0.135f;
                float minY = maxY - 0.115f;
                Image rowBg = CreateImage("ShopRow_" + (i + 1), shopSub.transform, navBgSprite, new Color(1f, 0.98f, 0.92f, 0.95f));
                SetAnchors(rowBg.rectTransform, new Vector2(0.11f, minY), new Vector2(0.92f, maxY));

                Image rIcon = CreateImage("Icon", rowBg.transform, shopIcons[i], Color.white);
                SetAnchors(rIcon.rectTransform, new Vector2(0.03f, 0.10f), new Vector2(0.19f, 0.90f));
                rIcon.preserveAspect = true;
                rIcon.raycastTarget = false;

                TextMeshProUGUI rTitle = CreateTMP("Title", rowBg.transform, font, shopNames[i], 24f, new Color(0.22f, 0.12f, 0.08f, 1f), TextAlignmentOptions.Left, FontStyles.Bold);
                SetAnchors(rTitle.rectTransform, new Vector2(0.21f, 0.12f), new Vector2(0.68f, 0.88f));
                rTitle.enableAutoSizing = true;
                rTitle.fontSizeMin = 16f;
                rTitle.fontSizeMax = 24f;
                rTitle.raycastTarget = false;

                Button buyBtn = CreateSpriteButton("BuyButton", rowBg.transform, navBgSprite);
                buyBtn.GetComponent<Image>().color = new Color(0.18f, 0.76f, 0.22f, 1f);
                buyBtn.GetComponent<Image>().preserveAspect = false;
                SetAnchors(buyBtn.GetComponent<RectTransform>(), new Vector2(0.71f, 0.16f), new Vector2(0.96f, 0.84f));
                buyBtn.gameObject.AddComponent<UIButtonPressEffect>();

                TextMeshProUGUI buyLbl = CreateTMP("PriceText", buyBtn.transform, font, "$" + shopCosts[i], 24f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
                StretchFull(buyLbl.gameObject);
                buyLbl.raycastTarget = false;

                shopBuyBtns[i] = buyBtn;
                shopBuyLbls[i] = buyLbl;
            }
            shopStatusTxt.text = "Earn cash from repairs to upgrade tools!";
            shopSub.SetActive(false);

            // 3. Levels Subscreen (Interactive Winding Level Map 1-6)
            Sprite levelsHeaderSprite = LoadSprite("Assets/Art/UI/Level_Map_Header_HD.png") ?? navLevelsSprite;
            GameObject levelsSub = CreateNotebookSubscreen("LevelsSubscreen", subscreenContainer.transform, notebookSprite, ribbonSprite, closeHdSprite, levelsHeaderSprite, displayFont, font, orangeMat, "Level Map", "Current: Level 1 / 6", out Button levelsCloseBtn, out TextMeshProUGUI levelsStatusTxt);
            TextMeshProUGUI levelsRibbonTxt = levelsSub.transform.Find("RibbonBanner/RibbonText").GetComponent<TextMeshProUGUI>();

            Sprite levelPathSprite = LoadSprite("Assets/Art/UI/Level_Path_HD.png");
            Sprite nodeCurrentSprite = LoadSprite("Assets/Art/UI/Level_Node_Current_HD.png");
            Sprite nodeLockedSprite = LoadSprite("Assets/Art/UI/Level_Node_Locked_HD.png");

            Image windingRoad = CreateImage("WindingRoad", levelsSub.transform, levelPathSprite, Color.white);
            SetAnchors(windingRoad.rectTransform, new Vector2(0.14f, 0.27f), new Vector2(0.88f, 0.74f));
            windingRoad.preserveAspect = false;
            windingRoad.raycastTarget = false;

            // 6 Node positions matching the winding S-curve:
            // L1(top-left), L2(top-right), L3(mid-right), L4(mid-left), L5(bot-left), L6(bot-right)
            Vector2[] nodeCenters = {
                new Vector2(0.30f, 0.65f),
                new Vector2(0.72f, 0.65f),
                new Vector2(0.72f, 0.50f),
                new Vector2(0.30f, 0.50f),
                new Vector2(0.30f, 0.35f),
                new Vector2(0.72f, 0.35f)
            };
            Button[] levelNodeBtns = new Button[6];
            for (int i = 0; i < 6; i++)
            {
                bool isCurrent = (i == 0);
                Button nBtn = CreateSpriteButton("LevelNode_" + (i + 1), levelsSub.transform, isCurrent ? nodeCurrentSprite : nodeLockedSprite);
                Vector2 c = nodeCenters[i];
                SetAnchors(nBtn.GetComponent<RectTransform>(), new Vector2(c.x - 0.11f, c.y - 0.065f), new Vector2(c.x + 0.11f, c.y + 0.065f));
                nBtn.gameObject.AddComponent<UIButtonPressEffect>();

                Image itemThumb = CreateImage("ItemIcon", nBtn.transform, albumSprites[i], isCurrent ? Color.white : new Color(0.8f, 0.8f, 0.85f, 0.65f));
                SetAnchors(itemThumb.rectTransform, new Vector2(0.22f, 0.22f), new Vector2(0.78f, 0.78f));
                itemThumb.preserveAspect = true;
                itemThumb.raycastTarget = false;

                TextMeshProUGUI numTxt = CreateTMP("LevelNum", nBtn.transform, displayFont, (i + 1).ToString(), 24f, Color.white, TextAlignmentOptions.Center, FontStyles.Normal);
                SetAnchors(numTxt.rectTransform, new Vector2(0.66f, 0.66f), new Vector2(1.04f, 1.04f));
                numTxt.raycastTarget = false;
                CrazyRepairFontAndTextPresets.AttachCartoonEffect(numTxt, CartoonText3DEffect.ThemePreset.Yellow, yellowMat);

                if (isCurrent)
                {
                    Image nowPill = CreateImage("CurrentBadge", nBtn.transform, navBgSprite, new Color(0.18f, 0.78f, 0.24f, 1f));
                    SetAnchors(nowPill.rectTransform, new Vector2(0.12f, -0.22f), new Vector2(0.88f, 0.10f));
                    nowPill.raycastTarget = false;
                    TextMeshProUGUI nowTxt = CreateTMP("NowText", nowPill.transform, font, "NOW", 16f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
                    StretchFull(nowTxt.gameObject);
                    nowTxt.raycastTarget = false;
                    nBtn.gameObject.AddComponent<Animator>().runtimeAnimatorController = workshopTabCtrl;
                }
                else
                {
                    Image lockBadge = CreateImage("LockBadge", nBtn.transform, lockBadgeSprite, Color.white);
                    SetAnchors(lockBadge.rectTransform, new Vector2(0.28f, 0.28f), new Vector2(0.72f, 0.72f));
                    lockBadge.preserveAspect = true;
                    lockBadge.raycastTarget = false;
                }

                levelNodeBtns[i] = nBtn;
            }

            // Bottom Interactive Level Detail Card
            Image detailCard = CreateImage("LevelDetailCard", levelsSub.transform, navBgSprite, new Color(1f, 0.98f, 0.92f, 0.96f));
            SetAnchors(detailCard.rectTransform, new Vector2(0.11f, 0.13f), new Vector2(0.91f, 0.255f));
            Image detailIcon = CreateImage("DetailIcon", detailCard.transform, albumSprites[0], Color.white);
            SetAnchors(detailIcon.rectTransform, new Vector2(0.055f, 0.20f), new Vector2(0.190f, 0.86f));
            detailIcon.preserveAspect = true;
            detailIcon.raycastTarget = false;

            TextMeshProUGUI detailTitle = CreateTMP("DetailTitle", detailCard.transform, displayFont, "Level 1: Brick Game", 28f, Color.white, TextAlignmentOptions.Left, FontStyles.Normal);
            SetAnchors(detailTitle.rectTransform, new Vector2(0.21f, 0.50f), new Vector2(0.70f, 0.90f));
            detailTitle.enableAutoSizing = true;
            detailTitle.fontSizeMin = 18f;
            detailTitle.fontSizeMax = 28f;
            detailTitle.characterSpacing = 2.8f;
            detailTitle.raycastTarget = false;
            CrazyRepairFontAndTextPresets.AttachCartoonEffect(detailTitle, CartoonText3DEffect.ThemePreset.Orange, orangeMat);

            TextMeshProUGUI detailDesc = CreateTMP("DetailDesc", detailCard.transform, font, "Current Level • Reward: $25 — Ready!", 18f, new Color(0.38f, 0.22f, 0.12f, 1f), TextAlignmentOptions.Left, FontStyles.Normal);
            SetAnchors(detailDesc.rectTransform, new Vector2(0.21f, 0.14f), new Vector2(0.70f, 0.50f));
            detailDesc.enableAutoSizing = true;
            detailDesc.fontSizeMin = 13f;
            detailDesc.fontSizeMax = 18f;
            detailDesc.raycastTarget = false;

            TextMeshProUGUI detailRewardTxt = CreateTMP("DetailRewardText", detailCard.transform, displayFont, "+$25", 32f, Color.white, TextAlignmentOptions.Center, FontStyles.Normal);
            SetAnchors(detailRewardTxt.rectTransform, new Vector2(0.72f, 0.60f), new Vector2(0.93f, 0.94f));
            detailRewardTxt.enableAutoSizing = true;
            detailRewardTxt.fontSizeMin = 22f;
            detailRewardTxt.fontSizeMax = 34f;
            detailRewardTxt.characterSpacing = 3.0f;
            detailRewardTxt.raycastTarget = false;
            CrazyRepairFontAndTextPresets.AttachCartoonEffect(detailRewardTxt, CartoonText3DEffect.ThemePreset.Green, greenMat);
            CartoonText3DEffect detailRewardFx = detailRewardTxt.GetComponent<CartoonText3DEffect>();

            Button levelsPlayBtn = CreateSpriteButton("PlayLevelButton", detailCard.transform, navBgSprite);
            levelsPlayBtn.GetComponent<Image>().color = new Color(0.18f, 0.78f, 0.24f, 1f);
            levelsPlayBtn.GetComponent<Image>().preserveAspect = false;
            SetAnchors(levelsPlayBtn.GetComponent<RectTransform>(), new Vector2(0.72f, 0.15f), new Vector2(0.93f, 0.56f));
            levelsPlayBtn.gameObject.AddComponent<UIButtonPressEffect>();
            TextMeshProUGUI playLbl = CreateTMP("PlayLabel", levelsPlayBtn.transform, font, "Play", 24f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            StretchFull(playLbl.gameObject);
            playLbl.raycastTarget = false;

            levelsStatusTxt.text = "Tap Play to enter the repair table!";
            levelsSub.SetActive(false);

            // 4. Tools Subscreen
            Sprite toolsHeaderSprite = LoadSprite("Assets/Art/UI/Repair_Toolkit_Header_HD.png") ?? toolsSprite;
            GameObject toolsSub = CreateNotebookSubscreen("ToolsSubscreen", subscreenContainer.transform, notebookSprite, ribbonSprite, closeHdSprite, toolsHeaderSprite, displayFont, font, orangeMat, "Repair Toolkit", "Workshop Tools (4)", out Button toolsCloseBtn, out TextMeshProUGUI toolsStatusTxt);
            string[] toolNames = { "Screwdriver", "Cleaning Sponge", "Magnifying Glass", "Screw Bowl" };
            Button[] toolCardBtns = new Button[4];
            for (int i = 0; i < 4; i++)
            {
                int col = i % 2;
                int row = i / 2;
                float minX = 0.12f + col * 0.41f;
                float maxX = minX + 0.37f;
                float maxY = 0.72f - row * 0.28f;
                float minY = maxY - 0.255f;

                Button tBtn = CreateSpriteButton("ToolCard_" + (i + 1), toolsSub.transform, polaroidSprite);
                SetAnchors(tBtn.GetComponent<RectTransform>(), new Vector2(minX, minY), new Vector2(maxX, maxY));
                tBtn.GetComponent<Image>().preserveAspect = false;
                tBtn.gameObject.AddComponent<UIButtonPressEffect>();

                Image tIcon = CreateImage("ToolIcon", tBtn.transform, shopIcons[i], Color.white);
                SetAnchors(tIcon.rectTransform, new Vector2(0.16f, 0.28f), new Vector2(0.84f, 0.86f));
                tIcon.preserveAspect = true;
                tIcon.raycastTarget = false;

                TextMeshProUGUI tLbl = CreateTMP("Label", tBtn.transform, font, toolNames[i] + " (Lv. 1)", 22f, new Color(0.20f, 0.12f, 0.08f, 1f), TextAlignmentOptions.Center, FontStyles.Bold);
                SetAnchors(tLbl.rectTransform, new Vector2(0.06f, 0.04f), new Vector2(0.94f, 0.24f));
                tLbl.enableAutoSizing = true;
                tLbl.fontSizeMin = 14f;
                tLbl.fontSizeMax = 22f;
                tLbl.raycastTarget = false;
                toolCardBtns[i] = tBtn;
            }
            toolsStatusTxt.text = "Tap any tool to inspect its workshop role!";
            toolsSub.SetActive(false);

            // PopupContainer (Settings Modal with Loop vs Level-Wise + Transition Modal)
            GameObject popupContainer = CreateContainer("PopupContainer", canvasGo.transform);
            StretchFull(popupContainer);

            // SettingsPopup (Notebook style + Level-Wise vs Loop toggle)
            GameObject settingsPopup = CreateModalOverlay("SettingsPopup", popupContainer.transform);
            settingsPopup.AddComponent<CanvasGroup>();
            GameObject settingsCard = CreateNotebookSubscreen("SettingsCard", settingsPopup.transform, notebookSprite, ribbonSprite, closeHdSprite, settingsSprite, displayFont, font, orangeMat, "Settings", "Game Preferences", out Button settingsCloseBtn, out TextMeshProUGUI settingsFeedbackTxt);
            SetAnchors(settingsCard.GetComponent<RectTransform>(), new Vector2(0.05f, 0.18f), new Vector2(0.95f, 0.82f));

            Button soundToggleBtn = CreateSettingsRow("SoundRow", settingsCard.transform, font, "Sound: ON", toggleOnSprite, 0.60f, 0.72f, out TextMeshProUGUI soundStatusTxt, out Image soundToggleImg);
            Button vibToggleBtn = CreateSettingsRow("VibrationRow", settingsCard.transform, font, "Vibration: ON", toggleOnSprite, 0.46f, 0.58f, out TextMeshProUGUI vibStatusTxt, out Image vibToggleImg);
            Button loopToggleBtn = CreateSettingsRow("LoopModeRow", settingsCard.transform, font, "Mode: Level-Wise", toggleOffSprite, 0.32f, 0.44f, out TextMeshProUGUI loopStatusTxt, out Image loopToggleImg);

            TextMeshProUGUI loopDescTxt = CreateTMP("LoopDescText", settingsCard.transform, font, "Plays levels sequentially in order (1 -> 2 -> ... -> 6).", 20f, new Color(0.38f, 0.22f, 0.12f, 1f), TextAlignmentOptions.Center, FontStyles.Normal);
            SetAnchors(loopDescTxt.rectTransform, new Vector2(0.12f, 0.23f), new Vector2(0.90f, 0.31f));

            Button resetBtn = CreateSpriteButton("ResetProgressButton", settingsCard.transform, navBgSprite);
            resetBtn.GetComponent<Image>().color = new Color(0.86f, 0.28f, 0.22f, 1f);
            resetBtn.GetComponent<Image>().preserveAspect = false;
            SetAnchors(resetBtn.GetComponent<RectTransform>(), new Vector2(0.11f, 0.12f), new Vector2(0.49f, 0.21f));
            resetBtn.gameObject.AddComponent<UIButtonPressEffect>();
            TextMeshProUGUI resetLbl = CreateTMP("ResetLabel", resetBtn.transform, font, "Reset Progress", 22f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            StretchFull(resetLbl.gameObject);
            resetLbl.raycastTarget = false;

            Button returnHomeBtn = CreateSpriteButton("ReturnHomeButton", settingsCard.transform, navBgSprite);
            returnHomeBtn.GetComponent<Image>().color = new Color(0.20f, 0.56f, 0.88f, 1f);
            returnHomeBtn.GetComponent<Image>().preserveAspect = false;
            SetAnchors(returnHomeBtn.GetComponent<RectTransform>(), new Vector2(0.53f, 0.12f), new Vector2(0.91f, 0.21f));
            returnHomeBtn.gameObject.AddComponent<UIButtonPressEffect>();
            TextMeshProUGUI homeLbl = CreateTMP("HomeLabel", returnHomeBtn.transform, font, "Home Page", 22f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            StretchFull(homeLbl.gameObject);
            homeLbl.raycastTarget = false;

            settingsFeedbackTxt.text = "";
            settingsPopup.SetActive(false);

            // TransitionPopup
            GameObject transitionPopup = CreatePopup("TransitionPopup", popupContainer.transform, squarePanelSprite, closeHdSprite, displayFont, orangeMat, "Next Phase", out Button transitionCloseBtn);
            TextMeshProUGUI transitionMsgTxt = CreateTMP("TransitionMessageText", transitionPopup.transform.Find("Card"), font, "Ready for ReassembleScene!", 26f, new Color(0.22f, 0.12f, 0.08f, 1f), TextAlignmentOptions.Center, FontStyles.Normal);
            SetAnchors(transitionMsgTxt.rectTransform, new Vector2(0.10f, 0.16f), new Vector2(0.90f, 0.72f));

            // ScreenFadeOverlay (kept transparent & inactive; live-snapshot SceneTransitionManager handles cross-scene transitions)
            Image fadeOverlay = CreateImage("ScreenFadeOverlay", canvasGo.transform, null, Color.clear);
            StretchFull(fadeOverlay.gameObject);
            CanvasGroup fadeGroup = fadeOverlay.gameObject.AddComponent<CanvasGroup>();
            fadeGroup.alpha = 0f;
            fadeGroup.blocksRaycasts = false;
            fadeOverlay.gameObject.SetActive(false);

            // WorkshopController (Root Manager Object)
            GameObject controllerGo = new GameObject("WorkshopController");
            controllerGo.AddComponent<GameManager>();
            WorkshopController controller = controllerGo.AddComponent<WorkshopController>();

            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("screenFadeGroup").objectReferenceValue = fadeGroup;
            so.FindProperty("transitionGearSprite").objectReferenceValue = settingsSprite;
            so.FindProperty("workshopMainView").objectReferenceValue = workshopMainView;
            so.FindProperty("startRepairButton").objectReferenceValue = startRepairBtn;
            so.FindProperty("repairPackageButton").objectReferenceValue = repairPkgBtn;
            so.FindProperty("topShopButton").objectReferenceValue = topShopBtn;
            so.FindProperty("topSettingsButton").objectReferenceValue = topSettingsBtn;

            so.FindProperty("navWorkshopButton").objectReferenceValue = navWorkshopBtn;
            so.FindProperty("navAlbumButton").objectReferenceValue = navAlbumBtn;
            so.FindProperty("navLevelsButton").objectReferenceValue = navLevelsBtn;
            so.FindProperty("navToolsButton").objectReferenceValue = navToolsBtn;
            so.FindProperty("navWorkshopBg").objectReferenceValue = navWorkshopBtn.GetComponent<Image>();
            so.FindProperty("navAlbumBg").objectReferenceValue = navAlbumBtn.GetComponent<Image>();
            so.FindProperty("navLevelsBg").objectReferenceValue = navLevelsBtn.GetComponent<Image>();
            so.FindProperty("navToolsBg").objectReferenceValue = navToolsBtn.GetComponent<Image>();
            so.FindProperty("navWorkshopLabel").objectReferenceValue = navWorkshopBtn.GetComponentInChildren<TextMeshProUGUI>();
            so.FindProperty("navAlbumLabel").objectReferenceValue = navAlbumBtn.GetComponentInChildren<TextMeshProUGUI>();
            so.FindProperty("navLevelsLabel").objectReferenceValue = navLevelsBtn.GetComponentInChildren<TextMeshProUGUI>();
            so.FindProperty("navToolsLabel").objectReferenceValue = navToolsBtn.GetComponentInChildren<TextMeshProUGUI>();
            so.FindProperty("navWorkshopIcon").objectReferenceValue = navWorkshopBtn.transform.Find("Icon").GetComponent<Image>();
            so.FindProperty("navAlbumIcon").objectReferenceValue = navAlbumBtn.transform.Find("Icon").GetComponent<Image>();
            so.FindProperty("navLevelsIcon").objectReferenceValue = navLevelsBtn.transform.Find("Icon").GetComponent<Image>();
            so.FindProperty("navToolsIcon").objectReferenceValue = navToolsBtn.transform.Find("Icon").GetComponent<Image>();
            so.FindProperty("navTabActiveSprite").objectReferenceValue = navTabActiveSprite;
            so.FindProperty("navTabInactiveSprite").objectReferenceValue = navTabInactiveSprite;
            so.FindProperty("navWorkshopActiveIcon").objectReferenceValue = workshopActiveIcon;
            so.FindProperty("navWorkshopInactiveIcon").objectReferenceValue = workshopInactiveIcon;
            so.FindProperty("navAlbumActiveIcon").objectReferenceValue = albumActiveIcon;
            so.FindProperty("navAlbumInactiveIcon").objectReferenceValue = albumSprite;
            so.FindProperty("navLevelsActiveIcon").objectReferenceValue = levelsActiveIcon;
            so.FindProperty("navLevelsInactiveIcon").objectReferenceValue = navLevelsSprite;
            so.FindProperty("navToolsActiveIcon").objectReferenceValue = toolsActiveIcon;
            so.FindProperty("navToolsInactiveIcon").objectReferenceValue = toolsSprite;

            so.FindProperty("customerImage").objectReferenceValue = customerImg;
            so.FindProperty("customerAnimator").objectReferenceValue = customerAnim;
            so.FindProperty("parcelAnimator").objectReferenceValue = parcelAnim;
            so.FindProperty("customerIdleSprite").objectReferenceValue = customerIdleSprite;
            so.FindProperty("customerHappySprite").objectReferenceValue = customerHappySprite;
            so.FindProperty("dialogueText").objectReferenceValue = dialogueTxt;
            so.FindProperty("parcelHintBanner").objectReferenceValue = parcelHintBanner.gameObject;
            so.FindProperty("parcelHintText").objectReferenceValue = parcelHintTxt;

            so.FindProperty("albumSubscreen").objectReferenceValue = albumSub;
            so.FindProperty("albumCloseButton").objectReferenceValue = albumCloseBtn;
            so.FindProperty("albumStatusText").objectReferenceValue = albumStatusTxt;
            SetObjectArray(so.FindProperty("albumItemButtons"), albumItemBtns);

            so.FindProperty("shopSubscreen").objectReferenceValue = shopSub;
            so.FindProperty("shopCloseButton").objectReferenceValue = shopCloseBtn;
            so.FindProperty("shopStatusText").objectReferenceValue = shopStatusTxt;
            SetObjectArray(so.FindProperty("shopBuyButtons"), shopBuyBtns);
            SetObjectArray(so.FindProperty("shopBuyLabels"), shopBuyLbls);

            so.FindProperty("levelsSubscreen").objectReferenceValue = levelsSub;
            so.FindProperty("levelsCloseButton").objectReferenceValue = levelsCloseBtn;
            so.FindProperty("levelsRibbonText").objectReferenceValue = levelsRibbonTxt;
            so.FindProperty("levelsStatusText").objectReferenceValue = levelsStatusTxt;
            so.FindProperty("levelsDetailTitle").objectReferenceValue = detailTitle;
            so.FindProperty("levelsDetailDesc").objectReferenceValue = detailDesc;
            so.FindProperty("levelsRewardText").objectReferenceValue = detailRewardTxt;
            so.FindProperty("levelsRewardEffect").objectReferenceValue = detailRewardFx;
            so.FindProperty("levelsDetailIcon").objectReferenceValue = detailIcon;
            so.FindProperty("levelsPlayButton").objectReferenceValue = levelsPlayBtn;
            SetObjectArray(so.FindProperty("levelNodeButtons"), levelNodeBtns);
            SetObjectArray(so.FindProperty("levelItemSprites"), albumSprites);

            so.FindProperty("toolsSubscreen").objectReferenceValue = toolsSub;
            so.FindProperty("toolsCloseButton").objectReferenceValue = toolsCloseBtn;
            so.FindProperty("toolsStatusText").objectReferenceValue = toolsStatusTxt;
            SetObjectArray(so.FindProperty("toolCardButtons"), toolCardBtns);

            so.FindProperty("settingsPopup").objectReferenceValue = settingsPopup;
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
            so.FindProperty("returnHomeButton").objectReferenceValue = returnHomeBtn;
            so.FindProperty("settingsFeedbackText").objectReferenceValue = settingsFeedbackTxt;
            so.FindProperty("toggleOnSprite").objectReferenceValue = toggleOnSprite;
            so.FindProperty("toggleOffSprite").objectReferenceValue = toggleOffSprite;

            so.FindProperty("transitionPopup").objectReferenceValue = transitionPopup;
            so.FindProperty("transitionCloseButton").objectReferenceValue = transitionCloseBtn;
            so.FindProperty("transitionMessageText").objectReferenceValue = transitionMsgTxt;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Save Scene
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();

            Debug.Log("[CrazyRepair] Built and saved " + ScenePath);
        }

        private static Button CreateNavButton(
            string name,
            Transform parent,
            Sprite activeTabSprite,
            Sprite inactiveTabSprite,
            Sprite activeIconSprite,
            Sprite inactiveIconSprite,
            string label,
            bool isSelected,
            TMP_FontAsset font,
            float minX,
            float maxX)
        {
            Color textColor = isSelected ? new Color(0.22f, 0.10f, 0.02f, 1f) : new Color(0.95f, 0.96f, 1f, 1f);

            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Image bg = go.GetComponent<Image>();
            bg.sprite = isSelected ? activeTabSprite : inactiveTabSprite;
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 2.2f;
            bg.color = Color.white;
            SetAnchors(bg.rectTransform, new Vector2(minX, 0.08f), new Vector2(maxX, 0.92f));

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = bg;
            go.AddComponent<UIButtonPressEffect>();

            Image icon = CreateImage("Icon", go.transform, isSelected ? activeIconSprite : inactiveIconSprite, Color.white);
            SetAnchors(icon.rectTransform, new Vector2(0.14f, 0.31f), new Vector2(0.86f, 0.90f));
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            TextMeshProUGUI lbl = CreateTMP("Label", go.transform, font, label, 24f, textColor, TextAlignmentOptions.Center, FontStyles.Bold);
            SetAnchors(lbl.rectTransform, new Vector2(0.04f, 0.145f), new Vector2(0.96f, 0.365f));
            lbl.enableAutoSizing = true;
            lbl.fontSizeMin = 15f;
            lbl.fontSizeMax = 24f;
            lbl.raycastTarget = false;
            Shadow lblShadow = lbl.gameObject.AddComponent<Shadow>();
            lblShadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
            lblShadow.effectDistance = new Vector2(0f, -2f);
            lblShadow.enabled = !isSelected;

            return btn;
        }

        private static GameObject CreatePopup(
            string name,
            Transform parent,
            Sprite cardSprite,
            Sprite closeSprite,
            TMP_FontAsset displayFont,
            Material titleMat,
            string title,
            out Button closeBtn)
        {
            GameObject overlay = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            overlay.transform.SetParent(parent, false);
            overlay.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.68f);
            StretchFull(overlay);

            Image card = CreateImage("Card", overlay.transform, cardSprite, new Color(1f, 0.97f, 0.90f, 1f));
            SetAnchors(card.rectTransform, new Vector2(0.08f, 0.25f), new Vector2(0.92f, 0.75f));

            TextMeshProUGUI titleTxt = CreateTMP("TitleText", card.transform, displayFont, title, 42f, Color.white, TextAlignmentOptions.Center, FontStyles.Normal);
            SetAnchors(titleTxt.rectTransform, new Vector2(0.12f, 0.78f), new Vector2(0.84f, 0.94f));
            CrazyRepairFontAndTextPresets.AttachCartoonEffect(titleTxt, CartoonText3DEffect.ThemePreset.Orange, titleMat);

            closeBtn = CreateSpriteButton("CloseButton", card.transform, closeSprite);
            SetAnchors(closeBtn.GetComponent<RectTransform>(), new Vector2(0.84f, 0.80f), new Vector2(0.97f, 0.95f));
            closeBtn.gameObject.AddComponent<UIButtonPressEffect>();

            overlay.SetActive(false);
            return overlay;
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

        private static GameObject CreateNotebookSubscreen(
            string name,
            Transform parent,
            Sprite notebookSprite,
            Sprite ribbonSprite,
            Sprite closeSprite,
            Sprite headerIconSprite,
            TMP_FontAsset displayFont,
            TMP_FontAsset cleanFont,
            Material titleMat,
            string title,
            string ribbonText,
            out Button closeBtn,
            out TextMeshProUGUI statusTxt)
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

            Image headerBadge = CreateImage("HeaderIconBg", root.transform, null, Color.clear);
            SetAnchors(headerBadge.rectTransform, new Vector2(0.145f, 0.848f), new Vector2(0.265f, 0.942f));
            headerBadge.enabled = false;
            headerBadge.raycastTarget = false;

            Image headerIcon = CreateImage("HeaderIcon", headerBadge.transform, headerIconSprite, Color.white);
            SetAnchors(headerIcon.rectTransform, Vector2.zero, Vector2.one);
            headerIcon.preserveAspect = true;
            headerIcon.raycastTarget = false;

            TextMeshProUGUI titleTxt = CreateTMP("TitleText", root.transform, displayFont, title, 44f, Color.white, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            SetAnchors(titleTxt.rectTransform, new Vector2(0.285f, 0.848f), new Vector2(0.85f, 0.942f));
            titleTxt.enableAutoSizing = true;
            titleTxt.fontSizeMin = 24f;
            titleTxt.fontSizeMax = 46f;
            titleTxt.raycastTarget = false;
            CrazyRepairFontAndTextPresets.AttachCartoonEffect(titleTxt, CartoonText3DEffect.ThemePreset.Orange, titleMat);

            Image ribbon = CreateImage("RibbonBanner", root.transform, ribbonSprite, Color.white);
            SetAnchors(ribbon.rectTransform, new Vector2(0.16f, 0.76f), new Vector2(0.86f, 0.84f));
            ribbon.preserveAspect = false;
            ribbon.raycastTarget = false;

            TextMeshProUGUI ribbonTxt = CreateTMP("RibbonText", ribbon.transform, cleanFont, ribbonText, 26f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            SetAnchors(ribbonTxt.rectTransform, new Vector2(0.10f, 0.10f), new Vector2(0.90f, 0.90f));
            ribbonTxt.raycastTarget = false;
            Outline ribOut = ribbonTxt.gameObject.AddComponent<Outline>();
            ribOut.effectColor = new Color(0.35f, 0.12f, 0.03f, 0.95f);
            ribOut.effectDistance = new Vector2(1.5f, -1.5f);

            statusTxt = CreateTMP("StatusText", root.transform, cleanFont, "", 22f, new Color(0.28f, 0.16f, 0.08f, 1f), TextAlignmentOptions.Center, FontStyles.Bold);
            SetAnchors(statusTxt.rectTransform, new Vector2(0.12f, 0.05f), new Vector2(0.90f, 0.13f));
            statusTxt.enableAutoSizing = true;
            statusTxt.fontSizeMin = 16f;
            statusTxt.fontSizeMax = 24f;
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

        private static Button CreateSettingsRow(
            string name,
            Transform parent,
            TMP_FontAsset font,
            string labelText,
            Sprite toggleSprite,
            float minY,
            float maxY,
            out TextMeshProUGUI statusTxt,
            out Image toggleImg)
        {
            Sprite pillSprite = LoadSprite("Assets/Art/UI/Nav_Button_Bg.png");
            Image rowBg = CreateImage(name, parent, pillSprite, new Color(1f, 0.98f, 0.92f, 0.96f));
            SetAnchors(rowBg.rectTransform, new Vector2(0.11f, minY), new Vector2(0.91f, maxY));

            statusTxt = CreateTMP("Label", rowBg.transform, font, labelText, 26f, new Color(0.22f, 0.12f, 0.08f, 1f), TextAlignmentOptions.Left, FontStyles.Bold);
            SetAnchors(statusTxt.rectTransform, new Vector2(0.06f, 0.12f), new Vector2(0.64f, 0.88f));
            statusTxt.enableAutoSizing = true;
            statusTxt.fontSizeMin = 16f;
            statusTxt.fontSizeMax = 26f;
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

        private static void SetAsFirstBuildScene(string scenePath)
        {
            List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>();
            list.Add(new EditorBuildSettingsScene(scenePath, true));
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            {
                if (s.path != scenePath) list.Add(s);
            }
            EditorBuildSettings.scenes = list.ToArray();
        }

        #endregion
    }
}
