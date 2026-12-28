using System.Collections.Generic;
using CrazyRepair.Repair;
using CrazyRepair.Repair.Cleaning;
using UnityEditor;
using UnityEngine;

namespace CrazyRepair.Editor
{
    public static class CleaningSwitchingTests
    {
        [MenuItem("CrazyRepair/Tests/Run Cleaning Switching Tests")]
        public static void RunAllTests()
        {
            int passed = 0;
            int failed = 0;

            void Assert(bool cond, string label)
            {
                if (cond)
                {
                    passed++;
                    Debug.Log($"[CleaningSwitchingTests] PASS: {label}");
                }
                else
                {
                    failed++;
                    Debug.LogError($"[CleaningSwitchingTests] FAIL: {label}");
                }
            }

            GameObject dirtyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Devices/BrickGame_Dirty_Prefab.prefab");
            GameObject cleanPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Devices/BrickGame_Clean_Prefab.prefab");
            Assert(dirtyPrefab != null, "Dirty Brick Game prefab loaded");
            Assert(cleanPrefab != null, "Clean Brick Game prefab loaded");

            GameObject root = Object.Instantiate(dirtyPrefab);
            root.name = "CleaningSwitchingTest_Root";
            GadgetRepairController controller = root.AddComponent<GadgetRepairController>();

            try
            {
                controller.InitializeGadget(root.transform, null, null, cleanPrefab);
                CleaningStageManager mgr = controller.CleaningManager;

                Assert(mgr != null, "CleaningStageManager created");
                Assert(mgr.Entries.Count == 5, $"All 5 cleanable components registered (got {mgr.Entries.Count})");
                Assert(!mgr.IsCleaningActive, "CleaningStageManager is inactive during RemoveScrews phase");
                Assert(!mgr.SwitchToComponent(mgr.Entries[1].cleanable),
                    "Switching is blocked before screws/disassembly complete");
                Assert(mgr.ActiveComponent != null && mgr.ActiveComponent.ComponentDisplayName == "Front Casing",
                    "Front Casing is initial active component");

                mgr.ApplyImmediateLayout();
                Assert(mgr.IsCleaningActive, "CleaningStageManager activates when entering cleaning stage");

                // Verify non-overlapping right-side slots
                var rightPositions = new List<Vector3>();
                Vector3 mainPos = Vector3.zero;
                for (int i = 0; i < mgr.Entries.Count; i++)
                {
                    var e = mgr.Entries[i];
                    if (e.isInMainSlot)
                        mainPos = e.moveRoot.localPosition;
                    else
                        rightPositions.Add(e.moveRoot.localPosition);
                }

                Assert(rightPositions.Count == 4, $"4 components arranged in top row (got {rightPositions.Count})");
                Assert(Mathf.Abs(mainPos.x) < 0.001f, $"Main position is centered horizontally (x={mainPos.x:F3})");
                bool allSeparated = true;
                for (int i = 0; i < rightPositions.Count; i++)
                {
                    if (rightPositions[i].z <= mainPos.z)
                        allSeparated = false;
                    if (Vector3.Distance(rightPositions[i], mainPos) < 0.1f)
                        allSeparated = false;
                    for (int j = i + 1; j < rightPositions.Count; j++)
                    {
                        if (Vector3.Distance(rightPositions[i], rightPositions[j]) < 0.04f)
                            allSeparated = false;
                    }
                }
                Assert(allSeparated, "Main position and all 4 top-row slots are cleanly separated above main workspace");

                CleanableComponent motherboard = null;
                CleanableComponent lcd = null;
                for (int i = 0; i < mgr.Entries.Count; i++)
                {
                    if (mgr.Entries[i].cleanable.ComponentDisplayName == "Motherboard")
                        motherboard = mgr.Entries[i].cleanable;
                    else if (mgr.Entries[i].cleanable.ComponentDisplayName == "LCD Screen")
                        lcd = mgr.Entries[i].cleanable;
                }
                Assert(motherboard != null && lcd != null, "Found Motherboard and LCD Screen cleanables");

                Vector3 mbOriginalSlot = mgr.Entries[1].moveRoot.localPosition;

                // 1. Test fast 3-4s cleaning speed on Front Casing + auto-advance to Motherboard
                CleanableComponent front = mgr.ActiveComponent;
                Assert(front.CleanedPercent == 0, $"Front Casing starts at 0% (got {front.CleanedPercent}%)");

                for (int ix = 0; ix < 5; ix++)
                {
                    for (int iy = 0; iy < 5; iy++)
                    {
                        Vector2 uv = new Vector2(0.15f + ix * 0.175f, 0.15f + iy * 0.175f);
                        front.StampDirectUVForTest(uv, 0.22f, 0.78f);
                    }
                }
                Assert(front.IsCleanComplete && front.CleanedPercent == 100,
                    $"Front Casing reaches 100% within fast 3-4s pass (got {front.CleanedPercent}%)");

                // 2. Auto-advance should have switched ActiveComponent to Motherboard
                Assert(mgr.ActiveComponent == motherboard, "Auto-advanced ActiveComponent to Motherboard on 100% clean");
                Assert(Vector3.Distance(mgr.Entries[1].moveRoot.localPosition, mainPos) < 0.001f,
                    "Motherboard moved into Main Cleaning Position");
                Assert(Vector3.Distance(mgr.Entries[0].moveRoot.localPosition, mbOriginalSlot) < 0.001f,
                    "Front Casing moved into Motherboard's previous right-side slot");

                // 2b. Verify mixed-parenting (detached to null vs still parented) stays aligned in world space
                Transform detachedRoot = mgr.Entries[1].moveRoot;
                detachedRoot.SetParent(null, true);
                mgr.ApplyImmediateLayout();
                Assert(Vector3.Distance(detachedRoot.position, root.transform.TransformPoint(mainPos)) < 0.001f,
                    "Detached (parent==null) Motherboard aligns accurately to world Main Cleaning Position");
                detachedRoot.SetParent(root.transform, true);
                mgr.ApplyImmediateLayout();

                // 3. Partially clean Motherboard
                motherboard.StampDirectUVForTest(new Vector2(0.35f, 0.45f), 0.22f, 0.78f);
                motherboard.StampDirectUVForTest(new Vector2(0.55f, 0.55f), 0.22f, 0.78f);
                int mbPartialPct = motherboard.CleanedPercent;
                Assert(mbPartialPct > 0 && mbPartialPct < 100,
                    $"Motherboard is partially cleaned (got {mbPartialPct}%)");

                // 4. Switch to LCD Screen, clean partially, then switch back to Motherboard
                Assert(mgr.SwitchToComponent(lcd), "Switched to LCD Screen");
                lcd.StampDirectUVForTest(new Vector2(0.5f, 0.5f), 0.22f, 0.78f);
                int lcdPartialPct = lcd.CleanedPercent;
                Assert(lcdPartialPct > 0 && lcdPartialPct < 100,
                    $"LCD Screen is partially cleaned (got {lcdPartialPct}%)");

                Assert(mgr.SwitchToComponent(motherboard), "Switched back to Motherboard");
                Assert(motherboard.CleanedPercent == mbPartialPct,
                    $"Motherboard cleaning progress preserved after switching ({motherboard.CleanedPercent}% == {mbPartialPct}%)");
                Assert(front.CleanedPercent == 100 && front.IsCleanComplete,
                    $"Front Casing remained 100% clean after switching ({front.CleanedPercent}%)");
                Assert(lcd.CleanedPercent == lcdPartialPct,
                    $"LCD Screen remained {lcdPartialPct}% clean after switching ({lcd.CleanedPercent}%)");

                // 5. Complete all remaining cleanables and verify AllCleanablesComplete
                bool allCompletedEventFired = false;
                mgr.OnAllCleanablesCompleted += () => allCompletedEventFired = true;

                for (int i = 0; i < mgr.Entries.Count; i++)
                {
                    CleanableComponent c = mgr.Entries[i].cleanable;
                    if (c.IsCleanComplete) continue;
                    for (int ix = 0; ix < 5; ix++)
                    {
                        for (int iy = 0; iy < 5; iy++)
                        {
                            c.StampDirectUVForTest(new Vector2(0.15f + ix * 0.175f, 0.15f + iy * 0.175f), 0.22f, 0.78f);
                        }
                    }
                }

                Assert(mgr.AllCleanablesComplete, "AllCleanablesComplete is true once all 5 reach 100%");
                Assert(allCompletedEventFired, "OnAllCleanablesCompleted fired");
                Assert(controller.CurrentPhase == GadgetRepairController.RepairPhase.ReassembleInternals,
                    "Manual reassembly stage unlocked on completion");
                Assert(!mgr.IsCleaningActive, "CleaningStageManager is deactivated once reassembly begins");
                Assert(Vector3.Distance(mgr.Entries[0].moveRoot.localPosition, Vector3.zero) < 0.001f,
                    "FrontCasing_Module recenters to (0,0,0) when reassembly begins");

                // Verify independent Interactable3DObject movement does not affect other parts
                var mbI3d = mgr.Entries[1].moveRoot.gameObject.AddComponent<Interactable3DObject>();
                var lcdI3d = mgr.Entries[2].moveRoot.gameObject.AddComponent<Interactable3DObject>();
                mbI3d.SyncFromCurrentTransform();
                lcdI3d.SyncFromCurrentTransform();
                Vector3 lcdPosBefore = mgr.Entries[2].moveRoot.position;
                mgr.Entries[1].moveRoot.position += new Vector3(0.08f, 0f, 0.04f);
                mbI3d.SyncFromCurrentTransform();
                Assert(Vector3.Distance(mgr.Entries[2].moveRoot.position, lcdPosBefore) < 0.0001f &&
                       Vector3.Distance(lcdI3d.TargetWorldPos, lcdPosBefore) < 0.0001f,
                    "Moving Motherboard does not affect LCD position or TargetWorldPos");

                // 6. Verify Front_Label_Decal has CleanableComponent while UV-less incompatible meshes do not
                Transform labelTf = root.transform.Find("Front_Casing_Shell/Front_Label_Decal") ??
                                    System.Array.Find(root.GetComponentsInChildren<Transform>(true), t => t.name.Contains("Front_Label_Decal"));
                Assert(labelTf != null && labelTf.GetComponent<CleanableComponent>() != null,
                    "Front_Label_Decal (UV-compatible) has CleanableComponent");

                string[] uvlessNames = { "LCD_Bezel", "Btn_Up", "PCB_IC_0", "Screw_1" };
                bool noneHaveCleanable = true;
                foreach (string uName in uvlessNames)
                {
                    Transform uTf = System.Array.Find(root.GetComponentsInChildren<Transform>(true), t => t.name.Contains(uName));
                    if (uTf != null && uTf.GetComponent<CleanableComponent>() != null)
                        noneHaveCleanable = false;
                }
                Assert(noneHaveCleanable, "UV-less incompatible meshes do NOT have CleanableComponent");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            Debug.Log($"[CleaningSwitchingTests] SUMMARY: Passed={passed}, Failed={failed}");
            if (failed > 0)
            {
                throw new System.Exception($"CleaningSwitchingTests failed: {failed} failure(s), {passed} passed.");
            }
        }
    }
}
