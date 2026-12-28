using CrazyRepair.Managers;
using CrazyRepair.Repair;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CrazyRepair.Clock
{
    /// <summary>
    /// Clock-isolated screwdriver controller matching Brick Game's proven tip-sensor
    /// alignment, hold progress, and synchronized spin behaviour without modifying Level 1.
    /// </summary>
    public class ClockScrewdriverController : MonoBehaviour
    {
        [SerializeField] private ScrewdriverTipSensor tipSensor;
        [SerializeField] private Transform toolStageRoot;
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private float alignLerpSpeed = 16f;
        [SerializeField] private float holdDuration = 1.5f;
        [SerializeField] private Vector3 trayCornerOrigin = new Vector3(0.112f, 0.045f, 0.165f);

        public bool IsEngaged => engagedScrew != null;
        public bool IsAnimatingSpin => isAnimatingSpin;
        public bool IsReinstallMode { get; set; }

        private ClockScrewInteractable engagedScrew;
        private Transform[] traySlots;
        private int nextTrayIndex;
        private bool isAnimatingSpin;
        private float holdTimer;
        private float ratchetTimer;
        private float preEngageTimer;
        private float tipContactCooldown;
        private float postScrewCooldown;
        private const float PreEngageDelay = 0.10f;
        private Image unlockRingImage;
        private static Sprite cachedRingSprite;

        public void Configure(ScrewdriverTipSensor sensor, Transform stageRoot, Transform[] slots, TextMeshProUGUI hintText = null)
        {
            tipSensor = sensor;
            toolStageRoot = stageRoot;
            traySlots = slots;
            statusText = hintText;
        }

        private void Update()
        {
            if (tipSensor == null || isAnimatingSpin) return;

            if (tipContactCooldown > 0f)
                tipContactCooldown -= Time.unscaledDeltaTime;
            if (postScrewCooldown > 0f)
            {
                postScrewCooldown -= Time.unscaledDeltaTime;
                HideUnlockRing();
                return;
            }

            ScrewInteractionZone zone = tipSensor.CurrentScrewZone;
            ClockScrewInteractable target = null;
            if (zone != null)
            {
                target = zone.GetComponentInParent<ClockScrewInteractable>();
                if (target == null)
                {
                    var holeTarget = zone.GetComponentInParent<ClockScrewHoleTarget>();
                    if (holeTarget != null) target = holeTarget.TargetScrew;
                }
            }

            bool valid = target != null &&
                         ((!IsReinstallMode && target.State == ClockScrewInteractable.ScrewState.Installed) ||
                          (IsReinstallMode && target.State == ClockScrewInteractable.ScrewState.RemovedInTray));

            if (!valid)
            {
                engagedScrew = null;
                holdTimer = 0f;
                preEngageTimer = 0f;
                ratchetTimer = 0f;
                HideUnlockRing();
                return;
            }

            if (engagedScrew != target)
            {
                engagedScrew = target;
                holdTimer = 0f;
                preEngageTimer = 0f;
                ratchetTimer = 0f;
            }

            // Brief steady-hold gate prevents accidental buzzing while passing near a screw
            if (preEngageTimer < PreEngageDelay)
            {
                preEngageTimer += Time.unscaledDeltaTime;
                if (preEngageTimer >= PreEngageDelay && tipContactCooldown <= 0f && Application.isPlaying)
                {
                    tipContactCooldown = 0.50f;
                    HapticFeedbackManager.EnsureInstance().PlayTipContact();
                }
                return;
            }

            // Smoothly align screwdriver tip to screw head (or open clock hole during ScrewBack)
            Vector3 targetWorldPos = IsReinstallMode ? engagedScrew.GetHoleWorldPosition() : engagedScrew.GetScrewCenterWorld();
            if (toolStageRoot != null)
            {
                Vector3 tipOffset = tipSensor.transform.position - toolStageRoot.position;
                Vector3 outwardNormal = engagedScrew.GetShaftAxisWorld().normalized;
                Vector3 targetTipPos = targetWorldPos + outwardNormal * 0.004f;
                Vector3 desiredRoot = targetTipPos - tipOffset;
                toolStageRoot.position = Vector3.Lerp(toolStageRoot.position, desiredRoot, 1f - Mathf.Exp(-alignLerpSpeed * Time.unscaledDeltaTime));
            }

            holdTimer += Time.unscaledDeltaTime * (engagedScrew.IsRusty && !IsReinstallMode ? 0.78f : 1f);
            ratchetTimer += Time.unscaledDeltaTime;
            if (ratchetTimer >= 0.22f)
            {
                ratchetTimer = 0f;
                if (Application.isPlaying)
                {
                    HapticFeedbackManager.EnsureInstance().PlayRatchetPulse();
                    RepairAudioManager.EnsureInstance().PlayRatchetTick();
                }
            }

            float norm = Mathf.Clamp01(holdTimer / Mathf.Max(0.2f, holdDuration));
            UpdateUnlockRing(engagedScrew, norm);
            if (statusText != null)
            {
                int pct = Mathf.RoundToInt(norm * 100f);
                statusText.text = IsReinstallMode
                    ? $"Tightening Screw... {pct}%"
                    : $"Unscrewing Screw... {pct}%";
            }

            if (norm >= 1f)
            {
                isAnimatingSpin = true;
                HideUnlockRing();
                ClockScrewInteractable active = engagedScrew;
                engagedScrew = null;
                holdTimer = 0f;

                // Keep screwdriver steady (no direction swing); only the screw rotates around its own center.
                if (IsReinstallMode)
                {
                    active.ExecuteAnimatedReinstall();
                }
                else
                {
                    Transform slot = traySlots != null && traySlots.Length > 0
                        ? traySlots[nextTrayIndex % traySlots.Length]
                        : null;
                    // Fixed top-right mat tray corner (2x2 compact grid) so all 4 screws stay fixed & never move with clock
                    int trayIdx = nextTrayIndex % 4;
                    float col = (trayIdx % 2) * 0.020f;
                    float row = (trayIdx / 2) * 0.022f;
                    active.SetFallbackTrayWorldPosition(new Vector3(trayCornerOrigin.x + col, trayCornerOrigin.y, trayCornerOrigin.z - row));
                    nextTrayIndex++;
                    active.ExecuteAnimatedUnscrew(slot);
                }

                Invoke(nameof(FinishSpin), 0.65f);
            }
        }

        private void EnsureUnlockRing()
        {
            if (unlockRingImage != null) return;
            Canvas canvas = statusText != null
                ? statusText.canvas
                : (GameObject.Find("ClockHUDCanvas")?.GetComponent<Canvas>() ?? FindFirstObjectByType<Canvas>());
            if (canvas == null) return;

            if (cachedRingSprite == null)
                cachedRingSprite = CreateCrispRingSprite(128, 0.72f, 0.96f);

            var go = new GameObject("ScrewUnlockRingHUD", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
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

        private void UpdateUnlockRing(ClockScrewInteractable screw, float progress)
        {
            if (screw == null)
            {
                HideUnlockRing();
                return;
            }
            EnsureUnlockRing();
            if (unlockRingImage == null) return;

            Camera cam = Camera.main;
            if (cam == null)
            {
                HideUnlockRing();
                return;
            }

            Vector3 screenPos = cam.WorldToScreenPoint(IsReinstallMode ? screw.GetHoleWorldPosition() : screw.GetScrewCenterWorld());
            if (screenPos.z <= 0f)
            {
                HideUnlockRing();
                return;
            }

            Canvas canvas = unlockRingImage.canvas;
            Camera uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (canvas != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(
                    canvas.transform as RectTransform, screenPos, uiCam, out Vector3 uiWorldPos))
            {
                unlockRingImage.rectTransform.position = uiWorldPos;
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
            CancelInvoke(nameof(FinishSpin));
            isAnimatingSpin = false;
            engagedScrew = null;
            holdTimer = 0f;
            preEngageTimer = 0f;
            tipContactCooldown = 0f;
            postScrewCooldown = 0f;
            ratchetTimer = 0f;
            HideUnlockRing();
        }

        private void FinishSpin()
        {
            isAnimatingSpin = false;
            postScrewCooldown = 0.45f;
        }
    }
}
