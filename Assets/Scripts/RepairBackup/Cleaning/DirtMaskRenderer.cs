using UnityEngine;

namespace CrazyRepair.RepairBackup.Cleaning
{
    /// <summary>
    /// GPU RenderTexture dirt-mask manager.
    /// White (1.0) = dirty, Black (0.0) = clean.
    /// Stamps soft circular brushes via CrazyRepair/DirtMaskBrush with zero per-frame allocations,
    /// and downsamples to 32x32 for fast mobile cleaning-percentage calculation.
    /// </summary>
    public class DirtMaskRenderer : MonoBehaviour
    {
        [SerializeField] private int maskResolution = 256;
        [SerializeField] private float progressSampleInterval = 0.06f;

        private RenderTexture maskRT;
        private RenderTexture scratchRT;
        private RenderTexture evalRT;
        private Texture2D evalTex;
        private Material brushMat;

        private float lastSampleTime = -10f;
        private float cleanedNormalized;
        private bool dirtyEvalPending;

        private static readonly int BrushUvId = Shader.PropertyToID("_BrushUV");
        private static readonly int BrushRadiusId = Shader.PropertyToID("_BrushRadius");
        private static readonly int BrushStrengthId = Shader.PropertyToID("_BrushStrength");

        public RenderTexture MaskTexture => maskRT;
        public float CleanedNormalized => cleanedNormalized;
        public int CleanedPercent => Mathf.Clamp(Mathf.RoundToInt(cleanedNormalized * 100f), 0, 100);

        public void Initialize(int resolution = 256)
        {
            maskResolution = Mathf.Clamp(resolution, 64, 512);
            ReleaseResources();

            maskRT = new RenderTexture(maskResolution, maskResolution, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            maskRT.wrapMode = TextureWrapMode.Clamp;
            maskRT.filterMode = FilterMode.Bilinear;
            maskRT.Create();

            scratchRT = new RenderTexture(maskResolution, maskResolution, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            scratchRT.wrapMode = TextureWrapMode.Clamp;
            scratchRT.filterMode = FilterMode.Bilinear;
            scratchRT.Create();

            evalRT = new RenderTexture(32, 32, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            evalRT.Create();
            evalTex = new Texture2D(32, 32, TextureFormat.RGBA32, false, true);

            Shader brushShader = Shader.Find("CrazyRepair/DirtMaskBrush") ??
                                 Resources.Load<Material>("Shaders/DirtMaskBrush_Template")?.shader;
            if (brushShader != null)
                brushMat = new Material(brushShader);

            ResetToDirty();
        }

        public void ResetToDirty()
        {
            FillMask(Color.white);
            cleanedNormalized = 0f;
            dirtyEvalPending = false;
        }

        public void FillClean()
        {
            FillMask(Color.black);
            cleanedNormalized = 1f;
            dirtyEvalPending = false;
        }

        private void FillMask(Color c)
        {
            if (maskRT == null) return;
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = maskRT;
            GL.Clear(false, true, c);
            RenderTexture.active = prev;
        }

        public void StampBrushAtUV(Vector2 uv, float radius = 0.085f, float strength = 0.55f)
        {
            if (maskRT == null || scratchRT == null || brushMat == null) return;

            brushMat.SetVector(BrushUvId, new Vector4(uv.x, uv.y, 0f, 0f));
            brushMat.SetFloat(BrushRadiusId, Mathf.Clamp(radius, 0.005f, 0.5f));
            brushMat.SetFloat(BrushStrengthId, Mathf.Clamp01(strength));

            Graphics.Blit(maskRT, scratchRT, brushMat);
            Graphics.Blit(scratchRT, maskRT);

            dirtyEvalPending = true;
            if (Time.unscaledTime - lastSampleTime >= progressSampleInterval)
                EvaluateCleanedFraction();
        }

        public float EvaluateCleanedFraction()
        {
            if (maskRT == null || evalRT == null || evalTex == null) return cleanedNormalized;

            lastSampleTime = Time.unscaledTime;
            dirtyEvalPending = false;

            Graphics.Blit(maskRT, evalRT);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = evalRT;
            evalTex.ReadPixels(new Rect(0, 0, 32, 32), 0, 0, false);
            evalTex.Apply(false, false);
            RenderTexture.active = prev;

            Color32[] pixels = evalTex.GetPixels32();
            double sumClean = 0.0;
            for (int i = 0; i < pixels.Length; i++)
            {
                // White (255) = dirty (0 clean), Black (0) = clean (1 clean)
                sumClean += 1.0 - (pixels[i].r / 255.0);
            }

            cleanedNormalized = Mathf.Clamp01((float)(sumClean / pixels.Length));
            return cleanedNormalized;
        }

        private void LateUpdate()
        {
            if (dirtyEvalPending && Time.unscaledTime - lastSampleTime >= progressSampleInterval)
                EvaluateCleanedFraction();
        }

        private void OnDestroy()
        {
            ReleaseResources();
        }

        private void ReleaseResources()
        {
            if (maskRT != null) { maskRT.Release(); DestroyImmediate(maskRT); maskRT = null; }
            if (scratchRT != null) { scratchRT.Release(); DestroyImmediate(scratchRT); scratchRT = null; }
            if (evalRT != null) { evalRT.Release(); DestroyImmediate(evalRT); evalRT = null; }
            if (evalTex != null) { DestroyImmediate(evalTex); evalTex = null; }
            if (brushMat != null) { DestroyImmediate(brushMat); brushMat = null; }
        }
    }
}
