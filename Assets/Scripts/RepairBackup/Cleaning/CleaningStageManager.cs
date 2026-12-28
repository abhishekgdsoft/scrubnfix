using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CrazyRepair.RepairBackup.Cleaning
{
    /// <summary>
    /// Manages one prominent Main Cleaning Position and a vertical Right-Side Component Area
    /// on the blue workbench mat. Tapping any right-side component smoothly swaps it into
    /// the main position without resetting any component's dirt mask or cleaning percentage.
    /// </summary>
    public class CleaningStageManager : MonoBehaviour
    {
        [Serializable]
        public class CleanableSlotEntry
        {
            public CleanableComponent cleanable;
            public Transform moveRoot;
            public Vector3 slotLocalPosition;
            public Vector3 baseLocalScale;
            public Vector3 baseWorldScale;
            public Quaternion baseLocalRotation;
            public Quaternion stageLocalRotation;
            public bool isInMainSlot;
        }

        [Header("Layout")]
        [SerializeField] private Vector3 mainCleaningLocalPosition = new Vector3(0.0f, 0.025f, -0.045f);
        [SerializeField] private float mainScaleMultiplier = 1.0f;
        [SerializeField] private float rightSlotScaleMultiplier = 0.44f;
        [SerializeField] private Vector3 rightSlotStartLocalPosition = new Vector3(-0.025f, 0.015f, 0.125f);
        [SerializeField] private float rightSlotVerticalSpacing = 0.046f;
        [SerializeField] private float switchDuration = 0.38f;
        [SerializeField] private float autoAdvanceDelay = 0.45f;

        [Header("References")]
        [SerializeField] private Camera stageCamera;
        [SerializeField] private WorkshopToolStageRotator stageRotator;
        [SerializeField] private SpongeController spongeController;
        [SerializeField] private TMPro.TextMeshProUGUI statusHintText;

        private readonly List<CleanableSlotEntry> entries = new List<CleanableSlotEntry>();
        private CleanableComponent activeComponent;
        private bool isCleaningActive;
        private bool isTransitioning;
        private bool allCleanNotified;
        private Coroutine activeTransitionCoroutine;
        private Coroutine autoAdvanceCoroutine;
        private Quaternion initialStageWorldRotation = Quaternion.identity;
        private bool hasInitialStageRotation;

        public CleanableComponent ActiveComponent => activeComponent;
        public bool IsCleaningActive => isCleaningActive;
        public bool IsTransitioning => isTransitioning;
        public IReadOnlyList<CleanableSlotEntry> Entries => entries;

        public bool AllCleanablesComplete
        {
            get
            {
                if (entries.Count == 0) return false;
                for (int i = 0; i < entries.Count; i++)
                {
                    if (entries[i].cleanable != null && !entries[i].cleanable.IsCleanComplete)
                        return false;
                }
                return true;
            }
        }

        public event Action<CleanableComponent> OnActiveComponentChanged;
        public event Action OnAllCleanablesCompleted;

        public void ConfigureReferences(
            Camera cam,
            WorkshopToolStageRotator rotator,
            SpongeController sponge,
            TMPro.TextMeshProUGUI hintText)
        {
            if (cam != null) stageCamera = cam;
            if (rotator != null) stageRotator = rotator;
            if (sponge != null) spongeController = sponge;
            if (hintText != null) statusHintText = hintText;

            if (spongeController != null && activeComponent != null)
            {
                spongeController.SetTargetCleanable(activeComponent);
            }
        }

        public void SetSpongeController(SpongeController sponge)
        {
            spongeController = sponge;
            if (spongeController != null && activeComponent != null)
            {
                spongeController.SetTargetCleanable(activeComponent);
            }
        }

        public void ClearRegistrations()
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].cleanable != null)
                    entries[i].cleanable.OnCleaningCompleted -= HandleCleanableCompleted;
            }
            entries.Clear();
            activeComponent = null;
            isCleaningActive = false;
            allCleanNotified = false;
            isTransitioning = false;
            hasInitialStageRotation = false;
            if (activeTransitionCoroutine != null)
            {
                StopCoroutine(activeTransitionCoroutine);
                activeTransitionCoroutine = null;
            }
            if (autoAdvanceCoroutine != null)
            {
                StopCoroutine(autoAdvanceCoroutine);
                autoAdvanceCoroutine = null;
            }
        }

        public void RegisterCleanable(CleanableComponent comp, Transform moveRoot = null)
        {
            if (comp == null) return;

            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].cleanable == comp) return;
            }

            if (!hasInitialStageRotation)
            {
                initialStageWorldRotation = transform.rotation;
                hasInitialStageRotation = true;
            }

            Transform root = moveRoot != null ? moveRoot : comp.transform;
            var entry = new CleanableSlotEntry
            {
                cleanable = comp,
                moveRoot = root,
                baseLocalScale = root.localScale,
                baseWorldScale = root.lossyScale,
                baseLocalRotation = root.localRotation,
                stageLocalRotation = Quaternion.Inverse(initialStageWorldRotation) * root.rotation,
                isInMainSlot = false
            };

            comp.OnCleaningCompleted -= HandleCleanableCompleted;
            comp.OnCleaningCompleted += HandleCleanableCompleted;
            entries.Add(entry);

            if (activeComponent == null)
            {
                activeComponent = comp;
                entry.isInMainSlot = true;
            }

            AssignDefaultSlotPositions();
        }

        public void TransitionIntoCleaningLayout(float duration = 0.48f)
        {
            if (!Application.isPlaying || !gameObject.activeInHierarchy)
            {
                ApplyImmediateLayout();
                return;
            }
            if (activeTransitionCoroutine != null)
                StopCoroutine(activeTransitionCoroutine);
            activeTransitionCoroutine = StartCoroutine(TransitionIntoCleaningRoutine(duration));
        }

        private IEnumerator TransitionIntoCleaningRoutine(float dur)
        {
            isCleaningActive = true;
            isTransitioning = true;
            AssignDefaultSlotPositions();
            Vector3 mainStageLocal = ResolveStageLocalPosition(mainCleaningLocalPosition);

            var startPos = new List<Vector3>(entries.Count);
            var startRot = new List<Quaternion>(entries.Count);
            var startScale = new List<Vector3>(entries.Count);
            var endPos = new List<Vector3>(entries.Count);
            var endRot = new List<Quaternion>(entries.Count);
            var endScale = new List<Vector3>(entries.Count);

            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                bool isMain = e.cleanable == activeComponent;
                e.isInMainSlot = isMain;
                if (e.moveRoot != null)
                {
                    startPos.Add(e.moveRoot.localPosition);
                    startRot.Add(e.moveRoot.rotation);
                    startScale.Add(e.moveRoot.localScale);
                    endPos.Add(StageLocalToMoveRootLocal(isMain ? mainStageLocal : e.slotLocalPosition, e.moveRoot));
                    Quaternion baseStageRot = hasInitialStageRotation ? initialStageWorldRotation : transform.rotation;
                    endRot.Add(baseStageRot * e.stageLocalRotation);
                    endScale.Add(ComputeMoveRootLocalScale(e, isMain ? mainScaleMultiplier : rightSlotScaleMultiplier));
                }
                else
                {
                    startPos.Add(Vector3.zero); startRot.Add(Quaternion.identity); startScale.Add(Vector3.one);
                    endPos.Add(Vector3.zero); endRot.Add(Quaternion.identity); endScale.Add(Vector3.one);
                }
            }

            if (statusHintText != null)
                statusHintText.text = "Use Sponge to clean each 3D component!";

            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float eased = 1f - Mathf.Pow(1f - u, 3f);

                for (int i = 0; i < entries.Count; i++)
                {
                    var mr = entries[i].moveRoot;
                    if (mr == null) continue;
                    mr.localPosition = Vector3.Lerp(startPos[i], endPos[i], eased);
                    mr.rotation = Quaternion.Slerp(startRot[i], endRot[i], eased);
                    mr.localScale = Vector3.Lerp(startScale[i], endScale[i], eased);
                }
                yield return null;
            }

            isTransitioning = false;
            activeTransitionCoroutine = null;
            ApplyImmediateLayout();
            UpdateHintForActive();
        }

        /// <summary>
        /// Places the active component in the main cleaning position and all other components
        /// neatly stacked vertically on the right side of the blue mat.
        /// </summary>
        public void ApplyImmediateLayout()
        {
            isCleaningActive = true;
            AssignDefaultSlotPositions();
            Vector3 mainStageLocal = ResolveStageLocalPosition(mainCleaningLocalPosition);
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry.moveRoot == null) continue;

                if (entry.cleanable == activeComponent)
                {
                    entry.isInMainSlot = true;
                    ApplyEntryPoseImmediate(entry, mainStageLocal, mainScaleMultiplier);
                    ConfigureSlotInteractable(entry, true);
                }
                else
                {
                    entry.isInMainSlot = false;
                    ApplyEntryPoseImmediate(entry, entry.slotLocalPosition, rightSlotScaleMultiplier);
                    ConfigureSlotInteractable(entry, false);
                }
            }

            if (spongeController != null && activeComponent != null)
            {
                spongeController.SetTargetCleanable(activeComponent);
            }
        }

        private void ConfigureSlotInteractable(CleanableSlotEntry entry, bool isMainActive)
        {
            if (entry == null || entry.moveRoot == null) return;
            var i3d = entry.moveRoot.GetComponent<Interactable3DObject>();
            if (isMainActive)
            {
                if (Application.isPlaying && i3d == null)
                    i3d = entry.moveRoot.gameObject.AddComponent<Interactable3DObject>();
                if (i3d != null)
                {
                    i3d.enabled = true;
                    i3d.SetAllowMove(false);
                    i3d.SetFull360Rotation(true);
                    i3d.Mode = Interactable3DObject.InteractionMode.Rotate;
                    if (spongeController != null && spongeController.transform.parent != null)
                        i3d.SetToolStageToIgnore(spongeController.transform.parent);
                    i3d.SyncFromCurrentTransform();
                }
            }
            else if (i3d != null)
            {
                i3d.SetFull360Rotation(false);
                i3d.enabled = false;
            }
        }

        /// <summary>
        /// Keeps all top-row components in their current mat positions for reassembly.
        /// If another part was in the center main slot, moves only that part into frontCasingRoot's
        /// vacated top-row slot so nothing overlaps the centered Front Casing.
        /// </summary>
        public void PrepareForReassembly(Transform frontCasingRoot)
        {
            if (frontCasingRoot == null || activeComponent == null) return;

            CleanableSlotEntry activeEntry = FindEntry(activeComponent);
            if (activeEntry == null || activeEntry.moveRoot == null) return;
            if (activeEntry.moveRoot == frontCasingRoot || activeEntry.moveRoot.IsChildOf(frontCasingRoot))
                return;

            CleanableSlotEntry frontEntry = null;
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.moveRoot != null && (e.moveRoot == frontCasingRoot || e.moveRoot.IsChildOf(frontCasingRoot)))
                {
                    frontEntry = e;
                    break;
                }
            }

            if (frontEntry != null && !frontEntry.isInMainSlot)
            {
                activeEntry.moveRoot.localPosition = StageLocalToMoveRootLocal(frontEntry.slotLocalPosition, activeEntry.moveRoot);
                activeEntry.moveRoot.localScale = ComputeMoveRootLocalScale(activeEntry, rightSlotScaleMultiplier);
                Quaternion baseStageRot = hasInitialStageRotation ? initialStageWorldRotation : transform.rotation;
                activeEntry.moveRoot.rotation = baseStageRot * activeEntry.stageLocalRotation;
                activeEntry.slotLocalPosition = frontEntry.slotLocalPosition;
                activeEntry.isInMainSlot = false;
            }
        }

        public void DeactivateCleaningLayout()
        {
            isCleaningActive = false;
            isTransitioning = false;
            if (activeTransitionCoroutine != null)
            {
                StopCoroutine(activeTransitionCoroutine);
                activeTransitionCoroutine = null;
            }
            if (autoAdvanceCoroutine != null)
            {
                StopCoroutine(autoAdvanceCoroutine);
                autoAdvanceCoroutine = null;
            }
        }

        private void ApplyEntryPoseImmediate(CleanableSlotEntry entry, Vector3 stageLocalPos, float scaleMultiplier)
        {
            if (entry == null || entry.moveRoot == null) return;
            entry.moveRoot.localPosition = StageLocalToMoveRootLocal(stageLocalPos, entry.moveRoot);
            Quaternion baseStageRot = hasInitialStageRotation ? initialStageWorldRotation : transform.rotation;
            entry.moveRoot.rotation = baseStageRot * entry.stageLocalRotation;
            entry.moveRoot.localScale = ComputeMoveRootLocalScale(entry, scaleMultiplier);
        }

        private Vector3 StageLocalToMoveRootLocal(Vector3 stageLocalPos, Transform moveRoot)
        {
            Vector3 worldPos = transform.TransformPoint(stageLocalPos);
            return moveRoot.parent != null ? moveRoot.parent.InverseTransformPoint(worldPos) : worldPos;
        }

        private Vector3 ComputeMoveRootLocalScale(CleanableSlotEntry entry, float multiplier)
        {
            Vector3 desiredWorldScale = entry.baseWorldScale * multiplier;
            Vector3 parentLossy = entry.moveRoot != null && entry.moveRoot.parent != null
                ? entry.moveRoot.parent.lossyScale
                : Vector3.one;
            return new Vector3(
                Mathf.Abs(parentLossy.x) > 0.0001f ? desiredWorldScale.x / parentLossy.x : desiredWorldScale.x,
                Mathf.Abs(parentLossy.y) > 0.0001f ? desiredWorldScale.y / parentLossy.y : desiredWorldScale.y,
                Mathf.Abs(parentLossy.z) > 0.0001f ? desiredWorldScale.z / parentLossy.z : desiredWorldScale.z);
        }

        private void AssignDefaultSlotPositions()
        {
            // Place all 4 top-row slots cleanly right of the 4 screws (31%, 49%, 67%, 85% X; 68% Y)
            // so Rear Casing, Motherboard, LCD, and Button Panel never overlap screws or each other.
            Camera cam = stageCamera != null ? stageCamera : Camera.main;
            float[] viewportXs = { 0.31f, 0.49f, 0.67f, 0.85f };
            Plane stagePlane = new Plane(Vector3.up, transform.position);

            int slotIdx = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].cleanable == activeComponent)
                {
                    entries[i].isInMainSlot = true;
                    continue;
                }

                entries[i].isInMainSlot = false;
                bool placedFromCam = false;
                if (cam != null)
                {
                    float vx = slotIdx < viewportXs.Length ? viewportXs[slotIdx] : 0.85f;
                    Ray r = cam.ViewportPointToRay(new Vector3(vx, 0.68f, 0f));
                    if (stagePlane.Raycast(r, out float enter))
                    {
                        Vector3 worldPt = r.GetPoint(enter);
                        entries[i].slotLocalPosition = transform.InverseTransformPoint(worldPt);
                        placedFromCam = true;
                    }
                }

                if (!placedFromCam)
                {
                    Vector3 rawSlot = new Vector3(
                        rightSlotStartLocalPosition.x + slotIdx * rightSlotVerticalSpacing,
                        rightSlotStartLocalPosition.y,
                        rightSlotStartLocalPosition.z);
                    entries[i].slotLocalPosition = ResolveStageLocalPosition(rawSlot);
                }
                slotIdx++;
            }
        }

        /// <summary>
        /// Ensures +X in layout coordinates always maps to screen-right relative to the camera,
        /// even when the parent device stage is rotated 180 degrees around Y.
        /// </summary>
        private Vector3 ResolveStageLocalPosition(Vector3 layoutLocalPos)
        {
            Camera cam = stageCamera != null ? stageCamera : Camera.main;
            if (cam == null) return layoutLocalPos;

            // If this is the centered main position (x == 0), project directly to viewport center (50% X, 43% Y)
            if (Mathf.Approximately(layoutLocalPos.x, 0f))
            {
                Plane stagePlane = new Plane(Vector3.up, transform.position);
                Ray centerRay = cam.ViewportPointToRay(new Vector3(0.50f, 0.43f, 0f));
                if (stagePlane.Raycast(centerRay, out float enter))
                    return transform.InverseTransformPoint(centerRay.GetPoint(enter));
            }

            float xSign = Vector3.Dot(transform.TransformDirection(Vector3.right), cam.transform.right) < 0f ? -1f : 1f;
            float zSign = Vector3.Dot(transform.TransformDirection(Vector3.forward), cam.transform.up) < 0f ? -1f : 1f;
            return new Vector3(layoutLocalPos.x * xSign, layoutLocalPos.y, layoutLocalPos.z * zSign);
        }

        public bool SwitchToComponent(CleanableComponent target)
        {
            if (!isCleaningActive || target == null || target == activeComponent || isTransitioning)
                return false;

            if (autoAdvanceCoroutine != null)
            {
                StopCoroutine(autoAdvanceCoroutine);
                autoAdvanceCoroutine = null;
            }

            CleanableSlotEntry incoming = FindEntry(target);
            if (incoming == null) return false;

            CleanableSlotEntry outgoing = FindEntry(activeComponent);
            Vector3 targetSlotPos = incoming.slotLocalPosition;

            if (outgoing != null)
            {
                outgoing.isInMainSlot = false;
                outgoing.slotLocalPosition = targetSlotPos;
            }

            incoming.isInMainSlot = true;
            activeComponent = target;

            if (spongeController != null)
            {
                spongeController.SetTargetCleanable(activeComponent);
            }

            UpdateHintForActive();
            OnActiveComponentChanged?.Invoke(activeComponent);

            if (Application.isPlaying && gameObject.activeInHierarchy)
            {
                if (activeTransitionCoroutine != null)
                    StopCoroutine(activeTransitionCoroutine);
                activeTransitionCoroutine = StartCoroutine(AnimateSwapCoroutine(outgoing, incoming, targetSlotPos));
            }
            else
            {
                ApplyImmediateSwap(outgoing, incoming, targetSlotPos);
            }

            return true;
        }

        /// <summary>
        /// Immediately snaps a switch without waiting for coroutine frames (used by tests or inactive objects).
        /// </summary>
        public void ApplyImmediateSwap(CleanableSlotEntry outgoing, CleanableSlotEntry incoming, Vector3 outgoingSlotPos)
        {
            if (outgoing != null && outgoing.moveRoot != null)
            {
                ApplyEntryPoseImmediate(outgoing, outgoingSlotPos, rightSlotScaleMultiplier);
                ConfigureSlotInteractable(outgoing, false);
            }

            if (incoming != null && incoming.moveRoot != null)
            {
                ApplyEntryPoseImmediate(incoming, ResolveStageLocalPosition(mainCleaningLocalPosition), mainScaleMultiplier);
                ConfigureSlotInteractable(incoming, true);
            }

            isTransitioning = false;
        }

        private IEnumerator AnimateSwapCoroutine(CleanableSlotEntry outgoing, CleanableSlotEntry incoming, Vector3 outgoingSlotPos)
        {
            isTransitioning = true;

            Vector3 outStartPos = outgoing != null && outgoing.moveRoot != null ? outgoing.moveRoot.localPosition : Vector3.zero;
            Quaternion outStartRot = outgoing != null && outgoing.moveRoot != null ? outgoing.moveRoot.rotation : Quaternion.identity;
            Vector3 outStartScale = outgoing != null && outgoing.moveRoot != null ? outgoing.moveRoot.localScale : Vector3.one;
            Vector3 outEndPos = outgoing != null && outgoing.moveRoot != null ? StageLocalToMoveRootLocal(outgoingSlotPos, outgoing.moveRoot) : Vector3.zero;
            Quaternion outEndRot = outgoing != null ? transform.rotation * outgoing.stageLocalRotation : Quaternion.identity;
            Vector3 outEndScale = outgoing != null ? ComputeMoveRootLocalScale(outgoing, rightSlotScaleMultiplier) : Vector3.one;

            Vector3 inStartPos = incoming.moveRoot != null ? incoming.moveRoot.localPosition : Vector3.zero;
            Quaternion inStartRot = incoming.moveRoot != null ? incoming.moveRoot.rotation : Quaternion.identity;
            Vector3 inStartScale = incoming.moveRoot != null ? incoming.moveRoot.localScale : Vector3.one;
            Vector3 inEndPos = incoming.moveRoot != null ? StageLocalToMoveRootLocal(ResolveStageLocalPosition(mainCleaningLocalPosition), incoming.moveRoot) : Vector3.zero;
            Quaternion inEndRot = transform.rotation * incoming.stageLocalRotation;
            Vector3 inEndScale = ComputeMoveRootLocalScale(incoming, mainScaleMultiplier);

            float elapsed = 0f;
            float dur = Mathf.Max(0.05f, switchDuration);

            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                // Smooth cubic ease-in-out
                float eased = u < 0.5f ? 4f * u * u * u : 1f - Mathf.Pow(-2f * u + 2f, 3f) * 0.5f;

                if (outgoing != null && outgoing.moveRoot != null)
                {
                    outgoing.moveRoot.localPosition = Vector3.Lerp(outStartPos, outEndPos, eased);
                    outgoing.moveRoot.rotation = Quaternion.Slerp(outStartRot, outEndRot, eased);
                    outgoing.moveRoot.localScale = Vector3.Lerp(outStartScale, outEndScale, eased);
                }

                if (incoming.moveRoot != null)
                {
                    incoming.moveRoot.localPosition = Vector3.Lerp(inStartPos, inEndPos, eased);
                    incoming.moveRoot.rotation = Quaternion.Slerp(inStartRot, inEndRot, eased);
                    incoming.moveRoot.localScale = Vector3.Lerp(inStartScale, inEndScale, eased);
                }

                yield return null;
            }

            ApplyImmediateSwap(outgoing, incoming, outgoingSlotPos);
            activeTransitionCoroutine = null;
        }

        private void Update()
        {
            if (!isCleaningActive || entries.Count <= 1 || isTransitioning) return;

            if (stageRotator != null && stageRotator.IsMovingTool)
                return;

            if (!WasTapPressedThisFrame(out Vector2 screenPos))
                return;

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            Camera cam = stageCamera != null ? stageCamera : Camera.main;
            if (cam == null) return;

            Ray ray = cam.ScreenPointToRay(screenPos);
            CleanableComponent tapped = RaycastRightSideCleanable(ray);
            if (tapped != null && tapped != activeComponent)
            {
                SwitchToComponent(tapped);
            }
        }

        private CleanableComponent RaycastRightSideCleanable(Ray ray)
        {
            float bestDist = float.MaxValue;
            CleanableComponent best = null;

            RaycastHit[] hits = Physics.RaycastAll(ray, 10f);
            for (int i = 0; i < hits.Length; i++)
            {
                Transform t = hits[i].transform;
                for (int e = 0; e < entries.Count; e++)
                {
                    var entry = entries[e];
                    if (entry.cleanable == null || entry.cleanable == activeComponent) continue;
                    if (t == entry.moveRoot || t.IsChildOf(entry.moveRoot))
                    {
                        if (hits[i].distance < bestDist)
                        {
                            bestDist = hits[i].distance;
                            best = entry.cleanable;
                        }
                    }
                }
            }

            if (best != null) return best;

            // Fallback bounds check so tapping any right-side component works even if its collider is disabled
            for (int e = 0; e < entries.Count; e++)
            {
                var entry = entries[e];
                if (entry.cleanable == null || entry.cleanable == activeComponent || entry.moveRoot == null)
                    continue;

                Renderer r = entry.cleanable.GetComponent<Renderer>();
                if (r == null) r = entry.moveRoot.GetComponentInChildren<Renderer>();
                if (r != null && r.bounds.IntersectRay(ray, out float dist) && dist < bestDist)
                {
                    bestDist = dist;
                    best = entry.cleanable;
                }
            }

            return best;
        }

        private static bool WasTapPressedThisFrame(out Vector2 screenPos)
        {
            if (Pointer.current != null && Pointer.current.press.wasPressedThisFrame)
            {
                screenPos = Pointer.current.position.ReadValue();
                return true;
            }

#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetMouseButtonDown(0))
            {
                screenPos = Input.mousePosition;
                return true;
            }
#endif

            screenPos = Vector2.zero;
            return false;
        }

        private void HandleCleanableCompleted(CleanableComponent comp)
        {
            if (Application.isPlaying)
            {
                CrazyRepair.Managers.RepairAudioManager.EnsureInstance().PlayCleanCompleteDing();
                CrazyRepair.Managers.HapticFeedbackManager.EnsureInstance().PlaySnap();
            }

            if (AllCleanablesComplete && !allCleanNotified)
            {
                allCleanNotified = true;
                if (statusHintText != null)
                {
                    statusHintText.text = "All components clean! Ready for reassembly.";
                }
                OnAllCleanablesCompleted?.Invoke();
                return;
            }

            if (isCleaningActive && comp == activeComponent && statusHintText != null)
            {
                CleanableComponent nextDirty = FindNextUncleanedComponent(comp);
                if (nextDirty != null)
                    statusHintText.text = $"{comp.ComponentDisplayName} Clean! 100% — Tap {nextDirty.ComponentDisplayName} to clean next";
            }
        }

        private IEnumerator AutoAdvanceAfterDelayCoroutine(CleanableComponent nextDirty)
        {
            yield return new WaitForSeconds(autoAdvanceDelay);
            autoAdvanceCoroutine = null;
            if (isCleaningActive && nextDirty != null && !nextDirty.IsCleanComplete)
                SwitchToComponent(nextDirty);
        }

        private CleanableComponent FindNextUncleanedComponent(CleanableComponent exclude)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var c = entries[i].cleanable;
                if (c != null && c != exclude && !c.IsCleanComplete)
                    return c;
            }
            return null;
        }

        private void UpdateHintForActive()
        {
            if (statusHintText == null || activeComponent == null) return;

            int pct = activeComponent.CleanedPercent;
            if (pct >= 100)
            {
                statusHintText.text = $"{activeComponent.ComponentDisplayName} Clean! 100%";
                return;
            }

            string prompt = GetContextualCleanInstruction(activeComponent.ComponentDisplayName);
            statusHintText.text = $"{prompt} ({pct}%)";
        }

        private static string GetContextualCleanInstruction(string displayName)
        {
            if (string.IsNullOrEmpty(displayName)) return "Clean the component.";
            string lower = displayName.ToLowerInvariant();
            if (lower.Contains("motherboard")) return "Clean the motherboard.";
            if (lower.Contains("lcd") || lower.Contains("screen")) return "Remove dirt from the LCD.";
            if (lower.Contains("front")) return "Clean the front casing.";
            if (lower.Contains("button")) return "Clean the button panel.";
            if (lower.Contains("rear") || lower.Contains("back")) return "Clean the rear casing.";
            return $"Clean the {displayName}.";
        }

        private CleanableSlotEntry FindEntry(CleanableComponent comp)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].cleanable == comp)
                    return entries[i];
            }
            return null;
        }
    }
}
