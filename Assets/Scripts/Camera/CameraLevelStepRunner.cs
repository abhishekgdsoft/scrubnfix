using System.Collections.Generic;
using UnityEngine;

namespace CrazyRepair.CameraLevel
{
    /// <summary>
    /// Tracks the 13-step ScrubNFix Level 4 Camera checklist and overall progress 0..1.
    /// </summary>
    public class CameraLevelStepRunner : MonoBehaviour
    {
        public static readonly string[] StepLabels =
        {
            "1. Tap Flash to reveal hidden damage",
            "2. Unscrew front Screw_1..4",
            "3. Disassemble Camera groups",
            "4. Unscrew Lens_Screw_1..3",
            "5. Replace Lens Glass & refit Lens Screws",
            "6. Fix Shutter Blade, Spring, Gear & Lever",
            "7. Reset Mirror to 45\u00B0",
            "8. Replace Flash Bulb",
            "9. Reseat Film Cartridge & Strip",
            "10. Close & latch Back Door",
            "11. Clean all parts to 95%",
            "12. Reassemble & tighten front screws",
            "13. Press Shutter Button to test!"
        };

        private readonly HashSet<int> completedSteps = new HashSet<int>();
        public int CompletedCount => completedSteps.Count;
        public float Progress01 => StepLabels.Length > 0 ? Mathf.Clamp01((float)completedSteps.Count / StepLabels.Length) : 1f;

        public void ResetSteps() => completedSteps.Clear();

        public void MarkStepDone(int oneBasedStep)
        {
            if (oneBasedStep >= 1 && oneBasedStep <= StepLabels.Length)
                completedSteps.Add(oneBasedStep);
        }

        public bool IsStepDone(int oneBasedStep) => completedSteps.Contains(oneBasedStep);

        public string GetNextStepLabel()
        {
            for (int i = 1; i <= StepLabels.Length; i++)
            {
                if (!completedSteps.Contains(i)) return StepLabels[i - 1];
            }
            return "All steps complete!";
        }
    }
}
