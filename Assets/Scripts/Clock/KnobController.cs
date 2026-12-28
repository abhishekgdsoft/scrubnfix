using System;
using UnityEngine;

namespace CrazyRepair.Clock
{
    /// <summary>
    /// Handles circular drags on Knob_Time (adjusts Hand_Hour/Hand_Minute)
    /// and Knob_Alarm (adjusts Hand_Alarm) during POWER_ON.
    /// </summary>
    public class KnobController : MonoBehaviour
    {
        private ClockController clock;
        private float currentMinuteAngle;
        private float alarmTargetAngle = 180f;
        private bool alarmTriggered;

        public bool TimeSet { get; private set; }
        public bool AlarmSet { get; private set; }

        public event Action OnAlarmTriggered;

        public void Initialize(ClockController controller)
        {
            clock = controller;
        }

        public void TurnTimeKnob(float deltaDegrees)
        {
            if (clock == null) return;
            if (clock.KnobTime != null) clock.KnobTime.Rotate(Vector3.forward, deltaDegrees, Space.Self);
            currentMinuteAngle += deltaDegrees;
            if (clock.HandMinute != null) clock.HandMinute.Rotate(Vector3.forward, deltaDegrees, Space.Self);
            if (clock.HandHour != null) clock.HandHour.Rotate(Vector3.forward, deltaDegrees / 12f, Space.Self);
            if (Mathf.Abs(deltaDegrees) > 5f) TimeSet = true;
            CheckAlarmArrival();
        }

        public void TurnAlarmKnob(float deltaDegrees)
        {
            if (clock == null) return;
            if (clock.KnobAlarm != null) clock.KnobAlarm.Rotate(Vector3.forward, deltaDegrees, Space.Self);
            alarmTargetAngle += deltaDegrees;
            if (clock.HandAlarm != null) clock.HandAlarm.Rotate(Vector3.forward, deltaDegrees, Space.Self);
            if (Mathf.Abs(deltaDegrees) > 5f) AlarmSet = true;
            CheckAlarmArrival();
        }

        public void TickSecondHand(float deltaSeconds)
        {
            if (clock == null || clock.HandSecond == null) return;
            float deg = -6f * deltaSeconds;
            clock.HandSecond.Rotate(Vector3.forward, deg, Space.Self);
            currentMinuteAngle += deg / 60f;
            CheckAlarmArrival();
        }

        public void TriggerAlarmFromKnobTap()
        {
            if (alarmTriggered) return;
            if (clock != null)
            {
                if (clock.KnobTime != null) clock.KnobTime.Rotate(Vector3.forward, 45f, Space.Self);
                if (clock.KnobAlarm != null) clock.KnobAlarm.Rotate(Vector3.forward, 45f, Space.Self);
            }
            TimeSet = true;
            AlarmSet = true;
            alarmTriggered = true;
            OnAlarmTriggered?.Invoke();
        }

        private void CheckAlarmArrival()
        {
            if (alarmTriggered || !TimeSet || !AlarmSet) return;
            if (Mathf.Abs(Mathf.DeltaAngle(currentMinuteAngle, alarmTargetAngle)) <= 20f)
            {
                alarmTriggered = true;
                OnAlarmTriggered?.Invoke();
            }
        }
    }
}
