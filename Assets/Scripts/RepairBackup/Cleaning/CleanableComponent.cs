using System;
using UnityEngine;

namespace CrazyRepair.RepairBackup.Cleaning
{
    /// <summary>
    /// Reusable cleanable 3D surface component.
    /// Binds a CrazyRepair/URP_DirtMaskLit runtime material, DirtMaskRenderer, and CleaningSurfaceDetector
    /// onto a target MeshRenderer (e.g. Brick Game Front_Casing_Shell) to support progressive sponge cleaning.
    /// </summary>
    public class CleanableComponent : MonoBehaviour
    {
        [SerializeField] private string componentDisplayName = "Front Casing";
        [SerializeField] [Range(0.45f, 0.99f)] private float completionThreshold = 0.68f;
        [SerializeField] private Color cleanBaseColor = new Color(0.981f, 0.769f, 0.050f, 1f);
        [SerializeField] private Texture2D cleanTexture;
        [SerializeField] private float cleanSmoothness = 0.62f;
        [SerializeField] private float dirtySmoothness = 0.28f;
        [SerializeField] private float metallicValue = 0.0f;

        private MeshRenderer targetRenderer;
        private DirtMaskRenderer maskRenderer;
        private CleaningSurfaceDetector surfaceDetector;
        private Material runtimeDirtMaterial;
        private readonly System.Collections.Generic.List<CleanableComponent> linkedCleanables = new System.Collections.Generic.List<CleanableComponent>();
        private bool isCleanComplete;
        private int lastReportedPercent = -1;

        public string ComponentDisplayName => componentDisplayName;
        public bool IsCleanComplete => isCleanComplete;
        public int CleanedPercent => isCleanComplete ? 100 : (maskRenderer != null ? maskRenderer.CleanedPercent : 0);
        public DirtMaskRenderer MaskRenderer => maskRenderer;

        public event Action<int> OnProgressChanged;
        public event Action<CleanableComponent> OnCleaningCompleted;

        public void Initialize(
            string displayName = "Front Casing",
            Color? cleanColor = null,
            Texture2D cleanTex = null,
            float? dirtySmooth = null,
            float? cleanSmooth = null,
            float? metallic = null)
        {
            componentDisplayName = displayName;
            if (cleanColor.HasValue) cleanBaseColor = cleanColor.Value;
            if (cleanTex != null) cleanTexture = cleanTex;
            if (dirtySmooth.HasValue) dirtySmoothness = dirtySmooth.Value;
            if (cleanSmooth.HasValue) cleanSmoothness = cleanSmooth.Value;
            if (metallic.HasValue) metallicValue = metallic.Value;

            targetRenderer = GetComponent<MeshRenderer>();
            MeshFilter mf = GetComponent<MeshFilter>();
            if (targetRenderer == null || mf == null || mf.sharedMesh == null) return;

            maskRenderer = gameObject.GetComponent<DirtMaskRenderer>();
            if (maskRenderer == null) maskRenderer = gameObject.AddComponent<DirtMaskRenderer>();
            maskRenderer.Initialize(256);

            surfaceDetector = gameObject.GetComponent<CleaningSurfaceDetector>();
            if (surfaceDetector == null) surfaceDetector = gameObject.AddComponent<CleaningSurfaceDetector>();
            surfaceDetector.Initialize(mf.sharedMesh);

            SetupDirtMaskMaterial();
            lastReportedPercent = 0;
            isCleanComplete = false;
        }

        private void SetupDirtMaskMaterial()
        {
            Shader dirtLit = Shader.Find("CrazyRepair/URP_DirtMaskLit") ??
                             Resources.Load<Material>("Shaders/DirtMaskLit_Template")?.shader;
            if (dirtLit == null)
            {
                Debug.LogWarning("[CleanableComponent] Shader 'CrazyRepair/URP_DirtMaskLit' not found.");
                return;
            }

            Material origMat = targetRenderer.sharedMaterial;
            Texture dirtyTex = origMat != null && origMat.HasProperty("_BaseMap") ? origMat.GetTexture("_BaseMap") : null;
            Color dirtyCol = origMat != null && origMat.HasProperty("_BaseColor") ? origMat.GetColor("_BaseColor") : Color.white;

            runtimeDirtMaterial = new Material(dirtLit);
            runtimeDirtMaterial.name = gameObject.name + "_DirtMaskRuntime";
            runtimeDirtMaterial.SetColor("_CleanColor", cleanBaseColor);
            runtimeDirtMaterial.SetTexture("_CleanMap", cleanTexture != null ? cleanTexture : Texture2D.whiteTexture);
            runtimeDirtMaterial.SetFloat("_CleanSmoothness", cleanSmoothness);
            runtimeDirtMaterial.SetTexture("_DirtyMap", dirtyTex != null ? dirtyTex : Texture2D.whiteTexture);
            runtimeDirtMaterial.SetColor("_DirtyColor", dirtyCol);
            runtimeDirtMaterial.SetFloat("_DirtySmoothness", dirtySmoothness);
            runtimeDirtMaterial.SetFloat("_Metallic", metallicValue);
            runtimeDirtMaterial.SetTexture("_DirtMask", maskRenderer.MaskTexture);

            targetRenderer.sharedMaterial = runtimeDirtMaterial;
        }

        public void AddLinkedCleanable(CleanableComponent linked)
        {
            if (linked != null && linked != this && !linkedCleanables.Contains(linked))
                linkedCleanables.Add(linked);
        }

        public bool TryScrubAlongRay(Ray ray, float maxDistance, float brushRadius, float brushStrength, out Vector3 hitPoint, out Vector3 hitNormal)
        {
            hitPoint = Vector3.zero;
            hitNormal = Vector3.up;

            bool anyHit = false;
            for (int i = 0; i < linkedCleanables.Count; i++)
            {
                if (linkedCleanables[i] != null &&
                    linkedCleanables[i].TryScrubAlongRay(ray, maxDistance, brushRadius, brushStrength, out Vector3 lHit, out Vector3 lNorm))
                {
                    hitPoint = lHit;
                    hitNormal = lNorm;
                    anyHit = true;
                }
            }

            if (isCleanComplete || surfaceDetector == null || maskRenderer == null)
                return anyHit;

            if (!surfaceDetector.RaycastSurfaceUV(ray, maxDistance, out Vector2 uv, out hitPoint, out hitNormal))
                return anyHit;

            maskRenderer.StampBrushAtUV(uv, brushRadius, brushStrength);
            RefreshProgress();
            return true;
        }

        public void StampDirectUVForTest(Vector2 uv, float radius = 0.085f, float strength = 0.65f)
        {
            if (maskRenderer == null || isCleanComplete) return;
            maskRenderer.StampBrushAtUV(uv, radius, strength);
            maskRenderer.EvaluateCleanedFraction();
            RefreshProgress();
        }

        private void RefreshProgress()
        {
            if (maskRenderer == null) return;

            float norm = maskRenderer.CleanedNormalized;
            if (!isCleanComplete && norm >= completionThreshold)
            {
                isCleanComplete = true;
                maskRenderer.FillClean();
                if (lastReportedPercent != 100)
                {
                    lastReportedPercent = 100;
                    OnProgressChanged?.Invoke(100);
                }
                OnCleaningCompleted?.Invoke(this);
                return;
            }

            int pct = Mathf.Clamp(Mathf.RoundToInt((norm / completionThreshold) * 100f), 0, 99);
            if (pct != lastReportedPercent)
            {
                lastReportedPercent = pct;
                OnProgressChanged?.Invoke(pct);
            }
        }

        private void OnDestroy()
        {
            if (runtimeDirtMaterial != null)
            {
                DestroyImmediate(runtimeDirtMaterial);
                runtimeDirtMaterial = null;
            }
        }
    }
}
