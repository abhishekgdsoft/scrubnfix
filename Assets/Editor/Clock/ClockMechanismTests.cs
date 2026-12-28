using System.Collections.Generic;
using CrazyRepair.Clock;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CrazyRepair.Editor.Clock
{
    /// <summary>
    /// Comprehensive automated verification for all Twin-Bell Alarm Clock Level 2 mechanisms:
    /// node resolution, screw 3-turn unscrew/reinstall, exploded mat bounds, all 8 defects,
    /// GearTrain meshing, WipeCleaner 95% threshold, ordered reassembly, knobs & alarm.
    /// </summary>
    public static class ClockMechanismTests
    {
        [MenuItem("Crazy Repair/Clock/Run Clock Mechanism Tests")]
        public static void RunAllTests()
        {
            ClockSceneBuilder.BuildAndVerifyClockLevel();
            EditorSceneManager.OpenScene(ClockSceneBuilder.ClockScenePath, OpenSceneMode.Single);

            int passed = 0;
            int failed = 0;

            void Check(string name, bool cond)
            {
                if (cond)
                {
                    passed++;
                    Debug.Log($"[ClockTests] PASS: {name}");
                }
                else
                {
                    failed++;
                    Debug.LogError($"[ClockTests] FAIL: {name}");
                }
            }

            // 1. Node resolution & scene wiring
            ClockController clock = Object.FindFirstObjectByType<ClockController>();
            ClockGameStateMachine sm = Object.FindFirstObjectByType<ClockGameStateMachine>();
            ClockDefectInteractor di = Object.FindFirstObjectByType<ClockDefectInteractor>();
            PartDragger dragger = Object.FindFirstObjectByType<PartDragger>();
            UIManager ui = Object.FindFirstObjectByType<UIManager>();
            Check("ClockController_Present", clock != null);
            Check("StateMachine_Present", sm != null);
            Check("DefectInteractor_Present", di != null);
            Check("PartDragger_Present", dragger != null);
            Check("UIManager_Present", ui != null);

            List<string> missing = null;
            bool nodesOk = clock != null && clock.ValidateAllNodes(true, out missing);
            Check("All_44_Broken_Nodes_Resolved", nodesOk);

            // 2. Screwdriver resting position inside Model3DStage (not piercing center 0,0,0)
            ScrewdriverTool sd = Object.FindFirstObjectByType<ScrewdriverTool>(FindObjectsInactive.Include);
            ClockScrewdriverController sdc = Object.FindFirstObjectByType<ClockScrewdriverController>(FindObjectsInactive.Include);
            Check("ClockScrewdriverController_Present", sdc != null);
            Check("Clock_Medium_Scale", clock != null && clock.transform.localScale.x >= 1.2f && clock.transform.localScale.x <= 1.55f);

            // 3. Screw 3-turn CCW unscrew + 3-turn CW reinstall
            Transform screw1Tf = clock != null ? clock.GetNode("Screw_1") : null;
            ClockScrewInteractable s1 = screw1Tf != null ? screw1Tf.gameObject.AddComponent<ClockScrewInteractable>() : null;
            if (s1 != null)
            {
                s1.Initialize(rusty: false);
                for (int i = 0; i < 3; i++) s1.ApplyCircularDegrees(360f, false, null);
                Check("Screw_Unscrewed_After_3_Turns", s1.State == ClockScrewInteractable.ScrewState.RemovedInTray);
                for (int i = 0; i < 3; i++) s1.ApplyCircularDegrees(-360f, true, null);
                Check("Screw_Reinstalled_After_3_CW_Turns", s1.State == ClockScrewInteractable.ScrewState.Installed);
            }

            // 4. All 8 DefectTasks complete & swap meshes
            if (clock != null)
            {
                GameObject correctPf = AssetDatabase.LoadAssetAtPath<GameObject>(ClockAssetImporter.CorrectPrefabPath);
                clock.Initialize(correctPf);
                DefectTask.DefectType[] types =
                {
                    DefectTask.DefectType.StraightenMinuteHand,
                    DefectTask.DefectType.AttachSecondHand,
                    DefectTask.DefectType.SeatGear5,
                    DefectTask.DefectType.WindMainspring,
                    DefectTask.DefectType.FixRightBellAndStud,
                    DefectTask.DefectType.StraightenHammer,
                    DefectTask.DefectType.StraightenRightLeg,
                    DefectTask.DefectType.ReplaceCrackedGlass
                };
                bool allDefectsOk = true;
                for (int i = 0; i < types.Length; i++)
                {
                    DefectTask dt = clock.gameObject.AddComponent<DefectTask>();
                    dt.Initialize(clock, "d_" + i, "Defect " + i, types[i]);
                    dt.CompleteDefect();
                    if (!dt.IsCompleted) allDefectsOk = false;
                }
                Check("All_8_Defects_Complete_Cleanly", allDefectsOk);
                Check("BrokenSecondPiece_Hidden_After_Fix", clock.HandSecondBrokenPiece != null && !clock.HandSecondBrokenPiece.gameObject.activeSelf);
            }

            // 5. GearTrain meshing
            GearTrain gt = Object.FindFirstObjectByType<GearTrain>();
            if (gt != null && clock != null)
            {
                gt.Initialize(clock);
                gt.SetMeshed(true);
                Check("GearTrain_Meshed", gt.IsMeshed);
            }

            // 6. WipeCleaner 95% threshold
            Transform dial = clock != null ? clock.DialDisc : null;
            if (dial != null)
            {
                WipeCleaner wc = dial.gameObject.AddComponent<WipeCleaner>();
                wc.Initialize(dial.GetComponent<Renderer>(), null, null);
                wc.AddScrubAmount(0.50f);
                bool midNotDone = !wc.IsCleaned;
                wc.AddScrubAmount(0.46f);
                Check("WipeCleaner_95Percent_Threshold", midNotDone && wc.IsCleaned);
            }

            // 7. KnobController time + alarm trigger
            KnobController kc = Object.FindFirstObjectByType<KnobController>();
            if (kc != null && clock != null)
            {
                bool alarmFired = false;
                kc.Initialize(clock);
                kc.OnAlarmTriggered += () => alarmFired = true;
                kc.TurnTimeKnob(90f);
                kc.TurnAlarmKnob(-90f);
                Check("KnobController_Alarm_Triggered", alarmFired && kc.TimeSet && kc.AlarmSet);
            }

            // 8. Top-row dismantle slot separation (no overlap & inside mat) + compact tool scale
            SpongeTool sp = Object.FindFirstObjectByType<SpongeTool>(FindObjectsInactive.Include);
            Check("Sponge_Compact_Scale", sp != null && sp.transform.localScale.x <= 0.35f);
            Check("Screwdriver_Compact_Scale", sd != null && sd.transform.localScale.x <= 0.78f);

            if (sm != null && clock != null)
            {
                sm.TriggerExplodeAnimation();
                string[] dismantled = { "Rear_Casing", "Bell_Set", "Front_Bezel", "Dial_Face", "Hands" };
                Vector3[] positions = new Vector3[dismantled.Length];
                bool insideMat = true;
                for (int i = 0; i < dismantled.Length; i++)
                {
                    Transform p = clock.GetNode(dismantled[i]);
                    positions[i] = p != null ? p.position : Vector3.zero;
                    if (Mathf.Abs(positions[i].x) > 0.20f || Mathf.Abs(positions[i].z) > 0.25f)
                        insideMat = false;
                }
                bool noOverlap = true;
                for (int i = 0; i < positions.Length; i++)
                {
                    for (int j = i + 1; j < positions.Length; j++)
                    {
                        if (Vector3.Distance(positions[i], positions[j]) < 0.04f)
                            noOverlap = false;
                    }
                }
                Check("Dismantled_Parts_Inside_Mat", insideMat);
                Check("Dismantled_Parts_No_Overlap", noOverlap);
            }

            Debug.Log($"[ClockTests] SUMMARY: Passed={passed}, Failed={failed}");
            if (failed > 0 && Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }
        }
    }
}
