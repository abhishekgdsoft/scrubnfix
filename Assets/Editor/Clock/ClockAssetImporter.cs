using System.Collections.Generic;
using CrazyRepair.Clock;
using UnityEditor;
using UnityEngine;

namespace CrazyRepair.Editor.Clock
{
    /// <summary>
    /// Imports the Twin-Bell Alarm Clock GLB models into Prefabs/Clock with GPU-instanced
    /// materials, colliders, and LevelData, and verifies every named node resolves cleanly.
    /// </summary>
    public static class ClockAssetImporter
    {
        public const string BrokenGlbPath = "Assets/Models/Clock/clock_broken.glb";
        public const string CorrectGlbPath = "Assets/Models/Clock/clock_correct.glb";
        public const string BrokenExplodedGlbPath = "Assets/Models/Clock/clock_broken_exploded.glb";
        public const string CorrectExplodedGlbPath = "Assets/Models/Clock/clock_correct_exploded.glb";
        public const string DirtOverlayPath = "Assets/Textures/Clock/clock_dirt_overlay_casing.png";

        public const string BrokenPrefabPath = "Assets/Prefabs/Clock/Clock_Broken.prefab";
        public const string CorrectPrefabPath = "Assets/Prefabs/Clock/Clock_Correct.prefab";
        public const string BrokenExplodedPrefabPath = "Assets/Prefabs/Clock/Clock_Broken_Exploded.prefab";
        public const string CorrectExplodedPrefabPath = "Assets/Prefabs/Clock/Clock_Correct_Exploded.prefab";
        public const string LevelDataPath = "Assets/ScriptableObjects/ClockLevelData.asset";

        [MenuItem("Crazy Repair/Clock/Import Clock Prefabs & Verify Nodes")]
        public static void ImportAndVerifyClockAssets()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            EnsureFolders();

            GameObject correctPrefab = BuildClockPrefab(CorrectGlbPath, CorrectPrefabPath, isBroken: false, correctRef: null);
            GameObject brokenPrefab = BuildClockPrefab(BrokenGlbPath, BrokenPrefabPath, isBroken: true, correctRef: correctPrefab);
            GameObject brokenExpPrefab = BuildClockPrefab(BrokenExplodedGlbPath, BrokenExplodedPrefabPath, isBroken: true, correctRef: correctPrefab);
            GameObject correctExpPrefab = BuildClockPrefab(CorrectExplodedGlbPath, CorrectExplodedPrefabPath, isBroken: false, correctRef: null);

            CreateOrUpdateLevelData(brokenPrefab, correctPrefab, brokenExpPrefab, correctExpPrefab);
            VerifyAllClockPrefabs();
            AssetDatabase.SaveAssets();
        }

        private static GameObject BuildClockPrefab(string glbPath, string prefabPath, bool isBroken, GameObject correctRef)
        {
            GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            if (src == null)
            {
                Debug.LogError("[ClockAssetImporter] Missing GLB at " + glbPath);
                return null;
            }

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            inst.name = System.IO.Path.GetFileNameWithoutExtension(prefabPath);

            // Enable GPU Instancing on all materials and add colliders to interactive meshes
            MeshRenderer[] renderers = inst.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Material[] mats = renderers[i].sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] != null) mats[m].enableInstancing = true;
                }

                if (renderers[i].GetComponent<Collider>() == null)
                {
                    BoxCollider bc = renderers[i].gameObject.AddComponent<BoxCollider>();
                    MeshFilter mf = renderers[i].GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                    {
                        bc.center = mf.sharedMesh.bounds.center;
                        bc.size = Vector3.Max(mf.sharedMesh.bounds.size, Vector3.one * 0.006f);
                    }
                }
            }

            ClockController ctrl = inst.AddComponent<ClockController>();
            ctrl.Initialize(correctRef);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
            Object.DestroyImmediate(inst);
            Debug.Log("[ClockAssetImporter] Saved " + prefabPath);
            return saved;
        }

        private static void CreateOrUpdateLevelData(GameObject broken, GameObject correct, GameObject brokenExp, GameObject correctExp)
        {
            LevelData data = AssetDatabase.LoadAssetAtPath<LevelData>(LevelDataPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<LevelData>();
                AssetDatabase.CreateAsset(data, LevelDataPath);
            }

            data.levelName = "Level 2: Twin-Bell Alarm Clock";
            data.levelIndex = 1;
            data.brokenModel = broken;
            data.correctModel = correct;
            data.brokenExplodedModel = brokenExp;
            data.correctExplodedModel = correctExp;
            data.casingDirtOverlay = AssetDatabase.LoadAssetAtPath<Texture2D>(DirtOverlayPath);
            data.targetFrameRate = 60;
            data.parStarsSeconds = new Vector3(180f, 120f, 75f);
            data.defects = new[]
            {
                new LevelData.DefectDefinition { id = "hand_minute", displayName = "Straighten Minute Hand", targetNodeName = "Hand_Minute" },
                new LevelData.DefectDefinition { id = "hand_second", displayName = "Repair Second Hand", targetNodeName = "Hand_Second" },
                new LevelData.DefectDefinition { id = "gear_5", displayName = "Seat & Mesh Gear 5", targetNodeName = "Gear_5" },
                new LevelData.DefectDefinition { id = "mainspring", displayName = "Reconnect & Wind Mainspring", targetNodeName = "Mainspring" },
                new LevelData.DefectDefinition { id = "bell_right", displayName = "Fix Right Bell & Stud", targetNodeName = "Bell_Right" },
                new LevelData.DefectDefinition { id = "hammer", displayName = "Straighten & Test Hammer", targetNodeName = "Hammer" },
                new LevelData.DefectDefinition { id = "leg_right", displayName = "Straighten Right Leg", targetNodeName = "Leg_Right" },
                new LevelData.DefectDefinition { id = "glass", displayName = "Replace Cracked Glass", targetNodeName = "Glass" }
            };
            EditorUtility.SetDirty(data);
        }

        public static bool VerifyAllClockPrefabs()
        {
            string[] paths = { BrokenPrefabPath, CorrectPrefabPath, BrokenExplodedPrefabPath, CorrectExplodedPrefabPath };
            bool allOk = true;
            for (int i = 0; i < paths.Length; i++)
            {
                GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                if (pf == null)
                {
                    Debug.LogError("[ClockVerify] Missing prefab: " + paths[i]);
                    allOk = false;
                    continue;
                }
                ClockController ctrl = pf.GetComponent<ClockController>();
                bool requireBroken = paths[i].Contains("Broken");
                List<string> missing = null;
                if (ctrl == null || !ctrl.ValidateAllNodes(requireBroken, out missing))
                {
                    Debug.LogError($"[ClockVerify] {paths[i]} missing nodes: {string.Join(", ", missing)}");
                    allOk = false;
                }
                else
                {
                    Debug.Log($"[ClockVerify] {paths[i]}: All {(requireBroken ? 44 : 43)} nodes resolved cleanly.");
                }
            }
            return allOk;
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Clock"))
                AssetDatabase.CreateFolder("Assets/Prefabs", "Clock");
            if (!AssetDatabase.IsValidFolder("Assets/ScriptableObjects"))
                AssetDatabase.CreateFolder("Assets", "ScriptableObjects");
        }
    }
}
