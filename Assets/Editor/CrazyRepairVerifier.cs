using CrazyRepair.Repair;
using CrazyRepair.UI;
using CrazyRepair.Workshop;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrazyRepair.Editor
{
    /// <summary>
    /// Verifies WorkshopScene.unity for missing references, Animator Controllers, and CanvasScaler settings.
    /// </summary>
    public static class CrazyRepairVerifier
    {
        private const string ScenePath = "Assets/Scenes/WorkshopScene.unity";

        [MenuItem("Crazy Repair/Verify Workshop Scene")]
        public static void VerifyWorkshopScene()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                Debug.LogError("[CrazyRepair Verify] Failed to open " + ScenePath);
                return;
            }

            int errors = 0;

            CanvasScaler scaler = Object.FindAnyObjectByType<CanvasScaler>();
            if (scaler == null)
            {
                Debug.LogError("[CrazyRepair Verify] Missing CanvasScaler!");
                errors++;
            }
            else
            {
                Debug.Log($"[CrazyRepair Verify] CanvasScaler: Mode={scaler.uiScaleMode}, RefRes={scaler.referenceResolution}, Match={scaler.screenMatchMode}, MatchWeight={scaler.matchWidthOrHeight}");
                if (scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize ||
                    scaler.referenceResolution != new Vector2(1080f, 1920f) ||
                    Mathf.Abs(scaler.matchWidthOrHeight - 0.5f) > 0.01f)
                {
                    Debug.LogError("[CrazyRepair Verify] CanvasScaler settings mismatch!");
                    errors++;
                }
            }

            Animator[] animators = Object.FindObjectsByType<Animator>(FindObjectsInactive.Include);
            foreach (Animator anim in animators)
            {
                if (anim.runtimeAnimatorController == null)
                {
                    Debug.LogError("[CrazyRepair Verify] Animator missing controller on: " + anim.name);
                    errors++;
                }
            }

            Button[] buttons = Object.FindObjectsByType<Button>(FindObjectsInactive.Include);
            foreach (Button btn in buttons)
            {
                Image img = btn.GetComponent<Image>();
                if (img == null || img.sprite == null)
                {
                    Debug.LogError("[CrazyRepair Verify] Button missing Image or Sprite: " + btn.name);
                    errors++;
                }

                if (btn.GetComponent<CrazyRepair.UI.UIButtonPressEffect>() == null)
                {
                    Debug.LogError("[CrazyRepair Verify] Button missing UIButtonPressEffect: " + btn.name);
                    errors++;
                }
            }

            WorkshopController controller = Object.FindAnyObjectByType<WorkshopController>();
            if (controller == null)
            {
                Debug.LogError("[CrazyRepair Verify] Missing WorkshopController!");
                errors++;
            }
            else
            {
                SerializedObject so = new SerializedObject(controller);
                string[] required =
                {
                    "screenFadeGroup", "workshopMainView", "startRepairButton", "repairPackageButton",
                    "topShopButton", "topSettingsButton",
                    "navWorkshopButton", "navAlbumButton", "navLevelsButton", "navToolsButton",
                    "navWorkshopBg", "navAlbumBg", "navLevelsBg", "navToolsBg",
                    "navWorkshopLabel", "navAlbumLabel", "navLevelsLabel", "navToolsLabel",
                    "navWorkshopIcon", "navAlbumIcon", "navLevelsIcon", "navToolsIcon",
                    "navTabActiveSprite", "navTabInactiveSprite",
                    "navWorkshopActiveIcon", "navWorkshopInactiveIcon",
                    "navAlbumActiveIcon", "navAlbumInactiveIcon",
                    "navLevelsActiveIcon", "navLevelsInactiveIcon",
                    "navToolsActiveIcon", "navToolsInactiveIcon",
                    "customerImage", "customerAnimator", "parcelAnimator", "customerIdleSprite", "customerHappySprite",
                    "dialogueText", "parcelHintBanner", "parcelHintText",
                    "albumSubscreen", "albumCloseButton", "albumStatusText",
                    "shopSubscreen", "shopCloseButton", "shopStatusText",
                    "levelsSubscreen", "levelsCloseButton", "levelsRibbonText", "levelsStatusText",
                    "levelsDetailTitle", "levelsDetailDesc", "levelsRewardText", "levelsRewardEffect", "levelsDetailIcon", "levelsPlayButton",
                    "toolsSubscreen", "toolsCloseButton", "toolsStatusText",
                    "settingsPopup", "settingsCloseButton",
                    "soundToggleButton", "soundToggleImage", "soundStatusText",
                    "vibrationToggleButton", "vibrationToggleImage", "vibrationStatusText",
                    "loopModeToggleButton", "loopModeToggleImage", "loopModeStatusText", "loopModeDescText",
                    "resetProgressButton", "returnHomeButton", "settingsFeedbackText",
                    "toggleOnSprite", "toggleOffSprite",
                    "transitionPopup", "transitionCloseButton", "transitionMessageText"
                };

                foreach (string field in required)
                {
                    SerializedProperty prop = so.FindProperty(field);
                    if (prop == null || prop.objectReferenceValue == null)
                    {
                        Debug.LogError("[CrazyRepair Verify] Missing WorkshopController reference: " + field);
                        errors++;
                    }
                }
            }

            errors += VerifyTransitionRoot("WorkshopTransitionRoot", "CrazyRepair Verify");
            errors += VerifyCartoonTextInOpenScene("CrazyRepair Verify");

            Debug.Log($"[CrazyRepair Verify] Finished with {errors} error(s). Animators: {animators.Length}, Buttons: {buttons.Length}.");
        }

        [MenuItem("Crazy Repair/Verify Home Scene")]
        public static void VerifyHomeScene()
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/HomeScene.unity", OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                Debug.LogError("[CrazyRepair VerifyHome] Failed to open Assets/Scenes/HomeScene.unity");
                return;
            }

            int errors = 0;
            CanvasScaler scaler = Object.FindAnyObjectByType<CanvasScaler>();
            if (scaler == null || scaler.referenceResolution != new Vector2(1080f, 1920f))
            {
                Debug.LogError("[CrazyRepair VerifyHome] CanvasScaler mismatch!");
                errors++;
            }

            Button[] buttons = Object.FindObjectsByType<Button>(FindObjectsInactive.Include);
            foreach (Button btn in buttons)
            {
                Image img = btn.GetComponent<Image>();
                if (img == null || img.sprite == null)
                {
                    Debug.LogError("[CrazyRepair VerifyHome] Button missing sprite: " + btn.name);
                    errors++;
                }
                if (btn.GetComponent<CrazyRepair.UI.UIButtonPressEffect>() == null)
                {
                    Debug.LogError("[CrazyRepair VerifyHome] Button missing UIButtonPressEffect: " + btn.name);
                    errors++;
                }
            }

            // Check exact equal dimensions of the 3 mode buttons
            string[] modeNames = { "LevelModeButton", "EndlessModeButton", "SettingsCardButton" };
            RectTransform firstModeRt = GameObject.Find(modeNames[0])?.GetComponent<RectTransform>();
            foreach (string mName in modeNames)
            {
                RectTransform rt = GameObject.Find(mName)?.GetComponent<RectTransform>();
                if (rt == null)
                {
                    Debug.LogError("[CrazyRepair VerifyHome] Missing mode button: " + mName);
                    errors++;
                }
                else if (firstModeRt != null &&
                         (Vector2.Distance(rt.anchorMax - rt.anchorMin, firstModeRt.anchorMax - firstModeRt.anchorMin) > 0.001f))
                {
                    Debug.LogError("[CrazyRepair VerifyHome] Button size mismatch on: " + mName);
                    errors++;
                }
            }

            errors += VerifyTransitionRoot("HomeTransitionRoot", "CrazyRepair VerifyHome");

            Animator[] animators = Object.FindObjectsByType<Animator>(FindObjectsInactive.Include);
            errors += VerifyCartoonTextInOpenScene("CrazyRepair VerifyHome");
            Debug.Log($"[CrazyRepair VerifyHome] Finished with {errors} error(s). Animators: {animators.Length}, Buttons: {buttons.Length}.");
        }

        private static int VerifyCartoonTextInOpenScene(string tag)
        {
            int errors = 0;
            CartoonText3DEffect[] effects = Object.FindObjectsByType<CartoonText3DEffect>(FindObjectsInactive.Include);
            if (effects.Length == 0)
            {
                Debug.LogError($"[{tag}] Zero CartoonText3DEffect components found in scene!");
                return 1;
            }

            foreach (CartoonText3DEffect fx in effects)
            {
                TMP_Text tmp = fx.GetComponent<TMP_Text>();
                if (tmp == null || tmp.font == null || tmp.fontSharedMaterial == null)
                {
                    Debug.LogError($"[{tag}] Incomplete TMP setup on CartoonText3DEffect: {fx.name}");
                    errors++;
                    continue;
                }
                if (tmp.font.atlasPadding < 22 || tmp.font.atlasWidth < 2048)
                {
                    Debug.LogError($"[{tag}] Font '{tmp.font.name}' lacks high-padding 2048px atlas (padding={tmp.font.atlasPadding}, width={tmp.font.atlasWidth}) on {fx.name}");
                    errors++;
                }
                if (tmp.fontSharedMaterial.shader == null || tmp.fontSharedMaterial.shader.name != "CrazyRepair/TMP Cartoon 3D")
                {
                    Debug.LogError($"[{tag}] Material '{tmp.fontSharedMaterial.name}' on '{fx.name}' uses shader '{tmp.fontSharedMaterial.shader?.name}' instead of CrazyRepair/TMP Cartoon 3D!");
                    errors++;
                }
            }

            TMP_FontAsset lilita = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(CrazyRepairFontAndTextPresets.LilitaSdfPath);
            if (lilita == null || lilita.characterTable == null || lilita.characterTable.Count < 60)
            {
                Debug.LogError($"[{tag}] LilitaOne SDF font asset is missing or unpopulated!");
                errors++;
            }

            Debug.Log($"[{tag}] Verified {effects.Length} CartoonText3DEffect heading(s) cleanly.");
            return errors;
        }

        private static int VerifyTransitionRoot(string expectedName, string tag)
        {
            CrazyRepair.Managers.SceneTransitionRoot root = Object.FindAnyObjectByType<CrazyRepair.Managers.SceneTransitionRoot>();
            if (root == null || root.name != expectedName)
            {
                Debug.LogError($"[{tag}] Missing or misnamed SceneTransitionRoot '{expectedName}'!");
                return 1;
            }
            if (root.UiRoot == null || root.UiCanvasGroup == null)
            {
                Debug.LogError($"[{tag}] SceneTransitionRoot '{expectedName}' has missing UiRoot or UiCanvasGroup!");
                return 1;
            }
            return 0;
        }

        [MenuItem("Crazy Repair/Build And Verify All")]
        public static void BuildAndVerifyAll()
        {
            CrazyRepairProjectSetup.BuildAll();
            CrazyRepairReassembleBuilder.BuildReassembleScene();
            CrazyRepairHomeBuilder.BuildHomeScene();
            VerifyWorkshopScene();
            VerifyReassembleScene();
            VerifyHomeScene();
            RenderHomeAndWorkshopPreviews();
        }

        [MenuItem("Crazy Repair/Verify Reassemble Scene")]
        public static void VerifyReassembleScene()
        {
            Scene scene = EditorSceneManager.OpenScene(CrazyRepairReassembleBuilder.ReassembleScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                Debug.LogError("[CrazyRepair VerifyReassemble] Failed to open ReassembleScene.unity");
                return;
            }

            int errors = 0;
            CanvasScaler scaler = Object.FindAnyObjectByType<CanvasScaler>();
            if (scaler == null || scaler.referenceResolution != new Vector2(1080f, 1920f))
            {
                Debug.LogError("[CrazyRepair VerifyReassemble] CanvasScaler mismatch!");
                errors++;
            }

            Button[] buttons = Object.FindObjectsByType<Button>(FindObjectsInactive.Include);
            foreach (Button btn in buttons)
            {
                Image img = btn.GetComponent<Image>();
                if (img == null || img.sprite == null)
                {
                    Debug.LogError("[CrazyRepair VerifyReassemble] Button missing sprite: " + btn.name);
                    errors++;
                }
                if (btn.GetComponent<UIButtonPressEffect>() == null)
                {
                    Debug.LogError("[CrazyRepair VerifyReassemble] Button missing UIButtonPressEffect: " + btn.name);
                    errors++;
                }
            }

            RepairScreenController rc = Object.FindAnyObjectByType<RepairScreenController>();
            if (rc == null)
            {
                Debug.LogError("[CrazyRepair VerifyReassemble] Missing RepairScreenController!");
                errors++;
            }
            else
            {
                SerializedObject so = new SerializedObject(rc);
                string[] required =
                {
                    "backButton", "settingsButton", "levelTitleText", "statusHintText",
                    "tabActiveSprite", "tabInactiveSprite", "settingsPopup", "settingsCard", "settingsCloseButton",
                    "soundToggleButton", "vibrationToggleButton", "backToWorkshopButton", "returnHomeButton",
                    "toggleOnSprite", "toggleOffSprite",
                    "repairCompletePopup", "repairCompleteCard", "repairCompleteCloseButton", "confettiBurst",
                    "model3DStage"
                };
                foreach (string field in required)
                {
                    SerializedProperty prop = so.FindProperty(field);
                    if (prop == null || prop.objectReferenceValue == null)
                    {
                        Debug.LogError("[CrazyRepair VerifyReassemble] Missing reference: " + field);
                        errors++;
                    }
                }

                SerializedProperty toolPrefabsProp = so.FindProperty("toolPrefabs");
                if (toolPrefabsProp == null || toolPrefabsProp.arraySize != 4)
                {
                    Debug.LogError("[CrazyRepair VerifyReassemble] toolPrefabs array must have 4 entries!");
                    errors++;
                }
                else
                {
                    for (int i = 0; i < 4; i++)
                    {
                        if (toolPrefabsProp.GetArrayElementAtIndex(i).objectReferenceValue == null)
                        {
                            Debug.LogError($"[CrazyRepair VerifyReassemble] Missing toolPrefabs[{i}]!");
                            errors++;
                        }
                    }
                }
            }

            errors += VerifyTransitionRoot("ReassembleTransitionRoot", "CrazyRepair VerifyReassemble");

            errors += VerifyCartoonTextInOpenScene("CrazyRepair VerifyReassemble");
            Debug.Log($"[CrazyRepair VerifyReassemble] Finished with {errors} error(s). Buttons: {buttons.Length}.");
        }

        public static void RenderHomeAndWorkshopPreviews()
        {
            string outDir = @"C:\Users\ASUS\.gemini\antigravity\brain\cea1ac61-a63f-4cc7-b537-63622096d960\scratch\previews";
            System.IO.Directory.CreateDirectory(outDir);

            CaptureScene("Assets/Scenes/HomeScene.unity", outDir + @"\Home_1080x1920.png", 1080, 1920, null);
            CaptureScene("Assets/Scenes/HomeScene.unity", outDir + @"\Home_720x1280.png", 720, 1280, null);
            CaptureScene("Assets/Scenes/HomeScene.unity", outDir + @"\Home_1440x2960.png", 1440, 2960, null);
            CaptureScene("Assets/Scenes/WorkshopScene.unity", outDir + @"\Workshop_1080x1920.png", 1080, 1920, null);
            CaptureScene("Assets/Scenes/WorkshopScene.unity", outDir + @"\Workshop_Levels_1080x1920.png", 1080, 1920, () =>
            {
                GameObject mainView = GameObject.Find("WorkshopMainView");
                if (mainView != null) mainView.SetActive(false);
                Transform subCont = GameObject.Find("SubscreenContainer")?.transform;
                if (subCont != null)
                {
                    Transform lvls = subCont.Find("LevelsSubscreen");
                    if (lvls != null) lvls.gameObject.SetActive(true);
                }
            });
            CaptureScene(CrazyRepairReassembleBuilder.ReassembleScenePath, outDir + @"\Reassemble_1080x1920.png", 1080, 1920, null);
            CaptureScene(CrazyRepairReassembleBuilder.ReassembleScenePath, outDir + @"\Reassemble_LevelComplete_1080x1920.png", 1080, 1920, () =>
            {
                GameObject deviceStage = GameObject.Find("Device3DStage");
                if (deviceStage != null) deviceStage.SetActive(false);
                foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include))
                {
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = Camera.main;
                    c.planeDistance = 0.20f;
                }
                foreach (RectTransform rt in Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include))
                {
                    if (rt.name == "RepairCompletePopup")
                    {
                        rt.gameObject.SetActive(true);
                        var cg = rt.GetComponent<CanvasGroup>();
                        if (cg != null) cg.alpha = 1f;
                    }
                }
            });
            EditorSceneManager.OpenScene("Assets/Scenes/HomeScene.unity", OpenSceneMode.Single);
        }

        private static void CaptureScene(string scenePath, string outPath, int w, int h, System.Action beforeCapture)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            if (string.IsNullOrEmpty(outPath) || w <= 0 || h <= 0) return;

            beforeCapture?.Invoke();

            Canvas canvas = Object.FindAnyObjectByType<Canvas>();
            Camera cam = Camera.main ?? Object.FindAnyObjectByType<Camera>();
            if (canvas == null || cam == null)
            {
                Debug.LogWarning("[CrazyRepair Preview] Missing Canvas or Camera in " + scenePath);
                return;
            }

            foreach (CartoonText3DEffect fx in Object.FindObjectsByType<CartoonText3DEffect>(FindObjectsInactive.Include))
            {
                TMP_Text t = fx.GetComponent<TMP_Text>();
                if (t == null || t.fontSharedMaterial == null) continue;
                string mName = t.fontSharedMaterial.name;
                CartoonText3DEffect.ThemePreset preset = mName.Contains("Yellow")
                    ? CartoonText3DEffect.ThemePreset.Yellow
                    : mName.Contains("Green")
                        ? CartoonText3DEffect.ThemePreset.Green
                        : mName.Contains("Orange")
                            ? CartoonText3DEffect.ThemePreset.Orange
                            : CartoonText3DEffect.ThemePreset.White;
                fx.Configure(preset, t.fontSharedMaterial);
            }

            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 10f;

            Canvas.ForceUpdateCanvases();
            foreach (TMP_Text tmp in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude))
            {
                tmp.ForceMeshUpdate(true);
            }
            Canvas.ForceUpdateCanvases();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            cam.Render();

            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            System.IO.File.WriteAllBytes(outPath, tex.EncodeToPNG());
            Debug.Log("[CrazyRepair Preview] Saved " + outPath);

            RenderTexture.active = prev;
            cam.targetTexture = null;
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
        }
    }
}
