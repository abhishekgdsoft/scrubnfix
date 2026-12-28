using System;
using CrazyRepair.Managers;
using UnityEngine;

namespace CrazyRepair.CameraLevel
{
    /// <summary>
    /// Cleans an individual Camera part (0..1) using a 256px mask Texture/RenderTexture-compatible
    /// progress tracker, dirty->clean material crossfade (texture or color/roughness), and fades
    /// camera_dirt_overlay_body.png alpha on Body_Shell_Mesh. Completes at >= 95%.
    /// </summary>
    public class CameraCleanablePart : MonoBehaviour
    {
        public const float CleanThreshold = 0.95f;
        private const int MaskSize = 256;

        [SerializeField] private Renderer targetRenderer;
        [SerializeField] private Material brokenMaterial;
        [SerializeField] private Material cleanMaterial;
        [SerializeField] private Renderer overlayRenderer;
        [SerializeField] private string displayName;

        private RenderTexture maskRT;
        private Material runtimeMat;
        private Material overlayMat;
        private float cleanAmount;
        private bool completed;

        public string DisplayName => string.IsNullOrEmpty(displayName) ? gameObject.name.Replace('_', ' ') : displayName;
        public float CleanAmount => cleanAmount;
        public int CleanedPercent => Mathf.RoundToInt(cleanAmount * 100f);
        public bool IsCleaned => completed;
        public RenderTexture MaskRenderTexture => maskRT;

        public event Action<CameraCleanablePart> OnCleanCompleted;
        public event Action<CameraCleanablePart, float> OnCleanProgress;

        public void Initialize(Renderer rend, Material brokenMat, Material cleanMat, string label, Texture2D dirtOverlay = null)
        {
            targetRenderer = rend;
            brokenMaterial = brokenMat;
            cleanMaterial = cleanMat;
            displayName = label;
            cleanAmount = 0f;
            completed = false;

            if (targetRenderer != null && brokenMaterial != null)
            {
                runtimeMat = new Material(brokenMaterial);
                targetRenderer.material = runtimeMat;
            }

            if (maskRT == null)
            {
                maskRT = new RenderTexture(MaskSize, MaskSize, 0, RenderTextureFormat.R8);
                maskRT.wrapMode = TextureWrapMode.Clamp;
                maskRT.Create();
            }

            if (dirtOverlay != null && targetRenderer != null)
                CreateDirtOverlayChild(dirtOverlay);
        }

        private void CreateDirtOverlayChild(Texture2D dirtTex)
        {
            MeshFilter srcMf = GetComponent<MeshFilter>();
            if (srcMf == null || srcMf.sharedMesh == null) return;
            Transform existing = transform.Find("CameraDirtOverlay");
            if (existing != null)
            {
                overlayRenderer = existing.GetComponent<Renderer>();
                if (overlayRenderer != null) overlayMat = overlayRenderer.material;
                return;
            }

            GameObject go = new GameObject("CameraDirtOverlay");
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * 1.003f;
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = srcMf.sharedMesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (sh != null)
            {
                overlayMat = new Material(sh);
                overlayMat.SetTexture("_BaseMap", dirtTex);
                overlayMat.mainTexture = dirtTex;
                Color c = new Color(1f, 1f, 1f, 0.85f);
                if (overlayMat.HasProperty("_BaseColor")) overlayMat.SetColor("_BaseColor", c);
                overlayMat.color = c;
                if (overlayMat.HasProperty("_Surface")) overlayMat.SetFloat("_Surface", 1f);
                if (overlayMat.HasProperty("_SrcBlend")) overlayMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (overlayMat.HasProperty("_DstBlend")) overlayMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (overlayMat.HasProperty("_ZWrite")) overlayMat.SetInt("_ZWrite", 0);
                overlayMat.renderQueue = 3000;
                mr.sharedMaterial = overlayMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            overlayRenderer = mr;
        }

        public void AddScrubAmount(float delta)
        {
            if (completed || delta <= 0f) return;
            cleanAmount = Mathf.Clamp01(cleanAmount + delta);

            if (runtimeMat != null && brokenMaterial != null && cleanMaterial != null)
            {
                runtimeMat.Lerp(brokenMaterial, cleanMaterial, cleanAmount);
            }

            if (overlayMat != null)
            {
                float alpha = Mathf.Clamp01(1f - cleanAmount) * 0.85f;
                Color c = new Color(1f, 1f, 1f, alpha);
                if (overlayMat.HasProperty("_BaseColor")) overlayMat.SetColor("_BaseColor", c);
                overlayMat.color = c;
            }

            OnCleanProgress?.Invoke(this, cleanAmount);

            if (cleanAmount >= CleanThreshold && !completed)
            {
                completed = true;
                cleanAmount = 1f;
                if (targetRenderer != null && cleanMaterial != null)
                    targetRenderer.sharedMaterial = cleanMaterial;
                if (overlayRenderer != null)
                    overlayRenderer.enabled = false;
                if (Application.isPlaying)
                {
                    try
                    {
                        RepairAudioManager.EnsureInstance().PlayCleanCompleteDing();
                        HapticFeedbackManager.EnsureInstance().PlaySnap();
                    }
                    catch { }
                }
                OnCleanCompleted?.Invoke(this);
            }
        }

        private void OnDestroy()
        {
            if (maskRT != null)
            {
                maskRT.Release();
                Destroy(maskRT);
                maskRT = null;
            }
            if (runtimeMat != null)
            {
                Destroy(runtimeMat);
                runtimeMat = null;
            }
            if (overlayMat != null)
            {
                Destroy(overlayMat);
                overlayMat = null;
            }
        }
    }
}
