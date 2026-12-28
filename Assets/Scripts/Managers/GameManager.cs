using System;
using UnityEngine;

namespace CrazyRepair.Managers
{
    /// <summary>
    /// Stores money, sound, vibration, and Level-Wise / Loop game mode preferences.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        private const string SoundPrefKey = "CrazyRepair_SoundEnabled";
        private const string VibrationPrefKey = "CrazyRepair_VibrationEnabled";
        private const string LoopModePrefKey = "CrazyRepair_LoopMode";
        private const string CurrentLevelPrefKey = "CrazyRepair_CurrentLevel";
        private const string HighestLevelPrefKey = "CrazyRepair_HighestLevel";
        private const string MoneyPrefKey = "CrazyRepair_Money";
        private const int DefaultMoney = 12;

        public static GameManager Instance { get; private set; }

        [Header("Player State")]
        [SerializeField] private int currentMoney = DefaultMoney;

        public int CurrentMoney => currentMoney;
        public bool IsSoundEnabled { get; private set; } = true;
        public bool IsVibrationEnabled { get; private set; } = true;
        public bool IsLoopMode { get; private set; } = false;
        public int CurrentLevelIndex { get; private set; } = 0;
        public int HighestUnlockedLevel { get; private set; } = 1;

        public event Action<int> OnMoneyChanged;
        public event Action<bool> OnSoundChanged;
        public event Action<bool> OnVibrationChanged;
        public event Action<bool> OnLoopModeChanged;
        public event Action OnProgressReset;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            currentMoney = Mathf.Max(0, PlayerPrefs.GetInt(MoneyPrefKey, DefaultMoney));
            IsSoundEnabled = PlayerPrefs.GetInt(SoundPrefKey, 1) == 1;
            IsVibrationEnabled = PlayerPrefs.GetInt(VibrationPrefKey, 1) == 1;
            IsLoopMode = PlayerPrefs.GetInt(LoopModePrefKey, 0) == 1;
            CurrentLevelIndex = PlayerPrefs.GetInt(CurrentLevelPrefKey, 0);
            HighestUnlockedLevel = Mathf.Max(1, PlayerPrefs.GetInt(HighestLevelPrefKey, 1));
            AudioListener.volume = IsSoundEnabled ? 1f : 0f;
        }

        public void SelectLevel(int levelIndex)
        {
            if (levelIndex < 0 || levelIndex > HighestUnlockedLevel)
                return;
            CurrentLevelIndex = levelIndex;
            PlayerPrefs.SetInt(CurrentLevelPrefKey, CurrentLevelIndex);
            PlayerPrefs.Save();
        }

        public void UnlockAndAdvanceNextLevel(int totalLevels = 4)
        {
            int next = GetNextLevelIndex(CurrentLevelIndex, totalLevels);
            if (next > HighestUnlockedLevel)
            {
                HighestUnlockedLevel = next;
                PlayerPrefs.SetInt(HighestLevelPrefKey, HighestUnlockedLevel);
            }
            CurrentLevelIndex = next;
            PlayerPrefs.SetInt(CurrentLevelPrefKey, CurrentLevelIndex);
            PlayerPrefs.Save();
        }

        public void AddMoney(int amount)
        {
            currentMoney = Mathf.Max(0, currentMoney + amount);
            PlayerPrefs.SetInt(MoneyPrefKey, currentMoney);
            PlayerPrefs.Save();
            OnMoneyChanged?.Invoke(currentMoney);
        }

        public bool TrySpendMoney(int cost)
        {
            if (currentMoney < cost)
                return false;

            currentMoney -= cost;
            PlayerPrefs.SetInt(MoneyPrefKey, currentMoney);
            PlayerPrefs.Save();
            OnMoneyChanged?.Invoke(currentMoney);
            return true;
        }

        public void ToggleSound()
        {
            IsSoundEnabled = !IsSoundEnabled;
            AudioListener.volume = IsSoundEnabled ? 1f : 0f;
            PlayerPrefs.SetInt(SoundPrefKey, IsSoundEnabled ? 1 : 0);
            PlayerPrefs.Save();
            OnSoundChanged?.Invoke(IsSoundEnabled);
        }

        public void ToggleVibration()
        {
            IsVibrationEnabled = !IsVibrationEnabled;
            PlayerPrefs.SetInt(VibrationPrefKey, IsVibrationEnabled ? 1 : 0);
            PlayerPrefs.Save();
            OnVibrationChanged?.Invoke(IsVibrationEnabled);
        }

        public void ToggleLoopMode()
        {
            SetLoopMode(!IsLoopMode);
        }

        public void SetLoopMode(bool enabled)
        {
            IsLoopMode = enabled;
            PlayerPrefs.SetInt(LoopModePrefKey, IsLoopMode ? 1 : 0);
            PlayerPrefs.Save();
            OnLoopModeChanged?.Invoke(IsLoopMode);
        }

        /// <summary>
        /// Returns the next level index based on Level-Wise vs Loop All Levels mode.
        /// </summary>
        public int GetNextLevelIndex(int currentLevelIndex, int totalLevels)
        {
            if (totalLevels <= 0) return 0;
            if (IsLoopMode)
                return (currentLevelIndex + 1) % totalLevels;

            return Mathf.Min(currentLevelIndex + 1, totalLevels - 1);
        }

        public void ResetProgress()
        {
            currentMoney = DefaultMoney;
            IsSoundEnabled = true;
            IsVibrationEnabled = true;
            IsLoopMode = false;
            CurrentLevelIndex = 0;
            HighestUnlockedLevel = 1;

            AudioListener.volume = 1f;
            PlayerPrefs.SetInt(MoneyPrefKey, DefaultMoney);
            PlayerPrefs.SetInt(SoundPrefKey, 1);
            PlayerPrefs.SetInt(VibrationPrefKey, 1);
            PlayerPrefs.SetInt(LoopModePrefKey, 0);
            PlayerPrefs.SetInt(CurrentLevelPrefKey, 0);
            PlayerPrefs.SetInt(HighestLevelPrefKey, 0);
            PlayerPrefs.Save();

            OnMoneyChanged?.Invoke(currentMoney);
            OnSoundChanged?.Invoke(IsSoundEnabled);
            OnVibrationChanged?.Invoke(IsVibrationEnabled);
            OnLoopModeChanged?.Invoke(IsLoopMode);
            OnProgressReset?.Invoke();
        }
    }
}
