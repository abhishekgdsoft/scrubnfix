using System;
using UnityEngine;

namespace CrazyRepair.Clock
{
    /// <summary>
    /// Data-driven level definition so the Twin-Bell Alarm Clock, Brick Game,
    /// Cuckoo Clock, or Pocket Watch can share the same repair framework.
    /// </summary>
    [CreateAssetMenu(fileName = "LevelData", menuName = "ScrubNFix/Level Data")]
    public class LevelData : ScriptableObject
    {
        [Serializable]
        public struct DefectDefinition
        {
            public string id;
            public string displayName;
            public string targetNodeName;
            public bool startsCompleted;
        }

        [Header("Level Identity")]
        public string levelName = "Level 2: Twin-Bell Alarm Clock";
        public int levelIndex = 1;

        [Header("3D Models / Prefabs")]
        public GameObject brokenModel;
        public GameObject correctModel;
        public GameObject brokenExplodedModel;
        public GameObject correctExplodedModel;
        public Texture2D casingDirtOverlay;

        [Header("Defects & Scoring")]
        public DefectDefinition[] defects;
        public Vector3 parStarsSeconds = new Vector3(180f, 120f, 75f); // 1, 2, 3 star thresholds
        public int targetFrameRate = 60;
    }
}
