using System;
using CrazyRepair.Managers;
using UnityEngine;

namespace CrazyRepair.Clock
{
    /// <summary>
    /// Represents one repairable defect on the broken Twin-Bell Alarm Clock.
    /// Fires OnCompleted when fixed and swaps the node to its clean/correct mesh.
    /// </summary>
    public class DefectTask : MonoBehaviour
    {
        public enum DefectType
        {
            StraightenMinuteHand,
            AttachSecondHand,
            SeatGear5,
            WindMainspring,
            FixRightBellAndStud,
            StraightenHammer,
            StraightenRightLeg,
            ReplaceCrackedGlass
        }

        [SerializeField] private string defectId;
        [SerializeField] private string displayName;
        [SerializeField] private DefectType defectType;
        [SerializeField] private float progress; // 0..1

        private ClockController clock;
        private bool isCompleted;

        public string DefectId => defectId;
        public string DisplayName => displayName;
        public DefectType Type => defectType;
        public bool IsCompleted => isCompleted;
        public float Progress => progress;

        public event Action<DefectTask> OnCompleted;

        public void Initialize(ClockController controller, string id, string label, DefectType type)
        {
            clock = controller;
            defectId = id;
            displayName = label;
            defectType = type;
            progress = 0f;
            isCompleted = false;
        }

        public void AdvanceProgress(float delta)
        {
            if (isCompleted) return;
            progress = Mathf.Clamp01(progress + delta);
            if (progress >= 1f)
            {
                CompleteDefect();
            }
        }

        public void CompleteDefect()
        {
            if (isCompleted) return;
            isCompleted = true;
            progress = 1f;

            if (clock != null)
            {
                switch (defectType)
                {
                    case DefectType.StraightenMinuteHand:
                        clock.SwapPartFromCorrect("Hand_Minute");
                        break;
                    case DefectType.AttachSecondHand:
                        Transform brokenPiece = clock.HandSecondBrokenPiece;
                        if (brokenPiece != null) brokenPiece.gameObject.SetActive(false);
                        clock.SwapPartFromCorrect("Hand_Second");
                        break;
                    case DefectType.SeatGear5:
                        clock.SwapPartFromCorrect("Gear_5");
                        break;
                    case DefectType.WindMainspring:
                        clock.SwapPartFromCorrect("Mainspring");
                        break;
                    case DefectType.FixRightBellAndStud:
                        clock.SwapPartFromCorrect("Bell_Stud_Right");
                        clock.SwapPartFromCorrect("Bell_Right");
                        break;
                    case DefectType.StraightenHammer:
                        clock.SwapPartFromCorrect("Hammer");
                        break;
                    case DefectType.StraightenRightLeg:
                        clock.SwapPartFromCorrect("Leg_Right");
                        clock.SwapPartFromCorrect("Foot_Right");
                        break;
                    case DefectType.ReplaceCrackedGlass:
                        clock.SwapPartFromCorrect("Glass", swapMaterials: true);
                        break;
                }
            }

            if (Application.isPlaying)
            {
                HapticFeedbackManager.EnsureInstance().PlaySnap();
                RepairAudioManager.EnsureInstance().PlaySnapClick();
            }

            OnCompleted?.Invoke(this);
        }
    }
}
