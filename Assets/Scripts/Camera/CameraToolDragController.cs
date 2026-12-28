using System.Collections.Generic;
using CrazyRepair.Clock;
using CrazyRepair.Managers;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CrazyRepair.CameraLevel
{
    /// <summary>
    /// Single-owner tool controller strictly for CameraGameScene (exact Radio/Clock parity):
    /// - Constant visual Screwdriver size via distance-compensated scaling.
    /// - 3-way touch split: tool -> slide straight X/Z; empty mat -> Clock-parity tip turning;
    ///   camera body -> Interactable3DObject surface-only rotation.
    /// - Handles both front Screw_1..4 (rusty = longer hold) and Lens_Screw_1..3 (including Fault 2).
    /// - Strict Main Work Center physical Sponge contact (front-facing only, zero bleed, soap bubbles).
    /// </summary>
    public class CameraToolDragController : MonoBehaviour
    {
        private Transform sdTransform;
        private Transform spTransform;
        private Transform sdTipTransform;
        private HandInputController handInput;
        private CameraUIManager uiManager;
        private List<ClockScrewInteractable> activeScrews;
        private HashSet<ClockScrewInteractable> reinstallAllowedSet;
        private List<CameraCleanablePart> cleanables;
        private Transform[] traySlots;
        private int nextTrayIndex;
        private System.Func<bool> canCleanCheck;
        private System.Func<Transform> getCenteredRootCallback;
        private System.Action<string> onCleanBlocked;
        private System.Action<string> onWrongScrewUse;
        private Transform cameraRootCache;

        private bool isDraggingSd;
        private bool isRotatingSd;
        private bool isDraggingSp;
        private bool wasLastDownOnTool;
        private bool hasShownTurnHint;
        private Vector3 dragOffsetOnPlane;
        private Vector3 prevSpWorldPos;

        private ClockScrewInteractable engagedScrew;
        private float holdTimer;
        private float preEngageTimer;
        private float ratchetTimer;
        private float postScrewCooldown;
        private float tipContactCooldown;
        private float blockedHintCooldown;
        private bool isAnimatingSpin;
        private bool isReinstallMode;
        private const float NormalHoldDuration = 1.0f;
        private const float RustyHoldDuration = 1.35f;
        private const float PreEngageDelay = 0.12f;

        private Image unlockRingImage;
        private static Sprite cachedRingSprite;

        [Header("Camera Tool Tuning")]
        [SerializeField] private float spongeScaleMultiplier = 2.45f;
        [SerializeField] private float edgeExtendMargin = 0.025f;

        private bool hasScaledSponge;
        private bool hasCachedSdScale;
        private Vector3 sdBaseLocalScale = Vector3.one;
        private float sdRefCamDist = 1f;
        private bool hasMatBounds;
        private float matMinX = -0.22f;
        private float matMaxX = 0.22f;
        private float matMinZ = -0.34f;
        private float matMaxZ = 0.34f;
        private const float DragPlaneY = 0.085f;
        private static readonly Vector3 SpBaseEuler = new Vector3(12f, -15f, 0f);
        private Vector3 spVelocity;
        private float sdManualYaw = -22f;
        private float sdManualPitch = 20f;
        private float sdYawVel;
        private float sdPitchVel;
        private const float SdDragSensitivity = 0.32f;
        private const float SdRotationSmoothSpeed = 18f;
        private const float SdInertiaDamping = 6.5f;
        private const float SdMinPitch = -24f;
        private const float SdMaxPitch = 36f;
        private Vector2 prevRotatePos;
        private Vector2 prevSdPointerPos;
        private bool hasPrevSdPointerPos;
        private float sdPointerSpeedPx;
        private readonly Queue<ParticleSystem> bubblePool = new Queue<ParticleSystem>();
        private float bubbleCooldown;

        public bool IsEngaged => engagedScrew != null;
        public bool IsAnimatingSpin => isAnimatingSpin;
        public bool WasLastDownOnTool => wasLastDownOnTool;
        public bool IsReinstallMode
        {
            get => isReinstallMode;
            set => isReinstallMode = value;
        }

        public void Configure(
            Transform screwdriverTf,
            Transform spongeTf,
            HandInputController hand,
            CameraUIManager ui,
            Transform cameraRoot,
            List<ClockScrewInteractable> screws,
            List<CameraCleanablePart> cameraCleanables,
            Transform[] screwTraySlots,
            System.Func<bool> canClean,
            System.Action<string> cleanBlockedCallback,
            System.Func<Transform> getCenteredRoot,
            System.Action<string> wrongUseCallback = null)
        {
            sdTransform = screwdriverTf;
            spTransform = spongeTf;
            handInput = hand;
            uiManager = ui;
            cameraRootCache = cameraRoot;
            activeScrews = screws;
            cleanables = cameraCleanables;
            traySlots = screwTraySlots;
            canCleanCheck = canClean;
            onCleanBlocked = cleanBlockedCallback;
            getCenteredRootCallback = getCenteredRoot;
            onWrongScrewUse = wrongUseCallback;
            reinstallAllowedSet = new HashSet<ClockScrewInteractable>();

            CacheMatBounds();

            Vector3 spawnPos = new Vector3(
                Mathf.Lerp(matMinX, matMaxX, 0.32f),
                DragPlaneY,
                Mathf.Lerp(matMinZ, matMaxZ, 0.14f));

            if (sdTransform != null)
            {
                var tipSensor = sdTransform.GetComponentInChildren<CrazyRepair.Repair.ScrewdriverTipSensor>(true);
                sdTipTransform = tipSensor != null ? tipSensor.transform : null;
                if (!hasCachedSdScale)
                {
                    sdBaseLocalScale = sdTransform.localScale;
                    hasCachedSdScale = true;
                }
                Camera mainCam = Camera.main;
                if (mainCam != null)
                {
                    Vector3 matCenter = new Vector3((matMinX + matMaxX) * 0.5f, DragPlaneY, (matMinZ + matMaxZ) * 0.5f);
                    sdRefCamDist = Mathf.Max(0.25f, Vector3.Distance(mainCam.transform.position, matCenter));
                }
                sdTransform.position = spawnPos;
                sdTransform.localRotation = Quaternion.Euler(sdManualPitch, sdManualYaw, 0f);
                UpdateScrewdriverPerspectiveScale(mainCam);
            }

            if (spTransform != null)
            {
                if (!hasScaledSponge)
                {
                    spTransform.localScale *= spongeScaleMultiplier;
                    hasScaledSponge = true;
                }
                spTransform.position = spawnPos;
                spTransform.rotation = Quaternion.Euler(SpBaseEuler);
            }
        }

        public void SetScrewReinstallAllowed(ClockScrewInteractable screw, bool allowed)
        {
            if (screw == null) return;
            if (reinstallAllowedSet == null) reinstallAllowedSet = new HashSet<ClockScrewInteractable>();
            if (allowed) reinstallAllowedSet.Add(screw);
            else reinstallAllowedSet.Remove(screw);
        }

        public bool IsScreenPointOnActiveTool(Camera cam, Vector2 screenPos)
        {
            if (cam == null) return false;
            int toolIdx = uiManager != null ? uiManager.HeldToolIndex : -1;
            Transform activeTf = toolIdx == 0 ? sdTransform : (toolIdx == 1 ? spTransform : null);
            if (activeTf == null || !activeTf.gameObject.activeInHierarchy) return false;

            Renderer[] rends = activeTf.GetComponentsInChildren<Renderer>(false);
            if (rends.Length == 0) return false;
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);

            Vector3 mn = b.min;
            Vector3 mx = b.max;
            float minX = float.MaxValue, maxX = float.MinValue;
            float minY = float.MaxValue, maxY = float.MinValue;
            bool anyInFront = false;
            for (int cx = 0; cx < 2; cx++)
            {
                for (int cy = 0; cy < 2; cy++)
                {
                    for (int cz = 0; cz < 2; cz++)
                    {
                        Vector3 cs = cam.WorldToScreenPoint(new Vector3(cx == 0 ? mn.x : mx.x, cy == 0 ? mn.y : mx.y, cz == 0 ? mn.z : mx.z));
                        if (cs.z <= 0f) continue;
                        anyInFront = true;
                        if (cs.x < minX) minX = cs.x;
                        if (cs.x > maxX) maxX = cs.x;
                        if (cs.y < minY) minY = cs.y;
                        if (cs.y > maxY) maxY = cs.y;
                    }
                }
            }
            return anyInFront && screenPos.x >= minX && screenPos.x <= maxX && screenPos.y >= minY && screenPos.y <= maxY;
        }

        private void CacheMatBounds()
        {
            GameObject matGo = GameObject.Find("LargeRepairMat");
            if (matGo != null)
            {
                Renderer r = matGo.GetComponentInChildren<Renderer>(true);
                if (r != null)
                {
                    Bounds b = r.bounds;
                    if (b.size.x > 0.1f && b.size.z > 0.1f)
                    {
                        matMinX = b.min.x;
                        matMaxX = b.max.x;
                        matMinZ = b.min.z;
                        matMaxZ = b.max.z;
                        hasMatBounds = true;
                        return;
                    }
                }
            }
            matMinX = -0.22f;
            matMaxX = 0.22f;
            matMinZ = -0.34f;
            matMaxZ = 0.34f;
            hasMatBounds = true;
        }

        private Vector3 ClampToMat(Vector3 pt)
        {
            if (!hasMatBounds) CacheMatBounds();
            pt.x = Mathf.Clamp(pt.x, matMinX - edgeExtendMargin, matMaxX + edgeExtendMargin);
            pt.z = Mathf.Clamp(pt.z, matMinZ - edgeExtendMargin, matMaxZ + edgeExtendMargin);
            pt.y = DragPlaneY;
            return pt;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (blockedHintCooldown > 0f) blockedHintCooldown -= dt;
            if (postScrewCooldown > 0f) postScrewCooldown -= dt;
            if (tipContactCooldown > 0f) tipContactCooldown -= dt;
            if (bubbleCooldown > 0f) bubbleCooldown -= dt;

            int toolIdx = uiManager != null ? uiManager.HeldToolIndex : -1;
            if (toolIdx != 0)
            {
                ClearScrewEngagement();
                isDraggingSd = false;
                isRotatingSd = false;
                hasPrevSdPointerPos = false;
                sdPointerSpeedPx = 0f;
                if (hasShownTurnHint)
                {
                    hasShownTurnHint = false;
                    uiManager?.SetStatus("");
                }
            }
            if (toolIdx != 1) isDraggingSp = false;

            if (toolIdx == 0 && sdTransform != null && sdTransform.gameObject.activeInHierarchy)
            {
                if (!hasShownTurnHint && engagedScrew == null && !isAnimatingSpin && !isDraggingSd && !isRotatingSd)
                {
                    hasShownTurnHint = true;
                    uiManager?.SetStatus("Drag tool to move \u2022 Drag empty mat to turn tip");
                }
                UpdateScrewdriver();
            }
            else if (toolIdx == 1 && spTransform != null && spTransform.gameObject.activeInHierarchy)
            {
                UpdateSponge();
            }
            else if (handInput != null)
            {
                handInput.IsToolBusy = false;
            }
        }

        private void UpdateScrewdriver()
        {
            if (isAnimatingSpin) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            UpdateScrewdriverPerspectiveScale(cam);

            ReadPointer(out bool down, out bool held, out bool up, out Vector2 pos);
            float dtFrame = Mathf.Max(Time.unscaledDeltaTime, 0.001f);
            sdPointerSpeedPx = (hasPrevSdPointerPos && held && !down)
                ? (pos - prevSdPointerPos).magnitude / dtFrame
                : 0f;
            prevSdPointerPos = pos;
            hasPrevSdPointerPos = true;

            if (down && !IsOverUI())
            {
                if (IsPointerHitOnScrewdriver(cam, pos))
                {
                    wasLastDownOnTool = true;
                    isDraggingSd = true;
                    isRotatingSd = false;
                    Plane plane = new Plane(Vector3.up, new Vector3(0f, DragPlaneY, 0f));
                    if (plane.Raycast(cam.ScreenPointToRay(pos), out float enter))
                    {
                        Vector3 hitPt = cam.ScreenPointToRay(pos).GetPoint(enter);
                        dragOffsetOnPlane = new Vector3(sdTransform.position.x - hitPt.x, 0f, sdTransform.position.z - hitPt.z);
                    }
                    else dragOffsetOnPlane = Vector3.zero;
                    if (handInput != null) handInput.IsToolBusy = true;
                }
                else if (IsRayHitOnCamera(cam, pos))
                {
                    wasLastDownOnTool = false;
                    isDraggingSd = false;
                    isRotatingSd = false;
                    if (handInput != null) handInput.IsToolBusy = false;
                    if (!IsScreenNearAnyScrew(cam, pos, 58f) && onWrongScrewUse != null)
                        onWrongScrewUse.Invoke("Screwdriver is only for screws!");
                }
                else
                {
                    wasLastDownOnTool = false;
                    isDraggingSd = false;
                    isRotatingSd = true;
                    prevRotatePos = pos;
                    sdYawVel = 0f;
                    sdPitchVel = 0f;
                    if (handInput != null) handInput.IsToolBusy = true;
                }
            }
            else if (held && isDraggingSd)
            {
                Plane plane = new Plane(Vector3.up, new Vector3(0f, DragPlaneY, 0f));
                Ray ray = cam.ScreenPointToRay(pos);
                if (plane.Raycast(ray, out float enter))
                {
                    Vector3 hitPt = ray.GetPoint(enter);
                    Vector3 target = ClampToMat(new Vector3(hitPt.x + dragOffsetOnPlane.x, DragPlaneY, hitPt.z + dragOffsetOnPlane.z));
                    sdTransform.position = Vector3.Lerp(sdTransform.position, target, 1f - Mathf.Exp(-28f * Time.unscaledDeltaTime));
                }
                sdTransform.localRotation = Quaternion.Slerp(
                    sdTransform.localRotation,
                    Quaternion.Euler(sdManualPitch, sdManualYaw, 0f),
                    1f - Mathf.Exp(-SdRotationSmoothSpeed * Time.unscaledDeltaTime));
            }
            else if (held && isRotatingSd)
            {
                Vector2 delta = pos - prevRotatePos;
                prevRotatePos = pos;
                float dt = Mathf.Max(Time.unscaledDeltaTime, 0.001f);
                float dYaw = -delta.x * SdDragSensitivity;
                float dPitch = delta.y * SdDragSensitivity;
                sdManualYaw += dYaw;
                sdManualPitch = Mathf.Clamp(sdManualPitch + dPitch, SdMinPitch, SdMaxPitch);
                sdYawVel = Mathf.Lerp(sdYawVel, Mathf.Clamp(dYaw / dt, -420f, 420f), 0.45f);
                sdPitchVel = Mathf.Lerp(sdPitchVel, Mathf.Clamp(dPitch / dt, -240f, 240f), 0.45f);
                sdTransform.localRotation = Quaternion.Slerp(
                    sdTransform.localRotation,
                    Quaternion.Euler(sdManualPitch, sdManualYaw, 0f),
                    1f - Mathf.Exp(-SdRotationSmoothSpeed * dt));
            }
            else if (up)
            {
                wasLastDownOnTool = false;
                isDraggingSd = false;
                isRotatingSd = false;
                if (handInput != null) handInput.IsToolBusy = false;
            }
            else if (!isDraggingSd && !isRotatingSd)
            {
                float dt = Mathf.Max(Time.unscaledDeltaTime, 0.001f);
                if (Mathf.Abs(sdYawVel) > 0.01f || Mathf.Abs(sdPitchVel) > 0.01f)
                {
                    sdManualYaw += sdYawVel * dt;
                    sdManualPitch = Mathf.Clamp(sdManualPitch + sdPitchVel * dt, SdMinPitch, SdMaxPitch);
                    float damp = Mathf.Exp(-SdInertiaDamping * dt);
                    sdYawVel *= damp;
                    sdPitchVel *= damp;
                }
                sdTransform.localRotation = Quaternion.Slerp(
                    sdTransform.localRotation,
                    Quaternion.Euler(sdManualPitch, sdManualYaw, 0f),
                    1f - Mathf.Exp(-SdRotationSmoothSpeed * dt));
            }

            float sweepThreshold = Mathf.Max(220f, Screen.width * 0.16f);
            bool sweepingFast = isDraggingSd && engagedScrew == null && sdPointerSpeedPx > sweepThreshold;
            if (isRotatingSd || sweepingFast || postScrewCooldown > 0f || activeScrews == null || activeScrews.Count == 0)
            {
                ClearScrewEngagement();
                return;
            }

            Vector3 tipWorld = GetScrewdriverTipWorld();
            ClockScrewInteractable targetScrew = FindScrewNearTip(cam, tipWorld, engagedScrew, out bool targetIsReinstall);
            if (targetScrew == null)
            {
                ClearScrewEngagement();
                return;
            }

            if (engagedScrew != targetScrew)
            {
                engagedScrew = targetScrew;
                holdTimer = 0f;
                preEngageTimer = 0f;
                ratchetTimer = 0f;
            }

            if (preEngageTimer < PreEngageDelay)
            {
                preEngageTimer += Time.unscaledDeltaTime;
                if (preEngageTimer >= PreEngageDelay && tipContactCooldown <= 0f && Application.isPlaying)
                {
                    tipContactCooldown = 0.60f;
                    try { HapticFeedbackManager.EnsureInstance().PlayTipContact(); } catch { }
                }
                return;
            }

            float requiredDur = engagedScrew.IsRusty && !targetIsReinstall ? RustyHoldDuration : NormalHoldDuration;
            holdTimer += Time.unscaledDeltaTime;
            sdTransform.localRotation = Quaternion.Slerp(
                sdTransform.localRotation,
                Quaternion.Euler(sdManualPitch, sdManualYaw, 0f),
                1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));

            ratchetTimer += Time.unscaledDeltaTime;
            if (ratchetTimer >= 0.28f)
            {
                ratchetTimer = 0f;
                if (Application.isPlaying)
                {
                    try
                    {
                        HapticFeedbackManager.EnsureInstance().PlayRatchetPulse();
                        RepairAudioManager.EnsureInstance().PlayRatchetTick();
                    }
                    catch { }
                }
            }

            float norm = Mathf.Clamp01(holdTimer / requiredDur);
            Vector3 ringWorld = targetIsReinstall ? engagedScrew.GetHoleWorldPosition() : engagedScrew.GetScrewCenterWorld();
            UpdateRing(cam, ringWorld, norm);

            int pct = Mathf.RoundToInt(norm * 100f);
            uiManager?.SetStatus(targetIsReinstall ? $"Tightening screw... {pct}%" : $"Unscrewing screw... {pct}%");

            if (norm >= 1f)
            {
                isAnimatingSpin = true;
                HideRing();
                ClockScrewInteractable active = engagedScrew;
                engagedScrew = null;
                holdTimer = 0f;

                if (targetIsReinstall)
                {
                    active.ExecuteAnimatedReinstall();
                }
                else
                {
                    Transform slot = traySlots != null && traySlots.Length > 0
                        ? traySlots[nextTrayIndex % traySlots.Length]
                        : null;
                    nextTrayIndex++;
                    active.ExecuteAnimatedUnscrew(slot);
                }

                Invoke(nameof(FinishSpinLock), 0.78f);
            }
        }

        private void FinishSpinLock()
        {
            isAnimatingSpin = false;
            postScrewCooldown = 0.50f;
        }

        private void UpdateSponge()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            ReadPointer(out bool down, out bool held, out bool up, out Vector2 pos);

            if (down && !IsOverUI())
            {
                if (IsScreenNearTool(cam, spTransform, pos, Mathf.Max(95f, Screen.width * 0.12f)))
                {
                    wasLastDownOnTool = true;
                    isDraggingSp = true;
                    prevSpWorldPos = spTransform.position;
                    Plane plane = new Plane(Vector3.up, new Vector3(0f, DragPlaneY, 0f));
                    if (plane.Raycast(cam.ScreenPointToRay(pos), out float enter))
                    {
                        Vector3 hitPt = cam.ScreenPointToRay(pos).GetPoint(enter);
                        dragOffsetOnPlane = new Vector3(spTransform.position.x - hitPt.x, 0f, spTransform.position.z - hitPt.z);
                    }
                    else dragOffsetOnPlane = Vector3.zero;
                    if (handInput != null) handInput.IsToolBusy = true;
                }
                else
                {
                    wasLastDownOnTool = false;
                    isDraggingSp = false;
                    if (handInput != null) handInput.IsToolBusy = false;
                }
            }
            else if (held && isDraggingSp)
            {
                Plane plane = new Plane(Vector3.up, new Vector3(0f, DragPlaneY, 0f));
                Ray ray = cam.ScreenPointToRay(pos);
                Vector3 prevPos = spTransform.position;
                if (plane.Raycast(ray, out float enter))
                {
                    Vector3 hitPt = ray.GetPoint(enter);
                    Vector3 target = ClampToMat(new Vector3(hitPt.x + dragOffsetOnPlane.x, DragPlaneY, hitPt.z + dragOffsetOnPlane.z));
                    spTransform.position = Vector3.Lerp(spTransform.position, target, 1f - Mathf.Exp(-24f * Time.unscaledDeltaTime));
                }
                float dt = Mathf.Max(Time.unscaledDeltaTime, 0.001f);
                Vector3 instVel = (spTransform.position - prevPos) / dt;
                spVelocity = Vector3.Lerp(spVelocity, instVel, 1f - Mathf.Exp(-14f * dt));

                float spPitch = Mathf.Clamp(SpBaseEuler.x + spVelocity.z * 22f, -12f, 34f);
                float spYaw = SpBaseEuler.y + Mathf.Clamp(spVelocity.x * 26f, -25f, 25f);
                float spRoll = Mathf.Clamp(-spVelocity.x * 22f, -18f, 18f);
                spTransform.rotation = Quaternion.Slerp(spTransform.rotation, Quaternion.Euler(spPitch, spYaw, spRoll), 1f - Mathf.Exp(-12f * dt));

                float moved = Vector3.Distance(spTransform.position, prevSpWorldPos);
                if (moved > 0.002f && cleanables != null)
                {
                    prevSpWorldPos = spTransform.position;
                    ScrubCleanablesUnderSponge(cam, spTransform.position, moved);
                }
            }
            else if (up)
            {
                wasLastDownOnTool = false;
                isDraggingSp = false;
                if (handInput != null) handInput.IsToolBusy = false;
            }
            else if (!isDraggingSp)
            {
                float dt = Mathf.Max(Time.unscaledDeltaTime, 0.001f);
                spVelocity = Vector3.Lerp(spVelocity, Vector3.zero, 1f - Mathf.Exp(-8f * dt));
                spTransform.rotation = Quaternion.Slerp(spTransform.rotation, Quaternion.Euler(SpBaseEuler), 1f - Mathf.Exp(-6f * dt));
            }
        }

        private void ScrubCleanablesUnderSponge(Camera cam, Vector3 spongePos, float movedDist)
        {
            if (canCleanCheck != null && !canCleanCheck())
            {
                if (blockedHintCooldown <= 0f)
                {
                    blockedHintCooldown = 1.2f;
                    if (Application.isPlaying)
                    {
                        try
                        {
                            HapticFeedbackManager.EnsureInstance().PlayError();
                            RepairAudioManager.EnsureInstance().PlayWrongOrderBuzz();
                        }
                        catch { }
                    }
                    onCleanBlocked?.Invoke("First disassemble the Camera!");
                }
                return;
            }

            Vector3 spScreen = cam.WorldToScreenPoint(spongePos);
            if (spScreen.z <= 0f) return;
            Vector2 sp2 = new Vector2(spScreen.x, spScreen.y);
            Transform centerRoot = getCenteredRootCallback != null ? getCenteredRootCallback() : null;

            // Strict Main Work Center physical contact (front-most camera-facing solid hit only)
            Ray ray = cam.ScreenPointToRay(sp2);
            RaycastHit[] hits = Physics.RaycastAll(ray, 10f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            for (int i = 0; i < hits.Length; i++)
            {
                Transform ht = hits[i].transform;
                if (ht == null) continue;
                if (spTransform != null && (ht == spTransform || ht.IsChildOf(spTransform))) continue;
                if (sdTransform != null && (ht == sdTransform || ht.IsChildOf(sdTransform))) continue;

                bool frontFacing = Vector3.Dot(hits[i].normal, -ray.direction) > 0.15f;
                bool inPhysicalRange = Vector3.Distance(spongePos, hits[i].point) <= 0.065f;
                CameraCleanablePart cp = ht.GetComponentInParent<CameraCleanablePart>();
                bool inCenter = centerRoot == null || (cp != null && (cp.transform == centerRoot || cp.transform.IsChildOf(centerRoot)));

                if (cp != null && !cp.IsCleaned && frontFacing && inPhysicalRange && inCenter)
                {
                    cp.AddScrubAmount(Mathf.Clamp(movedDist * 5.2f, 0.03f, 0.14f));
                    SpawnBubbles(hits[i].point + hits[i].normal * 0.006f);
                    if (Application.isPlaying)
                    {
                        try
                        {
                            HapticFeedbackManager.EnsureInstance().PlayScrubTick();
                            RepairAudioManager.EnsureInstance().PlaySpongeScrub();
                        }
                        catch { }
                    }
                }
                return;
            }
        }

        private void UpdateScrewdriverPerspectiveScale(Camera cam)
        {
            if (cam == null || sdTransform == null || !hasCachedSdScale || sdRefCamDist <= 0.001f) return;
            float dist = Vector3.Distance(cam.transform.position, sdTransform.position);
            float factor = Mathf.Clamp(dist / sdRefCamDist, 0.65f, 1.35f);
            sdTransform.localScale = sdBaseLocalScale * factor;
        }

        private bool IsRayHitOnCamera(Camera cam, Vector2 screenPos)
        {
            if (cameraRootCache == null) return false;
            Ray ray = cam.ScreenPointToRay(screenPos);
            RaycastHit[] hits = Physics.RaycastAll(ray, 10f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Transform t = hits[i].transform;
                if (t != null && (t == cameraRootCache || t.IsChildOf(cameraRootCache)))
                    return true;
            }
            return false;
        }

        private bool IsScreenNearAnyScrew(Camera cam, Vector2 screenPos, float pxRadius)
        {
            if (activeScrews == null) return false;
            for (int i = 0; i < activeScrews.Count; i++)
            {
                ClockScrewInteractable s = activeScrews[i];
                if (s == null) continue;
                Vector3 wp = s.State == ClockScrewInteractable.ScrewState.Installed ? s.GetScrewCenterWorld() : s.GetHoleWorldPosition();
                Vector3 sp = cam.WorldToScreenPoint(wp);
                if (sp.z > 0f && Vector2.Distance(new Vector2(sp.x, sp.y), screenPos) <= pxRadius)
                    return true;
            }
            return false;
        }

        private Vector3 GetScrewdriverTipWorld()
        {
            if (sdTipTransform != null) return sdTipTransform.position;
            Renderer[] rends = sdTransform.GetComponentsInChildren<Renderer>(false);
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                return new Vector3(b.min.x, b.center.y, b.center.z);
            }
            return sdTransform.position;
        }

        private bool IsPointerHitOnScrewdriver(Camera cam, Vector2 screenPos)
        {
            if (sdTransform == null) return false;
            Ray ray = cam.ScreenPointToRay(screenPos);
            RaycastHit[] rayHits = Physics.RaycastAll(ray, 10f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < rayHits.Length; i++)
            {
                Transform t = rayHits[i].transform;
                if (t != null && (t == sdTransform || t.IsChildOf(sdTransform)))
                    return true;
            }
            return false;
        }

        private ClockScrewInteractable FindScrewNearTip(Camera cam, Vector3 tipWorld, ClockScrewInteractable currentEngaged, out bool asReinstall)
        {
            asReinstall = false;
            Vector3 tipScreen = cam.WorldToScreenPoint(tipWorld);
            if (tipScreen.z <= 0f) return null;

            float enterDist = Mathf.Max(46f, Screen.width * 0.036f);
            float exitDist = enterDist + 16f;
            float bestDist = float.MaxValue;
            ClockScrewInteractable best = null;
            bool bestReinstall = false;

            for (int i = 0; i < activeScrews.Count; i++)
            {
                ClockScrewInteractable s = activeScrews[i];
                if (s == null || !s.gameObject.activeInHierarchy) continue;

                bool canReinstall = (isReinstallMode || (reinstallAllowedSet != null && reinstallAllowedSet.Contains(s))) &&
                                    s.State == ClockScrewInteractable.ScrewState.RemovedInTray;
                bool canUnscrew = !isReinstallMode && s.State == ClockScrewInteractable.ScrewState.Installed;
                if (!canUnscrew && !canReinstall) continue;

                Vector3 worldPt = canReinstall ? s.GetHoleWorldPosition() : s.GetScrewCenterWorld();
                Vector3 sp = cam.WorldToScreenPoint(worldPt);
                if (sp.z <= 0f) continue;

                float d = Vector2.Distance(new Vector2(tipScreen.x, tipScreen.y), new Vector2(sp.x, sp.y));
                float threshold = (s == currentEngaged) ? exitDist : enterDist;
                if (d <= threshold && d < bestDist)
                {
                    bestDist = d;
                    best = s;
                    bestReinstall = canReinstall;
                }
            }
            asReinstall = bestReinstall;
            return best;
        }

        private static bool IsScreenNearTool(Camera cam, Transform toolTf, Vector2 screenPos, float maxDist)
        {
            Renderer[] rends = toolTf.GetComponentsInChildren<Renderer>(false);
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                Vector3 sp = cam.WorldToScreenPoint(b.center);
                if (sp.z > 0f && Vector2.Distance(new Vector2(sp.x, sp.y), screenPos) <= maxDist) return true;
                Vector3 sMin = cam.WorldToScreenPoint(b.min);
                Vector3 sMax = cam.WorldToScreenPoint(b.max);
                if (screenPos.x >= Mathf.Min(sMin.x, sMax.x) - 56f && screenPos.x <= Mathf.Max(sMin.x, sMax.x) + 56f &&
                    screenPos.y >= Mathf.Min(sMin.y, sMax.y) - 56f && screenPos.y <= Mathf.Max(sMin.y, sMax.y) + 56f)
                    return true;
            }
            Vector3 p = cam.WorldToScreenPoint(toolTf.position);
            return p.z > 0f && Vector2.Distance(new Vector2(p.x, p.y), screenPos) <= maxDist;
        }

        private static void ReadPointer(out bool down, out bool held, out bool up, out Vector2 pos)
        {
#if ENABLE_INPUT_SYSTEM
            if (Pointer.current != null)
            {
                down = Pointer.current.press.wasPressedThisFrame;
                held = Pointer.current.press.isPressed;
                up = Pointer.current.press.wasReleasedThisFrame;
                pos = Pointer.current.position.ReadValue();
                return;
            }
            down = held = up = false;
            pos = Vector2.zero;
#else
            down = Input.GetMouseButtonDown(0);
            held = Input.GetMouseButton(0);
            up = Input.GetMouseButtonUp(0);
            pos = Input.mousePosition;
#endif
        }

        private static bool IsOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        private void SpawnBubbles(Vector3 worldPos)
        {
            if (bubbleCooldown > 0f || !Application.isPlaying) return;
            bubbleCooldown = 0.08f;
            ParticleSystem ps = bubblePool.Count > 0 ? bubblePool.Dequeue() : CreateBubbleSystem();
            ps.transform.position = worldPos;
            ps.gameObject.SetActive(true);
            ps.Play();
            StartCoroutine(ReturnBubbleRoutine(ps, 0.65f));
        }

        private System.Collections.IEnumerator ReturnBubbleRoutine(ParticleSystem ps, float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            if (ps != null)
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.gameObject.SetActive(false);
                bubblePool.Enqueue(ps);
            }
        }

        private static ParticleSystem CreateBubbleSystem()
        {
            GameObject go = new GameObject("CameraSoapBubbles");
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = 0.50f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.009f);
            main.startColor = new Color(0.85f, 0.96f, 1f, 0.85f);
            main.maxParticles = 10;
            var em = ps.emission;
            em.enabled = true;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 4) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.012f;
            return ps;
        }

        private void ClearScrewEngagement()
        {
            engagedScrew = null;
            holdTimer = 0f;
            preEngageTimer = 0f;
            ratchetTimer = 0f;
            HideRing();
        }

        private void EnsureRing()
        {
            if (unlockRingImage != null) return;
            GameObject canvasGo = GameObject.Find("CameraHUDCanvas");
            Canvas canvas = canvasGo != null ? canvasGo.GetComponent<Canvas>() : FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            if (cachedRingSprite == null) cachedRingSprite = CreateRingSprite(128, 0.72f, 0.96f);

            var go = new GameObject("CameraScrewUnlockRingHUD", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(canvas.transform, false);
            go.transform.SetAsLastSibling();
            unlockRingImage = go.GetComponent<Image>();
            unlockRingImage.sprite = cachedRingSprite;
            unlockRingImage.type = Image.Type.Filled;
            unlockRingImage.fillMethod = Image.FillMethod.Radial360;
            unlockRingImage.fillOrigin = (int)Image.Origin360.Top;
            unlockRingImage.fillClockwise = true;
            unlockRingImage.raycastTarget = false;
            unlockRingImage.rectTransform.sizeDelta = new Vector2(88f, 88f);
            unlockRingImage.enabled = false;
        }

        private void UpdateRing(Camera cam, Vector3 worldPos, float progress)
        {
            EnsureRing();
            if (unlockRingImage == null) return;
            Vector3 sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z <= 0f) { HideRing(); return; }
            Canvas c = unlockRingImage.canvas;
            Camera uiCam = c != null && c.renderMode != RenderMode.ScreenSpaceOverlay ? c.worldCamera : null;
            if (c != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(c.transform as RectTransform, sp, uiCam, out Vector3 uiPt))
                unlockRingImage.rectTransform.position = uiPt;
            else
                unlockRingImage.rectTransform.position = sp;
            unlockRingImage.fillAmount = Mathf.Clamp01(progress);
            unlockRingImage.color = Color.Lerp(new Color(0.08f, 0.88f, 1f, 0.95f), new Color(0.18f, 0.98f, 0.45f, 1f), progress);
            unlockRingImage.enabled = true;
        }

        private void HideRing()
        {
            if (unlockRingImage != null) unlockRingImage.enabled = false;
        }

        private void OnDisable()
        {
            CancelInvoke(nameof(FinishSpinLock));
            isAnimatingSpin = false;
            isDraggingSd = false;
            isRotatingSd = false;
            isDraggingSp = false;
            wasLastDownOnTool = false;
            if (handInput != null) handInput.IsToolBusy = false;
            ClearScrewEngagement();
        }

        private static Sprite CreateRingSprite(int size, float innerNorm, float outerNorm)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float half = (size - 1) * 0.5f;
            float inv = 1f / half;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float r = Mathf.Sqrt(((x - half) * inv) * ((x - half) * inv) + ((y - half) * inv) * ((y - half) * inv));
                    float a = 0f;
                    if (r >= innerNorm && r <= outerNorm)
                        a = Mathf.Min(Mathf.Clamp01((r - innerNorm) * 16f), Mathf.Clamp01((outerNorm - r) * 16f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
