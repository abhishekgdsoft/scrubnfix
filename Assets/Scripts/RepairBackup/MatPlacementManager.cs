using System.Collections.Generic;
using UnityEngine;

namespace CrazyRepair.RepairBackup
{
    /// <summary>
    /// Top-down smart placement manager for the blue repair mat.
    /// Dynamically computes non-overlapping slots from mat dimensions and tracks occupancy,
    /// keeping the main gadget centered, detached parts organized, and screws in the Parts Bowl.
    /// </summary>
    public class MatPlacementManager : MonoBehaviour
    {
        public enum SlotRole
        {
            BackCover,
            Motherboard,
            DisplayScreen,
            ButtonPanel,
            ExtraPart
        }

        [Header("Mat Dimensions & Center")]
        [SerializeField] private Vector2 matHalfExtents = new Vector2(0.165f, 0.195f);
        [SerializeField] private float surfaceY = 0.012f;
        [SerializeField] private Transform screwBowlAnchor;

        private readonly Dictionary<SlotRole, Vector3> slotPositions = new Dictionary<SlotRole, Vector3>();
        private readonly Dictionary<SlotRole, GameObject> occupants = new Dictionary<SlotRole, GameObject>();

        public Transform ScrewBowlAnchor => screwBowlAnchor;
        public Vector2 MatHalfExtents => matHalfExtents;

        public void Configure(Vector2 halfExtents, float matSurfaceY, Transform bowlAnchor)
        {
            matHalfExtents = halfExtents;
            surfaceY = matSurfaceY;
            screwBowlAnchor = bowlAnchor;
            RebuildSlots();
        }

        private void Awake()
        {
            RebuildSlots();
        }

        public Vector2 GetSafeVisibleHalfExtents()
        {
            Camera cam = Camera.main;
            if (cam == null) return matHalfExtents;

            Plane matPlane = new Plane(Vector3.up, new Vector3(0f, surfaceY, 0f));
            Ray leftRay = cam.ViewportPointToRay(new Vector3(0.12f, 0.50f, 0f));
            Ray rightRay = cam.ViewportPointToRay(new Vector3(0.88f, 0.50f, 0f));
            Ray bottomRay = cam.ViewportPointToRay(new Vector3(0.50f, 0.24f, 0f));
            Ray topRay = cam.ViewportPointToRay(new Vector3(0.50f, 0.78f, 0f));

            float safeX = matHalfExtents.x;
            float safeZ = matHalfExtents.y;

            if (matPlane.Raycast(leftRay, out float el) && matPlane.Raycast(rightRay, out float er))
            {
                float halfW = Mathf.Abs(rightRay.GetPoint(er).x - leftRay.GetPoint(el).x) * 0.5f;
                if (halfW > 0.04f) safeX = Mathf.Min(matHalfExtents.x, halfW);
            }
            if (matPlane.Raycast(bottomRay, out float eb) && matPlane.Raycast(topRay, out float et))
            {
                float halfH = Mathf.Abs(topRay.GetPoint(et).z - bottomRay.GetPoint(eb).z) * 0.5f;
                if (halfH > 0.05f) safeZ = Mathf.Min(matHalfExtents.y, halfH);
            }

            return new Vector2(safeX, safeZ);
        }

        public void RebuildSlots()
        {
            slotPositions.Clear();
            Camera cam = Camera.main;
            if (cam != null)
            {
                Plane matPlane = new Plane(Vector3.up, new Vector3(0f, surfaceY, 0f));
                SlotRole[] rowRoles = { SlotRole.Motherboard, SlotRole.DisplayScreen, SlotRole.ButtonPanel, SlotRole.BackCover };
                float[] viewXs = { 0.31f, 0.49f, 0.67f, 0.85f };
                bool allOk = true;
                for (int i = 0; i < rowRoles.Length; i++)
                {
                    Ray r = cam.ViewportPointToRay(new Vector3(viewXs[i], 0.68f, 0f));
                    if (matPlane.Raycast(r, out float enter))
                        slotPositions[rowRoles[i]] = r.GetPoint(enter);
                    else
                        allOk = false;
                }
                Ray extraRay = cam.ViewportPointToRay(new Vector3(0.50f, 0.30f, 0f));
                if (allOk && matPlane.Raycast(extraRay, out float ee))
                {
                    slotPositions[SlotRole.ExtraPart] = extraRay.GetPoint(ee);
                    return;
                }
            }

            Vector2 safe = GetSafeVisibleHalfExtents();
            // Fallback horizontal top-row shelf above the centered workspace
            float topZ = safe.y * 0.68f;
            slotPositions[SlotRole.DisplayScreen] = new Vector3(-safe.x * 0.22f, surfaceY, topZ);
            slotPositions[SlotRole.ButtonPanel]   = new Vector3( safe.x * 0.12f, surfaceY, topZ);
            slotPositions[SlotRole.Motherboard]   = new Vector3( safe.x * 0.46f, surfaceY, topZ);
            slotPositions[SlotRole.BackCover]     = new Vector3( safe.x * 0.80f, surfaceY, topZ);
            slotPositions[SlotRole.ExtraPart]     = new Vector3( 0.00f,         surfaceY, -safe.y * 0.60f);
        }

        public Vector3 RequestSlotPosition(SlotRole preferred, GameObject part)
        {
            if (slotPositions.Count == 0) RebuildSlots();

            if (!IsSlotOccupiedByOther(preferred, part))
            {
                occupants[preferred] = part;
                return slotPositions[preferred];
            }

            foreach (SlotRole role in slotPositions.Keys)
            {
                if (!IsSlotOccupiedByOther(role, part))
                {
                    occupants[role] = part;
                    return slotPositions[role];
                }
            }

            return new Vector3(matHalfExtents.x * 0.5f, surfaceY, -matHalfExtents.y * 0.5f);
        }

        public void ReleaseSlot(GameObject part)
        {
            if (part == null) return;
            List<SlotRole> toClear = new List<SlotRole>();
            foreach (var kvp in occupants)
            {
                if (kvp.Value == part) toClear.Add(kvp.Key);
            }
            for (int i = 0; i < toClear.Count; i++)
                occupants.Remove(toClear[i]);
        }

        public Vector3 GetScrewStorageWorldPosition(int screwIndex)
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                Plane matPlane = new Plane(Vector3.up, new Vector3(0f, surfaceY + 0.004f, 0f));
                float vx = (screwIndex % 2 == 0) ? 0.11f : 0.17f;
                float vy = (screwIndex / 2 == 0) ? 0.84f : 0.79f;
                Ray r = cam.ViewportPointToRay(new Vector3(vx, vy, 0f));
                if (matPlane.Raycast(r, out float enter))
                    return r.GetPoint(enter);
            }

            // Fallback fixed top-left corner storage area inside the camera-safe mat bounds.
            Vector2 safe = GetSafeVisibleHalfExtents();
            Vector3 storageOrigin = new Vector3(-safe.x * 0.78f, surfaceY + 0.004f, safe.y * 0.84f);
            int col = screwIndex % 2;
            int row = screwIndex / 2;
            float spacingX = 0.016f;
            float spacingZ = 0.020f;
            return storageOrigin + new Vector3(col * spacingX, 0f, -row * spacingZ);
        }

        /// <summary>
        /// Returns 4 non-overlapping perimeter slots inside the camera-safe mat bounds
        /// around the centered Front Casing during manual reassembly.
        /// </summary>
        public Vector3 GetReassemblyCornerSlot(SlotRole role)
        {
            Vector2 safe = GetSafeVisibleHalfExtents();
            float x = safe.x * 0.64f;
            float z = safe.y * 0.62f;
            switch (role)
            {
                case SlotRole.DisplayScreen: return new Vector3(-x, surfaceY,  z);
                case SlotRole.Motherboard:   return new Vector3( x, surfaceY,  z);
                case SlotRole.BackCover:     return new Vector3(-x, surfaceY, -z);
                case SlotRole.ButtonPanel:   return new Vector3( x, surfaceY, -z);
                default:                     return new Vector3(0f, surfaceY, -safe.y * 0.72f);
            }
        }

        private bool IsSlotOccupiedByOther(SlotRole role, GameObject requester)
        {
            return occupants.TryGetValue(role, out GameObject existing) && existing != null && existing != requester;
        }
    }
}
