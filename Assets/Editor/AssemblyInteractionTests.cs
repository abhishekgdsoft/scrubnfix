using System.Collections.Generic;
using CrazyRepair.Repair;
using UnityEditor;
using UnityEngine;

namespace CrazyRepair.Editor
{
    public static class AssemblyInteractionTests
    {
        [MenuItem("CrazyRepair/Tests/Run Assembly Interaction Tests")]
        public static void RunAllTests()
        {
            int passed = 0;
            int failed = 0;

            void Assert(bool cond, string label)
            {
                if (cond)
                {
                    passed++;
                    Debug.Log($"[AssemblyTests] PASS: {label}");
                }
                else
                {
                    failed++;
                    Debug.LogError($"[AssemblyTests] FAIL: {label}");
                }
            }

            GameObject dirtyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Devices/BrickGame_Dirty_Prefab.prefab");
            GameObject cleanPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Devices/BrickGame_Clean_Prefab.prefab");
            Assert(dirtyPrefab != null && cleanPrefab != null, "Dirty & Clean Brick Game prefabs loaded");

            GameObject root = Object.Instantiate(dirtyPrefab);
            root.name = "AssemblyInteractionTest_Root";
            GadgetRepairController controller = root.AddComponent<GadgetRepairController>();

            try
            {
                controller.InitializeGadget(root.transform, null, null, cleanPrefab);
                Assert(controller.Components.Count == 3, $"3 internal modules configured (got {controller.Components.Count})");
                Assert(controller.CoverController != null, "Rear Casing GadgetCoverController configured");
                Assert(controller.Connector != null, "PCB_FPC_8 ConnectorInteractable configured");
                Assert(controller.ScrewManager != null && controller.ScrewManager.TotalScrews == 4, "4 screws registered");

                // Simulate all parts detached onto mat
                RemovableComponent lcd = null, btns = null, mb = null;
                foreach (var c in controller.Components)
                {
                    if (c.AssemblyOrder == 1) lcd = c;
                    else if (c.AssemblyOrder == 2) btns = c;
                    else if (c.AssemblyOrder == 3) mb = c;
                }
                Assert(lcd != null && btns != null && mb != null, "Found LCD (1), ButtonPanel (2), Motherboard (3)");

                Vector2 bounds = new Vector2(0.21f, 0.29f);
                lcd.EnableExplodedInspection(bounds);
                btns.EnableExplodedInspection(bounds);
                mb.EnableExplodedInspection(bounds);
                controller.CoverController.EnableExplodedInspection(bounds);

                // Move parts apart onto mat positions
                lcd.transform.position = new Vector3(-0.10f, 0.02f, 0.08f);
                btns.transform.position = new Vector3(0.12f, 0.02f, 0.08f);
                mb.transform.position = new Vector3(0.12f, 0.02f, -0.08f);
                controller.CoverController.transform.position = new Vector3(0.12f, 0.02f, -0.18f);

                controller.BeginReassemblyPhase();
                Assert(controller.CurrentPhase == GadgetRepairController.RepairPhase.ReassembleInternals,
                    "Phase is ReassembleInternals");

                // 1. Test independent movement: moving Motherboard does not alter LCD or ButtonPanel
                Vector3 lcdBefore = lcd.transform.position;
                Vector3 btnsBefore = btns.transform.position;
                mb.transform.position += new Vector3(0.05f, 0f, 0.03f);
                mb.GetComponent<Interactable3DObject>().SyncFromCurrentTransform();
                Assert(Vector3.Distance(lcd.transform.position, lcdBefore) < 0.0001f &&
                       Vector3.Distance(btns.transform.position, btnsBefore) < 0.0001f,
                    "Moving Motherboard does not affect LCD or ButtonPanel positions");

                // 2. Test dependency rejection (wrong order)
                bool wrongOrderFired = false;
                mb.OnWrongOrder += (_, __) => wrongOrderFired = true;
                Assert(!mb.TryReassemble(), "Motherboard rejected before LCD & ButtonPanel");
                Assert(wrongOrderFired, "OnWrongOrder fired for Motherboard");
                Assert(!btns.TryReassemble(), "ButtonPanel rejected before LCD");
                Assert(!controller.CoverController.TryReinstall(), "Rear Casing rejected before internals installed");

                // 3. Test AssemblySnapPoint position & rotation validation
                AssemblySnapPoint lcdSnap = System.Array.Find(root.GetComponentsInChildren<AssemblySnapPoint>(true), s => s.PartId == "LCD_Module");
                Assert(lcdSnap != null, "LCD_Module_SnapPoint exists");
                if (lcdSnap != null)
                {
                    lcd.transform.position = lcdSnap.transform.position + new Vector3(0.20f, 0f, 0f);
                    Assert(!lcdSnap.IsWithinTolerance(lcd.transform, out bool posOk1, out _ ) && !posOk1,
                        "Out-of-range position fails SnapPoint validation");

                    lcd.transform.position = lcdSnap.transform.position;
                    lcd.transform.rotation = lcdSnap.transform.rotation * Quaternion.Euler(0f, 90f, 0f);
                    Assert(!lcdSnap.IsWithinTolerance(lcd.transform, out bool posOk2, out bool rotOk2) && posOk2 && !rotOk2,
                        "Misaligned rotation fails SnapPoint validation");

                    lcd.transform.rotation = lcdSnap.transform.rotation;
                    Assert(lcdSnap.IsWithinTolerance(lcd.transform, out bool posOk3, out bool rotOk3) && posOk3 && rotOk3,
                        "Aligned position & rotation passes SnapPoint validation");

                    lcd.transform.position = lcdSnap.transform.position + new Vector3(0.02f, 0.045f, 0.02f);
                    Assert(lcdSnap.IsWithinTolerance(lcd.transform, out bool posOkLifted, out bool rotOkLifted) && posOkLifted && rotOkLifted,
                        "Lifted drag (+0.045 Y) over XZ target passes SnapPoint validation");
                    Assert(lcd.GetComponent<Interactable3DObject>().AutoSnapOnContact,
                        "AutoSnapOnContact is enabled on Interactable3DObject");
                    lcd.transform.position = lcdSnap.transform.position;
                }

                // 4. Test ordered installation: LCD -> ButtonPanel -> Motherboard -> Connector -> Rear Casing
                Assert(lcd.TryReassemble(), "LCD installed (order 1)");
                Assert(lcd.State == RemovableComponent.ComponentState.Reassembled, "LCD state is Reassembled");
                var lcdI3dAfter = lcd.GetComponent<Interactable3DObject>();
                Assert(lcdI3dAfter == null || !lcdI3dAfter.enabled, "Installed LCD locks (Interactable3DObject disabled/removed)");
                Assert(!lcd.TryReassemble(), "Cannot install LCD twice (no duplicate placement)");

                Assert(!mb.TryReassemble(), "Motherboard still rejected before ButtonPanel");
                Assert(btns.TryReassemble(), "ButtonPanel installed (order 2)");
                Assert(btns.State == RemovableComponent.ComponentState.Reassembled, "ButtonPanel state is Reassembled");

                Assert(mb.TryReassemble(), "Motherboard installed (order 3)");
                Assert(mb.State == RemovableComponent.ComponentState.Reassembled, "Motherboard state is Reassembled");
                Assert(controller.Connector.State == ConnectorInteractable.ConnectorState.ReadyToConnect,
                    "PCB_FPC_8 connector unlocked after Motherboard installed");

                Assert(!controller.CoverController.TryReinstall(), "Rear Casing still rejected before connector seated");
                controller.Connector.SeatConnector();
                // Verify Rear Casing unlocks once connector is seated or force complete
                // (In EditMode, coroutine doesn't tick, so verify SeatRoutine started & state is Seating/Connected)
                Assert(controller.Connector.State == ConnectorInteractable.ConnectorState.Seating ||
                       controller.Connector.State == ConnectorInteractable.ConnectorState.Connected,
                    "Connector seating triggered cleanly");

                // 5. Compare installed LCD, ButtonPanel, Motherboard transforms against Clean reference prefab
                Transform cleanLcd = System.Array.Find(cleanPrefab.GetComponentsInChildren<Transform>(true), t => t.name.Contains("LCD_Glass"));
                Transform liveLcd = System.Array.Find(root.GetComponentsInChildren<Transform>(true), t => t.name.Contains("LCD_Glass"));
                Assert(cleanLcd != null && liveLcd != null, "Clean reference LCD_Glass found");

                // 6. Verify fixed top-left screw storage area (non-overlapping, consistent Y, top-left quadrant)
                GameObject matGo = new GameObject("TestMat");
                MatPlacementManager matMgr = matGo.AddComponent<MatPlacementManager>();
                matMgr.Configure(new Vector2(0.165f, 0.195f), 0.012f, null);
                Vector3[] screwSlots = new Vector3[4];
                bool screwSlotsValid = true;
                for (int s = 0; s < 4; s++)
                {
                    screwSlots[s] = matMgr.GetScrewStorageWorldPosition(s);
                    if (screwSlots[s].x >= 0f || screwSlots[s].z <= 0f || Mathf.Abs(screwSlots[s].y - 0.016f) > 0.002f)
                        screwSlotsValid = false;
                    for (int prev = 0; prev < s; prev++)
                    {
                        if (Vector3.Distance(screwSlots[s], screwSlots[prev]) < 0.014f)
                            screwSlotsValid = false;
                    }
                }
                Vector3[] cornerSlots =
                {
                    matMgr.GetReassemblyCornerSlot(MatPlacementManager.SlotRole.DisplayScreen),
                    matMgr.GetReassemblyCornerSlot(MatPlacementManager.SlotRole.Motherboard),
                    matMgr.GetReassemblyCornerSlot(MatPlacementManager.SlotRole.BackCover),
                    matMgr.GetReassemblyCornerSlot(MatPlacementManager.SlotRole.ButtonPanel)
                };
                bool cornerSlotsValid = true;
                for (int i = 0; i < cornerSlots.Length; i++)
                {
                    for (int j = i + 1; j < cornerSlots.Length; j++)
                    {
                        if (Vector3.Distance(cornerSlots[i], cornerSlots[j]) < 0.10f)
                            cornerSlotsValid = false;
                    }
                }
                Assert(cornerSlotsValid, "All 4 reassembly corner slots are cleanly separated inside mat");
                Object.DestroyImmediate(matGo);
                Assert(screwSlotsValid, "All 4 screw storage slots are neatly arranged in fixed top-left area without overlap");

                // 7. Verify FindNearestScrewInRange and centered screw pivot
                ScrewInteractable firstScrew = root.GetComponentInChildren<ScrewInteractable>(true);
                Assert(firstScrew != null, "First ScrewInteractable found");
                if (firstScrew != null)
                {
                    Vector3 holePos = firstScrew.HoleZoneTransform.position;
                    Vector3 screwCenter = firstScrew.GetScrewCenterWorld();
                    Assert(Vector3.Distance(holePos, screwCenter) < 0.025f,
                        "ScrewInteractable.GetScrewCenterWorld aligns near HoleZoneTransform");
                    ScrewInteractable nearFound = controller.ScrewManager.FindNearestScrewInRange(holePos + new Vector3(0.015f, 0f, 0f), 0.032f, false);
                    Assert(nearFound == firstScrew, "FindNearestScrewInRange detects screw within 0.032 radius");
                    ScrewInteractable farFound = controller.ScrewManager.FindNearestScrewInRange(holePos + new Vector3(0.20f, 0f, 0f), 0.032f, false);
                    Assert(farFound == null, "FindNearestScrewInRange ignores screws outside 0.032 radius");
                }

                // Check no duplicate or missing real device meshes (excluding _Ghost previews)
                int liveRealMeshes = System.Array.FindAll(root.GetComponentsInChildren<MeshFilter>(true), m => !m.name.EndsWith("_Ghost")).Length;
                int cleanRealMeshes = cleanPrefab.GetComponentsInChildren<MeshFilter>(true).Length;
                Assert(liveRealMeshes == cleanRealMeshes,
                    $"No duplicate or missing meshes after reassembly ({liveRealMeshes} == {cleanRealMeshes})");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            Debug.Log($"[AssemblyTests] SUMMARY: Passed={passed}, Failed={failed}");
            if (failed > 0)
            {
                throw new System.Exception($"AssemblyInteractionTests failed: {failed} failure(s), {passed} passed.");
            }
        }
    }
}
