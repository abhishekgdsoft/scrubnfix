using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CrazyRepair.RepairBackup
{
    /// <summary>
    /// Dedicated 2-axis + diagonal touch/mouse rotation for the Brick Game 3D console.
    /// Claims input ONLY when the initial press raycast hits a collider under this transform
    /// (and is not over UI), keeping position and scale locked on the repair mat.
    /// </summary>
    public class ObjectTouchRotation : MonoBehaviour
    {
        [Header("Rotation Feel")]
        [SerializeField] private float horizontalSensitivity = 0.42f;
        [SerializeField] private float verticalSensitivity = 0.36f;
        [SerializeField] private float rotationSmoothSpeed = 18f;
        [SerializeField] private float inertiaDamping = 7.0f;

        [Header("Initial Upright Handheld Orientation")]
        [SerializeField] private Vector3 defaultEuler = new Vector3(14f, 180f, 0f);
        [SerializeField] private float minPitch = -70f;
        [SerializeField] private float maxPitch = 70f;

        private bool isDragging;
        private Vector2 lastPointerPos;
        private float targetYaw;
        private float targetPitch;
        private float yawVelocity;
        private float pitchVelocity;
        private Vector3 lockedWorldPos;
        private Vector3 lockedLocalScale;

        private Camera cachedCam;

        public bool IsDragging => isDragging;

        private void Awake()
        {
            cachedCam = Camera.main;
            lockedWorldPos = transform.position;
            lockedLocalScale = transform.localScale;
            ResetOrientation();
        }

        public void ResetOrientation()
        {
            isDragging = false;
            targetPitch = defaultEuler.x;
            targetYaw = defaultEuler.y;
            yawVelocity = 0f;
            pitchVelocity = 0f;
            transform.localRotation = Quaternion.Euler(targetPitch, targetYaw, defaultEuler.z);
        }

        private void Update()
        {
            if (cachedCam == null) cachedCam = Camera.main;

            HandlePointerInput();

            if (!isDragging)
            {
                if (Mathf.Abs(yawVelocity) > 0.01f || Mathf.Abs(pitchVelocity) > 0.01f)
                {
                    targetYaw += yawVelocity * Time.unscaledDeltaTime;
                    targetPitch = Mathf.Clamp(targetPitch + pitchVelocity * Time.unscaledDeltaTime, minPitch, maxPitch);

                    float decay = Mathf.Exp(-inertiaDamping * Time.unscaledDeltaTime);
                    yawVelocity *= decay;
                    pitchVelocity *= decay;
                }
            }

            Quaternion desired = Quaternion.Euler(targetPitch, targetYaw, defaultEuler.z);
            float t = 1f - Mathf.Exp(-rotationSmoothSpeed * Time.unscaledDeltaTime);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, desired, t);

            // Guarantee the console never drifts or scales during rotation
            transform.position = lockedWorldPos;
            transform.localScale = lockedLocalScale;
        }

        private void HandlePointerInput()
        {
            bool pressed = false;
            bool held = false;
            Vector2 pos = Vector2.zero;

#if ENABLE_INPUT_SYSTEM
            Pointer ptr = Pointer.current;
            if (ptr != null)
            {
                pressed = ptr.press.wasPressedThisFrame;
                held = ptr.press.isPressed;
                pos = ptr.position.ReadValue();
            }
#else
            pressed = Input.GetMouseButtonDown(0);
            held = Input.GetMouseButton(0);
            pos = Input.mousePosition;
#endif

            if (pressed)
            {
                bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!overUI && cachedCam != null)
                {
                    Ray ray = cachedCam.ScreenPointToRay(pos);
                    if (Physics.Raycast(ray, out RaycastHit hit, 10f) && hit.transform.IsChildOf(transform))
                    {
                        isDragging = true;
                        lastPointerPos = pos;
                        yawVelocity = 0f;
                        pitchVelocity = 0f;
                    }
                }
            }
            else if (held && isDragging)
            {
                Vector2 delta = pos - lastPointerPos;
                lastPointerPos = pos;

                float dt = Mathf.Max(Time.unscaledDeltaTime, 0.001f);
                float dYaw = -delta.x * horizontalSensitivity;
                float dPitch = delta.y * verticalSensitivity;

                targetYaw += dYaw;
                targetPitch = Mathf.Clamp(targetPitch + dPitch, minPitch, maxPitch);

                float instantYawVel = Mathf.Clamp(dYaw / dt, -480f, 480f);
                float instantPitchVel = Mathf.Clamp(dPitch / dt, -360f, 360f);
                yawVelocity = Mathf.Lerp(yawVelocity, instantYawVel, 0.45f);
                pitchVelocity = Mathf.Lerp(pitchVelocity, instantPitchVel, 0.45f);
            }
            else if (!held)
            {
                isDragging = false;
            }
        }
    }
}
