using System.IO;
using CrazyRepair.Clock;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrazyRepair.Editor.Clock
{
    /// <summary>
    /// Builds a separate playable preview scene (Assets/Scenes/ClockGameScene_V2Preview.unity)
    /// replicating the approved V2 UI mockup (glossy blue back button, centered green progress bar,
    /// dark status pill, cyan Screwdriver & gold Sponge buttons, top-mat 3+2 layout & bottom-center work area)
    /// without modifying ClockGameScene.unity or Level 1 Brick Game.
    /// </summary>
    public static class ClockPreviewSceneBuilder
    {
        private const string SourceScene = "Assets/Scenes/ClockGameScene.unity";
        private const string PreviewScene = "Assets/Scenes/ClockGameScene_V2Preview.unity";
        private const string ArtDir = "Assets/Art/UI_ClockV2";

        [MenuItem("Tools/ScrubNFix/Create Clock V2 Preview Scene")]
        public static void CreatePreviewScene()
        {
            if (!File.Exists(SourceScene))
            {
                Debug.LogError("[ClockPreviewSceneBuilder] Source scene not found: " + SourceScene);
                return;
            }

            GenerateV2Sprites();

            Scene scene = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
            EditorSceneManager.SaveScene(scene, PreviewScene);

            StylePreviewUI();
            ConfigureV2Layout();

            EditorSceneManager.SaveScene(scene, PreviewScene);
            AssetDatabase.SaveAssets();
            Debug.Log("[ClockPreviewSceneBuilder] Created " + PreviewScene + " successfully.");
        }

        public static void GenerateV2Sprites()
        {
            if (!Directory.Exists(ArtDir)) Directory.CreateDirectory(ArtDir);

            SaveRoundedPillTexture(ArtDir + "/V2_BackCircle.png", 128, 128, 63,
                new Color(0.28f, 0.70f, 0.98f, 1f), new Color(0.10f, 0.42f, 0.78f, 1f),
                new Color(0.85f, 0.95f, 1f, 0.85f), 4f, Vector4.zero);

            SaveRoundedPillTexture(ArtDir + "/V2_ProgressTrack.png", 128, 48, 22,
                new Color(0.20f, 0.16f, 0.14f, 0.65f), new Color(0.14f, 0.11f, 0.10f, 0.72f),
                new Color(0.45f, 0.36f, 0.30f, 0.45f), 2f, new Vector4(24, 16, 24, 16));

            SaveRoundedPillTexture(ArtDir + "/V2_ProgressFill.png", 128, 44, 20,
                new Color(0.42f, 0.94f, 0.44f, 1f), new Color(0.18f, 0.72f, 0.28f, 1f),
                new Color(0.75f, 1f, 0.75f, 0.6f), 1.5f, new Vector4(22, 14, 22, 14));

            SaveRoundedPillTexture(ArtDir + "/V2_StatusPill.png", 128, 64, 30,
                new Color(0.20f, 0.16f, 0.15f, 0.86f), new Color(0.12f, 0.10f, 0.10f, 0.90f),
                new Color(0.65f, 0.56f, 0.48f, 0.45f), 2f, new Vector4(32, 20, 32, 20));

            SaveRoundedPillTexture(ArtDir + "/V2_BtnCyan.png", 160, 88, 22,
                new Color(0.26f, 0.82f, 0.98f, 1f), new Color(0.08f, 0.58f, 0.82f, 1f),
                new Color(0.75f, 0.96f, 1f, 0.85f), 3f, new Vector4(28, 24, 28, 24));

            SaveRoundedPillTexture(ArtDir + "/V2_BtnGold.png", 160, 88, 22,
                new Color(1.00f, 0.84f, 0.26f, 1f), new Color(0.92f, 0.64f, 0.08f, 1f),
                new Color(1.00f, 0.95f, 0.65f, 0.85f), 3f, new Vector4(28, 24, 28, 24));

            AssetDatabase.Refresh();
        }

        private static void SaveRoundedPillTexture(
            string path, int w, int h, float radius,
            Color topCol, Color botCol, Color borderCol, float borderWidth, Vector4 borderSlices)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            float hw = w * 0.5f;
            float hh = h * 0.5f;
            float bx = hw - radius;
            float by = hh - radius;

            for (int y = 0; y < h; y++)
            {
                float gradT = (float)y / (h - 1);
                Color baseCol = Color.Lerp(botCol, topCol, gradT);
                if (gradT > 0.58f)
                    baseCol = Color.Lerp(baseCol, Color.white, (gradT - 0.58f) * 0.22f);

                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x - hw + 0.5f) - bx, 0f);
                    float dy = Mathf.Max(Mathf.Abs(y - hh + 0.5f) - by, 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - radius;

                    if (dist > 1.0f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float alpha = Mathf.Clamp01(1f - dist);
                    Color finalCol = baseCol;
                    if (dist > -borderWidth)
                    {
                        float bT = Mathf.Clamp01((dist + borderWidth) / Mathf.Max(0.5f, borderWidth));
                        finalCol = Color.Lerp(baseCol, borderCol, bT * 0.85f);
                    }
                    finalCol.a *= alpha;
                    tex.SetPixel(x, y, finalCol);
                }
            }
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                if (borderSlices != Vector4.zero)
                    importer.spriteBorder = borderSlices;
                importer.SaveAndReimport();
            }
        }

        private static void StylePreviewUI()
        {
            Sprite backSpr = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/V2_BackCircle.png");
            Sprite trackSpr = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/V2_ProgressTrack.png");
            Sprite fillSpr = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/V2_ProgressFill.png");
            Sprite statusSpr = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/V2_StatusPill.png");
            Sprite cyanSpr = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/V2_BtnCyan.png");
            Sprite goldSpr = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/V2_BtnGold.png");

            GameObject topBarBackdrop = GameObject.Find("TopBarBackdrop");
            if (topBarBackdrop != null)
                topBarBackdrop.GetComponent<Image>().color = new Color(0.18f, 0.13f, 0.10f, 0.25f);

            GameObject backBtn = GameObject.Find("BackButton");
            if (backBtn != null)
            {
                Image img = backBtn.GetComponent<Image>();
                img.sprite = backSpr;
                img.type = Image.Type.Simple;
                img.preserveAspect = true;
                img.color = Color.white;
            }

            GameObject levelTitle = GameObject.Find("LevelTitleText");
            if (levelTitle != null)
            {
                RectTransform rt = levelTitle.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.18f, 0.36f);
                rt.anchorMax = new Vector2(0.72f, 0.92f);
                TextMeshProUGUI tmp = levelTitle.GetComponent<TextMeshProUGUI>();
                if (tmp != null) tmp.alignment = TextAlignmentOptions.Center;
            }

            GameObject progressGo = GameObject.Find("ProgressBar");
            if (progressGo != null)
            {
                RectTransform rt = progressGo.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.26f, 0.896f);
                rt.anchorMax = new Vector2(0.74f, 0.916f);
                Image bg = progressGo.GetComponent<Image>();
                bg.sprite = trackSpr;
                bg.type = Image.Type.Sliced;
                bg.color = Color.white;
                Transform fill = progressGo.transform.Find("FillArea/Fill");
                if (fill != null)
                {
                    Image fillImg = fill.GetComponent<Image>();
                    fillImg.sprite = fillSpr;
                    fillImg.type = Image.Type.Sliced;
                    fillImg.color = Color.white;
                }
            }

            GameObject statusBanner = GameObject.Find("StatusHintBanner");
            if (statusBanner != null)
            {
                RectTransform rt = statusBanner.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.12f, 0.122f);
                rt.anchorMax = new Vector2(0.88f, 0.166f);
                Image img = statusBanner.GetComponent<Image>();
                img.sprite = statusSpr;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
            }

            GameObject dockContainer = GameObject.Find("BottomToolDock");
            if (dockContainer != null)
                dockContainer.GetComponent<Image>().color = new Color(0.14f, 0.10f, 0.08f, 0.35f);

            GameObject dockTray = GameObject.Find("ToolDockTray");
            if (dockTray != null)
                dockTray.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.08f);

            StyleToolButton("ScrewdriverButton", cyanSpr, new Vector2(0.05f, 0.12f), new Vector2(0.48f, 0.88f));
            StyleToolButton("SpongeButton", goldSpr, new Vector2(0.52f, 0.12f), new Vector2(0.95f, 0.88f));
        }

        private static void StyleToolButton(string name, Sprite bgSprite, Vector2 aMin, Vector2 aMax)
        {
            GameObject btn = GameObject.Find(name);
            if (btn == null) return;
            RectTransform rt = btn.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;

            Image img = btn.GetComponent<Image>();
            img.sprite = bgSprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;

            TextMeshProUGUI lbl = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (lbl != null)
            {
                lbl.fontSize = 28f;
                lbl.fontStyle = FontStyles.Bold;
                lbl.color = Color.white;
            }
        }

        private static void ConfigureV2Layout()
        {
            ClockGameStateMachine sm = Object.FindFirstObjectByType<ClockGameStateMachine>(FindObjectsInactive.Include);
            if (sm != null)
            {
                SerializedObject so = new SerializedObject(sm);
                so.FindProperty("useV2PreviewLayout").boolValue = true;
                so.FindProperty("v2TopRowScale").floatValue = 0.48f;
                so.FindProperty("v2WorkCenter").vector3Value = new Vector3(0f, 0.045f, -0.090f);
                so.FindProperty("v2WorkScaleBoost").floatValue = 1.08f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            ClockScrewdriverController sdc = Object.FindFirstObjectByType<ClockScrewdriverController>(FindObjectsInactive.Include);
            if (sdc != null)
            {
                SerializedObject so = new SerializedObject(sdc);
                so.FindProperty("trayCornerOrigin").vector3Value = new Vector3(0.112f, 0.045f, 0.265f);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
