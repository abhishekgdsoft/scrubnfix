using CrazyRepair.BrickGameV2;
using CrazyRepair.Clock;
using CrazyRepair.Repair;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrazyRepair.Editor
{
    /// <summary>
    /// Creates a new Brick Game scene (Assets/Scenes/BrickGameClockCloneScene.unity)
    /// cloned from ClockGameScene_V2Preview so Brick Game uses Clock's exact
    /// mechanism, two-tool toggle dock, circular screw loading, and top-row mat alignment.
    /// </summary>
    public static class BrickGameClockCloneBuilder
    {
        private const string SourceClockScenePath = "Assets/Scenes/ClockGameScene_V2Preview.unity";
        private const string LiveClockScenePath = "Assets/Scenes/ClockGameScene.unity";
        private const string TargetCloneScenePath = "Assets/Scenes/BrickGameClockCloneScene.unity";
        private const string TargetNewReassemblePath = "Assets/Scenes/NewReassemble.unity";
        private const string DirtyBrickPrefabPath = "Assets/Prefabs/Devices/BrickGame_Dirty_Prefab.prefab";
        private const string CleanBrickPrefabPath = "Assets/Prefabs/Devices/BrickGame_Clean_Prefab.prefab";

        [MenuItem("Crazy Repair/Scenes/Build Brick Game Clock-Clone Scene")]
        public static void BuildCloneScene()
        {
            BuildSceneFromClock(SourceClockScenePath, TargetCloneScenePath, "HomeScene", -1, false);
        }

        [MenuItem("Crazy Repair/Scenes/Build NewReassemble Scene (Clock-Aligned)")]
        public static void BuildNewReassembleScene()
        {
            BuildSceneFromClock(LiveClockScenePath, TargetNewReassemblePath, "ClockGameScene", 1, true);
        }

        private static void BuildSceneFromClock(
            string sourceClockPath,
            string targetScenePath,
            string nextSceneName,
            int nextLevelIndex,
            bool registerInBuildSettings)
        {
            BrickGameAndMatImporter.EnsureMatAndDevicesReady();

            if (!AssetDatabase.CopyAsset(sourceClockPath, targetScenePath))
            {
                Debug.LogError($"[BrickGameClockCloneBuilder] Failed to copy {sourceClockPath} to {targetScenePath}");
                return;
            }
            AssetDatabase.Refresh();

            Scene scene = EditorSceneManager.OpenScene(targetScenePath, OpenSceneMode.Single);

            // 1. Remove Clock device root
            ClockController oldClock = Object.FindFirstObjectByType<ClockController>(FindObjectsInactive.Include);
            if (oldClock != null)
            {
                Object.DestroyImmediate(oldClock.gameObject);
            }

            // 2. Instantiate BrickGame_Dirty_Prefab at Clock's exact V2 work center
            GameObject dirtyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DirtyBrickPrefabPath);
            GameObject cleanPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CleanBrickPrefabPath);
            if (dirtyPrefab == null)
            {
                Debug.LogError($"[BrickGameClockCloneBuilder] Missing prefab: {DirtyBrickPrefabPath}");
                return;
            }

            GameObject brickGo = (GameObject)PrefabUtility.InstantiatePrefab(dirtyPrefab);
            brickGo.name = "BrickGame_CloneRoot";
            brickGo.transform.position = new Vector3(0f, 0.045f, -0.090f);
            brickGo.transform.localScale = Vector3.one * 1.48f;
            brickGo.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);

            // 3. Clean up Clock-specific manager components & replace with BrickGameClockCloneStateMachine
            ClockGameStateMachine oldSm = Object.FindFirstObjectByType<ClockGameStateMachine>(FindObjectsInactive.Include);
            GameObject managerGo = oldSm != null ? oldSm.gameObject : new GameObject("BrickGameCloneManager");
            managerGo.name = "BrickGameCloneManager";

            if (oldSm != null) Object.DestroyImmediate(oldSm);
            var oldGear = managerGo.GetComponent<GearTrain>();
            if (oldGear != null) Object.DestroyImmediate(oldGear);
            var oldKnob = managerGo.GetComponent<KnobController>();
            if (oldKnob != null) Object.DestroyImmediate(oldKnob);
            var oldDragger = managerGo.GetComponent<PartDragger>();
            if (oldDragger != null) Object.DestroyImmediate(oldDragger);

            PartMover partMover = Object.FindFirstObjectByType<PartMover>(FindObjectsInactive.Include)
                ?? managerGo.AddComponent<PartMover>();
            HandInputController handInput = Object.FindFirstObjectByType<HandInputController>(FindObjectsInactive.Include)
                ?? managerGo.AddComponent<HandInputController>();
            InspectHints inspectHints = Object.FindFirstObjectByType<InspectHints>(FindObjectsInactive.Include)
                ?? managerGo.AddComponent<InspectHints>();
            UIManager uiManager = Object.FindFirstObjectByType<UIManager>(FindObjectsInactive.Include);
            ScrewdriverTool screwdriverTool = Object.FindFirstObjectByType<ScrewdriverTool>(FindObjectsInactive.Include);
            SpongeTool spongeTool = Object.FindFirstObjectByType<SpongeTool>(FindObjectsInactive.Include);

            // Update HandInputController target
            SerializedObject handSo = new SerializedObject(handInput);
            handSo.FindProperty("clockRoot").objectReferenceValue = brickGo.transform;
            handSo.ApplyModifiedPropertiesWithoutUndo();

            // Update WorkshopToolStageRotator & ScrewdriverTipSensor deviceStage references
            WorkshopToolStageRotator toolRotator = Object.FindFirstObjectByType<WorkshopToolStageRotator>(FindObjectsInactive.Include);
            if (toolRotator != null)
            {
                SerializedObject rotSo = new SerializedObject(toolRotator);
                rotSo.FindProperty("deviceStage").objectReferenceValue = brickGo.transform;
                rotSo.ApplyModifiedPropertiesWithoutUndo();
            }

            ScrewdriverTipSensor tipSensor = Object.FindFirstObjectByType<ScrewdriverTipSensor>(FindObjectsInactive.Include);
            if (tipSensor != null)
            {
                SerializedObject tipSo = new SerializedObject(tipSensor);
                SerializedProperty devProp = tipSo.FindProperty("deviceStage");
                if (devProp != null)
                {
                    devProp.objectReferenceValue = brickGo.transform;
                    tipSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // Find BackButton
            Button backBtn = null;
            GameObject backGo = GameObject.Find("BackButton");
            if (backGo != null) backBtn = backGo.GetComponent<Button>();

            // Configure BrickGameClockCloneStateMachine + BrickGameClonePartDragger
            BrickGameClockCloneStateMachine sm = managerGo.GetComponent<BrickGameClockCloneStateMachine>()
                ?? managerGo.AddComponent<BrickGameClockCloneStateMachine>();
            sm.Configure(brickGo.transform, cleanPrefab, partMover, handInput, screwdriverTool, spongeTool, inspectHints, uiManager, backBtn);
            EditorUtility.SetDirty(sm);

            BrickGameClonePartDragger dragger = managerGo.GetComponent<BrickGameClonePartDragger>()
                ?? managerGo.AddComponent<BrickGameClonePartDragger>();
            dragger.Configure(Camera.main, sm, brickGo.transform, handInput);
            EditorUtility.SetDirty(dragger);

            // Attach BrickGameCloneSpongeBridge onto SpongeTool
            if (spongeTool != null)
            {
                BrickGameCloneSpongeBridge bridge = spongeTool.GetComponent<BrickGameCloneSpongeBridge>()
                    ?? spongeTool.gameObject.AddComponent<BrickGameCloneSpongeBridge>();
                bridge.Configure(spongeTool, toolRotator, sm);
                EditorUtility.SetDirty(bridge);
            }

            // Configure UIManager completion navigation (Next Level -> ClockGameScene for NewReassemble)
            if (uiManager != null)
            {
                uiManager.ConfigureNavigation(nextSceneName, nextLevelIndex);
                EditorUtility.SetDirty(uiManager);
            }

            // Update HUD header text from Clock -> Brick Game
            TextMeshProUGUI[] tmps = Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < tmps.Length; i++)
            {
                if (tmps[i] == null) continue;
                if (tmps[i].text.Contains("Alarm Clock"))
                    tmps[i].text = tmps[i].text.Replace("Level 2: Alarm Clock", "Level 1: Brick Game").Replace("Twin-Bell Alarm Clock", "Brick Game");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, targetScenePath);

            if (registerInBuildSettings)
            {
                AddSceneToBuildSettingsIfMissing(targetScenePath);
            }

            AssetDatabase.Refresh();
            Debug.Log("[BrickGameClockCloneBuilder] Created Brick Game Clock-aligned scene: " + targetScenePath);
        }

        private static void AddSceneToBuildSettingsIfMissing(string scenePath)
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == scenePath)
                {
                    if (!scenes[i].enabled)
                    {
                        scenes[i].enabled = true;
                        EditorBuildSettings.scenes = scenes.ToArray();
                    }
                    return;
                }
            }
            scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
