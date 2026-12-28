using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CrazyRepair.Clock
{
    /// <summary>
    /// Allows the player to drag detached clock sub-assemblies from the top-row mat slots
    /// back onto the centered clock during REASSEMBLE (2 cm snap tolerance).
    /// </summary>
    public class PartDragger : MonoBehaviour
    {
        [SerializeField] private Camera worldCamera;
        [SerializeField] private ClockGameStateMachine stateMachine;
        [SerializeField] private ClockController clock;
        [SerializeField] private HandInputController handInput;

        private static readonly HashSet<string> ReassembleParts = new HashSet<string>
        {
            "Rear_Casing", "Movement", "Dial_Face", "Hands", "Front_Bezel", "Bell_Set"
        };

        private Transform draggedPart;
        private string draggedPartName;
        private Vector3 startWorldPos;
        private Vector2 pressStartPos;
        private bool suspendedArcball;
        private Plane dragPlane = new Plane(Vector3.up, new Vector3(0f, 0.045f, 0f));

        public void Configure(Camera cam, ClockGameStateMachine sm, ClockController ctrl, HandInputController hand)
        {
            worldCamera = cam;
            stateMachine = sm;
            clock = ctrl;
            handInput = hand;
        }

        private void Update()
        {
            if (stateMachine == null || stateMachine.CurrentPhase != ClockGameStateMachine.ClockPhase.Reassemble) return;
            if (handInput != null && handInput.IsToolHeld) return;

            Pointer ptr = Pointer.current;
            if (ptr == null) return;
            Camera cam = worldCamera != null ? worldCamera : Camera.main;
            if (cam == null) return;

            Vector2 pos = ptr.position.ReadValue();
            if (ptr.press.wasPressedThisFrame)
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
                Ray ray = cam.ScreenPointToRay(pos);
                if (Physics.Raycast(ray, out RaycastHit hit, 10f))
                {
                    Transform candidate = FindReassembleAncestor(hit.transform);
                    // Ignore Rear_Casing once it is already auto-placed as the base
                    if (candidate != null && candidate.parent == clock?.transform)
                        candidate = null;
                    if (candidate != null)
                    {
                        draggedPart = candidate;
                        draggedPartName = candidate.name;
                        startWorldPos = candidate.position;
                        pressStartPos = pos;
                        float planeY = clock != null ? clock.transform.position.y : candidate.position.y;
                        dragPlane = new Plane(Vector3.up, new Vector3(0f, planeY, 0f));
                        if (handInput != null)
                        {
                            handInput.InputEnabled = false;
                            suspendedArcball = true;
                        }
                    }
                }
            }
            else if (ptr.press.isPressed && draggedPart != null)
            {
                Ray ray = cam.ScreenPointToRay(pos);
                if (dragPlane.Raycast(ray, out float enter))
                {
                    draggedPart.position = ray.GetPoint(enter);
                    Vector3 targetLocal = clock != null ? clock.GetAssembledLocalPosition(draggedPartName) : Vector3.zero;
                    Vector3 targetWorld = clock != null ? clock.transform.TransformPoint(targetLocal) : targetLocal;
                    if (Vector3.Distance(draggedPart.position, targetWorld) <= 0.055f)
                    {
                        if (stateMachine.TrySnapReassemblePart(draggedPartName))
                        {
                            ReleaseDrag(restore: false);
                        }
                    }
                }
            }
            else if (ptr.press.wasReleasedThisFrame && draggedPart != null)
            {
                Vector3 targetLocal = clock != null ? clock.GetAssembledLocalPosition(draggedPartName) : Vector3.zero;
                Vector3 targetWorld = clock != null ? clock.transform.TransformPoint(targetLocal) : targetLocal;
                bool isQuickTap = Vector2.Distance(pos, pressStartPos) < 14f;
                bool nearTarget = Vector3.Distance(draggedPart.position, targetWorld) <= 0.075f;
                bool snapped = (isQuickTap || nearTarget) && stateMachine.TrySnapReassemblePart(draggedPartName);
                ReleaseDrag(restore: !snapped);
            }
        }

        private void ReleaseDrag(bool restore)
        {
            if (restore && draggedPart != null)
            {
                draggedPart.position = startWorldPos;
            }
            draggedPart = null;
            draggedPartName = null;
            if (suspendedArcball && handInput != null)
            {
                handInput.InputEnabled = true;
                suspendedArcball = false;
            }
        }

        private static Transform FindReassembleAncestor(Transform tf)
        {
            while (tf != null)
            {
                if (ReassembleParts.Contains(tf.name)) return tf;
                tf = tf.parent;
            }
            return null;
        }
    }
}
