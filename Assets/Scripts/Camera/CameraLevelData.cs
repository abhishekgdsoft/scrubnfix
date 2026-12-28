using System.Collections.Generic;
using UnityEngine;

namespace CrazyRepair.CameraLevel
{
    /// <summary>
    /// Reusable ScriptableObject holding level assets, fault definitions, scoring targets,
    /// and glTFast-imported rotation/screw axes for Level 4 (and future levels).
    /// </summary>
    [CreateAssetMenu(fileName = "CameraLevelData", menuName = "ScrubNFix/Camera/Level Data")]
    public class CameraLevelData : ScriptableObject
    {
        [Header("Level Metadata")]
        public int levelIndex = 3;
        public string levelTitle = "Level 4: Camera";
        public int targetFrameRate = 60;
        public int rewardCoins = 55;
        public float threeStarMaxSeconds = 360f;
        public int threeStarMaxMistakes = 2;

        [Header("Imported GLB Prefabs / Assets")]
        public GameObject brokenModel;
        public GameObject correctModel;
        public GameObject brokenExplodedModel;
        public GameObject correctExplodedModel;
        public Texture2D bodyDirtOverlayTexture;

        [Header("Data-Driven Axes (Verified After glTFast Import)")]
        public Vector3 frontScrewAxis = Vector3.forward;
        public Vector3 lensScrewAxis = Vector3.forward;
        public Vector3 mirrorHingeAxis = Vector3.right;
        public Vector3 backDoorHingeAxis = Vector3.up;

        [Header("Fault Definitions")]
        public List<CameraFaultData> faults = new List<CameraFaultData>();
    }
}
