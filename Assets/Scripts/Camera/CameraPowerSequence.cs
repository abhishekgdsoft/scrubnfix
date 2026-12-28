using System;
using System.Collections;
using CrazyRepair.Managers;
using UnityEngine;

namespace CrazyRepair.CameraLevel
{
    /// <summary>
    /// Level 4 Camera Power-On test sequence triggered by tapping Shutter_Button:
    /// Mirror flips up -> Shutter_Blade_A/B fire -> Flash_Bulb illuminates ->
    /// shutter audio + white photo-flash cut -> gentle turntable -> callback for Level Complete UI.
    /// </summary>
    public class CameraPowerSequence : MonoBehaviour
    {
        public void PlaySequence(CameraController cameraCtrl, CameraAetherFlash flash, Action onFinished)
        {
            StartCoroutine(SequenceRoutine(cameraCtrl, flash, onFinished));
        }

        private IEnumerator SequenceRoutine(CameraController ctrl, CameraAetherFlash flash, Action onFinished)
        {
            if (ctrl == null)
            {
                onFinished?.Invoke();
                yield break;
            }

            Transform shutterBtn = ctrl.ShutterButton;
            Transform mirror = ctrl.Mirror;
            Transform bladeA = ctrl.ShutterBladeA;
            Transform bladeB = ctrl.ShutterBladeB;
            Transform flashBulb = ctrl.FlashBulb;

            // 1. Depress shutter button briefly
            Vector3 btnStart = shutterBtn != null ? shutterBtn.localPosition : Vector3.zero;
            if (shutterBtn != null)
            {
                float t = 0f;
                while (t < 0.12f)
                {
                    t += Time.unscaledDeltaTime;
                    shutterBtn.localPosition = Vector3.Lerp(btnStart, btnStart + new Vector3(0f, -0.004f, 0f), t / 0.12f);
                    yield return null;
                }
            }

            // 2. Flip Mirror up (~45 deg -> ~80 deg)
            Quaternion mirStart = mirror != null ? mirror.localRotation : Quaternion.identity;
            Quaternion mirUp = mirStart * Quaternion.Euler(-35f, 0f, 0f);
            if (mirror != null)
            {
                float t = 0f;
                while (t < 0.14f)
                {
                    t += Time.unscaledDeltaTime;
                    mirror.localRotation = Quaternion.Slerp(mirStart, mirUp, t / 0.14f);
                    yield return null;
                }
            }

            // 3. Fire Shutter Blades + Flash Bulb + shutter SFX + white photo-flash cut
            if (Application.isPlaying)
            {
                try
                {
                    RepairAudioManager.EnsureInstance().PlayPowerOnChime();
                    HapticFeedbackManager.EnsureInstance().PlayScrewPop();
                }
                catch { }
            }
            if (flash != null) flash.PlayShutterFlashCut(0.24f);

            Renderer bulbRend = flashBulb != null ? flashBulb.GetComponent<Renderer>() : null;
            Material bulbMat = bulbRend != null ? bulbRend.material : null;
            if (bulbMat != null)
            {
                bulbMat.EnableKeyword("_EMISSION");
                if (bulbMat.HasProperty("_EmissionColor")) bulbMat.SetColor("_EmissionColor", Color.white * 4.5f);
            }

            Vector3 aStart = bladeA != null ? bladeA.localPosition : Vector3.zero;
            Vector3 bStart = bladeB != null ? bladeB.localPosition : Vector3.zero;
            float st = 0f;
            while (st < 0.18f)
            {
                st += Time.unscaledDeltaTime;
                float wave = Mathf.Sin(Mathf.Clamp01(st / 0.18f) * Mathf.PI);
                if (bladeA != null) bladeA.localPosition = aStart + new Vector3(-0.012f * wave, 0f, 0f);
                if (bladeB != null) bladeB.localPosition = bStart + new Vector3(0.012f * wave, 0f, 0f);
                yield return null;
            }
            if (bladeA != null) bladeA.localPosition = aStart;
            if (bladeB != null) bladeB.localPosition = bStart;
            if (mirror != null) mirror.localRotation = mirStart;
            if (shutterBtn != null) shutterBtn.localPosition = btnStart;
            if (bulbMat != null && bulbMat.HasProperty("_EmissionColor")) bulbMat.SetColor("_EmissionColor", Color.black);

            // 4. Short hero turntable spin
            Transform root = ctrl.transform;
            Quaternion startRot = root.rotation;
            float tt = 0f;
            const float spinDur = 1.4f;
            while (tt < spinDur)
            {
                tt += Time.unscaledDeltaTime;
                float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(tt / spinDur), 2f);
                root.rotation = startRot * Quaternion.Euler(0f, ease * 360f, 0f);
                yield return null;
            }
            root.rotation = startRot;
            onFinished?.Invoke();
        }
    }
}
