using System.Collections.Generic;
using CrazyRepair.Repair;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrazyRepair.Editor
{
    public static class Phase1CollisionTests
    {
        [MenuItem("Crazy Repair/Tools/Run Phase 1 Collision Tests")]
        public static void RunAllTests()
        {
            // Ensure prefabs are rebuilt with latest compound colliders & screw zones
            WorkshopToolsImporter.RunAll();
            BrickGameAndMatImporter.RunAll();
            CrazyRepairVerifier.BuildAndVerifyAll();

            Scene testScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject devRoot = new GameObject("Device3DStage");
            devRoot.transform.position = Vector3.zero;
            devRoot.transform.rotation = Quaternion.Euler(14f, 180f, 0f);

            GameObject brickPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BrickGameAndMatImporter.DirtyConsolePrefabPath);
            GameObject sdPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Tools/Screwdriver_Prefab.prefab");
            if (brickPrefab == null || sdPrefab == null)
            {
                Debug.LogError("[Phase1Test] Missing BrickGame_Dirty_Prefab or Screwdriver_Prefab!");
                return;
            }

            GameObject brickInst = Object.Instantiate(brickPrefab, devRoot.transform, false);
            brickInst.transform.localPosition = Vector3.zero;
            brickInst.transform.localRotation = Quaternion.identity;

            GameObject toolStage = new GameObject("Model3DStage");
            WorkshopToolStageRotator rotator = toolStage.AddComponent<WorkshopToolStageRotator>();
            GameObject sdInst = Object.Instantiate(sdPrefab, toolStage.transform, false);
            sdInst.transform.localPosition = Vector3.zero;
            sdInst.transform.localRotation = Quaternion.identity;
            sdInst.transform.localScale = Vector3.one * 0.78f;

            ScrewdriverTipSensor tipSensor = sdInst.GetComponentInChildren<ScrewdriverTipSensor>(true);
            if (tipSensor == null)
            {
                Debug.LogError("[Phase1Test] Missing ScrewdriverTipSensor on Screwdriver_Prefab!");
                return;
            }
            tipSensor.SetDeviceStage(devRoot.transform);

            ScrewInteractionZone[] zones = brickInst.GetComponentsInChildren<ScrewInteractionZone>(true);
            int passed = 0;
            int failed = 0;

            void Assert(bool cond, string name, string detail = "")
            {
                if (cond)
                {
                    passed++;
                    Debug.Log($"[Phase1Test PASS] {name} {detail}");
                }
                else
                {
                    failed++;
                    Debug.LogError($"[Phase1Test FAIL] {name} {detail}");
                }
            }

            // Test 1: Move screwdriver into console body -> must resolve penetration and not pass through
            toolStage.transform.position = devRoot.transform.position;
            Physics.SyncTransforms();
            bool resolved = rotator.ResolvePenetrationAgainst(devRoot.transform);
            bool stillPenetrating = rotator.ResolvePenetrationAgainst(devRoot.transform);
            Assert(resolved && !stillPenetrating, "Test 1 & 7: Console body blocks penetration without jitter",
                $"resolved={resolved}, secondPass={stillPenetrating}");

            // Test 2 & 6: Move screwdriver tip to each of the 4 screw interaction zones
            Assert(zones.Length == 4, "All 4 ScrewInteractionZones present", $"count={zones.Length}");
            HashSet<string> detectedIds = new HashSet<string>();
            Vector3 tipOffsetInToolStage = tipSensor.transform.position - toolStage.transform.position;

            for (int i = 0; i < zones.Length; i++)
            {
                ScrewInteractionZone z = zones[i];
                // Place tip right at the screw zone center on the rear casing
                toolStage.transform.position = z.transform.position - tipOffsetInToolStage;
                Physics.SyncTransforms();
                tipSensor.EvaluateContacts();

                bool hitThis = tipSensor.IsTouchingScrew && tipSensor.CurrentScrewZone == z && z.IsTipInside;
                if (hitThis) detectedIds.Add(z.ScrewId);
                Assert(hitThis, $"Test 2 & 6: Detect screw zone {z.ScrewId}",
                    $"detected={(tipSensor.CurrentScrewZone != null ? tipSensor.CurrentScrewZone.ScrewId : "none")}");
            }
            Assert(detectedIds.Count == 4, "Test 6: All 4 unique screws detected", $"unique={detectedIds.Count}");

            // Test 3: Move screwdriver handle against console (tip pointing away) -> must NOT trigger screw detection
            // Orient screwdriver so handle touches console while tip is far away (+X)
            toolStage.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            toolStage.transform.position = devRoot.transform.position + new Vector3(0.05f, 0f, -0.02f);
            Physics.SyncTransforms();
            tipSensor.EvaluateContacts();
            Assert(!tipSensor.IsTouchingScrew, "Test 3: Handle against console does not trigger screw detection",
                $"isTouchingScrew={tipSensor.IsTouchingScrew}");

            // Test 4: Move screwdriver far away -> collision and screw highlight release cleanly
            toolStage.transform.rotation = Quaternion.identity;
            toolStage.transform.position = new Vector3(0.5f, 0.5f, 0.5f);
            Physics.SyncTransforms();
            tipSensor.EvaluateContacts();
            bool anyZoneStillActive = false;
            foreach (ScrewInteractionZone z in zones)
                if (z.IsTipInside) anyZoneStillActive = true;
            Assert(!tipSensor.IsTouchingScrew && !tipSensor.IsTouchingConsoleBody && !anyZoneStillActive,
                "Test 4: Moving away releases collision and screw highlight");

            // Test 5: Rotate Brick Game -> collision boundaries & screw zones stay aligned
            devRoot.transform.rotation = Quaternion.Euler(28f, 45f, 0f);
            Physics.SyncTransforms();
            tipOffsetInToolStage = tipSensor.transform.position - toolStage.transform.position;
            toolStage.transform.position = zones[0].transform.position - tipOffsetInToolStage;
            Physics.SyncTransforms();
            tipSensor.EvaluateContacts();
            bool rotatedScrewHit = tipSensor.IsTouchingScrew && tipSensor.CurrentScrewZone == zones[0];

            toolStage.transform.position = devRoot.transform.position;
            Physics.SyncTransforms();
            bool rotatedBodyBlocked = rotator.ResolvePenetrationAgainst(devRoot.transform);
            Assert(rotatedScrewHit && rotatedBodyBlocked,
                "Test 5: Rotated Brick Game keeps body & screw colliders aligned",
                $"screwHit={rotatedScrewHit}, bodyBlocked={rotatedBodyBlocked}");

            Debug.Log($"[Phase1Test SUMMARY] Passed={passed}, Failed={failed}");
        }
    }
}
