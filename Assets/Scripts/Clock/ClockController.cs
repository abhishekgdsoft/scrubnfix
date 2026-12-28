using System.Collections.Generic;
using UnityEngine;

namespace CrazyRepair.Clock
{
    /// <summary>
    /// Resolves and caches every named node in the Twin-Bell Alarm Clock hierarchy by exact name
    /// (zero null references) and provides mesh/material swapping against the correct reference model.
    /// </summary>
    public class ClockController : MonoBehaviour
    {
        public static readonly string[] RequiredCommonNodes =
        {
            "Clock",
            "Front_Bezel", "Bezel_Ring", "Glass",
            "Dial_Face", "Dial_Disc",
            "Hands", "Hand_Alarm", "Hand_Hour", "Hand_Minute", "Hand_Second", "Hands_Center_Cap",
            "Movement", "Movement_Plate",
            "Gear_1", "Gear_2", "Gear_3", "Gear_4", "Gear_5", "Gear_6",
            "Balance_Wheel", "Mainspring",
            "Bell_Set", "Bell_Left", "Bell_Right", "Bell_Stud_Left", "Bell_Stud_Right", "Hammer",
            "Rear_Casing", "Rear_Shell", "Leg_Left", "Leg_Right", "Foot_Left", "Foot_Right",
            "Knob_Time", "Knob_Alarm", "Wind_Key", "Nameplate",
            "Screws", "Screw_1", "Screw_2", "Screw_3", "Screw_4"
        };

        public const string BrokenSecondPieceName = "Hand_Second_Broken_Piece";

        // Local exploded offsets in meters (matching spec cm values)
        public static readonly Vector3 OffsetFrontBezel = new Vector3(0f, 0f, 0.09f);
        public static readonly Vector3 OffsetHands = new Vector3(0f, 0f, 0.06f);
        public static readonly Vector3 OffsetDialFace = new Vector3(0f, 0f, 0.035f);
        public static readonly Vector3 OffsetMovement = Vector3.zero;
        public static readonly Vector3 OffsetRearCasing = new Vector3(0f, 0f, -0.06f);
        public static readonly Vector3 OffsetScrews = new Vector3(0f, 0f, -0.09f);
        public static readonly Vector3 OffsetBellSet = new Vector3(0f, 0.04f, 0f);

        private readonly Dictionary<string, Transform> nodes = new Dictionary<string, Transform>();
        private readonly Dictionary<string, Transform> correctNodes = new Dictionary<string, Transform>();
        private readonly Dictionary<string, Vector3> assembledLocalPositions = new Dictionary<string, Vector3>();
        private readonly Dictionary<string, Quaternion> assembledLocalRotations = new Dictionary<string, Quaternion>();

        [SerializeField] private GameObject correctReferencePrefab;

        public Transform RootClock => GetNode("Clock");
        public Transform FrontBezel => GetNode("Front_Bezel");
        public Transform BezelRing => GetNode("Bezel_Ring");
        public Transform Glass => GetNode("Glass");
        public Transform DialFace => GetNode("Dial_Face");
        public Transform DialDisc => GetNode("Dial_Disc");
        public Transform Hands => GetNode("Hands");
        public Transform HandAlarm => GetNode("Hand_Alarm");
        public Transform HandHour => GetNode("Hand_Hour");
        public Transform HandMinute => GetNode("Hand_Minute");
        public Transform HandSecond => GetNode("Hand_Second");
        public Transform HandsCenterCap => GetNode("Hands_Center_Cap");
        public Transform HandSecondBrokenPiece => GetNode(BrokenSecondPieceName);
        public Transform Movement => GetNode("Movement");
        public Transform MovementPlate => GetNode("Movement_Plate");
        public Transform BalanceWheel => GetNode("Balance_Wheel");
        public Transform Mainspring => GetNode("Mainspring");
        public Transform BellSet => GetNode("Bell_Set");
        public Transform BellLeft => GetNode("Bell_Left");
        public Transform BellRight => GetNode("Bell_Right");
        public Transform BellStudLeft => GetNode("Bell_Stud_Left");
        public Transform BellStudRight => GetNode("Bell_Stud_Right");
        public Transform Hammer => GetNode("Hammer");
        public Transform RearCasing => GetNode("Rear_Casing");
        public Transform RearShell => GetNode("Rear_Shell");
        public Transform LegLeft => GetNode("Leg_Left");
        public Transform LegRight => GetNode("Leg_Right");
        public Transform KnobTime => GetNode("Knob_Time");
        public Transform KnobAlarm => GetNode("Knob_Alarm");
        public Transform WindKey => GetNode("Wind_Key");
        public Transform ScrewsGroup => GetNode("Screws");

        public void Initialize(GameObject correctRefPrefab = null)
        {
            if (correctRefPrefab != null) correctReferencePrefab = correctRefPrefab;
            CacheHierarchy(transform, nodes, cacheAssembledPose: true);
            if (correctReferencePrefab != null)
            {
                CacheHierarchy(correctReferencePrefab.transform, correctNodes, cacheAssembledPose: false);
            }
        }

        private void Awake()
        {
            if (nodes.Count == 0)
                Initialize(correctReferencePrefab);
        }

        private void CacheHierarchy(Transform root, Dictionary<string, Transform> map, bool cacheAssembledPose)
        {
            map.Clear();
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (!map.ContainsKey(t.name))
                {
                    map[t.name] = t;
                }
                if (cacheAssembledPose && !assembledLocalPositions.ContainsKey(t.name))
                {
                    assembledLocalPositions[t.name] = t.localPosition;
                    assembledLocalRotations[t.name] = t.localRotation;
                }
            }
        }

        public Transform GetNode(string nodeName)
        {
            if (nodes.Count == 0) CacheHierarchy(transform, nodes, cacheAssembledPose: true);
            if (nodes.TryGetValue(nodeName, out Transform t)) return t;
            if (nodeName == "Clock") return transform;
            return null;
        }

        public Transform GetCorrectNode(string nodeName)
        {
            if (correctNodes.Count == 0 && correctReferencePrefab != null)
                CacheHierarchy(correctReferencePrefab.transform, correctNodes, cacheAssembledPose: false);
            return correctNodes.TryGetValue(nodeName, out Transform t) ? t : null;
        }

        public bool ValidateAllNodes(bool requireBrokenPiece, out List<string> missingNodes)
        {
            missingNodes = new List<string>();
            for (int i = 0; i < RequiredCommonNodes.Length; i++)
            {
                if (GetNode(RequiredCommonNodes[i]) == null)
                    missingNodes.Add(RequiredCommonNodes[i]);
            }
            if (requireBrokenPiece && GetNode(BrokenSecondPieceName) == null)
                missingNodes.Add(BrokenSecondPieceName);
            return missingNodes.Count == 0;
        }

        public Vector3 GetAssembledLocalPosition(string nodeName)
        {
            return assembledLocalPositions.TryGetValue(nodeName, out Vector3 p) ? p : Vector3.zero;
        }

        public Quaternion GetAssembledLocalRotation(string nodeName)
        {
            return assembledLocalRotations.TryGetValue(nodeName, out Quaternion r) ? r : Quaternion.identity;
        }

        /// <summary>
        /// Replaces a repaired part's mesh and local transform with the matching node from clock_correct.
        /// </summary>
        public bool SwapPartFromCorrect(string nodeName, bool swapMaterials = false)
        {
            Transform target = GetNode(nodeName);
            Transform src = GetCorrectNode(nodeName);
            if (target == null || src == null) return false;

            MeshFilter targetMf = target.GetComponent<MeshFilter>();
            MeshFilter srcMf = src.GetComponent<MeshFilter>();
            if (targetMf != null && srcMf != null && srcMf.sharedMesh != null)
            {
                targetMf.sharedMesh = srcMf.sharedMesh;
            }

            if (swapMaterials)
            {
                MeshRenderer targetMr = target.GetComponent<MeshRenderer>();
                MeshRenderer srcMr = src.GetComponent<MeshRenderer>();
                if (targetMr != null && srcMr != null)
                {
                    targetMr.sharedMaterials = srcMr.sharedMaterials;
                }
            }

            target.localPosition = src.localPosition;
            target.localRotation = src.localRotation;
            target.localScale = src.localScale;
            return true;
        }
    }
}
