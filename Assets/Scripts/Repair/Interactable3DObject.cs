using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CrazyRepair.Repair
{
    /// <summary>
    /// Reusable 3D interaction component for any repairable gadget or assembly part
    /// (Brick Game, TV remote, back covers, motherboards, LCDs, buttons, etc.).
    /// Supports:
    /// - Free movement constrained within the repair mat boundaries
    /// - Full 360-degree horizontal + broad vertical + diagonal rotation with smooth inertia
    /// - Optional assembly snap-into-place when dragged near its target slot
    /// - Strict single-object raycast claiming (never steals touches from UI or tools)
    /// </summary>
    public class Interactable3DObject : MonoBehaviour
    {
        public enum InteractionMode
        {
            Rotate,
            Move
        }

        [Header("Interaction Mode")]
        [SerializeField] private InteractionMode mode = InteractionMode.Move;
        [SerializeField] private bool allowMoveDuringInspect = true;

        [Header("Full Workbench Movement Bounds")]
        [SerializeField] private Vector2 matHalfExtents = new Vector2(0.21f, 0.29f);
        [SerializeField] private float movePlaneY = 0.012f;
        [SerializeField] private float dragLiftOffset = 0.045f;
        [SerializeField] private float moveSmoothSpeed = 20f;

        [Header("Free 3D Rotation & Inertia")]
        [SerializeField] private float horizontalSensitivity = 0.42f;
        [SerializeField] private float verticalSensitivity = 0.36f;
        [SerializeField] private float rotationSmoothSpeed = 18f;
        [SerializeField] private float inertiaDamping = 7.0f;
        [SerializeField] private Vector3 defaultEuler = new Vector3(14f, 180f, 0f);
        [SerializeField] private float minPitch = -75f;
        [SerializeField] private float maxPitch = 75f;

        [Header("Optional Assembly Snap")]
        [SerializeField] private Transform snapTarget;
        [SerializeField] private AssemblySnapPoint snapPoint;
        [SerializeField] private bool snapEnabled;
        [SerializeField] private bool autoSnapOnContact = true;
        [SerializeField] private float snapDistance = 0.12f;
        [SerializeField] private float snapSmoothSpeed = 16f;
        [SerializeField] private string wrongOrderReason = "Install required supporting component first!";
        [SerializeField] private UnityEvent onSnapped;
        [SerializeField] private UnityEvent<string> onInvalidPlacement;

        [Header("Touch Isolation")]
        [SerializeField] private Transform toolStageToIgnore;

        private static Interactable3DObject activeDraggedObject;

        private bool isDragging;
        private bool dragAsMove;
        private bool isSnapped;
        private bool isSnappingNow;
        private bool isSettlingPos;
        private bool isSettlingRot;
        private Vector2 lastPointerPos;
        private Vector3 targetWorldPos;
        private Vector3 dragOffsetOnPlane;
        private float targetYaw;
        private float targetPitch;
        private float targetRoll;
        private float yawVelocity;
        private float pitchVelocity;
        private bool full360Rotation;
        private Camera cachedCam;

        public InteractionMode Mode
        {
            get => mode;
            set => mode = value;
        }

        public bool IsDragging => isDragging;
        public bool IsSnapped => isSnapped;
        public bool AutoSnapOnContact => autoSnapOnContact;
        public Vector3 TargetWorldPos => targetWorldPos;
        public UnityEvent OnSnappedEvent => onSnapped ?? (onSnapped = new UnityEvent());
        public UnityEvent<string> OnInvalidPlacementEvent => onInvalidPlacement ?? (onInvalidPlacement = new UnityEvent<string>());
        public static bool AnyObjectDragging => activeDraggedObject != null;

        public void SetToolStageToIgnore(Transform toolStage) => toolStageToIgnore = toolStage;

        public void SetAllowMove(bool allowMove)
        {
            allowMoveDuringInspect = allowMove;
            if (!allowMove) mode = InteractionMode.Rotate;
        }

        public void SetFull360Rotation(bool full360)
        {
            full360Rotation = full360;
        }

        public void ConfigureSnap(Transform target, bool enabled, float distance = 0.12f, string wrongOrderMsg = null)
        {
            snapTarget = target;
            snapPoint = target != null ? target.GetComponent<AssemblySnapPoint>() : null;
            snapEnabled = enabled;
            snapDistance = distance;
            if (!string.IsNullOrEmpty(wrongOrderMsg))
                wrongOrderReason = wrongOrderMsg;
            isSnapped = false;
            isSnappingNow = false;
        }

        public void ConfigureBounds(Vector2 halfExtents)
        {
            matHalfExtents = halfExtents;
        }

        private void Awake()
        {
            cachedCam = Camera.main;
            targetWorldPos = transform.position;
            movePlaneY = transform.position.y;
            ResetTransformToRest();
        }

        private void OnDisable()
        {
            if (activeDraggedObject == this)
                activeDraggedObject = null;
            isDragging = false;
            isSettlingPos = false;
            isSettlingRot = false;
        }

        public void SyncFromCurrentTransform()
        {
            isDragging = false;
            isSnappingNow = false;
            isSettlingPos = false;
            isSettlingRot = false;
            if (activeDraggedObject == this) activeDraggedObject = null;

            targetWorldPos = transform.position;
            movePlaneY = transform.position.y;
            Vector3 e = transform.localEulerAngles;
            targetPitch = e.x > 180f ? e.x - 360f : e.x;
            targetYaw = e.y;
            targetRoll = e.z;
            yawVelocity = 0f;
            pitchVelocity = 0f;
        }

        public void ResetTransformToRest()
        {
            isDragging = false;
            isSnapped = false;
            isSnappingNow = false;
            if (activeDraggedObject == this) activeDraggedObject = null;

            targetPitch = defaultEuler.x;
            targetYaw = defaultEuler.y;
            targetRoll = defaultEuler.z;
            yawVelocity = 0f;
            pitchVelocity = 0f;
            transform.localRotation = Quaternion.Euler(targetPitch, targetYaw, defaultEuler.z);
        }

        private void Update()
        {
            if (cachedCam == null) cachedCam = Camera.main;

            if (isSnappingNow && snapTarget != null)
            {
                float snapT = 1f - Mathf.Exp(-snapSmoothSpeed * Time.unscaledDeltaTime);
                transform.position = Vector3.Lerp(transform.position, snapTarget.position, snapT);
                transform.rotation = Quaternion.Slerp(transform.rotation, snapTarget.rotation, snapT);

                if (Vector3.Distance(transform.position, snapTarget.position) < 0.001f &&
                    Quaternion.Angle(transform.rotation, snapTarget.rotation) < 0.5f)
                {
                    transform.position = snapTarget.position;
                    transform.rotation = snapTarget.rotation;
                    isSnappingNow = false;
                    isSnapped = true;
                    SetSelectionHighlight(false);
                    PlaySnapSound();
                    onSnapped?.Invoke();
                }
                return;
            }

            if (isSnapped) return;

            HandlePointerInput();

            if (!isDragging && (Mathf.Abs(yawVelocity) > 0.01f || Mathf.Abs(pitchVelocity) > 0.01f))
            {
                targetYaw += yawVelocity * Time.unscaledDeltaTime;
                targetPitch = full360Rotation
                    ? targetPitch + pitchVelocity * Time.unscaledDeltaTime
                    : Mathf.Clamp(targetPitch + pitchVelocity * Time.unscaledDeltaTime, minPitch, maxPitch);

                float decay = Mathf.Exp(-inertiaDamping * Time.unscaledDeltaTime);
                yawVelocity *= decay;
                pitchVelocity *= decay;
                isSettlingRot = true;
            }

            if (isDragging || isSettlingPos)
            {
                float posT = 1f - Mathf.Exp(-moveSmoothSpeed * Time.unscaledDeltaTime);
                transform.position = Vector3.Lerp(transform.position, targetWorldPos, posT);
                if (!isDragging && Vector3.Distance(transform.position, targetWorldPos) < 0.0004f)
                {
                    transform.position = targetWorldPos;
                    isSettlingPos = false;
                }
            }

            if (isDragging || isSettlingRot)
            {
                Quaternion desiredRot = Quaternion.Euler(targetPitch, targetYaw, targetRoll);
                float rotT = 1f - Mathf.Exp(-rotationSmoothSpeed * Time.unscaledDeltaTime);
                transform.localRotation = Quaternion.Slerp(transform.localRotation, desiredRot, rotT);
                if (!isDragging && Mathf.Abs(yawVelocity) <= 0.01f && Mathf.Abs(pitchVelocity) <= 0.01f &&
                    Quaternion.Angle(transform.localRotation, desiredRot) < 0.2f)
                {
                    transform.localRotation = desiredRot;
                    isSettlingRot = false;
                }
            }
        }

        private void HandlePointerInput()
        {
            bool pressed = false;
            bool held = false;
            Vector2 pos = Vector2.zero;

#if ENABLE_INPUT_SYSTEM
            Pointer ptr = Pointer.current;
            bool rightPressed = Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
            bool rightHeld = Mouse.current != null && Mouse.current.rightButton.isPressed;
            if (ptr != null)
            {
                pressed = ptr.press.wasPressedThisFrame || rightPressed;
                held = ptr.press.isPressed || rightHeld;
                pos = ptr.position.ReadValue();
            }
            else if (Mouse.current != null)
            {
                pressed = Mouse.current.leftButton.wasPressedThisFrame || rightPressed;
                held = Mouse.current.leftButton.isPressed || rightHeld;
                pos = Mouse.current.position.ReadValue();
            }
#else
            bool rightPressed = Input.GetMouseButtonDown(1);
            bool rightHeld = Input.GetMouseButton(1);
            pressed = Input.GetMouseButtonDown(0) || rightPressed;
            held = Input.GetMouseButton(0) || rightHeld;
            pos = Input.mousePosition;
#endif

            if (pressed)
            {
                if (activeDraggedObject != null && activeDraggedObject != this) return;
                bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!overUI && cachedCam != null)
                {
                    Ray ray = cachedCam.ScreenPointToRay(pos);
                    RaycastHit[] hits = Physics.RaycastAll(ray, 10f, ~0, QueryTriggerInteraction.Ignore);
                    if (hits != null && hits.Length > 0)
                    {
                        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                        for (int i = 0; i < hits.Length; i++)
                        {
                            RaycastHit hit = hits[i];
                            if (toolStageToIgnore != null && hit.transform.IsChildOf(toolStageToIgnore))
                                return;

                            GadgetCoverController hitCover = hit.transform.GetComponentInParent<GadgetCoverController>();
                            if (hitCover != null && hitCover.transform != transform &&
                                (hitCover.State == GadgetCoverController.CoverState.ReadyToOpen ||
                                 hitCover.State == GadgetCoverController.CoverState.RemovedOnMat))
                                return;

                            RemovableComponent hitComp = hit.transform.GetComponentInParent<RemovableComponent>();
                            if (hitComp != null && hitComp.transform != transform)
                            {
                                if (hitComp.State == RemovableComponent.ComponentState.UnlockedForRemoval ||
                                    hitComp.State == RemovableComponent.ComponentState.RemovedOnMat)
                                    return;
                                // Skip installed casings (like FrontCasing_Module) so parts underneath can still be grabbed
                                continue;
                            }

                            if (hit.transform.IsChildOf(transform))
                            {
                                SyncFromCurrentTransform();
                                isDragging = true;
                                activeDraggedObject = this;
                                SetSelectionHighlight(true);
                                lastPointerPos = pos;
                                yawVelocity = 0f;
                                pitchVelocity = 0f;

                                // Left-drag uses selected Mode; Right-drag performs the alternate action
                                bool wantMove = rightPressed ? (mode != InteractionMode.Move) : (mode == InteractionMode.Move);
                                dragAsMove = wantMove && allowMoveDuringInspect;
                                isSettlingPos = dragAsMove;
                                isSettlingRot = !dragAsMove;

                                if (dragAsMove)
                                {
                                    Plane movePlane = new Plane(Vector3.up, new Vector3(0f, movePlaneY, 0f));
                                    if (movePlane.Raycast(ray, out float enter))
                                    {
                                        Vector3 hitPt = ray.GetPoint(enter);
                                        dragOffsetOnPlane = new Vector3(targetWorldPos.x - hitPt.x, 0f, targetWorldPos.z - hitPt.z);
                                    }
                                    targetWorldPos.y = movePlaneY + dragLiftOffset;
                                }
                                break;
                            }
                        }
                    }
                }
            }
            else if (held && isDragging)
            {
                if (dragAsMove && cachedCam != null)
                {
                    Ray ray = cachedCam.ScreenPointToRay(pos);
                    Plane movePlane = new Plane(Vector3.up, new Vector3(0f, movePlaneY, 0f));
                    if (movePlane.Raycast(ray, out float enter))
                    {
                        Vector3 hitPt = ray.GetPoint(enter);
                        float clampedX = Mathf.Clamp(hitPt.x + dragOffsetOnPlane.x, -matHalfExtents.x, matHalfExtents.x);
                        float clampedZ = Mathf.Clamp(hitPt.z + dragOffsetOnPlane.z, -matHalfExtents.y, matHalfExtents.y);
                        targetWorldPos = new Vector3(clampedX, movePlaneY + dragLiftOffset, clampedZ);
                    }
                    if (snapEnabled && snapPoint != null)
                    {
                        snapPoint.IsWithinTolerance(transform, out bool posOk, out _);
                        AssemblySnapPoint.GhostFeedback fb = posOk
                            ? AssemblySnapPoint.GhostFeedback.ValidGreen
                            : AssemblySnapPoint.GhostFeedback.Neutral;
                        snapPoint.SetPreviewVisible(true, fb);

                        if (posOk && autoSnapOnContact && snapTarget != null)
                        {
                            isDragging = false;
                            dragAsMove = false;
                            isSettlingPos = false;
                            isSettlingRot = false;
                            SetSelectionHighlight(false);
                            if (activeDraggedObject == this) activeDraggedObject = null;
                            isSnappingNow = true;
                        }
                    }
                }
                else
                {
                    Vector2 delta = pos - lastPointerPos;
                    lastPointerPos = pos;

                    float dt = Mathf.Max(Time.unscaledDeltaTime, 0.001f);
                    float dYaw = -delta.x * horizontalSensitivity;
                    float dPitch = delta.y * verticalSensitivity;

                    targetYaw += dYaw;
                    targetPitch = full360Rotation
                        ? targetPitch + dPitch
                        : Mathf.Clamp(targetPitch + dPitch, minPitch, maxPitch);

                    float instantYawVel = Mathf.Clamp(dYaw / dt, -480f, 480f);
                    float instantPitchVel = Mathf.Clamp(dPitch / dt, -360f, 360f);
                    yawVelocity = Mathf.Lerp(yawVelocity, instantYawVel, 0.45f);
                    pitchVelocity = Mathf.Lerp(pitchVelocity, instantPitchVel, 0.45f);
                }
            }
            else if (!held && isDragging)
            {
                isDragging = false;
                SetSelectionHighlight(false);
                if (activeDraggedObject == this) activeDraggedObject = null;

                if (dragAsMove)
                {
                    targetWorldPos.y = movePlaneY;
                    if (snapTarget != null)
                    {
                        float flatDist = Vector3.Distance(new Vector3(targetWorldPos.x, snapTarget.position.y, targetWorldPos.z), snapTarget.position);
                        if (!snapEnabled)
                        {
                            if (flatDist <= snapDistance)
                                OnInvalidPlacementEvent.Invoke(wrongOrderReason);
                        }
                        else if (snapPoint != null)
                        {
                            snapPoint.IsWithinTolerance(transform, out bool posOk, out _);
                            if (posOk || flatDist <= snapDistance)
                            {
                                isSnappingNow = true;
                            }
                        }
                        else if (flatDist <= snapDistance)
                        {
                            isSnappingNow = true;
                        }
                    }
                }
                dragAsMove = false;
            }
        }

        private void SetSelectionHighlight(bool active)
        {
            MeshRenderer[] mrs = GetComponentsInChildren<MeshRenderer>(true);
            MaterialPropertyBlock pb = new MaterialPropertyBlock();
            int emissiveId = Shader.PropertyToID("_EmissionColor");
            Color c = active ? new Color(0.25f, 0.72f, 1.0f, 1f) * 0.22f : Color.black;
            for (int i = 0; i < mrs.Length; i++)
            {
                if (mrs[i] == null) continue;
                mrs[i].GetPropertyBlock(pb);
                pb.SetColor(emissiveId, c);
                mrs[i].SetPropertyBlock(pb);
            }
        }

        private static AudioClip cachedSnapClip;
        private void PlaySnapSound()
        {
            if (!Application.isPlaying) return;
            if (cachedSnapClip == null)
            {
                int sampleRate = 22050;
                int len = sampleRate / 18;
                float[] samples = new float[len];
                for (int i = 0; i < len; i++)
                {
                    float env = 1f - (float)i / len;
                    samples[i] = Mathf.Sin(2f * Mathf.PI * 880f * i / sampleRate) * env * env * 0.25f;
                }
                cachedSnapClip = AudioClip.Create("SnapClick", len, 1, sampleRate, false);
                cachedSnapClip.SetData(samples, 0);
            }
            AudioSource.PlayClipAtPoint(cachedSnapClip, transform.position, 0.4f);
        }
    }
}
