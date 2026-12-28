using System.Text;
using CrazyRepair.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace CrazyRepair.Editor
{
    /// <summary>
    /// Generates high-padding Lilita One / Titan One TextMeshPro SDF assets
    /// and shared 3D Cartoon Material Presets (Yellow, Green, Orange, White)
    /// plus crisp clean subtitle materials.
    /// </summary>
    public static class CrazyRepairFontAndTextPresets
    {
        public const string LilitaTtfPath = "Assets/Fonts/LilitaOne-Regular.ttf";
        public const string TitanTtfPath = "Assets/Fonts/TitanOne-Regular.ttf";
        public const string LilitaSdfPath = "Assets/Fonts/LilitaOne SDF.asset";
        public const string TitanSdfPath = "Assets/Fonts/TitanOne SDF.asset";
        public const string SansSdfPath = "Assets/Fonts/CrazyRepairSans SDF.asset";
        public const string BoldFallbackPath = "Assets/Fonts/CrazyRepairBold SDF.asset";

        public const string MatFolder = "Assets/Materials/Text/";
        public const string YellowMatPath = MatFolder + "CrazyRepair_3D_Yellow.mat";
        public const string GreenMatPath = MatFolder + "CrazyRepair_3D_Green.mat";
        public const string OrangeMatPath = MatFolder + "CrazyRepair_3D_Orange.mat";
        public const string WhiteMatPath = MatFolder + "CrazyRepair_3D_White.mat";
        public const string SubDarkMatPath = MatFolder + "CrazyRepair_SubDark_Clean.mat";
        public const string SubLightMatPath = MatFolder + "CrazyRepair_SubLight_Clean.mat";

        private const string CartoonShaderName = "CrazyRepair/TMP Cartoon 3D";
        private const string DistanceFieldShaderName = "TextMeshPro/Distance Field";

        public static void EnsureAll(
            out TMP_FontAsset displayFont,
            out TMP_FontAsset cleanFont,
            out Material yellowMat,
            out Material greenMat,
            out Material orangeMat,
            out Material whiteMat,
            out Material subDarkMat,
            out Material subLightMat)
        {
            EnsureFolder("Assets/Materials", "Text");

            displayFont = EnsureHighPaddingSDFFont(LilitaTtfPath, LilitaSdfPath, "LilitaOne SDF");
            TMP_FontAsset titanFont = EnsureHighPaddingSDFFont(TitanTtfPath, TitanSdfPath, "TitanOne SDF");
            if (displayFont == null) displayFont = titanFont;
            if (displayFont == null) displayFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFallbackPath);

            cleanFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SansSdfPath);
            if (cleanFont == null) cleanFont = displayFont;

            yellowMat = CreateOrUpdateCartoonPreset(
                displayFont,
                YellowMatPath,
                faceDilate: 0.020f,
                outlineWidth: 0.21f,
                outlineColor: new Color(0.14f, 0.05f, 0.01f, 1f),
                extrudeColor: new Color(0.68f, 0.25f, 0.02f, 1f),
                extrudeOffsetY: -0.36f,
                extrudeDilate: 0.04f,
                underlayColor: new Color(0f, 0f, 0f, 0.52f),
                underlayOffsetY: -0.68f,
                glossStrength: 0.58f);

            greenMat = CreateOrUpdateCartoonPreset(
                displayFont,
                GreenMatPath,
                faceDilate: 0.020f,
                outlineWidth: 0.20f,
                outlineColor: new Color(0.03f, 0.14f, 0.04f, 1f),
                extrudeColor: new Color(0.04f, 0.36f, 0.08f, 1f),
                extrudeOffsetY: -0.35f,
                extrudeDilate: 0.04f,
                underlayColor: new Color(0f, 0f, 0f, 0.48f),
                underlayOffsetY: -0.65f,
                glossStrength: 0.55f);

            orangeMat = CreateOrUpdateCartoonPreset(
                displayFont,
                OrangeMatPath,
                faceDilate: 0.015f,
                outlineWidth: 0.20f,
                outlineColor: new Color(0.16f, 0.04f, 0.01f, 1f),
                extrudeColor: new Color(0.55f, 0.14f, 0.02f, 1f),
                extrudeOffsetY: -0.32f,
                extrudeDilate: 0.04f,
                underlayColor: new Color(0f, 0f, 0f, 0.46f),
                underlayOffsetY: -0.62f,
                glossStrength: 0.55f);

            whiteMat = CreateOrUpdateCartoonPreset(
                displayFont,
                WhiteMatPath,
                faceDilate: 0.020f,
                outlineWidth: 0.22f,
                outlineColor: new Color(0.07f, 0.05f, 0.06f, 1f),
                extrudeColor: new Color(0.14f, 0.11f, 0.18f, 1f),
                extrudeOffsetY: -0.30f,
                extrudeDilate: 0.03f,
                underlayColor: new Color(0f, 0f, 0f, 0.44f),
                underlayOffsetY: -0.60f,
                glossStrength: 0.50f);

            subDarkMat = CreateCleanSubtitlePreset(cleanFont, SubDarkMatPath, enableUnderlay: false);
            subLightMat = CreateCleanSubtitlePreset(cleanFont, SubLightMatPath, enableUnderlay: true);

            AssetDatabase.SaveAssets();
        }

        public static void AttachCartoonEffect(TextMeshProUGUI tmp, CartoonText3DEffect.ThemePreset theme, Material sharedMat)
        {
            if (tmp == null) return;
            if (tmp.characterSpacing < 2.0f)
            {
                tmp.characterSpacing = tmp.fontSize >= 32f ? 4.2f : 2.8f;
            }
            CartoonText3DEffect fx = tmp.GetComponent<CartoonText3DEffect>();
            if (fx == null) fx = tmp.gameObject.AddComponent<CartoonText3DEffect>();
            fx.Configure(theme, sharedMat);
            tmp.ForceMeshUpdate(true);
        }

        private static TMP_FontAsset EnsureHighPaddingSDFFont(string ttfPath, string assetPath, string assetName)
        {
            Font ttf = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (ttf == null) return null;

            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null &&
                existing.atlasPadding >= 22 &&
                existing.atlasWidth >= 2048 &&
                existing.characterTable != null &&
                existing.characterTable.Count >= 60)
            {
                return existing;
            }

            if (existing != null)
            {
                AssetDatabase.DeleteAsset(assetPath);
                AssetDatabase.Refresh();
            }

            // 90pt glyphs with 24px SDF padding in a single 2048x2048 texture gives generous headroom
            // for thick outlines, 3D depth extrusion, and soft drop shadows on Page 0 with 1 draw call.
            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                ttf,
                90,
                24,
                GlyphRenderMode.SDFAA,
                2048,
                2048,
                AtlasPopulationMode.Dynamic,
                true);

            if (fontAsset == null) return null;

            fontAsset.name = assetName;
            fontAsset.isMultiAtlasTexturesEnabled = true;

            StringBuilder chars = new StringBuilder();
            for (int c = 32; c <= 126; c++) chars.Append((char)c);
            chars.Append("•—–→…");
            fontAsset.TryAddCharacters(chars.ToString(), out _);

            // Prevent runtime clear of baked glyphs while keeping dynamic fallback enabled
            SerializedObject fontSo = new SerializedObject(fontAsset);
            SerializedProperty clearProp = fontSo.FindProperty("m_ClearDynamicDataOnBuild");
            if (clearProp != null) clearProp.boolValue = false;
            fontSo.ApplyModifiedPropertiesWithoutUndo();

            AssetDatabase.CreateAsset(fontAsset, assetPath);
            if (fontAsset.atlasTexture != null)
            {
                fontAsset.atlasTexture.name = assetName + " Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
            }
            if (fontAsset.material != null)
            {
                fontAsset.material.name = assetName + " Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            return fontAsset;
        }

        private static Material CreateOrUpdateCartoonPreset(
            TMP_FontAsset font,
            string matPath,
            float faceDilate,
            float outlineWidth,
            Color outlineColor,
            Color extrudeColor,
            float extrudeOffsetY,
            float extrudeDilate,
            Color underlayColor,
            float underlayOffsetY,
            float glossStrength)
        {
            if (font == null || font.material == null) return null;

            Shader shader = Shader.Find(CartoonShaderName);
            if (shader == null)
            {
                Debug.LogWarning("[CrazyRepair] Shader not found: " + CartoonShaderName + ", falling back to TMP Distance Field.");
                shader = Shader.Find(DistanceFieldShaderName);
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(font.material);
                AssetDatabase.CreateAsset(mat, matPath);
            }

            mat.shader = shader;
            mat.SetTexture(ShaderUtilities.ID_MainTex, font.atlasTexture);
            mat.SetFloat(ShaderUtilities.ID_TextureWidth, font.atlasWidth);
            mat.SetFloat(ShaderUtilities.ID_TextureHeight, font.atlasHeight);
            mat.SetFloat(ShaderUtilities.ID_GradientScale, font.atlasPadding + 1);
            mat.SetFloat(ShaderUtilities.ID_WeightNormal, font.normalStyle);
            mat.SetFloat(ShaderUtilities.ID_WeightBold, font.boldStyle);

            mat.SetColor(ShaderUtilities.ID_FaceColor, Color.white);
            mat.SetFloat(ShaderUtilities.ID_FaceDilate, faceDilate);

            mat.SetColor(ShaderUtilities.ID_OutlineColor, outlineColor);
            mat.SetFloat(ShaderUtilities.ID_OutlineWidth, outlineWidth);
            mat.SetFloat(ShaderUtilities.ID_OutlineSoftness, 0.02f);

            mat.EnableKeyword("EXTRUDE_ON");
            mat.SetColor("_ExtrudeColor", extrudeColor);
            mat.SetFloat("_ExtrudeOffsetX", 0.04f);
            mat.SetFloat("_ExtrudeOffsetY", extrudeOffsetY);
            mat.SetFloat("_ExtrudeDilate", extrudeDilate);
            mat.SetFloat("_ExtrudeRimDark", 0.65f);

            mat.EnableKeyword("BEVEL_ON");
            mat.SetFloat("_Bevel", 0.44f);
            mat.SetFloat("_BevelOffset", -0.04f);
            mat.SetFloat("_BevelWidth", 0.16f);
            mat.SetFloat("_BevelClamp", 0.0f);
            mat.SetFloat("_BevelRoundness", 0.85f);
            mat.SetFloat("_LightAngle", 2.85f);
            mat.SetColor("_SpecularColor", Color.white);
            mat.SetFloat("_SpecularPower", 1.55f);
            mat.SetFloat("_Reflectivity", 8.0f);
            mat.SetFloat("_Diffuse", 0.20f);
            mat.SetFloat("_Ambient", 0.76f);
            mat.SetFloat("_GlossStrength", glossStrength);
            mat.SetFloat("_GlossThreshold", 0.12f);

            mat.EnableKeyword("UNDERLAY_ON");
            mat.SetColor(ShaderUtilities.ID_UnderlayColor, underlayColor);
            mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.04f);
            mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, underlayOffsetY);
            mat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.16f);
            mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.28f);

            mat.SetFloat("_Sharpness", 0.10f);
            ShaderUtilities.UpdateShaderRatios(mat);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateCleanSubtitlePreset(TMP_FontAsset font, string matPath, bool enableUnderlay)
        {
            if (font == null || font.material == null) return null;

            Shader shader = Shader.Find(DistanceFieldShaderName);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(font.material);
                AssetDatabase.CreateAsset(mat, matPath);
            }

            if (shader != null) mat.shader = shader;
            mat.SetTexture(ShaderUtilities.ID_MainTex, font.atlasTexture);
            mat.SetFloat(ShaderUtilities.ID_TextureWidth, font.atlasWidth);
            mat.SetFloat(ShaderUtilities.ID_TextureHeight, font.atlasHeight);
            mat.SetFloat(ShaderUtilities.ID_GradientScale, font.atlasPadding + 1);
            mat.SetFloat(ShaderUtilities.ID_WeightNormal, font.normalStyle);
            mat.SetFloat(ShaderUtilities.ID_WeightBold, font.boldStyle);

            mat.SetColor(ShaderUtilities.ID_FaceColor, Color.white);
            mat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.0f);
            mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.0f);
            mat.DisableKeyword("OUTLINE_ON");
            mat.DisableKeyword("BEVEL_ON");

            if (enableUnderlay)
            {
                mat.EnableKeyword("UNDERLAY_ON");
                mat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0.02f, 0.04f, 0.06f, 0.42f));
                mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.0f);
                mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.45f);
                mat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.0f);
                mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.08f);
            }
            else
            {
                mat.DisableKeyword("UNDERLAY_ON");
            }

            ShaderUtilities.UpdateShaderRatios(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFolder(string parent, string child)
        {
            string combined = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(combined))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }
    }
}
