using System.Collections.Generic;
using UnityEngine;

namespace CrazyRepair.Managers
{
    /// <summary>
    /// Zero-dependency procedural audio manager for Crazy Repair Game.
    /// Plays cozy workshop background music and tactile repair SFX (screwdriver, nutbolts,
    /// part detach, sponge scrub, snap-fit, power-on chime, and level complete fanfare),
    /// with optional custom clip overrides from Resources/Audio/.
    /// </summary>
    public class RepairAudioManager : MonoBehaviour
    {
        public static RepairAudioManager Instance { get; private set; }

        private AudioSource bgmSource;
        private AudioSource sfxSource;
        private readonly Dictionary<string, AudioClip> clipCache = new Dictionary<string, AudioClip>();
        private float lastScrubTime = -10f;

        private const int SampleRate = 22050;

        public static RepairAudioManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("RepairAudioManager");
            Instance = go.AddComponent<RepairAudioManager>();
            if (Application.isPlaying)
                DontDestroyOnLoad(go);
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
            if (Application.isPlaying)
                DontDestroyOnLoad(gameObject);

            bgmSource = gameObject.AddComponent<AudioSource>();
            bgmSource.loop = true;
            bgmSource.playOnAwake = false;
            bgmSource.volume = 0.16f;

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.loop = false;
            sfxSource.playOnAwake = false;
            sfxSource.volume = 0.70f;
        }

        private static bool CanPlayAudio()
        {
            if (!Application.isPlaying) return false;
            return GameManager.Instance == null || GameManager.Instance.IsSoundEnabled;
        }

        public void PlayWorkshopBGM()
        {
            if (!CanPlayAudio() || bgmSource == null) return;
            if (bgmSource.isPlaying && bgmSource.clip != null) return;

            AudioClip bgm = GetOrCreateClip("WorkshopBGM", BuildWorkshopBgmClip);
            if (bgm == null) return;
            bgmSource.clip = bgm;
            bgmSource.Play();
        }

        public void StopBGM()
        {
            if (bgmSource != null && bgmSource.isPlaying)
                bgmSource.Stop();
        }

        public void PlayButtonClick() => PlaySfx("UI_Click", BuildClickClip, 0.35f);
        public void PlayScrewTap() => PlaySfx("Screw_Tap", BuildScrewTapClip, 0.45f);
        public void PlayRatchetTick() => PlaySfx("Ratchet_Tick", BuildRatchetTickClip, 0.32f);
        public void PlayScrewPop() => PlaySfx("Screw_Pop", BuildScrewPopClip, 0.55f);
        public void PlayScrewTorque() => PlaySfx("Screw_Torque", BuildScrewTorqueClip, 0.55f);
        public void PlayPartDetach() => PlaySfx("Part_Detach", BuildPartDetachClip, 0.45f);
        public void PlayCleanCompleteDing() => PlaySfx("Clean_Ding", BuildCleanDingClip, 0.60f);
        public void PlaySnapClick() => PlaySfx("Snap_Click", BuildSnapClickClip, 0.55f);
        public void PlayWrongOrderBuzz() => PlaySfx("Wrong_Buzz", BuildWrongBuzzClip, 0.42f);
        public void PlayPowerOnChime() => PlaySfx("PowerOn_Chime", BuildPowerOnClip, 0.65f);
        public void PlayVictoryFanfare() => PlaySfx("Victory_Fanfare", BuildVictoryClip, 0.70f);
        public void PlayGearClick() => PlaySfx("Clock_GearClick", BuildGearClickClip, 0.45f);
        public void PlaySpringTwang() => PlaySfx("Clock_SpringTwang", BuildSpringTwangClip, 0.50f);
        public void PlayTickTock() => PlaySfx("Clock_TickTock", BuildTickTockClip, 0.35f);
        public void PlayBellRing() => PlaySfx("Clock_BellRing", BuildBellRingClip, 0.65f);

        public void PlaySpongeScrub()
        {
            if (!CanPlayAudio()) return;
            if (Time.unscaledTime - lastScrubTime < 0.14f) return;
            lastScrubTime = Time.unscaledTime;
            PlaySfx("Sponge_Scrub", BuildSpongeScrubClip, 0.28f);
        }

        private void PlaySfx(string key, System.Func<AudioClip> generator, float volume)
        {
            if (!CanPlayAudio() || sfxSource == null) return;
            AudioClip clip = GetOrCreateClip(key, generator);
            if (clip != null)
                sfxSource.PlayOneShot(clip, volume);
        }

        private AudioClip GetOrCreateClip(string key, System.Func<AudioClip> generator)
        {
            if (clipCache.TryGetValue(key, out AudioClip cached) && cached != null)
                return cached;

            AudioClip custom = Resources.Load<AudioClip>("Audio/" + key);
            AudioClip result = custom != null ? custom : generator?.Invoke();
            if (result != null)
                clipCache[key] = result;
            return result;
        }

        private static AudioClip BuildWorkshopBgmClip()
        {
            // Cozy 88 BPM 8-second loop (C - Am - F - G warm marimba arpeggio)
            float duration = 8.0f;
            int len = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[len];

            float[][] chords =
            {
                new[] { 261.63f, 329.63f, 392.00f, 523.25f }, // C
                new[] { 220.00f, 261.63f, 329.63f, 440.00f }, // Am
                new[] { 174.61f, 220.00f, 261.63f, 349.23f }, // F
                new[] { 196.00f, 246.94f, 293.66f, 392.00f }  // G
            };

            float stepDur = 0.5f; // 16 notes across 8s
            for (int step = 0; step < 16; step++)
            {
                int chordIdx = step / 4;
                float freq = chords[chordIdx][step % 4];
                int startSample = Mathf.RoundToInt(step * stepDur * SampleRate);
                int noteLen = Mathf.RoundToInt(0.45f * SampleRate);

                for (int i = 0; i < noteLen && (startSample + i) < len; i++)
                {
                    float t = (float)i / SampleRate;
                    float env = Mathf.Exp(-t * 4.8f) * Mathf.Min(1f, t / 0.012f);
                    float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.65f +
                                 Mathf.Sin(2f * Mathf.PI * freq * 2f * t) * 0.12f;
                    data[startSample + i] += tone * env * 0.28f;
                }
            }

            AudioClip clip = AudioClip.Create("WorkshopBGM", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildToneSequence(string name, float[] freqs, float noteDur, float decay, float amp)
        {
            int noteSamples = Mathf.RoundToInt(SampleRate * noteDur);
            int len = noteSamples * freqs.Length;
            float[] data = new float[len];
            for (int n = 0; n < freqs.Length; n++)
            {
                int offset = n * noteSamples;
                float f = freqs[n];
                for (int i = 0; i < noteSamples; i++)
                {
                    float t = (float)i / SampleRate;
                    float env = Mathf.Exp(-t * decay) * Mathf.Min(1f, t / 0.004f);
                    data[offset + i] = Mathf.Sin(2f * Mathf.PI * f * t) * env * amp;
                }
            }
            AudioClip clip = AudioClip.Create(name, len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildClickClip() => BuildToneSequence("UI_Click", new[] { 740f }, 0.045f, 35f, 0.35f);
        private static AudioClip BuildScrewTapClip() => BuildToneSequence("Screw_Tap", new[] { 1280f }, 0.04f, 45f, 0.35f);
        private static AudioClip BuildRatchetTickClip() => BuildToneSequence("Ratchet_Tick", new[] { 1650f, 1100f }, 0.022f, 65f, 0.30f);
        private static AudioClip BuildScrewPopClip() => BuildToneSequence("Screw_Pop", new[] { 520f, 880f }, 0.055f, 24f, 0.40f);
        private static AudioClip BuildScrewTorqueClip() => BuildToneSequence("Screw_Torque", new[] { 980f, 1420f }, 0.045f, 30f, 0.42f);
        private static AudioClip BuildPartDetachClip() => BuildToneSequence("Part_Detach", new[] { 440f, 660f }, 0.06f, 20f, 0.35f);
        private static AudioClip BuildCleanDingClip() => BuildToneSequence("Clean_Ding", new[] { 880f, 1318.5f }, 0.11f, 14f, 0.45f);
        private static AudioClip BuildSnapClickClip() => BuildToneSequence("Snap_Click", new[] { 880f, 1174.66f }, 0.045f, 28f, 0.45f);
        private static AudioClip BuildWrongBuzzClip() => BuildToneSequence("Wrong_Buzz", new[] { 210f, 175f }, 0.09f, 14f, 0.40f);
        private static AudioClip BuildPowerOnClip() => BuildToneSequence("PowerOn_Chime", new[] { 523.25f, 659.25f, 783.99f, 1046.50f }, 0.09f, 12f, 0.42f);
        private static AudioClip BuildVictoryClip() => BuildToneSequence("Victory_Fanfare", new[] { 523.25f, 659.25f, 783.99f, 1046.50f, 1318.51f }, 0.11f, 10f, 0.45f);
        private static AudioClip BuildGearClickClip() => BuildToneSequence("Clock_GearClick", new[] { 1900f, 1250f }, 0.025f, 55f, 0.38f);
        private static AudioClip BuildSpringTwangClip() => BuildToneSequence("Clock_SpringTwang", new[] { 240f, 360f, 480f }, 0.07f, 16f, 0.40f);
        private static AudioClip BuildTickTockClip() => BuildToneSequence("Clock_TickTock", new[] { 1500f }, 0.025f, 70f, 0.32f);
        private static AudioClip BuildBellRingClip() => BuildToneSequence("Clock_BellRing", new[] { 2200f, 2450f, 2200f, 2450f, 2200f, 2450f }, 0.10f, 18f, 0.48f);

        private static AudioClip BuildSpongeScrubClip()
        {
            int len = Mathf.RoundToInt(SampleRate * 0.09f);
            float[] data = new float[len];
            System.Random rng = new System.Random(42);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / len;
                float env = Mathf.Sin(t * Mathf.PI);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.72f + white * 0.28f;
                data[i] = lp * env * 0.32f;
            }
            AudioClip clip = AudioClip.Create("Sponge_Scrub", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
