using CrazyRepair.Managers;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CrazyRepair.Clock
{
    /// <summary>
    /// Active Screwdriver tool controller for the Twin-Bell Clock level:
    /// - Engages only Screw_1 .. Screw_4 via circular drag (CCW to unscrew, CW to screw back).
    /// - Using it on a non-screw object jiggles the object and shows a soft hint.
    /// </summary>
    public class ScrewdriverTool : MonoBehaviour
    {
        [SerializeField] private Camera worldCamera;
        [SerializeField] private Transform[] screwTraySlots;
        [SerializeField] private PartMover partMover;
        [SerializeField] private System.Action<string> onWrongTargetHint;

        public bool IsActiveTool { get; set; }
        public bool IsReinstallMode { get; set; }
        public bool IsEngaged => activeScrew != null;

        private ClockScrewInteractable activeScrew;
        private bool isDraggingTool;
        private Vector2 prevPointerPos;
        private int nextTrayIndex;
        [SerializeField] private HandInputController handInput;

        private void Awake()
        {
            if (handInput == null) handInput = FindFirstObjectByType<HandInputController>();
        }

        public void Configure(Camera cam, PartMover mover, Transform[] traySlots, System.Action<string> wrongHintCallback, HandInputController hand = null)
        {
            worldCamera = cam;
            partMover = mover;
            screwTraySlots = traySlots;
            onWrongTargetHint = wrongHintCallback;
            handInput = hand;
        }

        private void Update()
        {
            if (!IsActiveTool) return;
            Pointer ptr = Pointer.current;
            if (ptr == null) return;
            Camera cam = worldCamera != null ? worldCamera : Camera.main;
            if (cam == null) return;

            Vector2 pos = ptr.position.ReadValue();
            if (ptr.press.wasPressedThisFrame)
            {
                if (UnityEngine.EventSystems.EventSystem.current != null &&
                    UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
                    return;

                prevPointerPos = pos;
                Ray ray = cam.ScreenPointToRay(pos);
                bool hitSelf = IsPointerOverSelf(ray);
                ClockScrewInteractable foundScrew = FindScrewUnderRay(ray, out Vector3 hitPoint);

                if (foundScrew != null)
                {
                    activeScrew = foundScrew;
                    isDraggingTool = true;
                    transform.position = hitPoint - cam.transform.forward * 0.045f;
                    if (handInput != null) handInput.IsToolBusy = true;
                }
                else if (hitSelf)
                {
                    activeScrew = null;
                    isDraggingTool = true;
                    if (handInput != null) handInput.IsToolBusy = true;
                }
                else
                {
                    // Touch started on Clock or empty mat -> let HandInputController rotate Clock alone
                    activeScrew = null;
                    isDraggingTool = false;
                    if (handInput != null) handInput.IsToolBusy = false;
                }
            }
            else if (ptr.press.isPressed && isDraggingTool && activeScrew != null)
            {
                Vector3 screwScreen = cam.WorldToScreenPoint(activeScrew.transform.position);
                Vector2 center = new Vector2(screwScreen.x, screwScreen.y);
                Vector2 a = prevPointerPos - center;
                Vector2 b = pos - center;
                prevPointerPos = pos;

                float deltaDeg = (a.sqrMagnitude > 4f && b.sqrMagnitude > 4f) ? Vector2.SignedAngle(a, b) : 0f;
                // Support both circular drag AND steady hold-to-turn so mobile users never get stuck
                float holdAssistDeg = Time.unscaledDeltaTime * 720f * (IsReinstallMode ? -1f : 1f);
                float effectiveDeg = Mathf.Abs(deltaDeg) > 1.5f ? deltaDeg : holdAssistDeg;

                Transform slot = screwTraySlots != null && screwTraySlots.Length > 0
                    ? screwTraySlots[nextTrayIndex % screwTraySlots.Length]
                    : null;
                var before = activeScrew.State;
                activeScrew.ApplyCircularDegrees(effectiveDeg, IsReinstallMode, slot);
                if (before != activeScrew.State && activeScrew.State == ClockScrewInteractable.ScrewState.RemovedInTray)
                {
                    nextTrayIndex++;
                    activeScrew = null;
                }
                else if (before != activeScrew.State && activeScrew.State == ClockScrewInteractable.ScrewState.Installed)
                {
                    activeScrew = null;
                }
            }
            else if (ptr.press.isPressed && isDraggingTool && activeScrew == null)
            {
                // Brick-Game-style 3D drag: smooth X/Z across workbench + downward surface ray so tip hovers cleanly above Clock
                Plane hoverPlane = new Plane(Vector3.up, new Vector3(0f, 0.055f, 0f));
                Ray ray = cam.ScreenPointToRay(pos);
                if (hoverPlane.Raycast(ray, out float enter))
                {
                    Vector3 pt = ray.GetPoint(enter);
                    pt.x = Mathf.Clamp(pt.x, -0.20f, 0.20f);
                    pt.z = Mathf.Clamp(pt.z, -0.24f, 0.24f);
                    float surfaceY = SampleClockSurfaceY(pt);
                    pt.y = Mathf.Max(0.055f, surfaceY);
                    transform.position = Vector3.Lerp(transform.position, pt, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
                }
                ClockScrewInteractable screwUnderDrag = FindScrewUnderRay(ray, out _);
                if (screwUnderDrag == null) screwUnderDrag = FindScrewAtTip();
                if (screwUnderDrag != null)
                {
                    activeScrew = screwUnderDrag;
                    HapticFeedbackManager.EnsureInstance().PlayTipContact();
                }
            }
            else if (ptr.press.wasReleasedThisFrame)
            {
                activeScrew = null;
                isDraggingTool = false;
                if (handInput != null) handInput.IsToolBusy = false;
            }
        }

        private bool IsPointerOverSelf(Ray ray)
        {
            RaycastHit[] hits = Physics.SphereCastAll(ray, 0.018f, 10f, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].transform.IsChildOf(transform)) return true;
            }
            return false;
        }

        private float SampleClockSurfaceY(Vector3 worldXZ)
        {
            float highestY = 0.055f;
            CrazyRepair.Repair.ScrewdriverTipSensor tip = GetComponentInChildren<CrazyRepair.Repair.ScrewdriverTipSensor>(true);
            Vector3 tipXZ = tip != null ? worldXZ + (tip.transform.position - transform.position) : worldXZ;

            SampleDown(worldXZ, ref highestY);
            if (tip != null) SampleDown(tipXZ, ref highestY);
            return highestY;
        }

        private void SampleDown(Vector3 pt, ref float highestY)
        {
            Ray downRay = new Ray(new Vector3(pt.x, 0.6f, pt.z), Vector3.down);
            RaycastHit[] hits = Physics.RaycastAll(downRay, 1.0f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].transform.IsChildOf(transform)) continue;
                if (hits[i].point.y + 0.004f > highestY)
                    highestY = hits[i].point.y + 0.004f;
            }
        }

        private ClockScrewInteractable FindScrewAtTip()
        {
            CrazyRepair.Repair.ScrewdriverTipSensor tip = GetComponentInChildren<CrazyRepair.Repair.ScrewdriverTipSensor>(true);
            if (tip == null) return null;
            Collider[] cols = Physics.OverlapSphere(tip.transform.position, 0.022f, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i].transform.IsChildOf(transform)) continue;
                ClockScrewInteractable screw = cols[i].GetComponentInParent<ClockScrewInteractable>();
                if (screw != null)
                {
                    bool valid = (!IsReinstallMode && screw.State == ClockScrewInteractable.ScrewState.Installed) ||
                                 (IsReinstallMode && screw.State == ClockScrewInteractable.ScrewState.RemovedInTray);
                    if (valid) return screw;
                }
            }
            return null;
        }

        private ClockScrewInteractable FindScrewUnderRay(Ray ray, out Vector3 hitPoint)
        {
            hitPoint = Vector3.zero;
            RaycastHit[] hits = Physics.SphereCastAll(ray, 0.018f, 10f, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].transform.IsChildOf(transform)) continue;
                ClockScrewInteractable screw = hits[i].transform.GetComponentInParent<ClockScrewInteractable>();
                if (screw != null)
                {
                    bool valid = (!IsReinstallMode && screw.State == ClockScrewInteractable.ScrewState.Installed) ||
                                 (IsReinstallMode && screw.State == ClockScrewInteractable.ScrewState.RemovedInTray);
                    if (valid)
                    {
                        hitPoint = hits[i].point;
                        return screw;
                    }
                }
            }
            return null;
        }
    }
}
