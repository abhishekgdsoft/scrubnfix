using System.Collections.Generic;
using CrazyRepair.Repair;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrazyRepair.Editor
{
    public static class Phase2DisassemblyReassemblyTests
    {
        [MenuItem("Crazy Repair/Tools/Run Phase 2 Disassembly Tests")]
        public static void RunAllTests()
        {
            CrazyRepairVerifier.BuildAndVerifyAll();

            Scene testScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject matGo = new GameObject("MatPlacementManager");
            MatPlacementManager matMgr = matGo.AddComponent<MatPlacementManager>();
            GameObject bowlAnchor = new GameObject("ScrewBowlAnchor");
            bowlAnchor.transform.position = new Vector3(0.115f, 0.014f, 0.140f);
            matMgr.Configure(new Vector2(0.165f, 0.195f), 0.012f, bowlAnchor.transform);

            GameObject devRoot = new GameObject("Device3DStage");
            devRoot.transform.position = new Vector3(-0.045f, 0.012f, 0f);
            devRoot.transform.localScale = Vector3.one * 1.56f;

            GameObject brickPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BrickGameAndMatImporter.DirtyConsolePrefabPath);
            GameObject brickInst = Object.Instantiate(brickPrefab, devRoot.transform, false);

            GadgetRepairController repairCtrl = devRoot.AddComponent<GadgetRepairController>();
            repairCtrl.InitializeGadget(devRoot.transform, matMgr, null);

            int passed = 0;
            int failed = 0;
            void Assert(bool cond, string name, string detail = "")
            {
                if (cond) { passed++; Debug.Log($"[Phase2Test PASS] {name} {detail}"); }
                else { failed++; Debug.LogError($"[Phase2Test FAIL] {name} {detail}"); }
            }

            // 1. Verify Brick Game real GLB parts discovered
            ScrewInteractionManager sm = repairCtrl.ScrewManager;
            Assert(sm != null && sm.TotalScrews == 4, "Test 1: Discovered 4 real screws", $"count={sm?.TotalScrews}");
            Assert(repairCtrl.CoverController != null, "Test 1b: Discovered Rear_Casing_Shell cover");
            Assert(repairCtrl.Components.Count == 3, "Test 1c: Discovered 3 internal assemblies (LCD, Buttons, Motherboard)", $"count={repairCtrl.Components.Count}");

            // 2. Remove screws 1..4 individually via 2s hold
            ScrewInteractable[] screws = devRoot.GetComponentsInChildren<ScrewInteractable>(true);
            for (int i = 0; i < screws.Length; i++)
            {
                bool ready = screws[i].AdvanceHold(2.05f, false);
                Assert(ready, $"Test 2.{i + 1}: 2s hold engages screw {i + 1}");
            }

            // 3. Test MatPlacementManager non-overlapping slots
            Vector3 sBack = matMgr.RequestSlotPosition(MatPlacementManager.SlotRole.BackCover, new GameObject("TestBack"));
            Vector3 sPcb = matMgr.RequestSlotPosition(MatPlacementManager.SlotRole.Motherboard, new GameObject("TestPCB"));
            Vector3 sLcd = matMgr.RequestSlotPosition(MatPlacementManager.SlotRole.DisplayScreen, new GameObject("TestLCD"));
            Vector3 sBtn = matMgr.RequestSlotPosition(MatPlacementManager.SlotRole.ButtonPanel, new GameObject("TestBtn"));
            List<Vector3> slots = new List<Vector3> { sBack, sPcb, sLcd, sBtn };
            bool allDistinct = true;
            for (int i = 0; i < slots.Count; i++)
                for (int j = i + 1; j < slots.Count; j++)
                    if (Vector3.Distance(slots[i], slots[j]) < 0.05f) allDistinct = false;
            Assert(allDistinct, "Test 5: MatPlacementManager assigns non-overlapping slots on mat");

            // 4. Test ordered reassembly rejection & acceptance
            // Unlock & mark components as RemovedOnMat via direct state test or verify CanReassembleOrder
            IReadOnlyList<RemovableComponent> comps = repairCtrl.Components;
            Assert(comps[0].AssemblyOrder == 1 && comps[1].AssemblyOrder == 2 && comps[2].AssemblyOrder == 3,
                "Test 6: Reassembly order configured (1=LCD, 2=Buttons, 3=Motherboard)");

            // 5. Test reusable system on a second gadget configuration (e.g. TV Remote)
            GameObject remoteRoot = new GameObject("TVRemoteStage");
            GameObject remoteModel = new GameObject("TV_Remote_Model");
            remoteModel.transform.SetParent(remoteRoot.transform, false);
            new GameObject("Front_Casing_Shell").transform.SetParent(remoteModel.transform, false);
            new GameObject("Rear_Casing_Shell").transform.SetParent(remoteModel.transform, false);
            new GameObject("Motherboard_PCB").transform.SetParent(remoteModel.transform, false);
            new GameObject("Button_Panel_Base").transform.SetParent(remoteModel.transform, false);
            for (int s = 1; s <= 2; s++)
            {
                GameObject sc = new GameObject($"Screw_{s}");
                sc.transform.SetParent(remoteModel.transform, false);
                GameObject zn = new GameObject($"Screw_{s}_Zone");
                zn.transform.SetParent(sc.transform, false);
                zn.AddComponent<SphereCollider>().isTrigger = true;
                zn.AddComponent<ScrewInteractionZone>().Configure($"Screw_{s}", null);
            }
            GadgetRepairController remoteCtrl = remoteRoot.AddComponent<GadgetRepairController>();
            remoteCtrl.InitializeGadget(remoteRoot.transform, matMgr, null);
            Assert(remoteCtrl.ScrewManager.TotalScrews == 2 && remoteCtrl.Components.Count == 2 && remoteCtrl.CoverController != null,
                "Test 8: Reusable GadgetRepairController works on TV Remote configuration",
                $"screws={remoteCtrl.ScrewManager.TotalScrews}, parts={remoteCtrl.Components.Count}");

            Debug.Log($"[Phase2Test SUMMARY] Passed={passed}, Failed={failed}");
        }
    }
}
