using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CrazyRepair.RepairBackup
{
    /// <summary>
    /// Controls unlocking, lifting, placing on the mat, and reassembling the gadget's back cover.
    /// Keeps the cover visible and independently movable/rotatable after removal.
    /// </summary>
    public class GadgetCoverController : MonoBehaviour
    {
        public enum CoverState
        {
            Locked,
            ReadyToOpen,
            Lifting,
            RemovedOnMat,
            Closed
        }

        [SerializeField] private Vector3 liftOffset = new Vector3(0f, 0f, -0.045f);
        [SerializeField] private float liftDuration = 0.45f;

        private Transform originalParent;
        private Vector3 originalLocalPos;
        private Quaternion originalLocalRot;
        private Vector3 originalLocalScale;

        private CoverState state = CoverState.Locked;
        private MatPlacementManager placementManager;
        private AssemblySnapPoint snapPoint;
        private Interactable3DObject interactable;
        private Func<bool> canReinstallCheck;
        private Func<string> whyBlockedCheck;

        public CoverState State => state;
        public event Action OnCoverOpened;
        public event Action OnCoverReinstalled;
        public event Action<string> OnWrongOrderAttempt;

        public void Initialize(MatPlacementManager matMgr, AssemblySnapPoint snap, Func<bool> canReinstall, Func<string> whyBlocked = null)
        {
            placementManager = matMgr;
            snapPoint = snap;
            canReinstallCheck = canReinstall;
            whyBlockedCheck = whyBlocked;

            if (originalParent == null)
            {
                originalParent = transform.parent;
                originalLocalPos = transform.localPosition;
                originalLocalRot = transform.localRotation;
                originalLocalScale = transform.localScale;
            }
            if (snapPoint != null && !snapPoint.HasGhostMesh)
                snapPoint.CreateGhostFromSource(transform);
        }

        public void UnlockForOpening()
        {
            if (state == CoverState.Locked)
                state = CoverState.ReadyToOpen;
        }

        public void EnableExplodedInspection(Vector2 workspaceHalfExtents)
        {
            state = CoverState.RemovedOnMat;
            interactable = gameObject.GetComponent<Interactable3DObject>();
            if (interactable == null) interactable = gameObject.AddComponent<Interactable3DObject>();
            interactable.Mode = Interactable3DObject.InteractionMode.Move;
            interactable.ConfigureBounds(workspaceHalfExtents);
        }

        public void SetReassemblyMode(bool active)
        {
            if (state != CoverState.RemovedOnMat) return;
            bool canSnap = canReinstallCheck == null || canReinstallCheck();
            if (interactable != null)
            {
                // Preserve clean upright mat orientation from Cleaning; rotate to snap rotation only on snap arrival.
                interactable.enabled = true;
                interactable.SetAllowMove(true);
                interactable.Mode = Interactable3DObject.InteractionMode.Move;
                interactable.SyncFromCurrentTransform();
                string blockedMsg = whyBlockedCheck != null
                    ? whyBlockedCheck()
                    : "Install all internal components before closing Rear Casing!";
                interactable.ConfigureSnap(
                    snapPoint != null ? snapPoint.transform : null,
                    active && canSnap,
                    0.12f,
                    blockedMsg);
                interactable.OnSnappedEvent.RemoveListener(SnapBackToClosed);
                interactable.OnSnappedEvent.AddListener(SnapBackToClosed);
                interactable.OnInvalidPlacementEvent.RemoveListener(HandleInvalidClose);
                interactable.OnInvalidPlacementEvent.AddListener(HandleInvalidClose);
            }
            if (snapPoint != null)
                snapPoint.SetPreviewVisible(active && canSnap);
        }

        private void HandleInvalidClose(string reason)
        {
            if (Application.isPlaying) CrazyRepair.Managers.RepairAudioManager.EnsureInstance().PlayWrongOrderBuzz();
            string msg = whyBlockedCheck != null ? whyBlockedCheck() : reason;
            // Keep cover at its mat slot beside the console so it does not sink underneath on rejection
            if (placementManager != null && interactable != null)
            {
                Vector3 safeSlot = placementManager.RequestSlotPosition(MatPlacementManager.SlotRole.BackCover, gameObject);
                transform.position = safeSlot;
                interactable.SyncFromCurrentTransform();
            }
            OnWrongOrderAttempt?.Invoke(msg);
        }

        public bool TryReinstall()
        {
            if (state != CoverState.RemovedOnMat) return false;
            if (canReinstallCheck != null && !canReinstallCheck())
            {
                OnWrongOrderAttempt?.Invoke("Install all internal components before closing Rear Casing!");
                return false;
            }
            SnapBackToClosed();
            return true;
        }

        public void OpenCover()
        {
            if (state != CoverState.ReadyToOpen && state != CoverState.Locked) return;
            if (Application.isPlaying) CrazyRepair.Managers.RepairAudioManager.EnsureInstance().PlayPartDetach();
            StartCoroutine(LiftAndPlaceRoutine());
        }

        private void Update()
        {
            if (state != CoverState.ReadyToOpen) return;

            bool pressed = false;
            Vector2 pos = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            if (Pointer.current != null)
            {
                pressed = Pointer.current.press.wasPressedThisFrame;
                pos = Pointer.current.position.ReadValue();
            }
#else
            pressed = Input.GetMouseButtonDown(0);
            pos = Input.mousePosition;
#endif
            if (!pressed) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            Camera cam = Camera.main;
            if (cam == null) return;
            Ray ray = cam.ScreenPointToRay(pos);
            RaycastHit[] hits = Physics.RaycastAll(ray, 10f);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].transform.IsChildOf(transform))
                {
                    OpenCover();
                    break;
                }
            }
        }

        private IEnumerator LiftAndPlaceRoutine()
        {
            state = CoverState.Lifting;
            Vector3 startLocal = originalLocalPos;
            Vector3 liftedLocal = originalLocalPos + liftOffset;

            float t = 0f;
            while (t < liftDuration)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / liftDuration);
                transform.localPosition = Vector3.Lerp(startLocal, liftedLocal, p);
                yield return null;
            }

            Vector3 worldStart = transform.position;
            Vector3 matSlot = placementManager != null
                ? placementManager.RequestSlotPosition(MatPlacementManager.SlotRole.BackCover, gameObject)
                : worldStart + new Vector3(0.14f, 0f, 0.02f);

            transform.SetParent(null, true);
            Quaternion targetRot = Quaternion.Euler(90f, 180f, 0f);
            Quaternion startRot = transform.rotation;
            Vector3 startScale = transform.localScale;
            Vector3 topRowScale = (originalParent != null
                ? Vector3.Scale(originalParent.lossyScale, originalLocalScale)
                : startScale) * 0.44f;

            float placeDur = 0.35f;
            t = 0f;
            while (t < placeDur)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / placeDur);
                transform.position = Vector3.Lerp(worldStart, matSlot, p);
                transform.rotation = Quaternion.Slerp(startRot, targetRot, p);
                transform.localScale = Vector3.Lerp(startScale, topRowScale, p);
                yield return null;
            }

            transform.position = matSlot;
            transform.rotation = targetRot;
            transform.localScale = topRowScale;
            state = CoverState.RemovedOnMat;

            interactable = gameObject.GetComponent<Interactable3DObject>();
            if (interactable == null) interactable = gameObject.AddComponent<Interactable3DObject>();
            interactable.SetAllowMove(true);
            interactable.Mode = Interactable3DObject.InteractionMode.Move;
            if (placementManager != null) interactable.ConfigureBounds(placementManager.GetSafeVisibleHalfExtents());

            OnCoverOpened?.Invoke();
        }

        public void SnapBackToClosed()
        {
            if (placementManager != null) placementManager.ReleaseSlot(gameObject);
            if (snapPoint != null) snapPoint.SetPreviewVisible(false);

            transform.SetParent(originalParent, false);
            transform.localPosition = originalLocalPos;
            transform.localRotation = originalLocalRot;
            transform.localScale = originalLocalScale;

            if (interactable != null)
            {
                interactable.enabled = false;
                Destroy(interactable);
            }
            state = CoverState.Closed;
            if (Application.isPlaying)
            {
                CrazyRepair.Managers.RepairAudioManager.EnsureInstance().PlaySnapClick();
                CrazyRepair.Managers.HapticFeedbackManager.EnsureInstance().PlaySnap();
            }
            OnCoverReinstalled?.Invoke();
        }
    }
}
