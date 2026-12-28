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
    /// Reusable removable internal component (Motherboard, LCD, Button Panel, Battery, etc.).
    /// Supports tap/drag detachment to an empty repair mat slot, free inspection/movement,
    /// and ordered reassembly snapping with shake feedback on wrong order.
    /// </summary>
    public class RemovableComponent : MonoBehaviour
    {
        public enum ComponentState
        {
            Installed,
            UnlockedForRemoval,
            Detaching,
            RemovedOnMat,
            Reassembled
        }

        [SerializeField] private string componentName = "Component";
        [SerializeField] private int assemblyOrder = 1;
        [SerializeField] private MatPlacementManager.SlotRole preferredSlot = MatPlacementManager.SlotRole.Motherboard;
        [SerializeField] private Vector3 detachOffset = new Vector3(0f, 0f, -0.04f);

        private Transform originalParent;
        private Vector3 originalLocalPos;
        private Quaternion originalLocalRot;
        private Vector3 originalLocalScale;

        private ComponentState state = ComponentState.Installed;
        private MatPlacementManager placementManager;
        private AssemblySnapPoint snapPoint;
        private Interactable3DObject interactable;
        private Func<int, bool> canReassembleOrderCheck;

        public string ComponentName => componentName;
        public int AssemblyOrder => assemblyOrder;
        public MatPlacementManager.SlotRole PreferredSlot => preferredSlot;
        public ComponentState State => state;

        public event Action<RemovableComponent> OnDetached;
        public event Action<RemovableComponent> OnReassembled;
        public event Action<RemovableComponent, string> OnWrongOrder;

        public void Configure(
            string displayName,
            int order,
            MatPlacementManager.SlotRole slotRole,
            MatPlacementManager matMgr,
            AssemblySnapPoint snap,
            Func<int, bool> orderCheck)
        {
            componentName = displayName;
            assemblyOrder = order;
            preferredSlot = slotRole;
            placementManager = matMgr;
            snapPoint = snap;
            canReassembleOrderCheck = orderCheck;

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

        public void UnlockForRemoval()
        {
            if (state == ComponentState.Installed)
                state = ComponentState.UnlockedForRemoval;
        }

        public void EnableExplodedInspection(Vector2 workspaceHalfExtents)
        {
            state = ComponentState.RemovedOnMat;
            interactable = gameObject.GetComponent<Interactable3DObject>();
            if (interactable == null) interactable = gameObject.AddComponent<Interactable3DObject>();
            interactable.Mode = Interactable3DObject.InteractionMode.Move;
            interactable.ConfigureBounds(workspaceHalfExtents);
            SetReassemblyMode(true);
        }

        public void SetReassemblyMode(bool active)
        {
            if (state != ComponentState.RemovedOnMat) return;
            bool orderOk = canReassembleOrderCheck == null || canReassembleOrderCheck(assemblyOrder);

            if (interactable != null)
            {
                // Preserve clean upright mat orientation from Cleaning; rotate to snap rotation only on snap arrival.
                interactable.enabled = true;
                interactable.SetAllowMove(true);
                interactable.Mode = Interactable3DObject.InteractionMode.Move;
                interactable.SyncFromCurrentTransform();
                interactable.ConfigureSnap(
                    snapPoint != null ? snapPoint.transform : null,
                    active && orderOk,
                    0.12f,
                    $"Install earlier components before {componentName}!");
                interactable.OnSnappedEvent.RemoveListener(HandleSnapArrived);
                interactable.OnSnappedEvent.AddListener(HandleSnapArrived);
                interactable.OnInvalidPlacementEvent.RemoveListener(HandleInvalidPlacement);
                interactable.OnInvalidPlacementEvent.AddListener(HandleInvalidPlacement);
            }
            if (snapPoint != null)
                snapPoint.SetPreviewVisible(active && orderOk, orderOk ? AssemblySnapPoint.GhostFeedback.Neutral : AssemblySnapPoint.GhostFeedback.WrongOrderRed);
        }

        private void HandleSnapArrived()
        {
            TryReassemble();
        }

        private void HandleInvalidPlacement(string reason)
        {
            if (Application.isPlaying) CrazyRepair.Managers.RepairAudioManager.EnsureInstance().PlayWrongOrderBuzz();
            StartCoroutine(RedFlashAndShakeRoutine());
            OnWrongOrder?.Invoke(this, reason);
        }

        private IEnumerator RedFlashAndShakeRoutine()
        {
            MeshRenderer[] mrs = GetComponentsInChildren<MeshRenderer>(true);
            MaterialPropertyBlock pb = new MaterialPropertyBlock();
            int emissiveId = Shader.PropertyToID("_EmissionColor");
            for (int i = 0; i < mrs.Length; i++)
            {
                mrs[i].GetPropertyBlock(pb);
                pb.SetColor(emissiveId, new Color(0.95f, 0.15f, 0.15f, 1f) * 0.65f);
                mrs[i].SetPropertyBlock(pb);
            }

            yield return ShakeFeedbackRoutine();

            for (int i = 0; i < mrs.Length; i++)
            {
                mrs[i].GetPropertyBlock(pb);
                pb.SetColor(emissiveId, Color.black);
                mrs[i].SetPropertyBlock(pb);
            }
        }

        public void DetachToMat()
        {
            if (state != ComponentState.UnlockedForRemoval && state != ComponentState.Installed) return;
            if (Application.isPlaying) CrazyRepair.Managers.RepairAudioManager.EnsureInstance().PlayPartDetach();
            StartCoroutine(DetachRoutine());
        }

        private void Update()
        {
            if (state != ComponentState.UnlockedForRemoval) return;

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
            if (hits == null || hits.Length == 0) return;

            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                RemovableComponent hitComp = hits[i].transform.GetComponentInParent<RemovableComponent>();
                if (hitComp == null || hitComp.State != ComponentState.UnlockedForRemoval)
                    continue;

                if (hitComp == this)
                    DetachToMat();
                break;
            }
        }

        private IEnumerator DetachRoutine()
        {
            state = ComponentState.Detaching;
            Vector3 startLocal = originalLocalPos;
            Vector3 liftedLocal = originalLocalPos + detachOffset;

            float t = 0f;
            float liftDur = 0.30f;
            while (t < liftDur)
            {
                t += Time.unscaledDeltaTime;
                transform.localPosition = Vector3.Lerp(startLocal, liftedLocal, Mathf.Clamp01(t / liftDur));
                yield return null;
            }

            Vector3 worldStart = transform.position;
            Vector3 slotPos = placementManager != null
                ? placementManager.RequestSlotPosition(preferredSlot, gameObject)
                : worldStart + new Vector3(0.12f, 0f, -0.10f);

            transform.SetParent(null, true);
            Quaternion startRot = transform.rotation;
            Quaternion matRot = Quaternion.Euler(90f, 180f, 0f);
            Vector3 startScale = transform.localScale;
            Vector3 topRowScale = (originalParent != null
                ? Vector3.Scale(originalParent.lossyScale, originalLocalScale)
                : startScale) * 0.44f;

            float placeDur = 0.32f;
            t = 0f;
            while (t < placeDur)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / placeDur);
                transform.position = Vector3.Lerp(worldStart, slotPos, p);
                transform.rotation = Quaternion.Slerp(startRot, matRot, p);
                transform.localScale = Vector3.Lerp(startScale, topRowScale, p);
                yield return null;
            }

            transform.position = slotPos;
            transform.rotation = matRot;
            transform.localScale = topRowScale;
            state = ComponentState.RemovedOnMat;

            interactable = gameObject.GetComponent<Interactable3DObject>();
            if (interactable == null) interactable = gameObject.AddComponent<Interactable3DObject>();
            interactable.SetAllowMove(true);
            interactable.Mode = Interactable3DObject.InteractionMode.Move;
            if (placementManager != null) interactable.ConfigureBounds(placementManager.GetSafeVisibleHalfExtents());

            OnDetached?.Invoke(this);
        }

        public bool TryReassemble()
        {
            if (state != ComponentState.RemovedOnMat) return false;
            if (canReassembleOrderCheck != null && !canReassembleOrderCheck(assemblyOrder))
            {
                StartCoroutine(ShakeFeedbackRoutine());
                if (Application.isPlaying) CrazyRepair.Managers.HapticFeedbackManager.EnsureInstance().PlayError();
                OnWrongOrder?.Invoke(this, $"Install earlier components before {componentName}!");
                return false;
            }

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
            state = ComponentState.Reassembled;
            if (Application.isPlaying)
            {
                CrazyRepair.Managers.RepairAudioManager.EnsureInstance().PlaySnapClick();
                CrazyRepair.Managers.HapticFeedbackManager.EnsureInstance().PlaySnap();
            }
            OnReassembled?.Invoke(this);
            return true;
        }

        private IEnumerator ShakeFeedbackRoutine()
        {
            Vector3 basePos = transform.position;
            float t = 0f;
            while (t < 0.24f)
            {
                t += Time.unscaledDeltaTime;
                float offset = Mathf.Sin(t * 55f) * 0.008f;
                transform.position = basePos + new Vector3(offset, 0f, 0f);
                yield return null;
            }
            transform.position = basePos;
        }
    }
}
