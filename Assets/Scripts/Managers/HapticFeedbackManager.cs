using UnityEngine;

namespace CrazyRepair.Managers
{
    /// <summary>
    /// Low-latency Android haptic feedback manager for ScrubNFix.
    /// Respects GameManager.Instance.IsVibrationEnabled and safely no-ops in Unity Editor.
    /// </summary>
    public class HapticFeedbackManager : MonoBehaviour
    {
        public static HapticFeedbackManager Instance { get; private set; }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject vibrator;
        private static AndroidJavaClass vibrationEffectClass;
        private static int androidApiLevel;
        private static bool androidInitDone;
#endif

        public static HapticFeedbackManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("HapticFeedbackManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<HapticFeedbackManager>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitializeAndroidVibrator();
        }

        private void InitializeAndroidVibrator()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (false) Handheld.Vibrate(); // Ensures Unity includes android.permission.VIBRATE in APK manifest
            if (androidInitDone) return;
            androidInitDone = true;
            try
            {
                using (AndroidJavaClass version = new AndroidJavaClass("android.os.Build$VERSION"))
                {
                    androidApiLevel = version.GetStatic<int>("SDK_INT");
                }
                using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (activity != null)
                    {
                        vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    }
                }
                if (androidApiLevel >= 26)
                {
                    vibrationEffectClass = new AndroidJavaClass("android.os.VibrationEffect");
                }
            }
            catch
            {
                vibrator = null;
            }
#endif
        }

        private bool CanVibrate()
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsVibrationEnabled)
                return false;
            return true;
        }

        /// <summary>
        /// Triggers a short, crisp haptic pulse in milliseconds (Android API 26+ uses VibrationEffect).
        /// </summary>
        public void VibrateMs(long milliseconds, int amplitude = 128)
        {
            if (!CanVibrate()) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (!androidInitDone) InitializeAndroidVibrator();
                if (vibrator == null) return;

                if (androidApiLevel >= 26 && vibrationEffectClass != null)
                {
                    int clampedAmp = Mathf.Clamp(amplitude, 1, 255);
                    using (AndroidJavaObject effect = vibrationEffectClass.CallStatic<AndroidJavaObject>(
                        "createOneShot", milliseconds, clampedAmp))
                    {
                        vibrator.Call("vibrate", effect);
                    }
                }
                else
                {
                    vibrator.Call("vibrate", milliseconds);
                }
            }
            catch
            {
                // Ignore device-specific vibrator permission/hardware exceptions
            }
#endif
        }

        /// <summary>Micro-pulse when screwdriver tip first touches a screw head.</summary>
        public void PlayTipContact() => VibrateMs(15, 130);

        /// <summary>Light rhythmic tick while holding the screwdriver on a screw.</summary>
        public void PlayRatchetPulse() => VibrateMs(10, 95);

        /// <summary>Medium pop pulse when a screw finishes unscrewing or tightening.</summary>
        public void PlayScrewPop() => VibrateMs(28, 185);

        /// <summary>Crisp snap pulse when a component locks into its assembly position.</summary>
        public void PlaySnap() => VibrateMs(24, 165);

        /// <summary>Subtle micro-pulse during sponge scrubbing.</summary>
        public void PlayScrubTick() => VibrateMs(8, 70);

        /// <summary>Stronger warning pulse on wrong-order placement.</summary>
        public void PlayError() => VibrateMs(42, 215);
    }
}
