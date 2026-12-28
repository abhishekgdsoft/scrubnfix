using System.Collections.Generic;
using UnityEngine;

namespace CrazyRepair.CameraLevel
{
    /// <summary>
    /// Resolves and caches all exact SNAPFIX 35 Camera GLB nodes, re-parents the GLB root-sibling
    /// Mirror node safely inside Camera, records original & exploded poses, validates zero null
    /// references, and swaps broken meshes/materials for matching correct nodes by name.
    /// </summary>
    public class CameraController : MonoBehaviour
    {
        public static readonly string[] RequiredGroups =
        {
            "Body_Shell", "Top_Plate", "Viewfinder", "Flash_Unit",
            "Lens_Assembly", "Shutter_Mechanism", "Film_Chamber", "Back_Door", "Screws"
        };

        public static readonly string[] CriticalNodes =
        {
            "Body_Shell_Mesh", "Strap_Lug_L", "Strap_Lug_R",
            "Top_Plate_Shell", "Brand_Plate", "Shutter_Collar", "Shutter_Button", "Rewind_Knob", "Advance_Lever",
            "Prism", "Eyepiece_Ring", "Eyepiece_Glass",
            "Mirror",
            "Flash_Housing", "Flash_Reflector", "Flash_Bulb", "Flash_Capacitor", "Flash_Diffuser",
            "Lens_Mount", "Lens_Tube", "Focus_Ring", "Aperture_Ring", "Lens_Retaining_Ring",
            "Lens_Glass_Front", "Lens_Glass_Mid", "Lens_Glass_Rear",
            "Aperture_Blade_1", "Aperture_Blade_2", "Aperture_Blade_3",
            "Aperture_Blade_4", "Aperture_Blade_5", "Aperture_Blade_6",
            "Lens_Screw_1", "Lens_Screw_2", "Lens_Screw_3",
            "Mechanism_Plate", "Shutter_Blade_A", "Shutter_Blade_B", "Shutter_Spring",
            "Release_Lever", "Advance_Gear_1", "Advance_Gear_2", "Advance_Gear_3",
            "Film_Cartridge", "Film_Spool", "Film_Strip",
            "Back_Door_Panel", "Door_Window", "Hinge_Barrel_1", "Hinge_Barrel_2", "Door_Latch", "Back_Print",
            "Screw_1", "Screw_2", "Screw_3", "Screw_4"
        };

        public static readonly string[] GlowNodeNames =
        {
            "Glow_Lens_Crack", "Glow_Spring", "Glow_Gear", "Glow_Shutter"
        };

        // Verified directly from camera_broken_exploded.glb node matrices
        public static readonly Dictionary<string, Vector3> DefaultExplodedOffsets = new Dictionary<string, Vector3>
        {
            { "Body_Shell", Vector3.zero },
            { "Top_Plate", new Vector3(0f, 0.060f, 0f) },
            { "Viewfinder", new Vector3(0f, 0.032f, 0f) },
            { "Flash_Unit", new Vector3(0f, 0.095f, 0f) },
            { "Mirror", new Vector3(0f, 0.004f, 0.014f) },
            { "Lens_Assembly", new Vector3(0f, 0f, 0.080f) },
            { "Shutter_Mechanism", new Vector3(0f, 0f, -0.045f) },
            { "Film_Chamber", new Vector3(0f, 0f, -0.080f) },
            { "Back_Door", new Vector3(0.003f, 0f, -0.131f) },
            { "Screws", new Vector3(0f, 0f, 0.050f) },
            { "Glow_Lens", new Vector3(0f, 0f, 0.080f) },
            { "Glow_Mechanism", new Vector3(0f, 0f, -0.045f) }
        };

        [SerializeField] private GameObject correctReferencePrefab;
        [SerializeField] private Transform mirrorSiblingFallback;

        private readonly Dictionary<string, Transform> nodes = new Dictionary<string, Transform>();
        private readonly Dictionary<string, Vector3> originalLocalPos = new Dictionary<string, Vector3>();
        private readonly Dictionary<string, Quaternion> originalLocalRot = new Dictionary<string, Quaternion>();
        private readonly Dictionary<string, Vector3> originalLocalScale = new Dictionary<string, Vector3>();

        public GameObject CorrectReferencePrefab
        {
            get => correctReferencePrefab;
            set => correctReferencePrefab = value;
        }

        public Transform MirrorSiblingFallback
        {
            get => mirrorSiblingFallback;
            set => mirrorSiblingFallback = value;
        }

        public Transform BodyShellGroup => GetNode("Body_Shell");
        public Transform BodyShellMesh => GetNode("Body_Shell_Mesh");
        public Transform TopPlateGroup => GetNode("Top_Plate");
        public Transform ShutterButton => GetNode("Shutter_Button");
        public Transform AdvanceLever => GetNode("Advance_Lever");
        public Transform ViewfinderGroup => GetNode("Viewfinder");
        public Transform Mirror => GetNode("Mirror");
        public Transform FlashUnitGroup => GetNode("Flash_Unit");
        public Transform FlashBulb => GetNode("Flash_Bulb");
        public Transform LensAssemblyGroup => GetNode("Lens_Assembly");
        public Transform LensRetainingRing => GetNode("Lens_Retaining_Ring");
        public Transform LensGlassFront => GetNode("Lens_Glass_Front");
        public Transform LensScrew3 => GetNode("Lens_Screw_3");
        public Transform ShutterMechanismGroup => GetNode("Shutter_Mechanism");
        public Transform ShutterBladeA => GetNode("Shutter_Blade_A");
        public Transform ShutterBladeB => GetNode("Shutter_Blade_B");
        public Transform ShutterSpring => GetNode("Shutter_Spring");
        public Transform AdvanceGear1 => GetNode("Advance_Gear_1");
        public Transform AdvanceGear2 => GetNode("Advance_Gear_2");
        public Transform AdvanceGear3 => GetNode("Advance_Gear_3");
        public Transform FilmChamberGroup => GetNode("Film_Chamber");
        public Transform FilmCartridge => GetNode("Film_Cartridge");
        public Transform FilmSpool => GetNode("Film_Spool");
        public Transform FilmStrip => GetNode("Film_Strip");
        public Transform BackDoorGroup => GetNode("Back_Door");
        public Transform BackDoorPanel => GetNode("Back_Door_Panel");
        public Transform DoorLatch => GetNode("Door_Latch");
        public Transform ScrewsGroup => GetNode("Screws");
        public Transform GlowLensGroup => GetNode("Glow_Lens");
        public Transform GlowMechanismGroup => GetNode("Glow_Mechanism");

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

            // Re-parent Mirror if glTFast imported it as a root sibling of Camera
            Transform cameraNode = FindChildNamed(transform, "Camera");
            Transform targetParent = cameraNode != null ? cameraNode : transform;
            Transform existingMirror = FindChildNamed(transform, "Mirror");
            if (existingMirror == null)
            {
                if (mirrorSiblingFallback != null)
                {
                    existingMirror = mirrorSiblingFallback;
                }
                else
                {
                    GameObject globalMirror = GameObject.Find("Mirror");
                    if (globalMirror != null) existingMirror = globalMirror.transform;
                }
                if (existingMirror != null && existingMirror.parent != targetParent && !existingMirror.IsChildOf(transform))
                {
                    existingMirror.SetParent(targetParent, true);
                }
            }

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
            if (string.IsNullOrEmpty(nodeName)) return null;
            if (nodes.Count == 0) CacheAllNodes();
            nodes.TryGetValue(nodeName, out Transform t);
            return t;
        }

        public Vector3 GetOriginalLocalPos(string nodeName) =>
            originalLocalPos.TryGetValue(nodeName, out Vector3 p) ? p : Vector3.zero;

        public Quaternion GetOriginalLocalRot(string nodeName) =>
            originalLocalRot.TryGetValue(nodeName, out Quaternion r) ? r : Quaternion.identity;

        public Vector3 GetOriginalLocalScale(string nodeName) =>
            originalLocalScale.TryGetValue(nodeName, out Vector3 s) ? s : Vector3.one;

        public Transform FindCorrectReferenceNode(string nodeName)
        {
            if (correctReferencePrefab == null || string.IsNullOrEmpty(nodeName)) return null;
            Transform[] all = correctReferencePrefab.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == nodeName) return all[i];
            }
            return null;
        }

        /// <summary>
        /// Swaps a broken node's mesh and materials with the identical node from camera_correct.glb.
        /// Optionally copies the clean transform pose.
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
            for (int i = 0; i < CriticalNodes.Length; i++)
            {
                if (!nodes.ContainsKey(CriticalNodes[i]))
                    missing.Add(CriticalNodes[i]);
            }
            return missing.Count;
        }

        private static Transform FindChildNamed(Transform root, string targetName)
        {
            if (root == null) return null;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == targetName) return all[i];
            }
            return null;
        }
    }
}
