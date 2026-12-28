using System.Collections.Generic;
using UnityEngine;

namespace CrazyRepair.Radio
{
    /// <summary>
    /// Resolves and caches all exact Retro Radio GLB node names (from radio.py),
    /// stores original local poses, provides exploded offsets, and swaps broken
    /// meshes/materials for correct ones by node name.
    /// </summary>
    public class RadioController : MonoBehaviour
    {
        public static readonly string[] RequiredGroups =
        {
            "Cabinet", "Front_Panel", "Dial", "Knobs", "Speaker",
            "Tuning_Mechanism", "Chassis", "Antenna", "Back_Panel", "Screws"
        };

        public static readonly Dictionary<string, Vector3> ExplodedOffsets = new Dictionary<string, Vector3>
        {
            { "Cabinet", new Vector3(0f, 0f, 0f) },
            { "Front_Panel", new Vector3(0f, 0f, 0.10f) },
            { "Dial", new Vector3(0f, 0f, 0.06f) },
            { "Knobs", new Vector3(0f, 0f, 0.14f) },
            { "Speaker", new Vector3(-0.09f, 0f, -0.12f) },
            { "Tuning_Mechanism", new Vector3(0.09f, 0f, -0.12f) },
            { "Chassis", new Vector3(0f, -0.10f, -0.06f) },
            { "Antenna", new Vector3(0f, 0.07f, -0.03f) },
            { "Back_Panel", new Vector3(0f, 0f, -0.20f) },
            { "Screws", new Vector3(0f, 0f, -0.23f) }
        };

        private readonly Dictionary<string, Transform> nodes = new Dictionary<string, Transform>();
        private readonly Dictionary<string, Vector3> originalLocalPos = new Dictionary<string, Vector3>();
        private readonly Dictionary<string, Quaternion> originalLocalRot = new Dictionary<string, Quaternion>();
        private readonly Dictionary<string, Vector3> originalLocalScale = new Dictionary<string, Vector3>();

        [SerializeField] private GameObject correctReferencePrefab;

        public GameObject CorrectReferencePrefab
        {
            get => correctReferencePrefab;
            set => correctReferencePrefab = value;
        }

        public Transform CabinetShell => GetNode("Cabinet_Shell");
        public Transform FrontPanelPlate => GetNode("Front_Panel_Plate");
        public Transform DialScale => GetNode("Dial_Scale");
        public Transform DialGlass => GetNode("Dial_Glass");
        public Transform DialNeedle => GetNode("Dial_Needle");
        public Transform TuningKnob => GetNode("Tuning_Knob");
        public Transform VolumeKnob => GetNode("Volume_Knob");
        public Transform VolumePot => GetNode("Volume_Pot");
        public Transform SpeakerCloth => GetNode("Speaker_Cloth");
        public Transform DialCord => GetNode("Dial_Cord");
        public Transform Tube1Glow => GetNode("Tube_1_Glow");
        public Transform Tube2Glass => GetNode("Tube_2_Glass");
        public Transform Tube2Glow => GetNode("Tube_2_Glow");
        public Transform AntennaUpper => GetNode("Antenna_Upper");
        public Transform BackPanelPlate => GetNode("Back_Panel_Plate");

        private void Awake()
        {
            CacheAllNodes();
        }

        public void CacheAllNodes()
        {
            nodes.Clear();
            originalLocalPos.Clear();
            originalLocalRot.Clear();
            originalLocalScale.Clear();

            Transform[] all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (!nodes.ContainsKey(t.name))
                {
                    nodes[t.name] = t;
                    originalLocalPos[t.name] = t.localPosition;
                    originalLocalRot[t.name] = t.localRotation;
                    originalLocalScale[t.name] = t.localScale;
                }
            }
        }

        public Transform GetNode(string nodeName)
        {
            if (nodes.Count == 0) CacheAllNodes();
            nodes.TryGetValue(nodeName, out Transform t);
            return t;
        }

        public Vector3 GetOriginalLocalPos(string nodeName)
        {
            return originalLocalPos.TryGetValue(nodeName, out Vector3 p) ? p : Vector3.zero;
        }

        public Quaternion GetOriginalLocalRot(string nodeName)
        {
            return originalLocalRot.TryGetValue(nodeName, out Quaternion r) ? r : Quaternion.identity;
        }

        public Vector3 GetOriginalLocalScale(string nodeName)
        {
            return originalLocalScale.TryGetValue(nodeName, out Vector3 s) ? s : Vector3.one;
        }

        public Transform FindCorrectReferenceNode(string nodeName)
        {
            if (correctReferencePrefab == null) return null;
            Transform[] all = correctReferencePrefab.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i].name == nodeName) return all[i];
            return null;
        }

        /// <summary>
        /// Replaces a broken mesh, material, and local pose with the matching node from radio_correct.glb.
        /// </summary>
        public bool SwapToCorrectNode(string nodeName, bool copyTransform = false)
        {
            Transform broken = GetNode(nodeName);
            Transform correct = FindCorrectReferenceNode(nodeName);
            if (broken == null || correct == null) return false;

            MeshFilter bMf = broken.GetComponent<MeshFilter>();
            MeshFilter cMf = correct.GetComponent<MeshFilter>();
            if (bMf != null && cMf != null && cMf.sharedMesh != null)
                bMf.sharedMesh = cMf.sharedMesh;

            MeshRenderer bMr = broken.GetComponent<MeshRenderer>();
            MeshRenderer cMr = correct.GetComponent<MeshRenderer>();
            if (bMr != null && cMr != null && cMr.sharedMaterials != null && cMr.sharedMaterials.Length > 0)
                bMr.sharedMaterials = cMr.sharedMaterials;

            if (copyTransform)
            {
                broken.localPosition = correct.localPosition;
                broken.localRotation = correct.localRotation;
                broken.localScale = correct.localScale;
            }
            return true;
        }

        public int ValidateRequiredNodes(out List<string> missing)
        {
            if (nodes.Count == 0) CacheAllNodes();
            missing = new List<string>();
            for (int i = 0; i < RequiredGroups.Length; i++)
            {
                if (!nodes.ContainsKey(RequiredGroups[i]))
                    missing.Add(RequiredGroups[i]);
            }
            string[] critical =
            {
                "Cabinet_Shell", "Front_Panel_Plate", "Dial_Scale", "Dial_Glass", "Dial_Needle",
                "Tuning_Knob", "Volume_Knob", "Volume_Pot", "Speaker_Cloth", "Dial_Cord",
                "Pulley_1", "Pulley_2", "Pulley_3", "Tuning_Shaft",
                "Tube_1_Glow", "Tube_2_Glass", "Tube_2_Glow",
                "Antenna_Upper", "Back_Panel_Plate",
                "Screw_1", "Screw_2", "Screw_3", "Screw_4"
            };
            for (int i = 0; i < critical.Length; i++)
            {
                if (!nodes.ContainsKey(critical[i]))
                    missing.Add(critical[i]);
            }
            return missing.Count;
        }
    }
}
