using System.IO;
using CrazyRepair.Managers;
using CrazyRepair.Repair;
using CrazyRepair.Teaser;
using CrazyRepair.UI;
using TMPro;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrazyRepair.Editor
{
    /// <summary>
    /// Builds Assets/Scenes/TeaserCaptureScene.unity and records a 1080x1920 (9:16 portrait)
    /// promotional teaser MP4 via Unity Recorder without modifying existing gameplay scenes.
    /// </summary>
    [InitializeOnLoad]
    public static class TeaserRecorderRunner
    {
        public const string TeaserScenePath = "Assets/Scenes/TeaserCaptureScene.unity";
        private const string RawOutputFileNoExt = "Teaser/Raw/ScrubNFix_Teaser_Raw";
        private const string SessionPendingKey = "CrazyRepair_TeaserPending";
        private const string SessionBatchKey = "CrazyRepair_TeaserBatch";
        private const string SessionStartKey = "CrazyRepair_TeaserStartTime";

        private static RecorderController activeRecorder;
        private static RecorderControllerSettings activeControllerSettings;
        private static bool startedInPlayMode;

        static TeaserRecorderRunner()
        {
            EditorApplication.update -= MonitorRecordingTick;
            EditorApplication.update += MonitorRecordingTick;
            EditorApplication.update -= MonitorPreviewCaptureTick;
            EditorApplication.update += MonitorPreviewCaptureTick;
        }

        [MenuItem("Crazy Repair/Teaser/Build Teaser Scene")]
        public static void BuildTeaserScene()
        {
            BrickGameAndMatImporter.EnsureMatAndDevicesReady();
            CrazyRepairFontAndTextPresets.EnsureAll(
                out TMP_FontAsset displayFont,
                out TMP_FontAsset _,
                out Material yellowMat,
                out Material greenMat,
                out Material _,
                out Material _,
                out Material _,
                out Material _);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Camera + AudioListener
            GameObject camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            Camera cam = camGo.GetComponent<Camera>();
            cam.orthographic = false;
            cam.fieldOfView = 40f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 30f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.08f, 0.15f, 1f);
            camGo.transform.position = new Vector3(0.14f, 0.24f, -0.44f);
            camGo.transform.LookAt(new Vector3(-0.045f, 0.03f, 0f));

            // 2. Dramatic 3-Point Workshop Lighting
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.72f, 0.84f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.45f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.20f, 0.18f);

            GameObject keyLightGo = new GameObject("Key Directional Light");
            Light keyLight = keyLightGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(1.0f, 0.94f, 0.84f);
            keyLight.intensity = 1.85f;
            keyLight.shadows = LightShadows.Soft;
            keyLight.shadowStrength = 0.72f;
            keyLightGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            GameObject rimLightGo = new GameObject("Rim Light");
            Light rimLight = rimLightGo.AddComponent<Light>();
            rimLight.type = LightType.Directional;
            rimLight.color = new Color(0.55f, 0.78f, 1.0f);
            rimLight.intensity = 0.95f;
            rimLight.shadows = LightShadows.None;
            rimLightGo.transform.rotation = Quaternion.Euler(28f, 148f, 0f);

            // 3. BackgroundCanvas (behind 3D stage)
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

            Image background = CreateImage("Background", bgCanvasGo.transform, LoadSprite("Assets/Art/Backgrounds/Workshop_Main_Background_HD.png"), new Color(0.75f, 0.72f, 0.82f, 1f));
            SetAnchors(background.rectTransform, new Vector2(0f, 0.12f), new Vector2(1f, 1f));
            background.preserveAspect = false;

            Image lampGlow = CreateImage("LampGlow", background.transform, LoadSprite("Assets/Art/Effects/Lamp_Glow_HD.png"), new Color(1f, 0.92f, 0.72f, 0.70f));
            SetAnchors(lampGlow.rectTransform, new Vector2(0.10f, 0.48f), new Vector2(0.90f, 0.94f));

            Image vignette = CreateImage("EdgeVignette", background.transform, LoadSprite("Assets/Art/Effects/Edge_Vignette_HD.png"), new Color(1f, 1f, 1f, 0.72f));
            StretchFull(vignette.gameObject);

            Image workbench = CreateImage("WorkbenchStage", bgCanvasGo.transform, LoadSprite(BrickGameAndMatImporter.WoodBenchPath), Color.white);
            SetAnchors(workbench.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.92f));
            workbench.preserveAspect = false;

            Image largeMat = CreateImage("LargeRepairMat", workbench.transform, LoadSprite(BrickGameAndMatImporter.LargeMatPath), Color.white);
            SetAnchors(largeMat.rectTransform, new Vector2(0.03f, 0.04f), new Vector2(0.97f, 0.95f));
            largeMat.preserveAspect = false;

            // 4. Device3DStage + MatPlacementManager + GadgetRepairController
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
            BrickGameStateController stateCtrl = deviceStage.AddComponent<BrickGameStateController>();
            SerializedObject stateSo = new SerializedObject(stateCtrl);
            GameObject dirtyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BrickGameAndMatImporter.DirtyConsolePrefabPath);
            stateSo.FindProperty("dirtyAssembledPrefab").objectReferenceValue = dirtyPrefab;
            stateSo.FindProperty("dirtyExplodedPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(BrickGameAndMatImporter.DirtyExplodedPrefabPath);
            stateSo.FindProperty("cleanExplodedPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(BrickGameAndMatImporter.CleanExplodedPrefabPath);
            stateSo.FindProperty("cleanAssembledPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(BrickGameAndMatImporter.CleanConsolePrefabPath);
            stateSo.ApplyModifiedPropertiesWithoutUndo();

            // 5. Tool Instances (Screwdriver & Sponge)
            GameObject screwdriverPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Tools/Screwdriver_Prefab.prefab");
            GameObject spongePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Tools/CleaningSponge_Prefab.prefab");
            GameObject screwdriverInst = screwdriverPrefab != null ? (GameObject)PrefabUtility.InstantiatePrefab(screwdriverPrefab) : new GameObject("Screwdriver");
            screwdriverInst.name = "TeaserScrewdriver";
            screwdriverInst.SetActive(false);

            GameObject spongeInst = spongePrefab != null ? (GameObject)PrefabUtility.InstantiatePrefab(spongePrefab) : new GameObject("Sponge");
            spongeInst.name = "TeaserSponge";
            spongeInst.SetActive(false);

            // 6. Teaser Overlay UI (Captions + Final End Card + Fade)
            GameObject uiGo = new GameObject("TeaserOverlayCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            Canvas uiCanvas = uiGo.GetComponent<Canvas>();
            uiCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            uiCanvas.sortingOrder = 20;
            CanvasScaler uiScaler = uiGo.GetComponent<CanvasScaler>();
            uiScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            uiScaler.referenceResolution = new Vector2(1080f, 1920f);
            uiScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            uiScaler.matchWidthOrHeight = 0.5f;

            // Phase caption pill at top
            GameObject capGo = new GameObject("PhaseCaption", typeof(RectTransform), typeof(CanvasGroup));
            capGo.transform.SetParent(uiGo.transform, false);
            CanvasGroup capGroup = capGo.GetComponent<CanvasGroup>();
            SetAnchors(capGo.GetComponent<RectTransform>(), new Vector2(0.08f, 0.87f), new Vector2(0.92f, 0.94f));
            TextMeshProUGUI capTxt = CreateTMP("CaptionText", capGo.transform, displayFont, "FIX IT. CLEAN IT.", 52f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            StretchFull(capTxt.gameObject);
            CrazyRepairFontAndTextPresets.AttachCartoonEffect(capTxt, CartoonText3DEffect.ThemePreset.Yellow, yellowMat);

            // End Card (dimmed backdrop + Logo + Coming Soon)
            GameObject endGo = new GameObject("EndCard", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            endGo.transform.SetParent(uiGo.transform, false);
            endGo.GetComponent<Image>().color = new Color(0.08f, 0.05f, 0.13f, 0.92f);
            StretchFull(endGo);
            CanvasGroup endGroup = endGo.GetComponent<CanvasGroup>();
            endGroup.alpha = 0f;

            GameObject logoGo = new GameObject("LogoGroup", typeof(RectTransform), typeof(CanvasGroup));
            logoGo.transform.SetParent(endGo.transform, false);
            SetAnchors(logoGo.GetComponent<RectTransform>(), new Vector2(0.06f, 0.46f), new Vector2(0.94f, 0.72f));
            CanvasGroup logoGroup = logoGo.GetComponent<CanvasGroup>();
            TextMeshProUGUI titleTxt = CreateTMP("ScrubNFixLogo", logoGo.transform, displayFont, "ScrubNFix", 104f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            StretchFull(titleTxt.gameObject);
            CrazyRepairFontAndTextPresets.AttachCartoonEffect(titleTxt, CartoonText3DEffect.ThemePreset.Yellow, yellowMat);

            GameObject soonGo = new GameObject("ComingSoonGroup", typeof(RectTransform), typeof(CanvasGroup));
            soonGo.transform.SetParent(endGo.transform, false);
            SetAnchors(soonGo.GetComponent<RectTransform>(), new Vector2(0.14f, 0.28f), new Vector2(0.86f, 0.40f));
            CanvasGroup soonGroup = soonGo.GetComponent<CanvasGroup>();
            Image soonBg = soonGo.AddComponent<Image>();
            soonBg.sprite = LoadSprite("Assets/Art/UI/Mode_Card_Green_HD.png");
            soonBg.type = Image.Type.Sliced;
            TextMeshProUGUI soonTxt = CreateTMP("ComingSoonText", soonGo.transform, displayFont, "COMING SOON", 56f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            StretchFull(soonTxt.gameObject);
            CrazyRepairFontAndTextPresets.AttachCartoonEffect(soonTxt, CartoonText3DEffect.ThemePreset.Green, greenMat);

            // Fade overlay
            GameObject fadeGo = new GameObject("FadeOverlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            fadeGo.transform.SetParent(uiGo.transform, false);
            fadeGo.GetComponent<Image>().color = Color.black;
            StretchFull(fadeGo);
            CanvasGroup fadeGroup = fadeGo.GetComponent<CanvasGroup>();
            fadeGroup.alpha = 0f;

            // 7. GameManager + TeaserDirector
            GameObject directorGo = new GameObject("TeaserDirector", typeof(GameManager), typeof(TeaserDirector));
            TeaserDirector director = directorGo.GetComponent<TeaserDirector>();
            SerializedObject dirSo = new SerializedObject(director);
            dirSo.FindProperty("mainCamera").objectReferenceValue = cam;
            dirSo.FindProperty("deviceStage").objectReferenceValue = deviceStage.transform;
            dirSo.FindProperty("matPlacement").objectReferenceValue = matMgr;
            dirSo.FindProperty("repairController").objectReferenceValue = repairCtrl;
            dirSo.FindProperty("screwdriverInstance").objectReferenceValue = screwdriverInst;
            dirSo.FindProperty("spongeInstance").objectReferenceValue = spongeInst;
            dirSo.FindProperty("keyLight").objectReferenceValue = keyLight;
            dirSo.FindProperty("rimLight").objectReferenceValue = rimLight;
            dirSo.FindProperty("endCardGroup").objectReferenceValue = endGroup;
            dirSo.FindProperty("endCardLogoGroup").objectReferenceValue = logoGroup;
            dirSo.FindProperty("comingSoonGroup").objectReferenceValue = soonGroup;
            dirSo.FindProperty("fadeOverlayGroup").objectReferenceValue = fadeGroup;
            dirSo.FindProperty("phaseCaptionText").objectReferenceValue = capTxt;
            dirSo.FindProperty("phaseCaptionGroup").objectReferenceValue = capGroup;
            dirSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, TeaserScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[TeaserRecorder] Built and saved " + TeaserScenePath);
        }

        [MenuItem("Crazy Repair/Teaser/Record Teaser MP4 (9:16)")]
        public static void RecordTeaserInteractive()
        {
            StartRecordingSession(batchMode: false);
        }

        public static void RecordTeaserBatch()
        {
            StartRecordingSession(batchMode: true);
        }

        public static void CaptureScrewGuidancePreview()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/ReassembleScene.unity", OpenSceneMode.Single);
            PlayerPrefs.DeleteKey("ScrubNFix_ScrewHintShown");
            PlayerPrefs.Save();

            SessionState.SetBool("CrazyRepair_PreviewPending", true);
            SessionState.SetFloat("CrazyRepair_PreviewStart", (float)EditorApplication.timeSinceStartup);
            EditorApplication.isPlaying = true;
        }

        public static void CaptureClockScenePreview()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/ClockGameScene.unity", OpenSceneMode.Single);
            SessionState.SetBool("CrazyRepair_PreviewPending", true);
            SessionState.SetFloat("CrazyRepair_PreviewStart", (float)EditorApplication.timeSinceStartup);
            EditorApplication.isPlaying = true;
        }

        private static bool previewCaptured;
        private static double previewRecordStart;
        private static RecorderController previewRecorder;
        private static void MonitorPreviewCaptureTick()
        {
            if (!SessionState.GetBool("CrazyRepair_PreviewPending", false)) return;
            if (!EditorApplication.isPlaying) return;

            if (previewRecorder == null)
            {
                var dir = Object.FindFirstObjectByType<RepairScreenController>();
                var sd = Object.FindFirstObjectByType<ScrewdriverController>();
                Debug.Log($"[PreviewDiag] RepairScreen={dir != null}, ScrewdriverCtrl={sd != null}, Bubble={Object.FindFirstObjectByType<SpeechBubbleHintUI>() != null}");
                var ctrlSettings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
                var mov = ScriptableObject.CreateInstance<MovieRecorderSettings>();
                mov.name = "GuidancePreview";
                mov.Enabled = true;
                mov.EncoderSettings = new CoreEncoderSettings { Codec = CoreEncoderSettings.OutputCodec.MP4, EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High };
                mov.CaptureAudio = false;
                mov.ImageInputSettings = new GameViewInputSettings { OutputWidth = 1080, OutputHeight = 1920 };
                mov.OutputFile = "Teaser/Preview/guidance_clip";
                ctrlSettings.AddRecorderSettings(mov);
                ctrlSettings.SetRecordModeToManual();
                ctrlSettings.FrameRate = 30f;
                previewRecorder = new RecorderController(ctrlSettings);
                previewRecorder.PrepareRecording();
                previewRecorder.StartRecording();
                previewRecordStart = EditorApplication.timeSinceStartup;
                previewCaptured = true;
            }
            else if (previewCaptured && (EditorApplication.timeSinceStartup - previewRecordStart) > 2.5)
            {
                SessionState.SetBool("CrazyRepair_PreviewPending", false);
                EditorApplication.update -= MonitorPreviewCaptureTick;
                if (previewRecorder != null && previewRecorder.IsRecording()) previewRecorder.StopRecording();
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += () => EditorApplication.Exit(0);
            }
        }

        private static void StartRecordingSession(bool batchMode)
        {
            BuildTeaserScene();
            EditorSceneManager.OpenScene(TeaserScenePath, OpenSceneMode.Single);

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            Directory.CreateDirectory(Path.Combine(projectRoot, "Teaser", "Raw"));
            Directory.CreateDirectory(Path.Combine(projectRoot, "Teaser", "Export"));

            SessionState.SetBool(SessionPendingKey, true);
            SessionState.SetBool(SessionBatchKey, batchMode);
            SessionState.SetFloat(SessionStartKey, (float)EditorApplication.timeSinceStartup);
            startedInPlayMode = false;

            EditorApplication.isPlaying = true;
            Debug.Log("[TeaserRecorder] Entering Play Mode for 1080x1920 MP4 recording...");
        }

        private static void MonitorRecordingTick()
        {
            if (!SessionState.GetBool(SessionPendingKey, false)) return;

            if (EditorApplication.isPlaying && !startedInPlayMode)
            {
                startedInPlayMode = true;

                activeControllerSettings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
                MovieRecorderSettings movieSettings = ScriptableObject.CreateInstance<MovieRecorderSettings>();
                movieSettings.name = "CrazyRepairTeaser9x16";
                movieSettings.Enabled = true;
                movieSettings.EncoderSettings = new CoreEncoderSettings
                {
                    Codec = CoreEncoderSettings.OutputCodec.MP4,
                    EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High
                };
                movieSettings.CaptureAudio = true;
                movieSettings.ImageInputSettings = new GameViewInputSettings
                {
                    OutputWidth = 1080,
                    OutputHeight = 1920
                };
                movieSettings.OutputFile = RawOutputFileNoExt;

                activeControllerSettings.AddRecorderSettings(movieSettings);
                activeControllerSettings.SetRecordModeToManual();
                activeControllerSettings.FrameRate = 30f;
                activeControllerSettings.FrameRatePlayback = FrameRatePlayback.Constant;

                activeRecorder = new RecorderController(activeControllerSettings);
                activeRecorder.PrepareRecording();
                activeRecorder.StartRecording();
                Debug.Log("[TeaserRecorder] Unity Recorder started in Play Mode.");
                return;
            }

            if (EditorApplication.isPlaying && startedInPlayMode)
            {
                TeaserDirector dir = Object.FindFirstObjectByType<TeaserDirector>();
                float startTime = SessionState.GetFloat(SessionStartKey, 0f);
                bool timedOut = (EditorApplication.timeSinceStartup - startTime) > 75.0;
                if ((dir != null && dir.IsFinished) || timedOut)
                {
                    FinishRecordingSession();
                }
            }
        }

        private static void FinishRecordingSession()
        {
            bool batch = SessionState.GetBool(SessionBatchKey, false);
            SessionState.SetBool(SessionPendingKey, false);
            SessionState.SetBool(SessionBatchKey, false);

            if (activeRecorder != null && activeRecorder.IsRecording())
            {
                activeRecorder.StopRecording();
                Debug.Log("[TeaserRecorder] Unity Recorder stopped.");
            }

            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
            }

            EditorApplication.delayCall += () =>
            {
                Debug.Log("[TeaserRecorder] Recording session complete.");
                if (batch)
                {
                    EditorApplication.Exit(0);
                }
            };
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

        private static TextMeshProUGUI CreateTMP(string name, Transform parent, TMP_FontAsset font, string text, float size, Color color, TextAlignmentOptions align, FontStyles style)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.fontStyle = style;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void SetAnchors(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void StretchFull(GameObject go)
        {
            SetAnchors(go.GetComponent<RectTransform>(), Vector2.zero, Vector2.one);
        }
    }
}
