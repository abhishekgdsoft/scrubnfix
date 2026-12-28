using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace CrazyRepair.Clock
{
    /// <summary>
    /// Handles free-hand touch gestures when no tool is held:
    /// - 1-finger drag: arcball rotation with inertia
    /// - 2-finger twist: roll around camera forward axis
    /// - Pinch: smooth zoom
    /// - Double-tap: flip front/back 180 degrees
    /// - Swipe: triggers case open or leg/stud straighten
    /// </summary>
    public class HandInputController : MonoBehaviour
    {
        [SerializeField] private Transform clockRoot;
        [SerializeField] private Camera targetCamera;
        [SerializeField] private CrazyRepair.Repair.WorkshopToolStageRotator toolRotator;
        [SerializeField] private float rotateSpeed = 0.24f;
        [SerializeField] private float inertiaDamping = 7.5f;
        [SerializeField] private float minZoom = 0.7f;
        [SerializeField] private float maxZoom = 2.1f;

        public bool InputEnabled { get; set; } = true;
        public bool IsToolHeld { get; set; }
        public bool IsToolBusy { get; set; }
        public bool RequireHitTargetToRotate { get; set; }

        public event Action OnDoubleTapFlip;
        public event Action<Vector2> OnSwipeGesture;

        private Vector2 angularVelocity;
        private float lastTapTime;
        private float prevPinchDist;
        private float prevTwistAngle;
        private float currentZoom = 1f;
        private Vector3 baseClockScale = Vector3.one;
        private Vector2 swipeStartPos;
        private bool trackingSingleTouch;
        private bool trackingMouse;

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
            if (clockRoot != null) baseClockScale = clockRoot.localScale;
        }

        private void OnDisable()
        {
            EnhancedTouchSupport.Disable();
            trackingSingleTouch = false;
            trackingMouse = false;
            angularVelocity = Vector2.zero;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                trackingSingleTouch = false;
                trackingMouse = false;
                angularVelocity = Vector2.zero;
            }
        }

        public void SetActiveTarget(Transform target, Vector3 targetWorkScale)
        {
            clockRoot = target;
            baseClockScale = targetWorkScale;
            currentZoom = 1f;
            angularVelocity = Vector2.zero;
        }

        private void LateUpdate()
        {
            if (IsToolBusy ||
                (toolRotator != null && toolRotator.IsMovingTool) ||
                CrazyRepair.Repair.Interactable3DObject.AnyObjectDragging)
            {
                angularVelocity = Vector2.zero;
                trackingSingleTouch = false;
                trackingMouse = false;
                return;
            }
            // If clockRoot has Interactable3DObject (Brick-Game-style), let it handle 1-finger rotation cleanly
            bool delegate1FingerToInteractable = clockRoot != null &&
                clockRoot.GetComponent<CrazyRepair.Repair.Interactable3DObject>() != null;
            if (!InputEnabled || clockRoot == null)
            {
                angularVelocity = Vector2.zero;
                return;
            }

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                ApplyInertia();
                return;
            }

            int touchCount = Touch.activeTouches.Count;
            if (touchCount >= 2)
            {
                HandleMultiTouch(Touch.activeTouches[0], Touch.activeTouches[1]);
                trackingSingleTouch = false;
            }
            else if (touchCount == 1 && !delegate1FingerToInteractable)
            {
                HandleSingleTouch(Touch.activeTouches[0]);
            }
            else if (!delegate1FingerToInteractable)
            {
                HandleMouseFallback();
            }

            ApplyInertia();
        }

        private void HandleSingleTouch(Touch t)
        {
            if (t.phase == UnityEngine.InputSystem.TouchPhase.Began)
            {
                if (RequireHitTargetToRotate && !IsPointerOnTarget(t.screenPosition))
                {
                    trackingSingleTouch = false;
                    return;
                }
                trackingSingleTouch = true;
                swipeStartPos = t.screenPosition;
                angularVelocity = Vector2.zero;

                if (Time.unscaledTime - lastTapTime <= 0.30f)
                {
                    FlipFrontBack();
                    lastTapTime = 0f;
                }
                else
                {
                    lastTapTime = Time.unscaledTime;
                }
            }
            else if (t.phase == UnityEngine.InputSystem.TouchPhase.Moved && trackingSingleTouch)
            {
                Vector2 delta = t.delta;
                RotateArcball(delta);
            }
            else if (t.phase == UnityEngine.InputSystem.TouchPhase.Ended && trackingSingleTouch)
            {
                trackingSingleTouch = false;
                Vector2 swipe = t.screenPosition - swipeStartPos;
                if (swipe.magnitude > 90f)
                {
                    OnSwipeGesture?.Invoke(swipe);
                }
            }
        }

        private void HandleMultiTouch(Touch t0, Touch t1)
        {
            Vector2 p0 = t0.screenPosition;
            Vector2 p1 = t1.screenPosition;
            float dist = Vector2.Distance(p0, p1);
            float angle = Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg;

            if (t1.phase == UnityEngine.InputSystem.TouchPhase.Began)
            {
                prevPinchDist = dist;
                prevTwistAngle = angle;
                return;
            }

            float distDelta = dist - prevPinchDist;
            prevPinchDist = dist;
            currentZoom = Mathf.Clamp(currentZoom + distDelta * 0.0025f, minZoom, maxZoom);
            clockRoot.localScale = baseClockScale * currentZoom;

            float twistDelta = Mathf.DeltaAngle(prevTwistAngle, angle);
            prevTwistAngle = angle;
            Vector3 fwd = targetCamera != null ? targetCamera.transform.forward : Vector3.forward;
            clockRoot.Rotate(fwd, -twistDelta, Space.World);
        }

        private void HandleMouseFallback()
        {
            Pointer ptr = Pointer.current;
            if (ptr == null) return;

            if (ptr.press.wasPressedThisFrame)
            {
                Vector2 pressPos = ptr.position.ReadValue();
                if (RequireHitTargetToRotate && !IsPointerOnTarget(pressPos))
                {
                    trackingMouse = false;
                    return;
                }
                trackingMouse = true;
                swipeStartPos = pressPos;
                angularVelocity = Vector2.zero;
                if (Time.unscaledTime - lastTapTime <= 0.30f)
                {
                    FlipFrontBack();
                    lastTapTime = 0f;
                }
                else
                {
                    lastTapTime = Time.unscaledTime;
                }
            }
            else if (ptr.press.isPressed && trackingMouse)
            {
                RotateArcball(ptr.delta.ReadValue());
            }
            else if (ptr.press.wasReleasedThisFrame && trackingMouse)
            {
                trackingMouse = false;
                Vector2 swipe = ptr.position.ReadValue() - swipeStartPos;
                if (swipe.magnitude > 90f) OnSwipeGesture?.Invoke(swipe);
            }
            else if (!ptr.press.isPressed && trackingMouse)
            {
                // Safety: drop latched drag if focus was lost or release event was missed
                trackingMouse = false;
            }
        }

        private bool IsPointerOnTarget(Vector2 screenPos)
        {
            if (clockRoot == null) return false;
            Camera cam = targetCamera != null ? targetCamera : Camera.main;
            if (cam == null) return false;
            Ray ray = cam.ScreenPointToRay(screenPos);
            RaycastHit[] hits = Physics.RaycastAll(ray, 10f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                Transform ht = hits[i].transform;
                if (ht == null) continue;
                // Ignore thin antenna so touching empty upper-left blue mat never rotates the Radio
                if (ht.name.IndexOf("Antenna", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (ht == clockRoot || ht.IsChildOf(clockRoot))
                    return true;
                // Nearest solid hit belongs to something else — stop searching
                return false;
            }
            return false;
        }

        private void RotateArcball(Vector2 delta)
        {
            float yaw = -delta.x * rotateSpeed;
            float pitch = delta.y * rotateSpeed;
            clockRoot.Rotate(Vector3.up, yaw, Space.World);
            clockRoot.Rotate(Vector3.right, pitch, Space.World);
            angularVelocity = new Vector2(yaw, pitch) / Mathf.Max(0.001f, Time.unscaledDeltaTime);
        }

        private void ApplyInertia()
        {
            if (clockRoot == null || angularVelocity.sqrMagnitude < 0.01f) return;
            float dt = Time.unscaledDeltaTime;
            clockRoot.Rotate(Vector3.up, angularVelocity.x * dt, Space.World);
            clockRoot.Rotate(Vector3.right, angularVelocity.y * dt, Space.World);
            angularVelocity *= Mathf.Exp(-inertiaDamping * dt);
        }

        public void FlipFrontBack()
        {
            if (clockRoot == null) return;
            clockRoot.Rotate(Vector3.up, 180f, Space.World);
            angularVelocity = Vector2.zero;
            OnDoubleTapFlip?.Invoke();
        }
    }
}
