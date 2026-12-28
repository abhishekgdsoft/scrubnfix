using UnityEngine;

namespace CrazyRepair.Clock
{
    /// <summary>
    /// Controls Gear_1..Gear_6 and Balance_Wheel:
    /// Only spins continuously when all 6 gears are meshed (Gear_5 seated).
    /// Supports flick-to-test and live running during POWER_ON.
    /// </summary>
    public class GearTrain : MonoBehaviour
    {
        [SerializeField] private float baseSpeedDegPerSec = 90f;

        private Transform[] gears = new Transform[6];
        private Transform balanceWheel;
        private bool isMeshed;
        private bool isRunning;
        private float flickVelocity;

        public bool IsMeshed => isMeshed;

        public void Initialize(ClockController clock)
        {
            if (clock == null) return;
            for (int i = 0; i < 6; i++)
                gears[i] = clock.GetNode("Gear_" + (i + 1));
            balanceWheel = clock.BalanceWheel;
        }

        public void SetMeshed(bool meshed) => isMeshed = meshed;
        public void SetRunning(bool running) => isRunning = running;

        public void FlickTest(float impulseDegPerSec = 360f)
        {
            if (!isMeshed) return;
            flickVelocity = impulseDegPerSec;
        }

        private void Update()
        {
            if (!isMeshed) return;

            float speed = isRunning ? baseSpeedDegPerSec : flickVelocity;
            if (Mathf.Abs(speed) < 0.5f) return;

            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < gears.Length; i++)
            {
                if (gears[i] == null) continue;
                float dir = (i % 2 == 0) ? 1f : -1f;
                gears[i].Rotate(Vector3.forward, dir * speed * dt, Space.Self);
            }

            if (balanceWheel != null)
            {
                float osc = Mathf.Sin(Time.unscaledTime * 16f) * 35f;
                balanceWheel.localRotation = Quaternion.Euler(0f, 0f, osc);
            }

            if (!isRunning && flickVelocity > 0f)
            {
                flickVelocity = Mathf.Max(0f, flickVelocity - 240f * dt);
            }
        }
    }
}
