using System.Collections;
using TMPro;
using UnityEngine;

namespace CrazyRepair.UI
{
    /// <summary>
    /// Reusable component applying 3D cartoon typography (two-tone per-line face gradient,
    /// shared preset material with outline/extrusion/bevel/gloss/shadow, and optional pop animation)
    /// to live editable TextMeshPro headings and reward text.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TMP_Text))]
    public class CartoonText3DEffect : MonoBehaviour
    {
        public enum ThemePreset
        {
            White,
            Yellow,
            Green,
            Orange,
            Custom
        }

        [Header("Theme & Material")]
        [SerializeField] private ThemePreset theme = ThemePreset.White;
        [SerializeField] private Material sharedPresetMaterial;

        [Header("Two-Tone Face Gradient")]
        [SerializeField] private bool applyPerLineGradient = true;
        [SerializeField] private Color topColor = new Color(1.00f, 1.00f, 1.00f, 1f);
        [SerializeField] private Color bottomColor = new Color(0.88f, 0.93f, 1.00f, 1f);

        [Header("Pop Animation")]
        [SerializeField] private float popScale = 1.15f;
        [SerializeField] private float popDuration = 0.28f;

        private TMP_Text targetText;
        private Vector3 baseScale = Vector3.one;
        private bool baseScaleCaptured;
        private Coroutine popCoroutine;

        private void Awake()
        {
            CacheReferences();
            ApplyPresetColors();
            ApplyMaterialAndRefresh();
        }

        private void OnEnable()
        {
            CacheReferences();
            if (targetText != null)
            {
                targetText.OnPreRenderText -= HandlePreRenderText;
                targetText.OnPreRenderText += HandlePreRenderText;
                targetText.extraPadding = true;
            }
            ApplyPresetColors();
            ApplyMaterialAndRefresh();
        }

        private void OnDisable()
        {
            if (targetText != null)
            {
                targetText.OnPreRenderText -= HandlePreRenderText;
            }
        }

        private void OnValidate()
        {
            CacheReferences();
            ApplyPresetColors();
#if UNITY_EDITOR
            if (theme != ThemePreset.Custom)
            {
                string expectedPath = "Assets/Materials/Text/CrazyRepair_3D_" + theme + ".mat";
                Material autoMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(expectedPath);
                if (autoMat != null && (sharedPresetMaterial == null || sharedPresetMaterial.name.StartsWith("CrazyRepair_3D_")))
                {
                    sharedPresetMaterial = autoMat;
                }
            }
#endif
            ApplyMaterialAndRefresh();
        }

        public void Configure(ThemePreset newTheme, Material presetMat)
        {
            theme = newTheme;
            sharedPresetMaterial = presetMat;
            CacheReferences();
            ApplyPresetColors();
            ApplyMaterialAndRefresh();
        }

        public void SetTextAndPunch(string textValue)
        {
            CacheReferences();
            if (targetText != null)
            {
                targetText.text = textValue;
                targetText.ForceMeshUpdate();
            }
            PlayPopPunch();
        }

        public void PlayPopPunch()
        {
            if (!Application.isPlaying || !gameObject.activeInHierarchy) return;
            if (!baseScaleCaptured)
            {
                baseScale = transform.localScale;
                baseScaleCaptured = true;
            }
            if (popCoroutine != null) StopCoroutine(popCoroutine);
            popCoroutine = StartCoroutine(PopRoutine());
        }

        private void CacheReferences()
        {
            if (targetText == null) targetText = GetComponent<TMP_Text>();
            if (!baseScaleCaptured)
            {
                baseScale = transform.localScale;
                baseScaleCaptured = true;
            }
        }

        private void ApplyPresetColors()
        {
            switch (theme)
            {
                case ThemePreset.Yellow:
                    topColor = new Color(1.00f, 0.96f, 0.36f, 1f);
                    bottomColor = new Color(1.00f, 0.62f, 0.04f, 1f);
                    break;
                case ThemePreset.Green:
                    topColor = new Color(0.58f, 1.00f, 0.42f, 1f);
                    bottomColor = new Color(0.06f, 0.78f, 0.18f, 1f);
                    break;
                case ThemePreset.Orange:
                    topColor = new Color(1.00f, 0.82f, 0.24f, 1f);
                    bottomColor = new Color(0.96f, 0.35f, 0.03f, 1f);
                    break;
                case ThemePreset.White:
                    topColor = new Color(1.00f, 1.00f, 1.00f, 1f);
                    bottomColor = new Color(0.92f, 0.95f, 1.00f, 1f);
                    break;
            }
        }

        private void ApplyMaterialAndRefresh()
        {
            if (targetText == null) return;
            targetText.color = Color.white;
            targetText.extraPadding = true;
            if (sharedPresetMaterial != null)
            {
#if UNITY_EDITOR
                if (targetText.font == null || targetText.font.atlasTexture != sharedPresetMaterial.mainTexture)
                {
                    TMP_FontAsset lilita = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/LilitaOne SDF.asset");
                    if (lilita != null && lilita.atlasTexture == sharedPresetMaterial.mainTexture)
                        targetText.font = lilita;
                }
#endif
                if (targetText.font != null && targetText.font.atlasTexture == sharedPresetMaterial.mainTexture)
                    targetText.fontSharedMaterial = sharedPresetMaterial;
            }
            targetText.SetVerticesDirty();
        }

        private void HandlePreRenderText(TMP_TextInfo info)
        {
            if (!applyPerLineGradient || info == null || info.characterCount == 0) return;

            for (int i = 0; i < info.characterCount; i++)
            {
                TMP_CharacterInfo charInfo = info.characterInfo[i];
                if (!charInfo.isVisible) continue;

                int matIndex = charInfo.materialReferenceIndex;
                int vIndex = charInfo.vertexIndex;
                if (matIndex < 0 || matIndex >= info.meshInfo.Length) continue;

                Vector3[] verts = info.meshInfo[matIndex].vertices;
                Color32[] colors = info.meshInfo[matIndex].colors32;
                if (verts == null || colors == null || vIndex + 3 >= colors.Length) continue;

                int lineIdx = charInfo.lineNumber;
                float minY = charInfo.bottomLeft.y;
                float maxY = charInfo.topRight.y;
                if (lineIdx >= 0 && lineIdx < info.lineCount)
                {
                    TMP_LineInfo line = info.lineInfo[lineIdx];
                    float lineSpan = line.ascender - line.descender;
                    if (lineSpan > 0.01f)
                    {
                        minY = line.descender + lineSpan * 0.14f;
                        maxY = line.ascender - lineSpan * 0.08f;
                    }
                }

                float denom = Mathf.Max(0.01f, maxY - minY);
                float tBot = Mathf.Clamp01((verts[vIndex].y - minY) / denom);
                float tTop = Mathf.Clamp01((verts[vIndex + 1].y - minY) / denom);

                // Smooth S-curve separation so top & bottom tones read richly
                tBot = Mathf.SmoothStep(0f, 1f, tBot);
                tTop = Mathf.SmoothStep(0f, 1f, tTop);

                Color cBot = Color.Lerp(bottomColor, topColor, tBot);
                Color cTop = Color.Lerp(bottomColor, topColor, tTop);

                byte alpha0 = colors[vIndex].a;
                byte alpha1 = colors[vIndex + 1].a;
                byte alpha2 = colors[vIndex + 2].a;
                byte alpha3 = colors[vIndex + 3].a;

                Color32 bot32 = cBot;
                Color32 top32 = cTop;

                colors[vIndex] = new Color32(bot32.r, bot32.g, bot32.b, alpha0);
                colors[vIndex + 1] = new Color32(top32.r, top32.g, top32.b, alpha1);
                colors[vIndex + 2] = new Color32(top32.r, top32.g, top32.b, alpha2);
                colors[vIndex + 3] = new Color32(bot32.r, bot32.g, bot32.b, alpha3);
            }
        }

        private IEnumerator PopRoutine()
        {
            float half = Mathf.Max(0.04f, popDuration * 0.5f);
            float t = 0f;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / half);
                transform.localScale = Vector3.LerpUnclamped(baseScale, baseScale * popScale, Mathf.SmoothStep(0f, 1f, u));
                yield return null;
            }
            t = 0f;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / half);
                transform.localScale = Vector3.LerpUnclamped(baseScale * popScale, baseScale, Mathf.SmoothStep(0f, 1f, u));
                yield return null;
            }
            transform.localScale = baseScale;
            popCoroutine = null;
        }
    }
}
