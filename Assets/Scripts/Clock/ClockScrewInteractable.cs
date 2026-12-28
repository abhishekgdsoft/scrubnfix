using System;
using CrazyRepair.Managers;
using UnityEngine;

namespace CrazyRepair.Clock
{
    /// <summary>
    /// Individual clock screw (Screw_1 .. Screw_4):
    /// Requires 3 counter-clockwise turns (longer hold if rusty) to unscrew into the tray,
    /// and 3 clockwise turns to screw back during reassembly. Fires quarter-turn haptics.
    /// </summary>
    public class ClockScrewInteractable : MonoBehaviour
    {
        public enum ScrewState { Installed, RemovedInTray }

        [SerializeField] private bool isRusty = true;
        [SerializeField] private float requiredTurns = 3f;

        private float turnProgress; // 0..requiredTurns
        private int lastQuarterStep;
        private Vector3 installedLocalPos;
        private Quaternion installedLocalRot;
        private Vector3 installedLocalScale;
        private Vector3 localMeshCenter;
        private bool hasCachedMeshCenter;
        private Transform originalParent;
        private Transform holeAttachmentParent;
        private ScrewState state = ScrewState.Installed;
        private GameObject holeMarker;

        public ScrewState State => state;
        public bool IsRusty => isRusty;
        public float NormalizedProgress => Mathf.Clamp01(turnProgress / Mathf.Max(0.1f, requiredTurns));

        public event Action<ClockScrewInteractable> OnUnscrewed;
        public event Action<ClockScrewInteractable> OnReinstalled;

        public void Initialize(bool rusty, Transform rearCoverParent = null)
        {
            isRusty = rusty;
            originalParent = transform.parent;
            holeAttachmentParent = rearCoverParent != null ? rearCoverParent : originalParent;
            installedLocalPos = transform.localPosition;
            installedLocalRot = transform.localRotation;
            installedLocalScale = transform.localScale;
            MeshFilter mf = GetComponentInChildren<MeshFilter>(true);
            if (mf != null && mf.sharedMesh != null)
            {
                localMeshCenter = mf.sharedMesh.bounds.center;
                hasCachedMeshCenter = true;
            }
            EnsureHoleMarker();
        }

        private void EnsureHoleMarker()
        {
            if (holeMarker != null || originalParent == null) return;
            holeMarker = new GameObject("ScrewHoleMarker_" + gameObject.name);
            holeMarker.transform.SetParent(originalParent, false);
            holeMarker.transform.localPosition = installedLocalPos;
            holeMarker.transform.localRotation = installedLocalRot;
            if (holeAttachmentParent != null && holeAttachmentParent != originalParent)
                holeMarker.transform.SetParent(holeAttachmentParent, true);

            // Subtle, realistic dark gunmetal screw-hole bevel + deep recessed center (no bright highlight border)
            GameObject rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.name = "HoleRim";
            Destroy(rim.GetComponent<Collider>());
            rim.transform.SetParent(holeMarker.transform, false);
            rim.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            rim.transform.localScale = new Vector3(0.0048f, 0.0006f, 0.0048f);
            MeshRenderer rimR = rim.GetComponent<MeshRenderer>();
            if (rimR != null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (sh != null)
                {
                    Material m = new Material(sh);
                    m.color = new Color(0.26f, 0.23f, 0.22f, 1f);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.26f, 0.23f, 0.22f, 1f));
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.5f);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.4f);
                    rimR.sharedMaterial = m;
                }
            }

            GameObject inner = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            inner.name = "HoleSocket";
            Destroy(inner.GetComponent<Collider>());
            inner.transform.SetParent(holeMarker.transform, false);
            inner.transform.localPosition = new Vector3(0f, 0f, -0.0003f);
            inner.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            inner.transform.localScale = new Vector3(0.0034f, 0.0008f, 0.0034f);
            Renderer innerR = inner.GetComponent<Renderer>();
            if (innerR != null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (sh != null)
                {
                    Material m = new Material(sh);
                    m.color = new Color(0.05f, 0.05f, 0.06f, 1f);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.06f, 1f));
                    innerR.sharedMaterial = m;
                }
            }

            SphereCollider sc = holeMarker.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = 0.020f;

            var zone = holeMarker.AddComponent<CrazyRepair.Repair.ScrewInteractionZone>();
            zone.Configure(gameObject.name + "_Hole", null);

            var targetComp = holeMarker.AddComponent<ClockScrewHoleTarget>();
            targetComp.TargetScrew = this;

            holeMarker.SetActive(false);
        }

        public Vector3 GetHoleWorldPosition()
        {
            if (holeMarker != null) return holeMarker.transform.position;
            return originalParent != null ? originalParent.TransformPoint(installedLocalPos + localMeshCenter) : GetScrewCenterWorld();
        }

        public Vector3 GetScrewCenterWorld()
        {
            return hasCachedMeshCenter ? transform.TransformPoint(localMeshCenter) : transform.position;
        }

        private void SetScrewCenterWorld(Vector3 worldCenter)
        {
            if (!hasCachedMeshCenter)
            {
                transform.position = worldCenter;
                return;
            }
            Vector3 currentCenter = transform.TransformPoint(localMeshCenter);
            transform.position += (worldCenter - currentCenter);
        }

        public Vector3 GetShaftAxisWorld()
        {
            return originalParent != null ? -originalParent.forward : -transform.forward;
        }

        public void ExecuteAnimatedUnscrew(Transform traySlot, Action<float> onSpinStep = null)
        {
            if (state != ScrewState.Installed) return;
            StartCoroutine(AnimatedUnscrewRoutine(traySlot, onSpinStep));
        }

        public void ExecuteAnimatedReinstall(Action<float> onSpinStep = null)
        {
            if (state != ScrewState.RemovedInTray) return;
            StartCoroutine(AnimatedReinstallRoutine(onSpinStep));
        }

        private System.Collections.IEnumerator AnimatedUnscrewRoutine(Transform traySlot, Action<float> onSpinStep)
        {
            Vector3 startCenter = GetScrewCenterWorld();
            Vector3 axis = GetShaftAxisWorld().normalized;
            Vector3 liftCenter = startCenter + axis * 0.014f;

            float dur = 0.34f;
            float t = 0f;
            float prevAngle = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / dur);
                float ease = 1f - Mathf.Pow(1f - p, 2.2f);
                float angle = -540f * ease;
                float delta = angle - prevAngle;
                prevAngle = angle;

                Vector3 pivot = Vector3.Lerp(startCenter, liftCenter, ease);
                SetScrewCenterWorld(pivot);
                transform.RotateAround(pivot, axis, delta);
                onSpinStep?.Invoke(delta);
                yield return null;
            }

            Vector3 glideStart = GetScrewCenterWorld();
            Vector3 glideEnd = traySlot != null ? traySlot.position : fallbackTrayWorldPos;
            transform.SetParent(traySlot, true);
            float moveDur = 0.16f;
            t = 0f;
            while (t < moveDur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / moveDur);
                SetScrewCenterWorld(Vector3.Lerp(glideStart, glideEnd, u * u * (3f - 2f * u)));
                yield return null;
            }

            CompleteUnscrew(traySlot);
        }

        private Vector3 fallbackTrayWorldPos;

        public void SetFallbackTrayWorldPosition(Vector3 worldPos)
        {
            fallbackTrayWorldPos = worldPos;
        }

        private System.Collections.IEnumerator AnimatedReinstallRoutine(Action<float> onSpinStep)
        {
            Vector3 startCenter = GetScrewCenterWorld();
            Vector3 installedCenter = originalParent != null
                ? originalParent.TransformPoint(installedLocalPos + localMeshCenter)
                : installedLocalPos + localMeshCenter;
            Vector3 axis = GetShaftAxisWorld().normalized;
            Vector3 aboveCenter = installedCenter + axis * 0.014f;

            transform.SetParent(originalParent, true);
            float moveDur = 0.24f;
            float t = 0f;
            while (t < moveDur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / moveDur);
                SetScrewCenterWorld(Vector3.Lerp(startCenter, aboveCenter, u * u * (3f - 2f * u)));
                yield return null;
            }

            float dur = 0.34f;
            t = 0f;
            float prevAngle = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / dur);
                float ease = p * p * (3f - 2f * p);
                float angle = 540f * ease;
                float delta = angle - prevAngle;
                prevAngle = angle;

                Vector3 pivot = Vector3.Lerp(aboveCenter, installedCenter, ease);
                SetScrewCenterWorld(pivot);
                transform.RotateAround(pivot, axis, delta);
                onSpinStep?.Invoke(delta);
                yield return null;
            }

            CompleteReinstall();
        }

        /// <summary>
        /// Applies a circular drag delta in degrees (+CCW to unscrew, -CW to tighten).
        /// </summary>
        public void ApplyCircularDegrees(float deltaDegrees, bool reinstallMode, Transform traySlot)
        {
            if (!reinstallMode && state != ScrewState.Installed) return;
            if (reinstallMode && state != ScrewState.RemovedInTray) return;

            float resistance = isRusty && !reinstallMode ? 0.65f : 1f;
            float deltaTurns = (deltaDegrees / 360f) * resistance;

            if (!reinstallMode)
            {
                if (deltaTurns <= 0f) return;
                turnProgress = Mathf.Clamp(turnProgress + deltaTurns, 0f, requiredTurns);
                transform.Rotate(Vector3.forward, -deltaDegrees * resistance, Space.Self);
                transform.localPosition = installedLocalPos - Vector3.forward * (0.006f * NormalizedProgress);

                int qStep = Mathf.FloorToInt(turnProgress * 4f);
                if (qStep > lastQuarterStep)
                {
                    lastQuarterStep = qStep;
                    if (Application.isPlaying)
                    {
                        HapticFeedbackManager.EnsureInstance().PlayRatchetPulse();
                        RepairAudioManager.EnsureInstance().PlayRatchetTick();
                    }
                }

                if (turnProgress >= requiredTurns)
                {
                    CompleteUnscrew(traySlot);
                }
            }
            else
            {
                if (deltaTurns >= 0f) return;
                turnProgress = Mathf.Clamp(turnProgress - deltaTurns, 0f, requiredTurns);
                transform.Rotate(Vector3.forward, -deltaDegrees, Space.Self);

                int qStep = Mathf.FloorToInt(turnProgress * 4f);
                if (qStep > lastQuarterStep)
                {
                    lastQuarterStep = qStep;
                    if (Application.isPlaying)
                    {
                        HapticFeedbackManager.EnsureInstance().PlayRatchetPulse();
                        RepairAudioManager.EnsureInstance().PlayRatchetTick();
                    }
                }

                if (turnProgress >= requiredTurns)
                {
                    CompleteReinstall();
                }
            }
        }

        public void CompleteUnscrew(Transform traySlot)
        {
            state = ScrewState.RemovedInTray;
            turnProgress = 0f;
            lastQuarterStep = 0;
            if (holeMarker != null) holeMarker.SetActive(true);
            if (traySlot != null)
            {
                transform.SetParent(traySlot, true);
                transform.localPosition = Vector3.zero;
            }
            else
            {
                // Always unparent from Clock so removed screws never move/rotate with the clock
                transform.SetParent(null, true);
                if (fallbackTrayWorldPos != Vector3.zero)
                    SetScrewCenterWorld(fallbackTrayWorldPos);
            }
            if (Application.isPlaying)
            {
                HapticFeedbackManager.EnsureInstance().PlayScrewPop();
                RepairAudioManager.EnsureInstance().PlayScrewPop();
            }
            OnUnscrewed?.Invoke(this);
        }

        public void CompleteReinstall()
        {
            state = ScrewState.Installed;
            turnProgress = 0f;
            lastQuarterStep = 0;
            if (holeMarker != null) holeMarker.SetActive(false);
            transform.SetParent(originalParent, true);
            transform.localPosition = installedLocalPos;
            transform.localRotation = installedLocalRot;
            if (Application.isPlaying)
            {
                HapticFeedbackManager.EnsureInstance().PlayScrewPop();
                RepairAudioManager.EnsureInstance().PlayScrewTorque();
            }
            OnReinstalled?.Invoke(this);
        }
    }

    public class ClockScrewHoleTarget : MonoBehaviour
    {
        public ClockScrewInteractable TargetScrew { get; set; }
    }
}
