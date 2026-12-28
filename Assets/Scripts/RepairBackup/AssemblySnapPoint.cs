using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrazyRepair.RepairBackup
{
    /// <summary>
    /// Marks the target reassembly socket on a gadget for a RemovableComponent or GadgetCoverController.
    /// Renders a semi-transparent 3D ghost preview of the component at its exact original local transform
    /// and validates both position distance and rotation alignment tolerance.
    /// </summary>
    public class AssemblySnapPoint : MonoBehaviour
    {
        public enum GhostFeedback
        {
            Neutral,
            ValidGreen,
            MisalignedAmber,
            WrongOrderRed
        }

        [SerializeField] private string partId;
        [SerializeField] private int requiredOrder;
        [SerializeField] private float snapDistance = 0.12f;
        [SerializeField] private float maxVerticalOffset = 0.15f;
        [SerializeField] private float rotationToleranceDegrees = 45f;

        private LineRenderer previewRing;
        private GameObject ghostRoot;
        private readonly List<MeshRenderer> ghostRenderers = new List<MeshRenderer>();
        private Material ghostMat;

        private static readonly Color NeutralColor = new Color(0.25f, 0.85f, 1.0f, 0.28f);
        private static readonly Color ValidColor = new Color(0.20f, 0.98f, 0.45f, 0.42f);
        private static readonly Color AmberColor = new Color(1.00f, 0.72f, 0.15f, 0.38f);
        private static readonly Color RedColor = new Color(1.00f, 0.22f, 0.22f, 0.40f);
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public string PartId => partId;
        public int RequiredOrder => requiredOrder;
        public float SnapDistance => snapDistance;
        public float RotationToleranceDegrees => rotationToleranceDegrees;
        public bool HasGhostMesh => ghostRoot != null;

        public void Configure(string id, int order, float distance = 0.12f, float rotToleranceDeg = 45f)
        {
            partId = id;
            requiredOrder = order;
            snapDistance = distance;
            rotationToleranceDegrees = rotToleranceDeg;
        }

        private void Awake()
        {
            CreatePreviewRing();
            SetPreviewVisible(false);
        }

        public void CreateGhostFromSource(Transform sourceAssembly)
        {
            if (ghostRoot != null || sourceAssembly == null) return;

            ghostRoot = new GameObject("GhostPreview_" + partId);
            ghostRoot.transform.SetParent(transform, false);
            ghostRoot.transform.localPosition = Vector3.zero;
            ghostRoot.transform.localRotation = Quaternion.identity;
            ghostRoot.transform.localScale = Vector3.one;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            ghostMat = new Material(urpLit);
            ghostMat.SetFloat("_Surface", 1f);
            ghostMat.SetFloat("_Blend", 0f);
            ghostMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            ghostMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            ghostMat.SetFloat("_ZWrite", 0f);
            ghostMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            ghostMat.renderQueue = (int)RenderQueue.Transparent;
            ghostMat.SetColor(BaseColorId, NeutralColor);

            MeshFilter[] filters = sourceAssembly.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter srcMf = filters[i];
                if (srcMf.sharedMesh == null) continue;

                GameObject clone = new GameObject(srcMf.name + "_Ghost");
                clone.transform.SetParent(ghostRoot.transform, false);
                Matrix4x4 rel = sourceAssembly.worldToLocalMatrix * srcMf.transform.localToWorldMatrix;
                clone.transform.localPosition = rel.MultiplyPoint3x4(Vector3.zero);
                clone.transform.localRotation = rel.rotation;
                clone.transform.localScale = srcMf.transform.localScale;

                MeshFilter mf = clone.AddComponent<MeshFilter>();
                mf.sharedMesh = srcMf.sharedMesh;
                MeshRenderer mr = clone.AddComponent<MeshRenderer>();
                mr.sharedMaterial = ghostMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                ghostRenderers.Add(mr);
            }

            ghostRoot.SetActive(false);
        }

        public bool IsWithinTolerance(Transform candidate, out bool posOk, out bool rotOk)
        {
            if (candidate == null)
            {
                posOk = false;
                rotOk = false;
                return false;
            }
            float xzDist = Vector2.Distance(
                new Vector2(candidate.position.x, candidate.position.z),
                new Vector2(transform.position.x, transform.position.z));
            float dy = Mathf.Abs(candidate.position.y - transform.position.y);
            float angle = Quaternion.Angle(candidate.rotation, transform.rotation);
            posOk = xzDist <= snapDistance && dy <= maxVerticalOffset;
            rotOk = angle <= rotationToleranceDegrees;
            return posOk && rotOk;
        }

        public void SetPreviewVisible(bool visible, GhostFeedback feedback = GhostFeedback.Neutral)
        {
            if (previewRing != null)
                previewRing.enabled = visible;
            if (ghostRoot != null)
                ghostRoot.SetActive(visible);

            if (visible && ghostMat != null)
            {
                Color c = NeutralColor;
                switch (feedback)
                {
                    case GhostFeedback.ValidGreen: c = ValidColor; break;
                    case GhostFeedback.MisalignedAmber: c = AmberColor; break;
                    case GhostFeedback.WrongOrderRed: c = RedColor; break;
                }
                ghostMat.SetColor(BaseColorId, c);
            }
        }

        private void CreatePreviewRing()
        {
            GameObject ringGo = new GameObject("SnapPreviewRing");
            ringGo.transform.SetParent(transform, false);
            previewRing = ringGo.AddComponent<LineRenderer>();
            previewRing.useWorldSpace = false;
            previewRing.loop = true;
            previewRing.widthMultiplier = 0.0022f;
            previewRing.positionCount = 24;
            previewRing.shadowCastingMode = ShadowCastingMode.Off;
            previewRing.receiveShadows = false;

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (unlit != null)
            {
                Material m = new Material(unlit);
                m.color = new Color(0.25f, 0.95f, 0.55f, 0.85f);
                previewRing.sharedMaterial = m;
            }

            float r = 0.018f;
            for (int i = 0; i < 24; i++)
            {
                float a = (i / 24f) * Mathf.PI * 2f;
                previewRing.SetPosition(i, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
            }
        }
    }
}
