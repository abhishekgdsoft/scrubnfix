using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CrazyRepair.Repair
{
    /// <summary>
    /// Touch/mouse 3D interaction on the ReassembleScene workbench:
    /// - Dragging directly on the 3D tool moves it smoothly within the blue repair mat bounds.
    /// - Dragging on the workbench/mat outside the tool rotates (Y) and tilts (X) with release inertia.
    /// </summary>
    public class WorkshopToolStageRotator : MonoBehaviour
    {
        private enum DragMode
        {
            None,
            MoveOnMat,
            RotateTool
        }

        [Header("Move Bounds (Strictly Inside Blue Mat)")]
        [SerializeField] private Vector2 matHalfExtents = new Vector2(0.155f, 0.225f);
        [SerializeField] private Vector3 defaultLocalPos = new Vector3(-0.085f, 0f, -0.145f);
        [SerializeField] private float dragLiftHeight = 0.052f;
        [SerializeField] private float moveSmoothSpeed = 20f;

        [Header("Rotation & Inertia")]
        [SerializeField] private float dragSensitivity = 0.32f;
        [SerializeField] private float rotationSmoothSpeed = 18f;
        [SerializeField] private float inertiaDamping = 6.5f;
        [SerializeField] private float minPitch = -24f;
        [SerializeField] private float maxPitch = 36f;
        [SerializeField] private float defaultYaw = -22f;
        [SerializeField] private float defaultPitch = 10f;

        [Header("Touch Isolation")]
        [SerializeField] private Transform deviceStage;

        private DragMode dragMode = DragMode.None;
        public bool IsMovingTool => dragMode == DragMode.MoveOnMat;
        private Vector2 lastPointerPos;
        private Vector3 targetLocalPos;
        private Vector3 dragOffsetOnPlane;
        private float targetYaw;
        private float targetPitch;
        private float yawVelocity;
        private float pitchVelocity;

        private Camera cachedCam;
        private static readonly Plane WorkbenchPlane = new Plane(Vector3.up, Vector3.zero);
        private bool hasMatBounds;
        private float matMinX, matMaxX, matMinZ, matMaxZ;

        private void Awake()
        {
            cachedCam = Camera.main;
            CacheMatBounds();
            ResetOrientation();
        }

        private void CacheMatBounds()
        {
            // Override any stale scene-serialized matHalfExtents by measuring LargeRepairMat directly
            GameObject matObj = GameObject.Find("LargeRepairMat");
            if (matObj != null)
            {
                Renderer r = matObj.GetComponentInChildren<Renderer>();
                if (r != null)
                {
                    const float innerMargin = 0.008f;
                    Bounds b = r.bounds;
                    Vector3 parentPos = transform.parent != null ? transform.parent.position : Vector3.zero;
                    matMinX = (b.min.x - parentPos.x) + innerMargin;
                    matMaxX = (b.max.x - parentPos.x) - innerMargin;
                    matMinZ = (b.min.z - parentPos.z) + innerMargin;
                    matMaxZ = (b.max.z - parentPos.z) - innerMargin;
                    hasMatBounds = matMinX < matMaxX && matMinZ < matMaxZ;
                    return;
                }
            }

            float safeX = Mathf.Min(matHalfExtents.x, 0.155f);
            float safeZ = Mathf.Min(matHalfExtents.y, 0.225f);
            matMinX = -safeX;
            matMaxX = safeX;
            matMinZ = -safeZ;
            matMaxZ = safeZ;
            hasMatBounds = true;
        }

        public void ResetOrientation()
        {
            dragMode = DragMode.None;
            // Always spawn tools in the bottom-left corner inside the blue mat
            targetLocalPos = new Vector3(-0.085f, 0f, -0.145f);
            ClampTargetToMatBounds(ref targetLocalPos);
            bool isScrewdriver = GetComponentInChildren<ScrewdriverController>(false) != null;
            targetYaw = isScrewdriver ? -22f : defaultYaw;
            targetPitch = isScrewdriver ? 20f : defaultPitch;
            yawVelocity = 0f;
            pitchVelocity = 0f;
            transform.localPosition = targetLocalPos;
            transform.localRotation = Quaternion.Euler(targetPitch, targetYaw, 0f);
        }

        private void Update()
        {
            if (cachedCam == null) cachedCam = Camera.main;

            HandlePointerInput();

            // Yield transform control to ScrewdriverController or ClockScrewdriverController only while spinning,
            // or while engaged and NOT actively being dragged away by the player.
            ScrewdriverController sdCtrl = GetComponentInChildren<ScrewdriverController>(false);
            if (sdCtrl != null && (sdCtrl.IsAnimatingSpin || (sdCtrl.IsEngaged && dragMode == DragMode.None)))
            {
                targetLocalPos = transform.localPosition;
                return;
            }
            CrazyRepair.Clock.ClockScrewdriverController clockSdCtrl =
                GetComponentInChildren<CrazyRepair.Clock.ClockScrewdriverController>(false);
            if (clockSdCtrl != null && (clockSdCtrl.IsAnimatingSpin || (clockSdCtrl.IsEngaged && dragMode == DragMode.None)))
            {
                targetLocalPos = transform.localPosition;
                return;
            }

            if (dragMode != DragMode.RotateTool)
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

            ClampTargetToMatBounds(ref targetLocalPos);
            float baseTargetY = targetLocalPos.y;
            float minSurfaceLocalY = float.NegativeInfinity;
            // Single-owner smooth height clearance over Brick Game (Clock bypasses inside ApplyUpwardSurfaceClearance)
            if (deviceStage != null)
            {
                minSurfaceLocalY = ApplyUpwardSurfaceClearance(ref targetLocalPos);
            }
            float dt = Time.unscaledDeltaTime;
            float xzLerp = 1f - Mathf.Exp(-moveSmoothSpeed * dt);
            Vector3 currentLocal = transform.localPosition;
            float nextX = Mathf.Lerp(currentLocal.x, targetLocalPos.x, xzLerp);
            float nextZ = Mathf.Lerp(currentLocal.z, targetLocalPos.z, xzLerp);

            float desiredY = minSurfaceLocalY > float.NegativeInfinity
                ? Mathf.Max(baseTargetY, targetLocalPos.y)
                : baseTargetY;
            // Asymmetric smooth damper (no 1-frame teleport/cliff drop at Brick Game edges)
            float ySpeed = desiredY > currentLocal.y ? 20f : 10f;
            float nextY = Mathf.Lerp(currentLocal.y, desiredY, 1f - Mathf.Exp(-ySpeed * dt));
            transform.localPosition = new Vector3(nextX, nextY, nextZ);

            Quaternion desiredRot = Quaternion.Euler(targetPitch, targetYaw, 0f);
            float rotLerp = 1f - Mathf.Exp(-rotationSmoothSpeed * Time.unscaledDeltaTime);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, desiredRot, rotLerp);
        }

        private void ClampTargetToMatBounds(ref Vector3 localPos)
        {
            float leftExtent = 0f;
            float rightExtent = 0f;
            float backExtent = 0f;
            float frontExtent = 0f;

            Renderer[] renderers = GetComponentsInChildren<Renderer>(false);
            bool hasBounds = false;
            Bounds combined = default;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || !r.enabled || !(r is MeshRenderer)) continue;
                if (!hasBounds)
                {
                    combined = r.bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(r.bounds);
                }
            }

            if (hasBounds)
            {
                const float maxToolMargin = 0.025f;
                Vector3 pivotWorld = transform.position;
                leftExtent = Mathf.Min(maxToolMargin, Mathf.Max(0f, pivotWorld.x - combined.min.x));
                rightExtent = Mathf.Min(maxToolMargin, Mathf.Max(0f, combined.max.x - pivotWorld.x));
                backExtent = Mathf.Min(maxToolMargin, Mathf.Max(0f, pivotWorld.z - combined.min.z));
                frontExtent = Mathf.Min(maxToolMargin, Mathf.Max(0f, combined.max.z - pivotWorld.z));
            }

            if (!hasMatBounds) CacheMatBounds();

            float minX = matMinX + leftExtent;
            float maxX = matMaxX - rightExtent;
            float minZ = matMinZ + backExtent;
            float maxZ = matMaxZ - frontExtent;

            localPos.x = minX <= maxX ? Mathf.Clamp(localPos.x, minX, maxX) : (matMinX + matMaxX) * 0.5f;
            localPos.z = minZ <= maxZ ? Mathf.Clamp(localPos.z, minZ, maxZ) : (matMinZ + matMaxZ) * 0.5f;
        }

        private float ApplyUpwardSurfaceClearance(ref Vector3 localPos)
        {
            if (deviceStage == null) return float.NegativeInfinity;
            // Preserve Clock's working nutbolt height (skip Brick-Game MeshRenderer bell-height floor push)
            if (GetComponentInChildren<CrazyRepair.Clock.ClockScrewdriverController>(false) != null)
                return float.NegativeInfinity;

            Vector3 toolWorldPos = transform.parent != null
                ? transform.parent.TransformPoint(localPos)
                : localPos;

            // Measure active tool's true directional MeshRenderer footprint and bottom extent (no oversized symmetric box)
            float bottomExtent = 0f;
            float leftExt = 0.025f;
            float rightExt = 0.025f;
            float backExt = 0.025f;
            float frontExt = 0.025f;
            Renderer[] toolRenderers = GetComponentsInChildren<Renderer>(false);
            bool hasToolBounds = false;
            Bounds toolBounds = default;
            for (int i = 0; i < toolRenderers.Length; i++)
            {
                Renderer r = toolRenderers[i];
                if (r == null || !r.enabled || !(r is MeshRenderer)) continue;
                if (!hasToolBounds) { toolBounds = r.bounds; hasToolBounds = true; }
                else toolBounds.Encapsulate(r.bounds);
            }
            if (hasToolBounds)
            {
                bottomExtent = Mathf.Clamp(transform.position.y - toolBounds.min.y, 0f, 0.08f);
                leftExt = Mathf.Clamp(transform.position.x - toolBounds.min.x, 0.008f, 0.085f);
                rightExt = Mathf.Clamp(toolBounds.max.x - transform.position.x, 0.008f, 0.085f);
                backExt = Mathf.Clamp(transform.position.z - toolBounds.min.z, 0.008f, 0.085f);
                frontExt = Mathf.Clamp(toolBounds.max.z - transform.position.z, 0.008f, 0.085f);
            }

            const float featherRange = 0.030f;
            float footprintMinX = toolWorldPos.x - leftExt - 0.004f;
            float footprintMaxX = toolWorldPos.x + rightExt + 0.004f;
            float footprintMinZ = toolWorldPos.z - backExt - 0.004f;
            float footprintMaxZ = toolWorldPos.z + frontExt + 0.004f;

            bool isScrewdriver = GetComponentInChildren<ScrewdriverController>(false) != null ||
                                 GetComponentInChildren<CrazyRepair.Clock.ClockScrewdriverController>(false) != null;
            float clearance = isScrewdriver
                ? 0.018f + Mathf.Min(0.016f, bottomExtent * 0.35f)
                : bottomExtent + 0.010f;
            float parentY = transform.parent != null ? transform.parent.position.y : 0f;
            float baseWorldY = localPos.y + parentY;
            float bestTargetWorldY = baseWorldY;
            bool anyNear = false;

            // Check solid colliders under deviceStage with per-object smooth horizontal edge feathering
            Collider[] deviceCols = deviceStage.GetComponentsInChildren<Collider>(false);
            for (int i = 0; i < deviceCols.Length; i++)
            {
                Collider dc = deviceCols[i];
                if (dc == null || !dc.enabled || dc.isTrigger) continue;
                Bounds b = dc.bounds;
                float dx = Mathf.Max(0f, Mathf.Max(b.min.x - footprintMaxX, footprintMinX - b.max.x));
                float dz = Mathf.Max(0f, Mathf.Max(b.min.z - footprintMaxZ, footprintMinZ - b.max.z));
                float edgeDist = Mathf.Sqrt(dx * dx + dz * dz);
                if (edgeDist < featherRange)
                {
                    float w = 1f - (edgeDist / featherRange);
                    w = w * w * (3f - 2f * w);
                    float fullY = Mathf.Max(baseWorldY, b.max.y + clearance);
                    float featheredY = Mathf.Lerp(baseWorldY, fullY, w);
                    if (featheredY > bestTargetWorldY) bestTargetWorldY = featheredY;
                    anyNear = true;
                }
            }

            // Check visible MeshRenderers under deviceStage (covers raised rims/buttons with smaller colliders)
            MeshRenderer[] deviceMrs = deviceStage.GetComponentsInChildren<MeshRenderer>(false);
            for (int i = 0; i < deviceMrs.Length; i++)
            {
                MeshRenderer mr = deviceMrs[i];
                if (mr == null || !mr.enabled) continue;
                string n = mr.name;
                if (n.Contains("Ghost") || n.Contains("Ring") || n.Contains("Screw_")) continue;
                Bounds b = mr.bounds;
                float dx = Mathf.Max(0f, Mathf.Max(b.min.x - footprintMaxX, footprintMinX - b.max.x));
                float dz = Mathf.Max(0f, Mathf.Max(b.min.z - footprintMaxZ, footprintMinZ - b.max.z));
                float edgeDist = Mathf.Sqrt(dx * dx + dz * dz);
                if (edgeDist < featherRange)
                {
                    float w = 1f - (edgeDist / featherRange);
                    w = w * w * (3f - 2f * w);
                    float fullY = Mathf.Max(baseWorldY, b.max.y + clearance);
                    float featheredY = Mathf.Lerp(baseWorldY, fullY, w);
                    if (featheredY > bestTargetWorldY) bestTargetWorldY = featheredY;
                    anyNear = true;
                }
            }

            if (anyNear && bestTargetWorldY > baseWorldY)
            {
                float minLocalY = bestTargetWorldY - parentY;
                localPos.y = minLocalY;
                return minLocalY;
            }
            return float.NegativeInfinity;
        }

        /// <summary>
        /// Pushes the active tool out of any solid Brick Game colliders using Physics.ComputePenetration,
        /// allowing smooth sliding along the console surface with zero penetration or jitter.
        /// </summary>
        public bool ResolvePenetrationAgainst(Transform targetDevice)
        {
            if (targetDevice == null) return false;

            Collider[] toolCols = GetComponentsInChildren<Collider>(false);
            Collider[] deviceCols = targetDevice.GetComponentsInChildren<Collider>(false);
            if (toolCols.Length == 0 || deviceCols.Length == 0) return false;

            bool anyPenetration = false;
            for (int iter = 0; iter < 3; iter++)
            {
                bool movedThisPass = false;
                for (int i = 0; i < toolCols.Length; i++)
                {
                    Collider tc = toolCols[i];
                    if (tc == null || !tc.enabled || tc.isTrigger) continue;

                    for (int j = 0; j < deviceCols.Length; j++)
                    {
                        Collider dc = deviceCols[j];
                        if (dc == null || !dc.enabled || dc.isTrigger || dc is MeshCollider) continue;

                        if (Physics.ComputePenetration(
                            tc, tc.transform.position, tc.transform.rotation,
                            dc, dc.transform.position, dc.transform.rotation,
                            out Vector3 direction, out float distance))
                        {
                            if (distance > 0.0001f)
                            {
                                transform.position += direction * distance;
                                Physics.SyncTransforms();
                                anyPenetration = true;
                                movedThisPass = true;
                            }
                        }
                    }
                }
                if (!movedThisPass) break;
            }

            if (anyPenetration)
            {
                Vector3 lp = transform.localPosition;
                lp.x = Mathf.Clamp(lp.x, -matHalfExtents.x, matHalfExtents.x);
                lp.z = Mathf.Clamp(lp.z, -matHalfExtents.y, matHalfExtents.y);
                transform.localPosition = lp;
                targetLocalPos = new Vector3(lp.x, targetLocalPos.y, lp.z);
            }

            return anyPenetration;
        }

        private float GetDeviceSurfaceTopLocalY(Vector3 candidateLocalPos)
        {
            if (deviceStage == null) return 0f;
            Vector3 worldCandidate = transform.parent != null
                ? transform.parent.TransformPoint(candidateLocalPos)
                : candidateLocalPos;

            ScrewdriverTipSensor tip = GetComponentInChildren<ScrewdriverTipSensor>(true);
            Vector3 tipWorldCandidate = tip != null
                ? worldCandidate + (tip.transform.position - transform.position)
                : worldCandidate;

            float highestWorldY = float.MinValue;
            SampleSurfaceHeightAtXZ(worldCandidate, ref highestWorldY);
            if (tip != null) SampleSurfaceHeightAtXZ(tipWorldCandidate, ref highestWorldY);

            if (highestWorldY == float.MinValue) return 0f;
            Vector3 topWorld = new Vector3(worldCandidate.x, highestWorldY + 0.004f, worldCandidate.z);
            Vector3 topLocal = transform.parent != null
                ? transform.parent.InverseTransformPoint(topWorld)
                : topWorld;
            return topLocal.y;
        }

        private void SampleSurfaceHeightAtXZ(Vector3 worldPosXZ, ref float highestWorldY)
        {
            Ray downRay = new Ray(new Vector3(worldPosXZ.x, 0.6f, worldPosXZ.z), Vector3.down);
            RaycastHit[] hits = Physics.RaycastAll(downRay, 1.0f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i].collider;
                if (c == null || !c.transform.IsChildOf(deviceStage)) continue;
                if (hits[i].point.y > highestWorldY)
                    highestWorldY = hits[i].point.y;
            }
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
                if (Interactable3DObject.AnyObjectDragging) return;
                bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!overUI && cachedCam != null)
                {
                    Vector3 vp = cachedCam.ScreenToViewportPoint(pos);
                    if (vp.y >= 0.125f && vp.y <= 0.895f)
                    {
                        lastPointerPos = pos;
                        Ray ray = cachedCam.ScreenPointToRay(pos);
                        if (Physics.Raycast(ray, out RaycastHit hit, 10f))
                        {
                            if ((deviceStage != null && hit.transform.IsChildOf(deviceStage)) ||
                                hit.transform.GetComponentInParent<Interactable3DObject>() != null)
                            {
                                // Touched an Interactable3DObject (console or part): leave gesture to it
                                dragMode = DragMode.None;
                                return;
                            }
                            if (hit.transform.IsChildOf(transform))
                            {
                                dragMode = DragMode.MoveOnMat;
                                if (WorkbenchPlane.Raycast(ray, out float enter))
                                {
                                    Vector3 hitOnPlane = ray.GetPoint(enter);
                                    dragOffsetOnPlane = new Vector3(targetLocalPos.x - hitOnPlane.x, 0f, targetLocalPos.z - hitOnPlane.z);
                                }
                                targetLocalPos.y = dragLiftHeight;
                                return;
                            }
                        }

                        dragMode = DragMode.RotateTool;
                        yawVelocity = 0f;
                        pitchVelocity = 0f;
                    }
                }
            }
            else if (held && dragMode == DragMode.MoveOnMat && cachedCam != null)
            {
                Ray ray = cachedCam.ScreenPointToRay(pos);
                // Single unified drag plane for smooth X/Z + downward surface ray for exact hover height
                if (WorkbenchPlane.Raycast(ray, out float enter))
                {
                    Vector3 hitOnPlane = ray.GetPoint(enter);
                    float clampedX = Mathf.Clamp(hitOnPlane.x + dragOffsetOnPlane.x, -matHalfExtents.x, matHalfExtents.x);
                    float clampedZ = Mathf.Clamp(hitOnPlane.z + dragOffsetOnPlane.z, -matHalfExtents.y, matHalfExtents.y);
                    Vector3 candidateLocal = new Vector3(clampedX, dragLiftHeight, clampedZ);
                    // Let ApplyUpwardSurfaceClearance in Update() be the single smooth owner of Y height
                    targetLocalPos = candidateLocal;
                }
            }
            else if (held && dragMode == DragMode.RotateTool)
            {
                Vector2 delta = pos - lastPointerPos;
                lastPointerPos = pos;

                float dt = Mathf.Max(Time.unscaledDeltaTime, 0.001f);
                float dYaw = -delta.x * dragSensitivity;
                float dPitch = delta.y * dragSensitivity;

                targetYaw += dYaw;
                targetPitch = Mathf.Clamp(targetPitch + dPitch, minPitch, maxPitch);

                float instantYawVel = Mathf.Clamp(dYaw / dt, -420f, 420f);
                float instantPitchVel = Mathf.Clamp(dPitch / dt, -240f, 240f);
                yawVelocity = Mathf.Lerp(yawVelocity, instantYawVel, 0.45f);
                pitchVelocity = Mathf.Lerp(pitchVelocity, instantPitchVel, 0.45f);
            }
            else if (!held && dragMode != DragMode.None)
            {
                if (dragMode == DragMode.MoveOnMat)
                {
                    ScrewdriverTipSensor tip = GetComponentInChildren<ScrewdriverTipSensor>(false);
                    bool onScrew = tip != null && tip.IsTouchingScrew;
                    if (!onScrew)
                        targetLocalPos.y = 0f;
                }
                dragMode = DragMode.None;
            }
        }
    }
}
