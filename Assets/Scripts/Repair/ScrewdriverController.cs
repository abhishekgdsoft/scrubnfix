using UnityEngine;
using UnityEngine.UI;

namespace CrazyRepair.Repair
{
    /// <summary>
    /// Coordinates the active Screwdriver tool with ScrewInteractable targets via ScrewdriverTipSensor:
    /// aligns tip to screw head during hold, drives 2-second hold progress, and rotates screwdriver with the screw.
    /// </summary>
    public class ScrewdriverController : MonoBehaviour
    {
        [SerializeField] private ScrewdriverTipSensor tipSensor;
        [SerializeField] private ScrewInteractionManager screwManager;
        [SerializeField] private Transform toolStageRoot;
        [SerializeField] private TMPro.TextMeshProUGUI statusText;
        [SerializeField] private float alignLerpSpeed = 14f;
        [SerializeField] private float reinstallProximityRadius = 0.048f;
        [SerializeField] private Vector3 screwGripEuler = new Vector3(20f, -22f, 0f);

        private ScrewInteractable engagedScrew;
        private bool isReinstallMode;
        private bool isAnimatingSpin;
        private float reengageCooldownTimer;
        private float ratchetPulseTimer;
        private float preEngageTimer;
        private float tipContactCooldown;
        private const float PreEngageDelay = 0.12f;
        private Image unlockRingImage;
        private static Sprite cachedRingSprite;
        private ScrewInteractionZone guidedZone;
        private CrazyRepair.UI.SpeechBubbleHintUI speechBubbleHint;
        private Sprite screwdriverHintIcon;
        private bool hasDismissedFirstScrewHint;
        private bool hasDismissedReinstallHint;

        public void SetSpeechBubbleHint(CrazyRepair.UI.SpeechBubbleHintUI hint, Sprite icon = null)
        {
            speechBubbleHint = hint;
            screwdriverHintIcon = icon;
        }

        public bool IsEngaged => engagedScrew != null;
        public bool IsAnimatingSpin => isAnimatingSpin;

        public void Configure(ScrewdriverTipSensor sensor, ScrewInteractionManager manager, Transform stageRoot, TMPro.TextMeshProUGUI hintText = null)
        {
            tipSensor = sensor;
            screwManager = manager;
            toolStageRoot = stageRoot;
            statusText = hintText;
        }

        public void SetReinstallMode(bool reinstall)
        {
            isReinstallMode = reinstall;
        }

        private void Update()
        {
            if (tipSensor == null || screwManager == null || isAnimatingSpin) return;

            if (tipContactCooldown > 0f)
                tipContactCooldown -= Time.unscaledDeltaTime;

            if (reengageCooldownTimer > 0f)
            {
                reengageCooldownTimer -= Time.unscaledDeltaTime;
                HideUnlockRing();
                return;
            }

            // Evaluate contacts directly inside Update to eliminate 1-frame LateUpdate lag/skipping
            tipSensor.EvaluateContacts();

            UpdateFirstTimeScrewGuidance();

            WorkshopToolStageRotator rotator = toolStageRoot != null ? toolStageRoot.GetComponent<WorkshopToolStageRotator>() : null;
            bool userDraggingAway = rotator != null && rotator.IsMovingTool;

            ScrewInteractionZone zone = tipSensor.CurrentScrewZone;
            ScrewInteractable target = zone != null ? screwManager.GetScrewForZone(zone) : null;

            if (target == null)
            {
                target = screwManager.FindNearestScrewInRange(
                    tipSensor.transform.position,
                    isReinstallMode ? reinstallProximityRadius : 0.036f,
                    isReinstallMode);
            }

            bool validTarget = target != null &&
                               ((!isReinstallMode && target.State == ScrewInteractable.ScrewState.Installed) ||
                                (isReinstallMode && target.State == ScrewInteractable.ScrewState.InBowl));

            if (!validTarget)
            {
                if (engagedScrew != null)
                {
                    engagedScrew.ResetHold();
                    engagedScrew = null;
                }
                ratchetPulseTimer = 0f;
                preEngageTimer = 0f;
                HideUnlockRing();
                return;
            }

            if (engagedScrew != target)
            {
                if (engagedScrew != null) engagedScrew.ResetHold();
                engagedScrew = target;
                ratchetPulseTimer = 0f;
                preEngageTimer = 0f;
            }

            // Calm steady-hold gate prevents accidental buzzing/vibration when glancing past a screw
            if (preEngageTimer < PreEngageDelay)
            {
                preEngageTimer += Time.unscaledDeltaTime;
                if (preEngageTimer >= PreEngageDelay && tipContactCooldown <= 0f && Application.isPlaying)
                {
                    tipContactCooldown = 0.60f;
                    try { CrazyRepair.Managers.HapticFeedbackManager.EnsureInstance().PlayTipContact(); } catch { }
                }
                return;
            }

            // Hold screwdriver at its natural angled grip (no 90° vertical snap or bezel overlap).
            // Only guide the tip gently when the player is NOT actively dragging the screwdriver away.
            if (!userDraggingAway && toolStageRoot != null && tipSensor != null)
            {
                Vector3 outwardNormal = -engagedScrew.HoleZoneTransform.forward;
                if (outwardNormal.sqrMagnitude < 0.0001f) outwardNormal = Vector3.up;
                outwardNormal.Normalize();

                float t = 1f - Mathf.Exp(-alignLerpSpeed * Time.unscaledDeltaTime);
                Quaternion desiredRot = toolStageRoot.parent != null
                    ? toolStageRoot.parent.rotation * Quaternion.Euler(screwGripEuler)
                    : Quaternion.Euler(screwGripEuler);
                toolStageRoot.rotation = Quaternion.Slerp(toolStageRoot.rotation, desiredRot, t);

                // Measure tip offset after rotation settles so it never oscillates or clips the yellow rim
                Vector3 tipOffset = tipSensor.transform.position - toolStageRoot.position;
                Vector3 targetTipPos = engagedScrew.HoleZoneTransform.position + outwardNormal * 0.012f;
                Vector3 desiredRootPos = targetTipPos - tipOffset;
                toolStageRoot.position = Vector3.Lerp(toolStageRoot.position, desiredRootPos, t);
            }

            // Player holds the screwdriver tip steady on the screw/hole for 2s with circular loading ring
            bool completedHold = engagedScrew.AdvanceHold(Time.unscaledDeltaTime, isReinstallMode);
            if (!completedHold)
            {
                ratchetPulseTimer += Time.unscaledDeltaTime;
                if (ratchetPulseTimer >= 0.28f)
                {
                    ratchetPulseTimer = 0f;
                    if (Application.isPlaying)
                    {
                        try
                        {
                            CrazyRepair.Managers.HapticFeedbackManager.EnsureInstance().PlayRatchetPulse();
                            CrazyRepair.Managers.RepairAudioManager.EnsureInstance().PlayRatchetTick();
                        }
                        catch { }
                    }
                }
            }
            if (statusText != null && !completedHold)
            {
                int pct = Mathf.RoundToInt(engagedScrew.HoldNormalized * 100f);
                statusText.text = isReinstallMode
                    ? $"Hold steady! Tightening Screw {engagedScrew.ScrewIndex + 1}... {pct}%"
                    : $"Hold steady! Unscrewing Screw {engagedScrew.ScrewIndex + 1}... {pct}%";
            }
            if (!completedHold)
            {
                UpdateUnlockRing(engagedScrew.HoleZoneTransform.position, engagedScrew.HoldNormalized);
            }

            if (completedHold)
            {
                HideUnlockRing();
                if (!isReinstallMode && guidedZone != null)
                {
                    guidedZone.SetFirstScrewGuide(false);
                    guidedZone = null;
                    hasDismissedFirstScrewHint = true;
                    if (speechBubbleHint != null) speechBubbleHint.HideHint();
                }
                else if (isReinstallMode)
                {
                    hasDismissedReinstallHint = true;
                    if (speechBubbleHint != null) speechBubbleHint.HideHint();
                }
                isAnimatingSpin = true;
                ScrewInteractable active = engagedScrew;
                engagedScrew = null;
                preEngageTimer = 0f;
                ratchetPulseTimer = 0f;
                tipSensor.ClearDetection();

                if (isReinstallMode)
                {
                    if (statusText != null)
                        statusText.text = $"Connecting Screw {active.ScrewIndex + 1}...";
                    active.ExecuteReinstall();
                }
                else
                {
                    active.ExecuteUnscrew();
                }

                Invoke(nameof(FinishSpinLock), 0.78f);
            }
        }

        private void FinishSpinLock()
        {
            isAnimatingSpin = false;
            // Brief cooldown prevents instantly auto-jumping/latching the next screw right after completion
            reengageCooldownTimer = 0.55f;
            bool allRemoved = !isReinstallMode && screwManager != null && screwManager.TotalScrews > 0 && screwManager.RemovedCount >= screwManager.TotalScrews;
            bool allReinstalled = isReinstallMode && screwManager != null && screwManager.TotalScrews > 0 && screwManager.ReinstalledCount >= screwManager.TotalScrews;
            if (allRemoved || allReinstalled)
            {
                WorkshopToolStageRotator rotator = toolStageRoot != null ? toolStageRoot.GetComponent<WorkshopToolStageRotator>() : null;
                if (rotator != null) rotator.ResetOrientation();
            }
        }

        /// <summary>
        /// One-time helper for first-time players: pulses the first screw head and displays
        /// a clear rotate-or-hold hint until Screw 1 is removed, then disables itself permanently.
        /// </summary>
        private void UpdateFirstTimeScrewGuidance()
        {
            if (screwManager == null) return;

            if (isReinstallMode)
            {
                if (guidedZone != null)
                {
                    guidedZone.SetFirstScrewGuide(false);
                    guidedZone = null;
                }
                if (speechBubbleHint != null &&
                    !hasDismissedReinstallHint &&
                    screwManager.ReinstalledCount == 0 &&
                    engagedScrew == null)
                {
                    Transform holeTf = screwManager.FindFirstPendingHoleTransform(true);
                    speechBubbleHint.ShowHint("Move screwdriver over each glowing hole!", null, holeTf);
                }
                return;
            }

            if (hasDismissedFirstScrewHint || screwManager.RemovedCount > 0)
            {
                if (guidedZone != null)
                {
                    guidedZone.SetFirstScrewGuide(false);
                    guidedZone = null;
                }
                if (!hasDismissedFirstScrewHint && screwManager.RemovedCount > 0)
                {
                    hasDismissedFirstScrewHint = true;
                    if (speechBubbleHint != null) speechBubbleHint.HideHint();
                }
                return;
            }

            if (guidedZone == null)
            {
                ScrewInteractionZone[] zones = screwManager.GetComponentsInChildren<ScrewInteractionZone>(true);
                if (zones != null && zones.Length > 0)
                {
                    guidedZone = zones[0];
                    guidedZone.SetFirstScrewGuide(true);
                }
            }

            if (engagedScrew == null && guidedZone != null && Camera.main != null)
            {
                // Check if the screw faces toward or away from the camera
                Vector3 toCam = (Camera.main.transform.position - guidedZone.transform.position).normalized;
                float facing = Vector3.Dot(-guidedZone.transform.forward, toCam);
                if (statusText != null)
                {
                    statusText.text = facing < 0.15f
                        ? "Tip: Rotate Brick Game to the back, then hold screwdriver tip on the pulsing screw (2s)"
                        : "Drag screwdriver tip onto the pulsing screw & hold steady (2s)";
                }
                if (speechBubbleHint != null)
                {
                    string bubbleMsg = facing < 0.15f
                        ? "Rotate Brick Game to the back!"
                        : "Hold screwdriver tip on the pulsing screw (2s)!";
                    Transform bubbleTarget = guidedZone.transform;
                    if (facing < 0.15f)
                    {
                        var repairCtrl = guidedZone.GetComponentInParent<GadgetRepairController>();
                        if (repairCtrl != null) bubbleTarget = repairCtrl.transform;
                    }
                    speechBubbleHint.ShowHint(bubbleMsg, null, bubbleTarget);
                }
            }
        }
        private void EnsureUnlockRing()
        {
            if (unlockRingImage != null) return;
            Canvas canvas = statusText != null ? statusText.canvas : FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            if (cachedRingSprite == null)
                cachedRingSprite = CreateCrispRingSprite(128, 0.72f, 0.96f);

            var go = new GameObject("BrickScrewUnlockRingHUD", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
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

        private static Sprite CreateCrispRingSprite(int size, float innerNorm, float outerNorm)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float half = (size - 1) * 0.5f;
            float invHalf = 1f / half;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) * invHalf;
                    float dy = (y - half) * invHalf;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 0f;
                    if (r >= innerNorm && r <= outerNorm)
                    {
                        float edgeIn = Mathf.Clamp01((r - innerNorm) * 16f);
                        float edgeOut = Mathf.Clamp01((outerNorm - r) * 16f);
                        a = Mathf.Min(edgeIn, edgeOut);
                    }
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private void UpdateUnlockRing(Vector3 worldPos, float progress)
        {
            EnsureUnlockRing();
            if (unlockRingImage == null) return;
            Camera cam = Camera.main;
            if (cam == null) { HideUnlockRing(); return; }
            Vector3 screenPos = cam.WorldToScreenPoint(worldPos);
            if (screenPos.z <= 0f) { HideUnlockRing(); return; }

            Canvas canvas = unlockRingImage.canvas;
            Camera uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (canvas != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(
                    canvas.transform as RectTransform, screenPos, uiCam, out Vector3 worldUiPos))
            {
                unlockRingImage.rectTransform.position = worldUiPos;
            }
            else
            {
                unlockRingImage.rectTransform.position = screenPos;
            }

            unlockRingImage.fillAmount = Mathf.Clamp01(progress);
            unlockRingImage.color = Color.Lerp(
                new Color(0.05f, 0.88f, 1.0f, 0.95f),
                new Color(0.15f, 0.96f, 0.45f, 1.0f),
                progress);
            unlockRingImage.enabled = true;
        }

        private void HideUnlockRing()
        {
            if (unlockRingImage != null)
                unlockRingImage.enabled = false;
        }

        private void OnDisable()
        {
            CancelInvoke(nameof(FinishSpinLock));
            isAnimatingSpin = false;
            reengageCooldownTimer = 0f;
            preEngageTimer = 0f;
            tipContactCooldown = 0f;
            ratchetPulseTimer = 0f;
            if (engagedScrew != null)
            {
                engagedScrew.ResetHold();
                engagedScrew = null;
            }
            HideUnlockRing();
        }
    }
}
