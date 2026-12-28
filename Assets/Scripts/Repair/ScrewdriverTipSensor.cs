using UnityEngine;

namespace CrazyRepair.Repair
{
    /// <summary>
    /// Attached to the ScrewdriverTipZone child at the tip of the 3D screwdriver.
    /// Detects contact with ScrewInteractionZone triggers and solid Brick Game body colliders,
    /// while ignoring the screwdriver handle and shaft.
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public class ScrewdriverTipSensor : MonoBehaviour
    {
        [SerializeField] private Transform deviceStage;
        [SerializeField] private float consoleTouchPadding = 0.004f;
        [SerializeField] private float releaseGraceDistance = 0.055f;

        private SphereCollider tipCollider;
        private ScrewInteractionZone currentScrewZone;
        private bool isTouchingConsoleBody;
        private float tipContactHapticCooldown;

        private readonly Collider[] overlapBuffer = new Collider[16];

        public ScrewInteractionZone CurrentScrewZone => currentScrewZone;
        public bool IsTouchingScrew => currentScrewZone != null;
        public bool IsTouchingConsoleBody => isTouchingConsoleBody;

        public void SetDeviceStage(Transform stage)
        {
            deviceStage = stage;
        }

        private void Awake()
        {
            tipCollider = GetComponent<SphereCollider>();
            if (tipCollider != null) tipCollider.isTrigger = true;
        }

        private void LateUpdate()
        {
            EvaluateContacts();
        }

        private void OnDisable()
        {
            ClearDetection();
        }

        public void ClearDetection()
        {
            if (currentScrewZone != null)
            {
                currentScrewZone.SetTipHighlighted(false);
                currentScrewZone = null;
            }
            isTouchingConsoleBody = false;
        }

        /// <summary>
        /// Evaluates overlaps at the exact ScrewdriverTip world sphere so detection works
        /// identically in Play Mode and deterministic Physics tests.
        /// </summary>
        public void EvaluateContacts()
        {
            if (tipContactHapticCooldown > 0f)
                tipContactHapticCooldown -= Time.unscaledDeltaTime;

            if (tipCollider == null) tipCollider = GetComponent<SphereCollider>();
            if (tipCollider == null) return;

            Vector3 worldCenter = transform.TransformPoint(tipCollider.center);
            float maxScale = Mathf.Max(transform.lossyScale.x, Mathf.Max(transform.lossyScale.y, transform.lossyScale.z));
            float worldRadius = tipCollider.radius * maxScale;

            int count = Physics.OverlapSphereNonAlloc(worldCenter, worldRadius + consoleTouchPadding, overlapBuffer, ~0, QueryTriggerInteraction.Collide);

            ScrewInteractionZone closestScrew = null;
            float closestDistSq = float.MaxValue;
            bool touchedBody = false;

            Transform toolRoot = GetComponentInParent<Rigidbody>() != null
                ? GetComponentInParent<Rigidbody>().transform
                : (transform.parent != null ? transform.parent : transform);

            for (int i = 0; i < count; i++)
            {
                Collider other = overlapBuffer[i];
                if (other == null || other.transform.IsChildOf(toolRoot)) continue;
                if (deviceStage != null && !other.transform.IsChildOf(deviceStage)) continue;

                ScrewInteractionZone zone = other.GetComponent<ScrewInteractionZone>();
                if (zone != null)
                {
                    float dSq = (other.bounds.center - worldCenter).sqrMagnitude;
                    if (dSq <= (worldRadius + other.bounds.extents.x + 0.002f) * (worldRadius + other.bounds.extents.x + 0.002f) && dSq < closestDistSq)
                    {
                        closestDistSq = dSq;
                        closestScrew = zone;
                    }
                }
                else if (!other.isTrigger)
                {
                    touchedBody = true;
                }
            }

            // Tight XZ/vertical + short screen-space catch so only the screw directly under the tip engages
            if (closestScrew == null && deviceStage != null)
            {
                ScrewInteractionZone[] zones = deviceStage.GetComponentsInChildren<ScrewInteractionZone>(false);
                float bestXzSq = 0.026f * 0.026f;
                for (int i = 0; i < zones.Length; i++)
                {
                    ScrewInteractionZone z = zones[i];
                    if (z == null || !z.gameObject.activeInHierarchy) continue;
                    Vector3 zp = z.transform.position;
                    float dy = Mathf.Abs(zp.y - worldCenter.y);
                    if (dy > 0.065f) continue;
                    float dx = zp.x - worldCenter.x;
                    float dz = zp.z - worldCenter.z;
                    float xzSq = dx * dx + dz * dz;
                    if (xzSq <= bestXzSq)
                    {
                        bestXzSq = xzSq;
                        closestScrew = z;
                    }
                }

                // Short screen-space fallback for perspective parallax on bottom screws (never jumps across casing)
                Camera cam = Camera.main;
                if (closestScrew == null && cam != null)
                {
                    Vector3 tipScreen = cam.WorldToScreenPoint(worldCenter);
                    if (tipScreen.z > 0f)
                    {
                        float maxScreenDist = Mathf.Max(46f, Screen.width * 0.036f);
                        float bestScreenSq = maxScreenDist * maxScreenDist;
                        for (int i = 0; i < zones.Length; i++)
                        {
                            ScrewInteractionZone z = zones[i];
                            if (z == null || !z.gameObject.activeInHierarchy) continue;
                            Vector3 zs = cam.WorldToScreenPoint(z.transform.position);
                            if (zs.z <= 0f) continue;
                            float sdx = zs.x - tipScreen.x;
                            float sdy = zs.y - tipScreen.y;
                            float sSq = sdx * sdx + sdy * sdy;
                            if (sSq <= bestScreenSq)
                            {
                                bestScreenSq = sSq;
                                closestScrew = z;
                            }
                        }
                    }
                }
            }

            // Hysteresis: if already touching a screw zone, keep it until tip moves beyond releaseGraceDistance
            if (closestScrew == null && currentScrewZone != null && currentScrewZone.gameObject.activeInHierarchy)
            {
                float distToCurrent = Vector3.Distance(currentScrewZone.transform.position, worldCenter);
                if (distToCurrent <= releaseGraceDistance)
                    closestScrew = currentScrewZone;
            }

            if (currentScrewZone != closestScrew)
            {
                if (currentScrewZone != null) currentScrewZone.SetTipHighlighted(false);
                currentScrewZone = closestScrew;
                if (currentScrewZone != null)
                {
                    currentScrewZone.SetTipHighlighted(true);
                    // Trigger tactile tip-contact haptic simultaneously with the green screw highlight (cooldown-gated)
                    if (Application.isPlaying && tipContactHapticCooldown <= 0f)
                    {
                        tipContactHapticCooldown = 0.60f;
                        try { CrazyRepair.Managers.HapticFeedbackManager.EnsureInstance().PlayTipContact(); } catch { }
                    }
                }
            }

            isTouchingConsoleBody = touchedBody && currentScrewZone == null;
        }

        private void OnDrawGizmos()
        {
            SphereCollider col = GetComponent<SphereCollider>();
            if (col == null) return;
            Gizmos.color = currentScrewZone != null ? Color.green : (isTouchingConsoleBody ? Color.yellow : Color.red);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireSphere(col.center, col.radius);
        }
    }
}
