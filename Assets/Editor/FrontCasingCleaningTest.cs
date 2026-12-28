using CrazyRepair.Repair;
using CrazyRepair.Repair.Cleaning;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrazyRepair.Editor
{
    public static class FrontCasingCleaningTest
    {
        [MenuItem("Crazy Repair/Tools/Ensure Cleaning Shaders Included")]
        public static void EnsureCleaningShadersIncluded()
        {
            string[] shaderNames = { "CrazyRepair/URP_DirtMaskLit", "CrazyRepair/DirtMaskBrush" };
            string[] matNames = { "DirtMaskLit_Template.mat", "DirtMaskBrush_Template.mat" };

            if (!System.IO.Directory.Exists("Assets/Resources/Shaders"))
                System.IO.Directory.CreateDirectory("Assets/Resources/Shaders");

            var graphicsSettings = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.GraphicsSettings>("ProjectSettings/GraphicsSettings.asset");
            SerializedObject gsSo = graphicsSettings != null ? new SerializedObject(graphicsSettings) : null;
            SerializedProperty alwaysProp = gsSo != null ? gsSo.FindProperty("m_AlwaysIncludedShaders") : null;

            for (int i = 0; i < shaderNames.Length; i++)
            {
                Shader sh = Shader.Find(shaderNames[i]);
                if (sh == null) continue;

                string matPath = "Assets/Resources/Shaders/" + matNames[i];
                if (AssetDatabase.LoadAssetAtPath<Material>(matPath) == null)
                {
                    Material m = new Material(sh);
                    AssetDatabase.CreateAsset(m, matPath);
                }

                if (alwaysProp != null)
                {
                    bool already = false;
                    for (int j = 0; j < alwaysProp.arraySize; j++)
                    {
                        if (alwaysProp.GetArrayElementAtIndex(j).objectReferenceValue == sh)
                        {
                            already = true;
                            break;
                        }
                    }
                    if (!already)
                    {
                        int idx = alwaysProp.arraySize;
                        alwaysProp.InsertArrayElementAtIndex(idx);
                        alwaysProp.GetArrayElementAtIndex(idx).objectReferenceValue = sh;
                    }
                }
            }

            if (gsSo != null)
                gsSo.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Crazy Repair/Tools/Run Front Casing Cleaning Tests")]
        public static void RunAllTests()
        {
            EnsureCleaningShadersIncluded();
            CrazyRepairVerifier.BuildAndVerifyAll();

            Scene testScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject devRoot = new GameObject("Device3DStage");
            devRoot.transform.position = new Vector3(-0.045f, 0.012f, 0f);
            devRoot.transform.rotation = Quaternion.Euler(14f, 180f, 0f);
            devRoot.transform.localScale = Vector3.one * 1.56f;

            GameObject brickPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BrickGameAndMatImporter.DirtyConsolePrefabPath);
            GameObject brickInst = Object.Instantiate(brickPrefab, devRoot.transform, false);

            GameObject matGo = new GameObject("MatPlacementManager");
            MatPlacementManager matMgr = matGo.AddComponent<MatPlacementManager>();

            GadgetRepairController repairCtrl = devRoot.AddComponent<GadgetRepairController>();
            repairCtrl.InitializeGadget(brickInst.transform, matMgr, null);

            int passed = 0;
            int failed = 0;
            void Assert(bool cond, string name, string detail = "")
            {
                if (cond) { passed++; Debug.Log($"[CleaningTest PASS] {name} {detail}"); }
                else { failed++; Debug.LogError($"[CleaningTest FAIL] {name} {detail}"); }
            }

            CleanableComponent fc = repairCtrl.FrontCasingCleanable;
            Assert(fc != null && fc.MaskRenderer != null && fc.MaskRenderer.MaskTexture != null,
                "Test 1: Front_Casing_Shell has CleanableComponent & DirtMaskRenderer");

            // 1. Initial state is 0% cleaned (100% dirty)
            Assert(fc.CleanedPercent == 0 && !fc.IsCleanComplete,
                "Test 1b: Initially 0% cleaned (fully dirty)", $"pct={fc.CleanedPercent}");

            // 2. Raycast surface UV detection on solid yellow Front_Casing_Shell bezel (above LCD cutout)
            Physics.SyncTransforms();
            Vector3 worldBezelPt = devRoot.transform.position + new Vector3(0f, 0.095f, 0f);
            Ray frontRay = new Ray(worldBezelPt + new Vector3(0f, 0f, -0.4f), Vector3.forward);
            bool rayHit = fc.TryScrubAlongRay(frontRay, 2f, 0.11f, 0.65f, out Vector3 hitPt, out Vector3 hitNrm);
            float normAfterSingleTouch = fc.MaskRenderer.EvaluateCleanedFraction();
            int pctAfterSingleTouch = fc.CleanedPercent;
            Assert(rayHit && normAfterSingleTouch > 0.002f && pctAfterSingleTouch < 30,
                "Test 3 & 4: Single surface touch cleans only a small local area",
                $"rayHit={rayHit}, norm={normAfterSingleTouch:F4}, pct={pctAfterSingleTouch}%");

            // 3. Repeated rubbing expands cleaned area progressively
            fc.StampDirectUVForTest(new Vector2(0.25f, 0.25f), 0.14f, 0.85f);
            int pctAfterStroke2 = fc.CleanedPercent;
            fc.StampDirectUVForTest(new Vector2(0.75f, 0.75f), 0.14f, 0.85f);
            int pctAfterStroke3 = fc.CleanedPercent;
            Assert(pctAfterStroke2 > pctAfterSingleTouch && pctAfterStroke3 > pctAfterStroke2,
                "Test 5 & 7: Repeated strokes progressively increase cleaning percentage",
                $"p1={pctAfterSingleTouch}% -> p2={pctAfterStroke2}% -> p3={pctAfterStroke3}%");

            // 4. Verify untouched corner stays dirty until scrubbed, then reaches 100% when threshold met
            for (float u = 0.1f; u <= 0.9f; u += 0.2f)
                for (float v = 0.1f; v <= 0.9f; v += 0.2f)
                    fc.StampDirectUVForTest(new Vector2(u, v), 0.22f, 1.0f);

            Assert(fc.IsCleanComplete && fc.CleanedPercent == 100,
                "Test 8: Reaching threshold marks Front Casing 100% clean",
                $"complete={fc.IsCleanComplete}, pct={fc.CleanedPercent}%");

            // 5. Existing screws & components remain intact
            Assert(repairCtrl.ScrewManager.TotalScrews == 4 && repairCtrl.CoverController != null && repairCtrl.Components.Count == 3,
                "Test 9: Existing screws (4), cover, and components (3) preserved");

            Debug.Log($"[CleaningTest SUMMARY] Passed={passed}, Failed={failed}");
        }
    }
}
