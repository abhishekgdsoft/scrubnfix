using System;
using System.Collections.Generic;
using UnityEngine;

namespace CrazyRepair.CameraLevel
{
    /// <summary>
    /// Tracks completion of all 10 mechanical/optical SNAPFIX 35 camera faults,
    /// Flash-reveal unlock state for Faults 1, 4, and 5, and player mistake count.
    /// </summary>
    public class CameraFaultTracker : MonoBehaviour
    {
        public class FaultRuntimeState
        {
            public string id;
            public string displayName;
            public string brokenNodeName;
            public string correctNodeName;
            public CameraFixType fixType;
            public bool requiresFlashReveal;
            public string hint;
            public float holdDuration;
            public bool isRevealed;
            public bool isFixed;
        }

        private readonly List<FaultRuntimeState> faults = new List<FaultRuntimeState>();
        public IReadOnlyList<FaultRuntimeState> Faults => faults;
        public int Mistakes { get; private set; }

        public event Action<FaultRuntimeState> OnFaultCompleted;
        public event Action OnAllFaultsCompleted;

        public void InitializeFromDefaultsOrData(CameraLevelData data)
        {
            faults.Clear();
            Mistakes = 0;

            if (data != null && data.faults != null && data.faults.Count > 0)
            {
                for (int i = 0; i < data.faults.Count; i++)
                {
                    CameraFaultData fd = data.faults[i];
                    if (fd == null || fd.fixType == CameraFixType.Clean) continue;
                    faults.Add(new FaultRuntimeState
                    {
                        id = fd.id,
                        displayName = fd.displayName,
                        brokenNodeName = fd.brokenNodeName,
                        correctNodeName = string.IsNullOrEmpty(fd.correctNodeName) ? fd.brokenNodeName : fd.correctNodeName,
                        fixType = fd.fixType,
                        requiresFlashReveal = fd.requiresFlashReveal,
                        hint = fd.hint,
                        holdDuration = Mathf.Max(0.4f, fd.holdDuration),
                        isRevealed = !fd.requiresFlashReveal,
                        isFixed = false
                    });
                }
                return;
            }

            // Built-in fallback matching exact ScrubNFix Level 4 Camera spec (all 10 mechanical faults)
            AddDefault("lens_glass", "Lens Glass", "Lens_Glass_Front", CameraFixType.Replace, true, "Hold cracked Lens Glass to replace!");
            AddDefault("lens_screw_3", "Lens Screw 3", "Lens_Screw_3", CameraFixType.Reattach, false, "Use Screwdriver on popped Lens Screw 3!");
            AddDefault("shutter_blade_b", "Shutter Blade B", "Shutter_Blade_B", CameraFixType.Reset, false, "Hold Shutter Blade B to align parallel!");
            AddDefault("shutter_spring", "Shutter Spring", "Shutter_Spring", CameraFixType.Replace, true, "Hold snapped Shutter Spring to replace!");
            AddDefault("advance_gear_2", "Advance Gear 2", "Advance_Gear_2", CameraFixType.Replace, true, "Hold damaged Advance Gear 2 to replace!");
            AddDefault("advance_lever", "Advance Lever", "Advance_Lever", CameraFixType.Straighten, false, "Hold bent Advance Lever to straighten!");
            AddDefault("mirror", "Reflex Mirror", "Mirror", CameraFixType.Reset, false, "Hold stuck Mirror to lower to 45\u00B0!");
            AddDefault("flash_bulb", "Flash Bulb", "Flash_Bulb", CameraFixType.Replace, false, "Hold burnt Flash Bulb to replace!");
            AddDefault("film_strip", "Film Cartridge & Strip", "Film_Strip", CameraFixType.Reseat, false, "Hold Film Strip to reseat & thread!");
            AddDefault("back_door", "Back Door & Latch", "Door_Latch", CameraFixType.CloseAndLatch, false, "Hold Door Latch to close & lock Back Door!");
        }

        private void AddDefault(string id, string label, string node, CameraFixType type, bool flashReq, string hint)
        {
            faults.Add(new FaultRuntimeState
            {
                id = id,
                displayName = label,
                brokenNodeName = node,
                correctNodeName = node,
                fixType = type,
                requiresFlashReveal = flashReq,
                hint = hint,
                holdDuration = 0.75f,
                isRevealed = !flashReq,
                isFixed = false
            });
        }

        public void MarkFlashRevealed()
        {
            for (int i = 0; i < faults.Count; i++)
                faults[i].isRevealed = true;
        }

        public void RecordMistake() => Mistakes++;

        public int FixedCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < faults.Count; i++) if (faults[i].isFixed) c++;
                return c;
            }
        }

        public bool AllFixed
        {
            get
            {
                for (int i = 0; i < faults.Count; i++) if (!faults[i].isFixed) return false;
                return true;
            }
        }

        public FaultRuntimeState GetFaultById(string id)
        {
            for (int i = 0; i < faults.Count; i++)
                if (faults[i].id == id) return faults[i];
            return null;
        }

        public FaultRuntimeState GetFirstPendingFault()
        {
            for (int i = 0; i < faults.Count; i++)
                if (!faults[i].isFixed) return faults[i];
            return null;
        }

        public void MarkFixed(FaultRuntimeState fault)
        {
            if (fault == null || fault.isFixed) return;
            fault.isFixed = true;
            OnFaultCompleted?.Invoke(fault);
            if (AllFixed) OnAllFaultsCompleted?.Invoke();
        }
    }
}
