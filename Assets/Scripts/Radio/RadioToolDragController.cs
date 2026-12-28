using System.Collections.Generic;
using CrazyRepair.Clock;
using CrazyRepair.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CrazyRepair.Radio
{
    /// <summary>
    /// Clean, single-owner tool controller strictly for RadioGameScene:
    /// - Replaces competing ScrewdriverTool / ClockScrewdriverController / WorkshopToolStageRotator.
    /// - Moves the active Screwdriver or Sponge 1:1 across the full blue mat (including bottom edge).
    /// - Uses reliable screen-space tip matching so all 4 Radio screws unscrew & reinstall cleanly
    ///   with one 2D HUD circular loading ring, haptics, audio, and a 0.5s post-screw cooldown.
    /// - Wipes all 5 Radio WipeCleaner parts cleanly with the Sponge.
    /// </summary>
    public class RadioToolDragController : MonoBehaviour
    {
        private Transform sdTransform;
        private Transform spTransform;
        private Transform sdTipTransform;
        private HandInputController handInput;
        private RadioUIManager uiManager;
        private List<ClockScrewInteractable> screws;
        private List<WipeCleaner> cleaners;
        private Transform[] traySlots;
        private int nextTrayIndex;
        private System.Func<bool> canCleanCheck;
        private System.Func<Transform> getCenteredRootCallback;
        private System.Action<string> onCleanBlocked;
        private float blockedHintCooldown;
        private bool wasLastDownOnTool;

        public bool WasLastDownOnTool => wasLastDownOnTool;

        public bool IsScreenPointOnActiveTool(Camera cam, Vector2 screenPos)
        {
            if (cam == null) return false;
            int toolIdx = uiManager != null ? uiManager.HeldToolIndex : -1;
            Transform activeTf = toolIdx == 0 ? sdTransform : (toolIdx == 1 ? spTransform : null);
            if (activeTf == null || !activeTf.gameObject.activeInHierarchy) return false;

            Renderer[] rends = activeTf.GetComponentsInChildren<Renderer>(false);
            if (rends.Length == 0) return false;
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++)
                b.Encapsulate(rends[i].bounds);

            Vector3 min = b.min;
            Vector3 max = b.max;
            float minX = float.MaxValue, maxX = float.MinValue;
            float minY = float.MaxValue, maxY = float.MinValue;
            bool anyInFront = false;
            for (int cx = 0; cx < 2; cx++)
            {
                for (int cy = 0; cy < 2; cy++)
                {
                    for (int cz = 0; cz < 2; cz++)
                    {
                        Vector3 corner = new Vector3(cx == 0 ? min.x : max.x, cy == 0 ? min.y : max.y, cz == 0 ? min.z : max.z);
                        Vector3 cs = cam.WorldToScreenPoint(corner);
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

        private bool isDraggingSd;
        private bool isDraggingSp;
        private Vector3 dragOffsetOnPlane;
        private Vector3 prevSpWorldPos;

        private ClockScrewInteractable engagedScrew;
        private float holdTimer;
        private float preEngageTimer;
        private float ratchetTimer;
        private float postScrewCooldown;
        private bool isAnimatingSpin;
        private bool isReinstallMode;
        private const float HoldDuration = 1.0f;
        private const float PreEngageDelay = 0.12f;

        private Image unlockRingImage;
        private static Sprite cachedRingSprite;

        [Header("Radio Tool Tuning")]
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
        private static readonly Vector3 SdBaseEuler = new Vector3(18f, -25f, 0f);
        private static readonly Vector3 SpBaseEuler = new Vector3(12f, -15f, 0f);
        private Vector3 sdVelocity;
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
        private float tipContactCooldown;
        private bool isRotatingSd;
        private bool hasShownTurnHint;
        private Transform radioRootCache;
        private Vector2 prevRotatePos;
        private Vector2 prevSdPointerPos;
        private bool hasPrevSdPointerPos;
        private float sdPointerSpeedPx;

        public bool IsEngaged => engagedScrew != null;
        public bool IsAnimatingSpin => isAnimatingSpin;

        public bool IsReinstallMode
        {
            get => isReinstallMode;
            set => isReinstallMode = value;
        }

        public void Configure(
            Transform screwdriverTf,
            Transform spongeTf,
            HandInputController hand,
            RadioUIManager ui,
            List<ClockScrewInteractable> radioScrews,
            List<WipeCleaner> radioCleaners,
            Transform[] screwTraySlots,
            System.Func<bool> canClean = null,
            System.Action<string> cleanBlockedCallback = null,
            System.Func<Transform> getCenteredRoot = null)
        {
            sdTransform = screwdriverTf;
            spTransform = spongeTf;
            handInput = hand;
            uiManager = ui;
            screws = radioScrews;
            cleaners = radioCleaners;
            traySlots = screwTraySlots;
            canCleanCheck = canClean;
            onCleanBlocked = cleanBlockedCallback;
            getCenteredRootCallback = getCenteredRoot;

            CacheMatBounds();

            Vector3 spawnPos = new Vector3(
                Mathf.Lerp(matMinX, matMaxX, 0.32f),
                DragPlaneY,
                Mathf.Lerp(matMinZ, matMaxZ, 0.14f));

            if (sdTransform != null)
            {
                var tipSensor = sdTransform.GetComponentInChildren<CrazyRepair.Repair.ScrewdriverTipSensor>(true);
                sdTipTransform = tipSensor != null ? tipSensor.transform : null;
                // Keep natural angled grip synced with Clock's Model3DStage localRotation space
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
                spTransform.rotation = Quaternion.Euler(12f, -15f, 0f);
            }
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
            if (blockedHintCooldown > 0f)
                blockedHintCooldown -= Time.unscaledDeltaTime;

            int toolIdx = uiManager != null ? uiManager.HeldToolIndex : -1;
            if (toolIdx != 0)
            {
                ClearScrewEngagement();
                isDraggingSd = false;
                isRotatingSd = false;
                hasPrevSdPointerPos = false;
                if (hasShownTurnHint)
                {
                    hasShownTurnHint = false;
                    uiManager?.SetStatus("");
                }
                sdPointerSpeedPx = 0f;
            }
            if (toolIdx != 1)
            {
                isDraggingSp = false;
            }

            if (postScrewCooldown > 0f)
                postScrewCooldown -= Time.unscaledDeltaTime;
            if (tipContactCooldown > 0f)
                tipContactCooldown -= Time.unscaledDeltaTime;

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
                UpdateSponge();
            else if (handInput != null)
                handInput.IsToolBusy = false;
        }

        private void UpdateScrewdriver()
        {
            if (isAnimatingSpin) return;

            Camera cam = Camera.main;
            if (cam == null) return;
            UpdateScrewdriverPerspectiveScale(cam);

            bool down = false, held = false, up = false;
            Vector2 pos = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            if (Pointer.current != null)
            {
                down = Pointer.current.press.wasPressedThisFrame;
                held = Pointer.current.press.isPressed;
                up = Pointer.current.press.wasReleasedThisFrame;
                pos = Pointer.current.position.ReadValue();
            }
#else
            down = Input.GetMouseButtonDown(0);
            held = Input.GetMouseButton(0);
            up = Input.GetMouseButtonUp(0);
            pos = Input.mousePosition;
#endif

            float dtFrame = Mathf.Max(Time.unscaledDeltaTime, 0.001f);
            if (hasPrevSdPointerPos && held && !down)
                sdPointerSpeedPx = (pos - prevSdPointerPos).magnitude / dtFrame;
            else
                sdPointerSpeedPx = 0f;
            prevSdPointerPos = pos;
            hasPrevSdPointerPos = true;

            if (down && !IsOverUI())
            {
                // Exact Brick Game 3-way touch split:
                // 1) Hit Screwdriver directly (tight ray/spherecast) -> MoveOnMat
                // 2) Hit 3D Radio -> Rotate/Flip Radio (HandInputController)
                // 3) Hit Empty Blue Mat -> RotateTool (Screwdriver 3D rotation)
                if (IsPointerHitOnScrewdriver(cam, pos))
                {
                    isDraggingSd = true;
                    isRotatingSd = false;
                    Plane plane = new Plane(Vector3.up, new Vector3(0f, DragPlaneY, 0f));
                    if (plane.Raycast(cam.ScreenPointToRay(pos), out float enter))
                    {
                        Vector3 hitPt = cam.ScreenPointToRay(pos).GetPoint(enter);
                        dragOffsetOnPlane = new Vector3(sdTransform.position.x - hitPt.x, 0f, sdTransform.position.z - hitPt.z);
                    }
                    else
                    {
                        dragOffsetOnPlane = Vector3.zero;
                    }
                    if (handInput != null) handInput.IsToolBusy = true;
                }
                else if (IsRayHitOnRadio(cam, pos))
                {
                    isDraggingSd = false;
                    isRotatingSd = false;
                    if (handInput != null) handInput.IsToolBusy = false;
                }
                else
                {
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
                Vector3 prevPos = sdTransform.position;
                if (plane.Raycast(ray, out float enter))
                {
                    Vector3 hitPt = ray.GetPoint(enter);
                    Vector3 target = ClampToMat(new Vector3(hitPt.x + dragOffsetOnPlane.x, DragPlaneY, hitPt.z + dragOffsetOnPlane.z));
                    sdTransform.position = Vector3.Lerp(sdTransform.position, target, 1f - Mathf.Exp(-28f * Time.unscaledDeltaTime));
                }
                float dt = Mathf.Max(Time.unscaledDeltaTime, 0.001f);
                Vector3 instVel = (sdTransform.position - prevPos) / dt;
                sdVelocity = Vector3.Lerp(sdVelocity, instVel, 1f - Mathf.Exp(-14f * dt));

                // Hold manual 3D orientation steady while dragging (matches Clock localRotation — zero fighting tilt)
                sdTransform.localRotation = Quaternion.Slerp(
                    sdTransform.localRotation,
                    Quaternion.Euler(sdManualPitch, sdManualYaw, 0f),
                    1f - Mathf.Exp(-SdRotationSmoothSpeed * dt));
            }
            else if (held && isRotatingSd)
            {
                // Exact Clock WorkshopToolStageRotator rotation feel, sensitivity & damped inertia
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
                sdVelocity = Vector3.Lerp(sdVelocity, Vector3.zero, 1f - Mathf.Exp(-14f * dt));
                sdTransform.localRotation = Quaternion.Slerp(
                    sdTransform.localRotation,
                    Quaternion.Euler(sdManualPitch, sdManualYaw, 0f),
                    1f - Mathf.Exp(-SdRotationSmoothSpeed * dt));
            }

            // Allow screw engagement even while holding the Screwdriver (skip only while rotating tool or sweeping fast)
            float sweepSpeedThreshold = Mathf.Max(220f, Screen.width * 0.16f);
            bool sweepingFast = isDraggingSd && engagedScrew == null && sdPointerSpeedPx > sweepSpeedThreshold;
            if (isRotatingSd || sweepingFast || postScrewCooldown > 0f || screws == null || screws.Count == 0)
            {
                ClearScrewEngagement();
                return;
            }

            Vector3 tipWorld = GetScrewdriverTipWorld();
            ClockScrewInteractable targetScrew = FindScrewNearTip(cam, tipWorld, isReinstallMode, engagedScrew);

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

            // Brief steady-hold gate prevents accidental ticks/ring when hovering near a screw
            if (preEngageTimer < PreEngageDelay)
            {
                preEngageTimer += Time.unscaledDeltaTime;
                if (preEngageTimer >= PreEngageDelay && tipContactCooldown <= 0f && Application.isPlaying)
                {
                    tipContactCooldown = 0.60f;
                    HapticFeedbackManager.EnsureInstance().PlayTipContact();
                }
                return;
            }

            holdTimer += Time.unscaledDeltaTime;
            // Keep Screwdriver steady at its clean 3D angle (no wobbling whole-handle spin)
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
                    HapticFeedbackManager.EnsureInstance().PlayRatchetPulse();
                    RepairAudioManager.EnsureInstance().PlayRatchetTick();
                }
            }

            float norm = Mathf.Clamp01(holdTimer / HoldDuration);
            Vector3 ringWorld = isReinstallMode ? engagedScrew.GetHoleWorldPosition() : engagedScrew.GetScrewCenterWorld();
            UpdateRing(cam, ringWorld, norm);

            int pct = Mathf.RoundToInt(norm * 100f);
            uiManager?.SetStatus(isReinstallMode ? $"Tightening screw... {pct}%" : $"Unscrewing screw... {pct}%");

            if (norm >= 1f)
            {
                isAnimatingSpin = true;
                HideRing();
                ClockScrewInteractable active = engagedScrew;
                engagedScrew = null;
                holdTimer = 0f;

                if (isReinstallMode)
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

                Invoke(nameof(FinishSpinLock), 0.72f);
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

            bool down = false, held = false, up = false;
            Vector2 pos = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            if (Pointer.current != null)
            {
                down = Pointer.current.press.wasPressedThisFrame;
                held = Pointer.current.press.isPressed;
                up = Pointer.current.press.wasReleasedThisFrame;
                pos = Pointer.current.position.ReadValue();
            }
#else
            down = Input.GetMouseButtonDown(0);
            held = Input.GetMouseButton(0);
            up = Input.GetMouseButtonUp(0);
            pos = Input.mousePosition;
#endif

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
                    else
                    {
                        dragOffsetOnPlane = Vector3.zero;
                    }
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

                // Live 3D scrub tilt & roll while wiping
                float spPitch = Mathf.Clamp(SpBaseEuler.x + spVelocity.z * 22f, -12f, 34f);
                float spYaw = SpBaseEuler.y + Mathf.Clamp(spVelocity.x * 26f, -25f, 25f);
                float spRoll = Mathf.Clamp(-spVelocity.x * 22f, -18f, 18f);
                spTransform.rotation = Quaternion.Slerp(spTransform.rotation, Quaternion.Euler(spPitch, spYaw, spRoll), 1f - Mathf.Exp(-12f * dt));

                float moved = Vector3.Distance(spTransform.position, prevSpWorldPos);
                if (moved > 0.002f && cleaners != null)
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
            // Block cleaning completely until Radio disassembly finishes (RadioPhase.Clean)
            if (canCleanCheck != null && !canCleanCheck())
            {
                if (blockedHintCooldown <= 0f)
                {
                    blockedHintCooldown = 1.2f;
                    if (Application.isPlaying)
                    {
                        HapticFeedbackManager.EnsureInstance().PlayError();
                        RepairAudioManager.EnsureInstance().PlayWrongOrderBuzz();
                    }
                    onCleanBlocked?.Invoke("First disassemble the Radio!");
                }
                return;
            }

            Vector3 spScreen = cam.WorldToScreenPoint(spongePos);
            if (spScreen.z <= 0f) return;
            Vector2 sp2 = new Vector2(spScreen.x, spScreen.y);
            Transform centerRoot = getCenteredRootCallback != null ? getCenteredRootCallback() : null;

            // 1. Primary strict contact: direct solid raycast through Sponge center (front-most camera-facing surface only)
            Ray ray = cam.ScreenPointToRay(sp2);
            RaycastHit[] hits = Physics.RaycastAll(ray, 10f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            for (int i = 0; i < hits.Length; i++)
            {
                Transform ht = hits[i].transform;
                if (ht == null) continue;
                if (spTransform != null && (ht == spTransform || ht.IsChildOf(spTransform))) continue;
                if (sdTransform != null && (ht == sdTransform || ht.IsChildOf(sdTransform))) continue;

                // Stop at the first solid hit so the Sponge never cleans through the shell onto hidden backside parts
                bool frontFacing = Vector3.Dot(hits[i].normal, -ray.direction) > 0.15f;
                bool inPhysicalRange = Vector3.Distance(spongePos, hits[i].point) <= 0.065f;
                WipeCleaner wc = ht.GetComponentInParent<WipeCleaner>();
                bool inCenter = centerRoot == null || (wc != null && (wc.transform == centerRoot || wc.transform.IsChildOf(centerRoot)));

                if (wc != null && !wc.IsCleaned && frontFacing && inPhysicalRange && inCenter)
                {
                    wc.AddScrubAmount(Mathf.Clamp(movedDist * 5.2f, 0.03f, 0.14f));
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

            // 2. Tight unpadded fallback ONLY for centered dirty parts with zero enabled non-trigger colliders
            const float tightPad = 4f;
            for (int i = 0; i < cleaners.Count; i++)
            {
                WipeCleaner wc = cleaners[i];
                if (wc == null || wc.IsCleaned) continue;
                if (centerRoot != null && wc.transform != centerRoot && !wc.transform.IsChildOf(centerRoot))
                    continue;

                Collider[] cols = wc.GetComponentsInChildren<Collider>(false);
                bool hasSolidCol = false;
                for (int c = 0; c < cols.Length; c++)
                {
                    if (cols[c] != null && cols[c].enabled && !cols[c].isTrigger)
                    {
                        hasSolidCol = true;
                        break;
                    }
                }
                if (hasSolidCol) continue;

                Renderer r = wc.GetComponent<Renderer>();
                bool hit = false;
                if (r != null)
                {
                    Bounds b = r.bounds;
                    Vector3 min = b.min;
                    Vector3 max = b.max;
                    float minX = float.MaxValue, maxX = float.MinValue;
                    float minY = float.MaxValue, maxY = float.MinValue;
                    bool anyInFront = false;
                    for (int cx = 0; cx < 2; cx++)
                    {
                        for (int cy = 0; cy < 2; cy++)
                        {
                            for (int cz = 0; cz < 2; cz++)
                            {
                                Vector3 corner = new Vector3(cx == 0 ? min.x : max.x, cy == 0 ? min.y : max.y, cz == 0 ? min.z : max.z);
                                Vector3 cs = cam.WorldToScreenPoint(corner);
                                if (cs.z <= 0f) continue;
                                anyInFront = true;
                                if (cs.x < minX) minX = cs.x;
                                if (cs.x > maxX) maxX = cs.x;
                                if (cs.y < minY) minY = cs.y;
                                if (cs.y > maxY) maxY = cs.y;
                            }
                        }
                    }
                    if (anyInFront &&
                        sp2.x >= minX - tightPad && sp2.x <= maxX + tightPad &&
                        sp2.y >= minY - tightPad && sp2.y <= maxY + tightPad)
                    {
                        hit = true;
                    }
                }

                if (hit)
                {
                    wc.AddScrubAmount(Mathf.Clamp(movedDist * 5.2f, 0.03f, 0.14f));
                    if (Application.isPlaying)
                    {
                        try
                        {
                            HapticFeedbackManager.EnsureInstance().PlayScrubTick();
                            RepairAudioManager.EnsureInstance().PlaySpongeScrub();
                        }
                        catch { }
                    }
                    break;
                }
            }
        }

        private void UpdateScrewdriverPerspectiveScale(Camera cam)
        {
            if (cam == null || sdTransform == null || !hasCachedSdScale || sdRefCamDist <= 0.001f) return;
            float dist = Vector3.Distance(cam.transform.position, sdTransform.position);
            float factor = Mathf.Clamp(dist / sdRefCamDist, 0.65f, 1.35f);
            sdTransform.localScale = sdBaseLocalScale * factor;
        }

        private bool IsRayHitOnRadio(Camera cam, Vector2 screenPos)
        {
            if (radioRootCache == null)
            {
                GameObject rGo = GameObject.Find("Radio_Root");
                if (rGo != null) radioRootCache = rGo.transform;
            }
            if (radioRootCache == null) return false;

            Ray ray = cam.ScreenPointToRay(screenPos);
            // Ignore trigger colliders so invisible screw/fault trigger spheres never steal empty-mat RotateTool touches
            RaycastHit[] hits = Physics.RaycastAll(ray, 10f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Transform t = hits[i].transform;
                if (t == null) continue;
                // Ignore the tall thin antenna so dragging open upper-left blue mat turns the Screwdriver instead
                if (t.name.IndexOf("Antenna", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (t == radioRootCache || t.IsChildOf(radioRootCache))
                    return true;
            }
            return false;
        }

        private Vector3 GetScrewdriverTipWorld()
        {
            if (sdTipTransform != null)
                return sdTipTransform.position;

            Renderer[] rends = sdTransform.GetComponentsInChildren<Renderer>(false);
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++)
                    b.Encapsulate(rends[i].bounds);
                return new Vector3(b.min.x, b.center.y, b.center.z);
            }
            return sdTransform.position;
        }

        private bool IsPointerHitOnScrewdriver(Camera cam, Vector2 screenPos)
        {
            if (sdTransform == null) return false;
            Ray ray = cam.ScreenPointToRay(screenPos);

            // Strict raycast matching Clock's WorkshopToolStageRotator so near-tool empty-mat drags trigger RotateTool
            RaycastHit[] rayHits = Physics.RaycastAll(ray, 10f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < rayHits.Length; i++)
            {
                Transform t = rayHits[i].transform;
                if (t != null && (t == sdTransform || t.IsChildOf(sdTransform)))
                    return true;
            }

            // Fallback only if no non-trigger colliders exist: exact tight screen bounds with zero extra padding
            Collider[] cols = sdTransform.GetComponentsInChildren<Collider>(false);
            bool hasSolidCol = false;
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null && cols[i].enabled && !cols[i].isTrigger)
                {
                    hasSolidCol = true;
                    break;
                }
            }
            if (!hasSolidCol)
            {
                Renderer[] rends = sdTransform.GetComponentsInChildren<Renderer>(false);
                if (rends.Length > 0)
                {
                    Bounds b = rends[0].bounds;
                    for (int i = 1; i < rends.Length; i++)
                        b.Encapsulate(rends[i].bounds);
                    Vector3 sMin = cam.WorldToScreenPoint(b.min);
                    Vector3 sMax = cam.WorldToScreenPoint(b.max);
                    float minX = Mathf.Min(sMin.x, sMax.x);
                    float maxX = Mathf.Max(sMin.x, sMax.x);
                    float minY = Mathf.Min(sMin.y, sMax.y);
                    float maxY = Mathf.Max(sMin.y, sMax.y);
                    return screenPos.x >= minX && screenPos.x <= maxX && screenPos.y >= minY && screenPos.y <= maxY;
                }
            }
            return false;
        }

        private ClockScrewInteractable FindScrewNearTip(Camera cam, Vector3 tipWorld, bool reinstall, ClockScrewInteractable currentEngaged)
        {
            Vector3 tipScreen = cam.WorldToScreenPoint(tipWorld);
            if (tipScreen.z <= 0f) return null;

            // Balanced hysteresis: ~52px enter / ~68px exit at 1440w -> smooth pickup with zero flicker
            float enterDist = Mathf.Max(46f, Screen.width * 0.036f);
            float exitDist = enterDist + 16f;
            float bestDist = float.MaxValue;
            ClockScrewInteractable best = null;

            for (int i = 0; i < screws.Count; i++)
            {
                ClockScrewInteractable s = screws[i];
                if (s == null) continue;
                bool valid = (!reinstall && s.State == ClockScrewInteractable.ScrewState.Installed) ||
                             (reinstall && s.State == ClockScrewInteractable.ScrewState.RemovedInTray);
                if (!valid) continue;

                Vector3 worldPt = reinstall ? s.GetHoleWorldPosition() : s.GetScrewCenterWorld();
                Vector3 sp = cam.WorldToScreenPoint(worldPt);
                if (sp.z <= 0f) continue;

                float d = Vector2.Distance(new Vector2(tipScreen.x, tipScreen.y), new Vector2(sp.x, sp.y));
                float threshold = (s == currentEngaged) ? exitDist : enterDist;
                if (d <= threshold && d < bestDist)
                {
                    bestDist = d;
                    best = s;
                }
            }
            return best;
        }

        private static bool IsScreenNearTool(Camera cam, Transform toolTf, Vector2 screenPos, float maxDist)
        {
            Renderer[] rends = toolTf.GetComponentsInChildren<Renderer>(false);
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++)
                    b.Encapsulate(rends[i].bounds);

                Vector3 sp = cam.WorldToScreenPoint(b.center);
                if (sp.z > 0f && Vector2.Distance(new Vector2(sp.x, sp.y), screenPos) <= maxDist)
                    return true;
                Vector3 sMin = cam.WorldToScreenPoint(b.min);
                Vector3 sMax = cam.WorldToScreenPoint(b.max);
                float minX = Mathf.Min(sMin.x, sMax.x) - 56f;
                float maxX = Mathf.Max(sMin.x, sMax.x) + 56f;
                float minY = Mathf.Min(sMin.y, sMax.y) - 56f;
                float maxY = Mathf.Max(sMin.y, sMax.y) + 56f;
                if (screenPos.x >= minX && screenPos.x <= maxX && screenPos.y >= minY && screenPos.y <= maxY)
                    return true;
            }
            Vector3 p = cam.WorldToScreenPoint(toolTf.position);
            return p.z > 0f && Vector2.Distance(new Vector2(p.x, p.y), screenPos) <= maxDist;
        }

        private static bool IsOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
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
            GameObject canvasGo = GameObject.Find("RadioHUDCanvas");
            Canvas canvas = canvasGo != null ? canvasGo.GetComponent<Canvas>() : null;
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            if (cachedRingSprite == null)
                cachedRingSprite = CreateRingSprite(128, 0.72f, 0.96f);

            var go = new GameObject("RadioScrewUnlockRingHUD", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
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
            if (c != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(c.transform as RectTransform, sp, uiCam, out Vector3 worldUi))
                unlockRingImage.rectTransform.position = worldUi;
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
                    float dx = (x - half) * inv;
                    float dy = (y - half) * inv;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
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
