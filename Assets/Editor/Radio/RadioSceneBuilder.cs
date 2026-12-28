using CrazyRepair.Clock;
using CrazyRepair.Radio;
using CrazyRepair.Repair;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrazyRepair.Editor.Radio
{
    /// <summary>
    /// Builds Assets/Scenes/RadioGameScene.unity (Level 3: Retro Radio) cloned from ClockGameScene's
    /// proven workbench layout, adding the Radio-only Option C Hybrid tool-clipping fix:
    /// 1) Dedicated WorkshopTools URP Overlay camera (clears Depth only -> zero half-inside clipping!)
    /// 2) RadioToolClearance bounds hover above Radio and all detached Radio parts.
    /// Leaves Brick Game (ReassembleScene) and Alarm Clock (ClockGameScene) completely untouched.
    /// </summary>
    public static class RadioSceneBuilder
    {
        private const string SourceClockScenePath = "Assets/Scenes/ClockGameScene.unity";
        private const string TargetRadioScenePath = "Assets/Scenes/RadioGameScene.unity";
        private const string BrokenRadioGlbPath = "Assets/Models/Radio/radio_broken.glb";
        private const string CorrectRadioGlbPath = "Assets/Models/Radio/radio_correct.glb";
        private const string BrokenPrefabPath = "Assets/Prefabs/Devices/Radio_Broken_Prefab.prefab";
        private const string CorrectPrefabPath = "Assets/Prefabs/Devices/Radio_Correct_Prefab.prefab";
        private const string ToolsLayerName = "WorkshopTools";

        [MenuItem("Crazy Repair/Scenes/Build Radio Level 3 Scene")]
        public static void BuildRadioScene()
        {
            AssetDatabase.Refresh();

            GameObject brokenModel = AssetDatabase.LoadAssetAtPath<GameObject>(BrokenRadioGlbPath);
            GameObject correctModel = AssetDatabase.LoadAssetAtPath<GameObject>(CorrectRadioGlbPath);
            if (brokenModel == null || correctModel == null)
            {
                Debug.LogError("[RadioSceneBuilder] Radio GLBs not imported yet. Focus Unity Editor first so glTFast imports Assets/Models/Radio/*.glb.");
                return;
            }

            // Ensure prefab folder & save reference prefabs
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Devices"))
                AssetDatabase.CreateFolder("Assets/Prefabs", "Devices");

            GameObject brokenPrefab = SavePrefabCopy(brokenModel, BrokenPrefabPath);
            GameObject correctPrefab = SavePrefabCopy(correctModel, CorrectPrefabPath);

            // Copy Clock scene cleanly to RadioGameScene (overwrites old RadioGameScene only if user approves rebuild)
            if (AssetDatabase.LoadAssetAtPath<Object>(TargetRadioScenePath) != null)
                AssetDatabase.DeleteAsset(TargetRadioScenePath);

            if (!AssetDatabase.CopyAsset(SourceClockScenePath, TargetRadioScenePath))
            {
                Debug.LogError($"[RadioSceneBuilder] Failed to copy {SourceClockScenePath} to {TargetRadioScenePath}");
                return;
            }
            AssetDatabase.Refresh();

            Scene scene = EditorSceneManager.OpenScene(TargetRadioScenePath, OpenSceneMode.Single);

            // 1. Remove Clock device root
            ClockController oldClock = Object.FindFirstObjectByType<ClockController>(FindObjectsInactive.Include);
            if (oldClock != null) Object.DestroyImmediate(oldClock.gameObject);

            // 2. Remove Clock-specific manager components & attach Radio components
            ClockGameStateMachine oldSm = Object.FindFirstObjectByType<ClockGameStateMachine>(FindObjectsInactive.Include);
            GameObject managerGo = oldSm != null ? oldSm.gameObject : new GameObject("RadioGameManager");
            managerGo.name = "RadioGameManager";
            if (oldSm != null) Object.DestroyImmediate(oldSm);

            var oldGear = managerGo.GetComponent<GearTrain>();
            if (oldGear != null) Object.DestroyImmediate(oldGear);
            var oldKnob = managerGo.GetComponent<KnobController>();
            if (oldKnob != null) Object.DestroyImmediate(oldKnob);
            var oldDragger = managerGo.GetComponent<PartDragger>();
            if (oldDragger != null) Object.DestroyImmediate(oldDragger);

            // 3. Instantiate Radio_Broken_Prefab centered upright on the blue repair mat
            GameObject radioGo = (GameObject)PrefabUtility.InstantiatePrefab(brokenPrefab);
            radioGo.name = "Radio_Root";
            // Medium scale so full cabinet and bent antenna sit comfortably inside the blue mat
            radioGo.transform.position = new Vector3(0f, 0.045f, -0.095f);
            radioGo.transform.localScale = Vector3.one * 0.78f;
            radioGo.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);

            RadioController radioCtrl = radioGo.GetComponent<RadioController>();
            if (radioCtrl == null) radioCtrl = radioGo.AddComponent<RadioController>();
            radioCtrl.CorrectReferencePrefab = correctPrefab;
            radioCtrl.CacheAllNodes();
            if (radioCtrl.ValidateRequiredNodes(out var missing) > 0)
                Debug.LogWarning("[RadioSceneBuilder] Missing Radio nodes: " + string.Join(", ", missing));
            else
                Debug.Log("[RadioSceneBuilder] All required Radio GLB nodes resolved cleanly!");

            RadioGlowController glowCtrl = radioGo.GetComponent<RadioGlowController>();
            if (glowCtrl == null) glowCtrl = radioGo.AddComponent<RadioGlowController>();
            RadioFaultInteractor faultCtrl = managerGo.GetComponent<RadioFaultInteractor>();
            if (faultCtrl == null) faultCtrl = managerGo.AddComponent<RadioFaultInteractor>();

            // 4. Configure Radio-only Option C Hybrid Tool-Clipping Fix: WorkshopTools URP Overlay Camera
            int toolsLayer = LayerMask.NameToLayer(ToolsLayerName);
            Camera mainCam = Camera.main;
            if (toolsLayer >= 0 && mainCam != null)
            {
                mainCam.cullingMask &= ~(1 << toolsLayer);
                var baseData = mainCam.GetUniversalAdditionalCameraData();
                if (baseData != null)
                {
                    baseData.renderType = CameraRenderType.Base;

                    // Create or reuse ToolOverlayCamera child
                    Transform existingOverlay = mainCam.transform.Find("RadioToolOverlayCamera");
                    GameObject overlayGo = existingOverlay != null ? existingOverlay.gameObject : new GameObject("RadioToolOverlayCamera");
                    overlayGo.transform.SetParent(mainCam.transform, false);
                    overlayGo.transform.localPosition = Vector3.zero;
                    overlayGo.transform.localRotation = Quaternion.identity;

                    Camera overlayCam = overlayGo.GetComponent<Camera>();
                    if (overlayCam == null) overlayCam = overlayGo.AddComponent<Camera>();
                    overlayCam.fieldOfView = mainCam.fieldOfView;
                    overlayCam.nearClipPlane = mainCam.nearClipPlane;
                    overlayCam.farClipPlane = mainCam.farClipPlane;
                    overlayCam.cullingMask = 1 << toolsLayer;
                    overlayCam.clearFlags = CameraClearFlags.Depth;

                    var overlayData = overlayCam.GetUniversalAdditionalCameraData();
                    if (overlayData != null)
                        overlayData.renderType = CameraRenderType.Overlay;

                    if (!baseData.cameraStack.Contains(overlayCam))
                        baseData.cameraStack.Add(overlayCam);
                }
            }
            else if (toolsLayer < 0)
            {
                Debug.LogWarning("[RadioSceneBuilder] Layer 'WorkshopTools' not found in TagManager.");
            }

            // 5. Wire Tools, RadioToolClearance & WorkshopTools layer
            PartMover partMover = Object.FindFirstObjectByType<PartMover>(FindObjectsInactive.Include);
            if (partMover == null) partMover = managerGo.AddComponent<PartMover>();
            HandInputController handInput = Object.FindFirstObjectByType<HandInputController>(FindObjectsInactive.Include);
            if (handInput == null) handInput = managerGo.AddComponent<HandInputController>();
            InspectHints inspectHints = Object.FindFirstObjectByType<InspectHints>(FindObjectsInactive.Include);
            if (inspectHints == null) inspectHints = managerGo.AddComponent<InspectHints>();

            ScrewdriverTool sdTool = Object.FindFirstObjectByType<ScrewdriverTool>(FindObjectsInactive.Include);
            SpongeTool spTool = Object.FindFirstObjectByType<SpongeTool>(FindObjectsInactive.Include);
            RadioToolClearance sdClearance = null;
            RadioToolClearance spClearance = null;

            if (sdTool != null)
            {
                if (toolsLayer >= 0) SetLayerRecursive(sdTool.gameObject, toolsLayer);
                sdClearance = sdTool.GetComponent<RadioToolClearance>();
                if (sdClearance == null) sdClearance = sdTool.gameObject.AddComponent<RadioToolClearance>();
                sdClearance.Configure(radioGo.transform, true);
            }
            if (spTool != null)
            {
                if (toolsLayer >= 0) SetLayerRecursive(spTool.gameObject, toolsLayer);
                spClearance = spTool.GetComponent<RadioToolClearance>();
                if (spClearance == null) spClearance = spTool.gameObject.AddComponent<RadioToolClearance>();
                spClearance.Configure(radioGo.transform, false);
            }

            SerializedObject handSo = new SerializedObject(handInput);
            SerializedProperty clockProp = handSo.FindProperty("clockRoot");
            if (clockProp != null) clockProp.objectReferenceValue = radioGo.transform;
            handSo.ApplyModifiedPropertiesWithoutUndo();

            WorkshopToolStageRotator toolRotator = Object.FindFirstObjectByType<WorkshopToolStageRotator>(FindObjectsInactive.Include);
            if (toolRotator != null)
            {
                SerializedObject rotSo = new SerializedObject(toolRotator);
                SerializedProperty devProp = rotSo.FindProperty("deviceStage");
                if (devProp != null) devProp.objectReferenceValue = radioGo.transform;
                rotSo.ApplyModifiedPropertiesWithoutUndo();
            }

            ScrewdriverTipSensor tipSensor = Object.FindFirstObjectByType<ScrewdriverTipSensor>(FindObjectsInactive.Include);
            if (tipSensor != null)
            {
                SerializedObject tipSo = new SerializedObject(tipSensor);
                SerializedProperty devProp = tipSo.FindProperty("deviceStage");
                if (devProp != null) devProp.objectReferenceValue = radioGo.transform;
                tipSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // 6. Replace Clock UIManager with RadioUIManager preserving exact 2-tool HUD & popup references
            UIManager oldUi = Object.FindFirstObjectByType<UIManager>(FindObjectsInactive.Include);
            GameObject uiGo = oldUi != null ? oldUi.gameObject : managerGo;
            RadioUIManager radioUi = uiGo.GetComponent<RadioUIManager>();
            if (radioUi == null) radioUi = uiGo.AddComponent<RadioUIManager>();

            if (oldUi != null)
            {
                SerializedObject oldSo = new SerializedObject(oldUi);
                Button backBtn = GameObject.Find("BackButton")?.GetComponent<Button>();
                Button sdBtn = oldSo.FindProperty("screwdriverButton")?.objectReferenceValue as Button;
                Button spBtn = oldSo.FindProperty("spongeButton")?.objectReferenceValue as Button;
                Image sdBg = oldSo.FindProperty("screwdriverBg")?.objectReferenceValue as Image;
                Image spBg = oldSo.FindProperty("spongeBg")?.objectReferenceValue as Image;
                TextMeshProUGUI status = oldSo.FindProperty("statusText")?.objectReferenceValue as TextMeshProUGUI;
                Slider progress = oldSo.FindProperty("progressBar")?.objectReferenceValue as Slider;
                GameObject popup = oldSo.FindProperty("completePopup")?.objectReferenceValue as GameObject;
                TextMeshProUGUI starsLbl = oldSo.FindProperty("starsText")?.objectReferenceValue as TextMeshProUGUI;
                Button replayBtn = oldSo.FindProperty("replayButton")?.objectReferenceValue as Button;
                Button nextBtn = oldSo.FindProperty("nextLevelButton")?.objectReferenceValue as Button;
                Button homeBtn = oldSo.FindProperty("homeButton")?.objectReferenceValue as Button;

                radioUi.Configure(backBtn, sdBtn, spBtn, sdBg, spBg, status, progress, popup, starsLbl, replayBtn, homeBtn, nextBtn, sdTool, spTool, handInput);
                EditorUtility.SetDirty(radioUi);
                Object.DestroyImmediate(oldUi);
            }

            // 7. Create 4 neat top-left screw tray slots inside the blue mat
            GameObject trayRoot = new GameObject("RadioScrewTraySlots");
            Transform[] traySlots = new Transform[4];
            Vector3[] trayCoords =
            {
                new Vector3(-0.140f, 0.015f, 0.275f),
                new Vector3(-0.105f, 0.015f, 0.275f),
                new Vector3(-0.140f, 0.015f, 0.240f),
                new Vector3(-0.105f, 0.015f, 0.240f)
            };
            for (int i = 0; i < 4; i++)
            {
                var slotGo = new GameObject($"ScrewTraySlot_{i + 1}");
                slotGo.transform.SetParent(trayRoot.transform, false);
                slotGo.transform.position = trayCoords[i];
                traySlots[i] = slotGo.transform;
            }

            // 8. Wire RadioGameStateMachine
            RadioGameStateMachine sm = managerGo.GetComponent<RadioGameStateMachine>();
            if (sm == null) sm = managerGo.AddComponent<RadioGameStateMachine>();
            sm.Configure(radioCtrl, glowCtrl, faultCtrl, radioUi, handInput, partMover, inspectHints, sdTool, spTool, sdClearance, spClearance, traySlots);
            EditorUtility.SetDirty(sm);

            // 9. Update HUD title & canvas name
            Canvas hudCanvas = GameObject.Find("ClockHUDCanvas")?.GetComponent<Canvas>();
            if (hudCanvas != null) hudCanvas.gameObject.name = "RadioHUDCanvas";

            TextMeshProUGUI[] tmps = Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < tmps.Length; i++)
            {
                if (tmps[i] == null) continue;
                if (tmps[i].text.Contains("Alarm Clock"))
                    tmps[i].text = tmps[i].text.Replace("Level 2: Alarm Clock", "Level 3: Retro Radio").Replace("Twin-Bell Alarm Clock", "Retro Radio");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, TargetRadioScenePath);
            AddSceneToBuildSettingsIfMissing(TargetRadioScenePath);
            AssetDatabase.Refresh();
            Debug.Log("[RadioSceneBuilder] Successfully built Level 3 Retro Radio scene: " + TargetRadioScenePath);
        }

        private static GameObject SavePrefabCopy(GameObject sourceModel, string prefabPath)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(sourceModel);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
            Object.DestroyImmediate(instance);
            return prefab;
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
                SetLayerRecursive(t.GetChild(i).gameObject, layer);
        }

        private static void AddSceneToBuildSettingsIfMissing(string scenePath)
        {
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].path == scenePath)
                {
                    if (!list[i].enabled) { list[i].enabled = true; EditorBuildSettings.scenes = list.ToArray(); }
                    return;
                }
            }
            list.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
