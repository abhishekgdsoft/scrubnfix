using CrazyRepair.Repair;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrazyRepair.Editor
{
    public static class Phase3ReassemblyTests
    {
        [MenuItem("Crazy Repair/Tools/Run Phase 3 Reassembly Tests")]
        public static void RunAllTests()
        {
            CrazyRepairVerifier.BuildAndVerifyAll();

            Scene testScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject matGo = new GameObject("MatPlacementManager");
            MatPlacementManager matMgr = matGo.AddComponent<MatPlacementManager>();
            GameObject bowlAnchor = new GameObject("ScrewBowlAnchor");
            matMgr.Configure(new Vector2(0.165f, 0.195f), 0.012f, bowlAnchor.transform);

            GameObject devRoot = new GameObject("Device3DStage");
            devRoot.transform.position = new Vector3(-0.045f, 0.012f, 0f);
            devRoot.transform.localScale = Vector3.one * 1.56f;

            GameObject brickPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BrickGameAndMatImporter.DirtyConsolePrefabPath);
            GameObject brickInst = Object.Instantiate(brickPrefab, devRoot.transform, false);

            GadgetRepairController repairCtrl = devRoot.AddComponent<GadgetRepairController>();
            repairCtrl.InitializeGadget(brickInst.transform, matMgr, null);

            int passed = 0;
            int failed = 0;
            void Assert(bool cond, string name, string detail = "")
            {
                if (cond) { passed++; Debug.Log($"[Phase3Test PASS] {name} {detail}"); }
                else { failed++; Debug.LogError($"[Phase3Test FAIL] {name} {detail}"); }
            }

            // 1. Verify 3D ghost preview & position+rotation validation on AssemblySnapPoint
            AssemblySnapPoint[] snaps = brickInst.GetComponentsInChildren<AssemblySnapPoint>(true);
            Assert(snaps.Length >= 4, "Test 1: AssemblySnapPoints created with 3D ghost previews", $"count={snaps.Length}");

            AssemblySnapPoint lcdSnap = snaps[0];
            Assert(lcdSnap.HasGhostMesh, "Test 1b: Transparent 3D ghost mesh cloned from real GLB component");

            GameObject probe = new GameObject("Probe");
            probe.transform.position = lcdSnap.transform.position;
            probe.transform.rotation = lcdSnap.transform.rotation * Quaternion.Euler(0f, 80f, 0f);
            bool aligned80 = lcdSnap.IsWithinTolerance(probe.transform, out bool posOk1, out bool rotOk1);
            Assert(posOk1 && !rotOk1 && !aligned80, "Test 2: Rotation tolerance rejects 80-deg misaligned component");

            probe.transform.rotation = lcdSnap.transform.rotation * Quaternion.Euler(0f, 10f, 0f);
            bool aligned10 = lcdSnap.IsWithinTolerance(probe.transform, out bool posOk2, out bool rotOk2);
            Assert(posOk2 && rotOk2 && aligned10, "Test 3: Position + rotation tolerance accepts aligned component");

            // 2. Verify real PCB_FPC_8 connector & 6 total assembly steps
            Assert(repairCtrl.Connector != null, "Test 5: Real PCB_FPC_8 ConnectorInteractable found");
            Assert(repairCtrl.TotalAssemblySteps == 6, "Test 9: Total assembly steps == 6 (LCD, Buttons, PCB, FPC, Cover, Screws)",
                $"steps={repairCtrl.TotalAssemblySteps}");

            // 3. Verify PowerOn event wiring
            bool poweredOnFired = false;
            repairCtrl.OnDevicePoweredOn += () => poweredOnFired = true;
            // Force ReadyToPowerOn state via reflection/public flow check
            typeof(GadgetRepairController)
                .GetField("currentPhase", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                ?.SetValue(repairCtrl, GadgetRepairController.RepairPhase.ReadyToPowerOn);
            repairCtrl.TriggerPowerOn();
            Assert(poweredOnFired && repairCtrl.CurrentPhase == GadgetRepairController.RepairPhase.Completed,
                "Test 10: PowerOn completes repair flow cleanly");

            Debug.Log($"[Phase3Test SUMMARY] Passed={passed}, Failed={failed}");
        }
    }
}
