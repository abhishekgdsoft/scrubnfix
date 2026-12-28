using System.Collections.Generic;
using CrazyRepair.Clock;
using CrazyRepair.Managers;
using CrazyRepair.Repair;
using CrazyRepair.Repair.Cleaning;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CrazyRepair.BrickGameV2
{
    /// <summary>
    /// Guided drag-and-tap reassembler for Brick Game Clock-Clone, mirroring Clock's PartDragger.
    /// Allows dragging dismantled modules from the top-row mat slots onto the centered Front Casing.
    /// </summary>
    public class BrickGameClonePartDragger : MonoBehaviour
    {
        [SerializeField] private Camera worldCamera;
        [SerializeField] private BrickGameClockCloneStateMachine stateMachine;
        [SerializeField] private Transform deviceRoot;
        [SerializeField] private HandInputController handInput;

        private static readonly HashSet<string> ReassembleParts = new HashSet<string>
        {
            BrickGameClockCloneStateMachine.NodeFrontCasing,
            BrickGameClockCloneStateMachine.NodeRearCasing,
            BrickGameClockCloneStateMachine.NodeMotherboard,
            BrickGameClockCloneStateMachine.NodeButtonPanel,
            BrickGameClockCloneStateMachine.NodeLcd
        };

        private Transform draggedPart;
        private string draggedPartName;
        private Vector3 startWorldPos;
        private Vector2 pressStartPos;
        private bool suspendedArcball;
        private Plane dragPlane = new Plane(Vector3.up, new Vector3(0f, 0.045f, 0f));

        public void Configure(Camera cam, BrickGameClockCloneStateMachine sm, Transform root, HandInputController hand)
        {
            worldCamera = cam;
            stateMachine = sm;
            deviceRoot = root;
            handInput = hand;
        }

        private void Update()
        {
            if (stateMachine == null || stateMachine.CurrentPhase != BrickGameClockCloneStateMachine.ClonePhase.Reassemble) return;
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
                    if (stateMachine.TryHandleReassembleTap(hit.transform))
                        return;

                    Transform candidate = FindReassembleAncestor(hit.transform);
                    // Ignore parts already attached to the centered Front Casing / deviceRoot
                    if (candidate != null && deviceRoot != null && candidate.parent == deviceRoot)
                        candidate = null;

                    if (candidate != null)
                    {
                        draggedPart = candidate;
                        draggedPartName = candidate.name;
                        startWorldPos = candidate.position;
                        pressStartPos = pos;
                        float planeY = deviceRoot != null ? deviceRoot.position.y : candidate.position.y;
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
                    Vector3 targetWorld = deviceRoot != null ? deviceRoot.position : Vector3.zero;
                    if (Vector3.Distance(draggedPart.position, targetWorld) <= 0.085f)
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
                Vector3 targetWorld = deviceRoot != null ? deviceRoot.position : Vector3.zero;
                bool isQuickTap = Vector2.Distance(pos, pressStartPos) < 16f;
                bool nearTarget = Vector3.Distance(draggedPart.position, targetWorld) <= 0.11f;
                bool snapped = (isQuickTap || nearTarget) && stateMachine.TrySnapReassemblePart(draggedPartName);
                ReleaseDrag(restore: !snapped);
            }
        }

        private void ReleaseDrag(bool restore)
        {
            if (restore && draggedPart != null)
                draggedPart.position = startWorldPos;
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
