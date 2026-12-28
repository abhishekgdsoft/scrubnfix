using UnityEngine;

namespace CrazyRepair.Clock
{
    /// <summary>
    /// Persists unlocked level index and best star ratings (1..3) per level via PlayerPrefs.
    /// </summary>
    public static class SaveSystem
    {
        private const string UnlockedLevelKey = "ScrubNFix_UnlockedLevel";
        private const string StarsPrefix = "ScrubNFix_LevelStars_";

        public static int GetUnlockedLevel() => Mathf.Max(1, PlayerPrefs.GetInt(UnlockedLevelKey, 1));

        public static void UnlockLevel(int levelIndex)
        {
            if (levelIndex > GetUnlockedLevel())
            {
                PlayerPrefs.SetInt(UnlockedLevelKey, levelIndex);
                PlayerPrefs.Save();
            }
        }

        public static int GetStars(int levelIndex) => PlayerPrefs.GetInt(StarsPrefix + levelIndex, 0);

        public static void SaveStars(int levelIndex, int stars)
        {
            stars = Mathf.Clamp(stars, 1, 3);
            if (stars > GetStars(levelIndex))
            {
                PlayerPrefs.SetInt(StarsPrefix + levelIndex, stars);
                PlayerPrefs.Save();
            }
        }
    }
}
