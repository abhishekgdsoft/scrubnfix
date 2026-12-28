using System;
using System.Collections;
using UnityEngine;

namespace CrazyRepair.Repair
{
    /// <summary>
    /// Individual screw/nut controller: 2-second hold with circular progress ring,
    /// counter-clockwise unscrewing & outward lift, fly-to-bowl storage, and reverse reinstallation.
    /// </summary>
    public class ScrewInteractable : MonoBehaviour
    {
        public enum ScrewState
        {
            Installed,
            Unscrewing,
            InBowl,
            Reinstalling
        }

        [SerializeField] private int screwIndex;
        [SerializeField] private float holdDuration = 2.0f;
        [SerializeField] private float liftDistance = 0.014f;
        [SerializeField] private Transform holeZoneTransform;

        private Transform originalParent;
        private Vector3 originalLocalPos;
        private Quaternion originalLocalRot;
        private Vector3 originalLocalScale;
        private Vector3 localMeshCenter;
        private bool hasCachedMeshCenter;

        private ScrewState state = ScrewState.Installed;
        private float holdTimer;
        private LineRenderer progressRing;
        private MatPlacementManager placementManager;
        private const int RingSegments = 32;

        public int ScrewIndex => screwIndex;
        public ScrewState State => state;
        public float HoldDuration => holdDuration;
        public float HoldNormalized => Mathf.Clamp01(holdTimer / Mathf.Max(0.1f, holdDuration));
        public Transform HoleZoneTransform => holeZoneTransform != null ? holeZoneTransform : transform;

        public event Action<ScrewInteractable> OnScrewRemoved;
        public event Action<ScrewInteractable> OnScrewReinstalled;

        public void Initialize(int index, Transform zoneTransform, MatPlacementManager matMgr)
        {
            screwIndex = index;
            holeZoneTransform = zoneTransform;
            placementManager = matMgr;
            CacheOriginalTransform();
            EnsureProgressRing();
        }

        private void Awake()
        {
            CacheOriginalTransform();
            EnsureProgressRing();
        }

        private void CacheOriginalTransform()
        {
            if (originalParent != null) return;
            originalParent = transform.parent;
            originalLocalPos = transform.localPosition;
            originalLocalRot = transform.localRotation;
            originalLocalScale = transform.localScale;
            CacheMeshCenter();
        }

        private void CacheMeshCenter()
        {
            if (hasCachedMeshCenter) return;
            MeshFilter mf = GetComponentInChildren<MeshFilter>(true);
            if (mf != null && mf.sharedMesh != null)
            {
                localMeshCenter = transform.InverseTransformPoint(mf.transform.TransformPoint(mf.sharedMesh.bounds.center));
                hasCachedMeshCenter = true;
            }
        }

        public Vector3 GetScrewCenterWorld()
        {
            CacheMeshCenter();
            return transform.TransformPoint(localMeshCenter);
        }

        private void SetScrewCenterWorld(Vector3 targetCenterWorld)
        {
            CacheMeshCenter();
            Vector3 currentCenterWorld = transform.TransformPoint(localMeshCenter);
            transform.position += (targetCenterWorld - currentCenterWorld);
        }

        public void SetHoldProgress(float progress01)
        {
            holdTimer = Mathf.Clamp01(progress01) * holdDuration;
            UpdateProgressRing(Mathf.Clamp01(progress01));
        }

        public void ResetHold()
        {
            holdTimer = 0f;
            UpdateProgressRing(0f);
        }

        public bool AdvanceHold(float deltaTime, bool isReinstallMode)
        {
            if (isReinstallMode && state != ScrewState.InBowl) return false;
            if (!isReinstallMode && state != ScrewState.Installed) return false;

            holdTimer += deltaTime;
            float norm = Mathf.Clamp01(holdTimer / holdDuration);
            UpdateProgressRing(norm);
            return norm >= 1f;
        }

        public void ExecuteUnscrew(Action<float> onSpinStep = null)
        {
            if (state != ScrewState.Installed) return;
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (!gameObject.activeInHierarchy) return;
            StartCoroutine(UnscrewRoutine(onSpinStep));
        }

        public void ExecuteReinstall(Action<float> onSpinStep = null)
        {
            if (state != ScrewState.InBowl) return;
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (!gameObject.activeInHierarchy) return;
            StartCoroutine(ReinstallRoutine(onSpinStep));
        }

        private IEnumerator UnscrewRoutine(Action<float> onSpinStep)
        {
            state = ScrewState.Unscrewing;
            UpdateProgressRing(0f);

            // Detach hole zone so the hole remains detectable for reassembly
            if (holeZoneTransform != null && holeZoneTransform.parent == transform)
                holeZoneTransform.SetParent(originalParent, true);

            // Beat 1: Brief lock-in beat (0.12s)
            if (Application.isPlaying)
            {
                try
                {
                    CrazyRepair.Managers.RepairAudioManager.EnsureInstance().PlayScrewTap();
                    CrazyRepair.Managers.HapticFeedbackManager.EnsureInstance().PlayScrewPop();
                }
                catch { }
            }
            yield return new WaitForSecondsRealtime(0.12f);

            // Beat 2: Spin -540 deg in place around true mesh center + short axial lift + subtle pop (0.30s)
            float extractDur = 0.30f;
            float t = 0f;
            float prevAngle = 0f;
            int lastTickStep = -1;
            Vector3 holeCenterStart = GetScrewCenterWorld();
            Vector3 shaftOutAxis = originalParent != null ? -originalParent.forward : Vector3.forward;
            if (holeZoneTransform != null) shaftOutAxis = -holeZoneTransform.forward;
            Vector3 holeCenterOut = holeCenterStart + shaftOutAxis.normalized * liftDistance;

            while (t < extractDur)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / extractDur);
                int tickStep = Mathf.FloorToInt(p * 2f);
                if (Application.isPlaying && tickStep > lastTickStep && tickStep < 2)
                {
                    lastTickStep = tickStep;
                    try
                    {
                        CrazyRepair.Managers.RepairAudioManager.EnsureInstance().PlayRatchetTick();
                        CrazyRepair.Managers.HapticFeedbackManager.EnsureInstance().PlayRatchetPulse();
                    }
                    catch { }
                }
                float easeOut = 1f - Mathf.Pow(1f - p, 2.2f);
                float angle = -540f * easeOut;
                float deltaAngle = angle - prevAngle;
                prevAngle = angle;

                float pop = 1f + Mathf.Sin(p * Mathf.PI) * 0.08f;
                transform.localScale = originalLocalScale * pop;

                Vector3 pivotNow = Vector3.Lerp(holeCenterStart, holeCenterOut, easeOut);
                SetScrewCenterWorld(pivotNow);
                transform.RotateAround(pivotNow, shaftOutAxis.normalized, deltaAngle);
                onSpinStep?.Invoke(deltaAngle);
                yield return null;
            }
            transform.localScale = originalLocalScale;

            // Beat 3: Low smooth glide to top-left corner tray using real mesh center (0.23s)
            Vector3 centerStart = GetScrewCenterWorld();
            Quaternion rotStart = transform.rotation;
            Vector3 centerEnd = placementManager != null
                ? placementManager.GetScrewStorageWorldPosition(screwIndex)
                : centerStart + new Vector3(-0.14f, 0f, 0.14f);
            Quaternion rotEnd = Quaternion.Euler(90f, 0f, 0f);

            float moveDur = 0.23f;
            t = 0f;
            while (t < moveDur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / moveDur);
                float ease = u * u * (3f - 2f * u);
                float lowHover = Mathf.Sin(u * Mathf.PI) * 0.008f;
                transform.rotation = Quaternion.Slerp(rotStart, rotEnd, ease);
                Vector3 targetCenter = Vector3.Lerp(centerStart, centerEnd, ease);
                targetCenter.y += lowHover;
                SetScrewCenterWorld(targetCenter);
                yield return null;
            }

            transform.rotation = rotEnd;
            SetScrewCenterWorld(centerEnd);
            transform.SetParent(null, true);
            if (Application.isPlaying)
            {
                try
                {
                    CrazyRepair.Managers.RepairAudioManager.EnsureInstance().PlayScrewPop();
                    CrazyRepair.Managers.HapticFeedbackManager.EnsureInstance().PlayScrewPop();
                }
                catch { }
            }

            state = ScrewState.InBowl;
            holdTimer = 0f;
            OnScrewRemoved?.Invoke(this);
        }

        private IEnumerator ReinstallRoutine(Action<float> onSpinStep)
        {
            state = ScrewState.Reinstalling;
            UpdateProgressRing(0f);

            transform.SetParent(originalParent, true);
            Vector3 centerStart = GetScrewCenterWorld();
            Quaternion rotStart = transform.rotation;

            Vector3 installedCenterWorld = originalParent != null
                ? originalParent.TransformPoint(originalLocalPos + localMeshCenter)
                : originalLocalPos + localMeshCenter;
            Vector3 shaftOutAxis = holeZoneTransform != null
                ? -holeZoneTransform.forward
                : (originalParent != null ? -originalParent.forward : Vector3.forward);
            Vector3 aboveCenterWorld = installedCenterWorld + shaftOutAxis.normalized * liftDistance;
            Quaternion holeWorldRot = originalParent != null ? originalParent.rotation * originalLocalRot : originalLocalRot;

            // Beat 1: Low glide from top-left tray to above the screw hole (0.23s)
            float moveDur = 0.23f;
            float t = 0f;
            while (t < moveDur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / moveDur);
                float ease = u * u * (3f - 2f * u);
                float lowHover = Mathf.Sin(u * Mathf.PI) * 0.008f;
                transform.rotation = Quaternion.Slerp(rotStart, holeWorldRot, ease);
                Vector3 targetCenter = Vector3.Lerp(centerStart, aboveCenterWorld, ease);
                targetCenter.y += lowHover;
                SetScrewCenterWorld(targetCenter);
                yield return null;
            }

            transform.rotation = holeWorldRot;
            SetScrewCenterWorld(aboveCenterWorld);

            // Beat 2: Thread clockwise +540 deg into hole around true shaft center (0.30s)
            float seatDur = 0.30f;
            t = 0f;
            float prevAngle = 0f;
            int lastTickStep = -1;
            while (t < seatDur)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / seatDur);
                int tickStep = Mathf.FloorToInt(p * 2f);
                if (Application.isPlaying && tickStep > lastTickStep && tickStep < 2)
                {
                    lastTickStep = tickStep;
                    try
                    {
                        CrazyRepair.Managers.RepairAudioManager.EnsureInstance().PlayRatchetTick();
                        CrazyRepair.Managers.HapticFeedbackManager.EnsureInstance().PlayRatchetPulse();
                    }
                    catch { }
                }
                float ease = p * p * (3f - 2f * p);
                float angle = 540f * ease;
                float deltaAngle = angle - prevAngle;
                prevAngle = angle;

                Vector3 pivotNow = Vector3.Lerp(aboveCenterWorld, installedCenterWorld, ease);
                SetScrewCenterWorld(pivotNow);
                transform.RotateAround(pivotNow, shaftOutAxis.normalized, deltaAngle);
                onSpinStep?.Invoke(deltaAngle);
                yield return null;
            }

            // Beat 3: Crisp torque-lock settle (0.12s)
            if (Application.isPlaying)
            {
                try
                {
                    CrazyRepair.Managers.RepairAudioManager.EnsureInstance().PlayScrewTorque();
                    CrazyRepair.Managers.HapticFeedbackManager.EnsureInstance().PlayScrewPop();
                }
                catch { }
            }
            float lockDur = 0.12f;
            t = 0f;
            prevAngle = 0f;
            while (t < lockDur)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / lockDur);
                float twist = Mathf.Sin(p * Mathf.PI) * 15f;
                float deltaAngle = twist - prevAngle;
                prevAngle = twist;
                transform.RotateAround(installedCenterWorld, shaftOutAxis.normalized, deltaAngle);
                yield return null;
            }

            transform.localPosition = originalLocalPos;
            transform.localRotation = originalLocalRot;
            transform.localScale = originalLocalScale;
            state = ScrewState.Installed;
            holdTimer = 0f;
            OnScrewReinstalled?.Invoke(this);
        }

        private void EnsureProgressRing()
        {
            if (progressRing != null) return;
            Transform ringHost = holeZoneTransform != null ? holeZoneTransform : transform;
            GameObject ringGo = new GameObject("ScrewProgressRing");
            ringGo.transform.SetParent(ringHost, false);

            progressRing = ringGo.AddComponent<LineRenderer>();
            progressRing.useWorldSpace = false;
            progressRing.loop = false;
            progressRing.widthMultiplier = 0.0035f;
            progressRing.positionCount = 0;
            progressRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            progressRing.receiveShadows = false;

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (unlit != null)
            {
                Material m = new Material(unlit);
                m.color = new Color(0.20f, 0.98f, 0.45f, 1f);
                progressRing.sharedMaterial = m;
            }
            progressRing.enabled = false;
        }

        private void UpdateProgressRing(float progress01)
        {
            // Disabled: ScrewdriverController renders the single 2D HUD radial ring over the active hole
            // so no duplicate ring ever appears at the top-left screw tray during reinstall.
            if (progressRing != null)
            {
                progressRing.enabled = false;
                progressRing.positionCount = 0;
            }
        }
    }
}
