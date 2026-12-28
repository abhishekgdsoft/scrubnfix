using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrazyRepair.Editor.Clock
{
    /// <summary>
    /// Imports E:\Download\logo1.jpeg as the official ScrubNFix game logo:
    /// 1) Creates a transparent cutout sprite (Assets/Art/UI/ScrubNFix_Logo.png) for HomeScene.unity.
    /// 2) Creates a 1024x1024 app icon (Assets/Art/UI/ScrubNFix_AppIcon.png) for PlayerSettings (Default & Android).
    /// </summary>
    public static class ScrubNFixLogoUpdater
    {
        private const string SourceLogoPath = @"E:\Download\logo1.jpeg";
        private const string CutoutLogoAsset = "Assets/Art/UI/ScrubNFix_Logo.png";
        private const string AppIconAsset = "Assets/Art/UI/ScrubNFix_AppIcon.png";
        private const string HomeScenePath = "Assets/Scenes/HomeScene.unity";

        [MenuItem("Tools/ScrubNFix/Apply Game Logo (logo1.jpeg)")]
        public static void ApplyGameLogo()
        {
            if (!File.Exists(SourceLogoPath))
            {
                Debug.LogError("[ScrubNFixLogoUpdater] Source logo not found: " + SourceLogoPath);
                return;
            }

            byte[] bytes = File.ReadAllBytes(SourceLogoPath);
            Texture2D src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!src.LoadImage(bytes))
            {
                Debug.LogError("[ScrubNFixLogoUpdater] Failed to decode image: " + SourceLogoPath);
                Object.DestroyImmediate(src);
                return;
            }

            // 1. Save square 1024x1024 app icon (preserving dark backdrop) for APK only
            SaveSquareAppIcon(src, AppIconAsset, 1024);
            Object.DestroyImmediate(src);

            AssetDatabase.Refresh();

            // 2. Assign Default & Android App Icons
            Texture2D iconTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AppIconAsset);
            if (iconTex != null)
            {
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { iconTex }, IconKind.Any);
                int androidCount = PlayerSettings.GetIconSizes(NamedBuildTarget.Android, IconKind.Application).Length;
                if (androidCount > 0)
                {
                    Texture2D[] androidIcons = new Texture2D[androidCount];
                    for (int i = 0; i < androidCount; i++) androidIcons[i] = iconTex;
                    PlayerSettings.SetIcons(NamedBuildTarget.Android, androidIcons, IconKind.Application);
                }
            }

            // 3. Restore original wooden HomeLogo banner in HomeScene.unity (APK icon only, not in-game Home banner)
            RestoreOriginalHomeLogo();

            AssetDatabase.SaveAssets();
            Debug.Log("[ScrubNFixLogoUpdater] Applied E:\\Download\\logo1.jpeg as APK App Icon only and restored original HomeLogo.");
        }

        [MenuItem("Tools/ScrubNFix/Restore Original Home Logo")]
        public static void RestoreOriginalHomeLogo()
        {
            if (!File.Exists(HomeScenePath)) return;
            string prevScene = SceneManager.GetActiveScene().path;
            Scene scene = EditorSceneManager.OpenScene(HomeScenePath, OpenSceneMode.Single);
            GameObject homeLogo = GameObject.Find("HomeLogo");
            Sprite origBanner = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/Home_Logo_Banner_HD.png");
            if (homeLogo != null && origBanner != null && homeLogo.TryGetComponent(out Image img))
            {
                img.sprite = origBanner;
                img.type = Image.Type.Simple;
                img.preserveAspect = false;
                img.color = Color.white;

                Transform oldTxt = homeLogo.transform.Find("LogoText");
                if (oldTxt != null) oldTxt.gameObject.SetActive(true);
                Transform oldSd = homeLogo.transform.Find("LogoScrewdriver");
                if (oldSd != null) oldSd.gameObject.SetActive(true);

                RectTransform rt = homeLogo.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.39f, 0.36f);
                rt.anchorMax = new Vector2(0.85f, 0.98f);
            }
            GameObject topSettings = GameObject.Find("TopBar/SettingsButton");
            if (topSettings != null) topSettings.SetActive(false);
            EditorSceneManager.SaveScene(scene, HomeScenePath);

            if (!string.IsNullOrEmpty(prevScene) && prevScene != HomeScenePath && File.Exists(prevScene))
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
        }

        private static void SaveSquareAppIcon(Texture2D src, string assetPath, int size)
        {
            RenderTexture rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(src, rt);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D dst = new Texture2D(size, size, TextureFormat.RGBA32, false);
            dst.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            dst.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);

            Directory.CreateDirectory(Path.GetDirectoryName(assetPath));
            File.WriteAllBytes(assetPath, dst.EncodeToPNG());
            Object.DestroyImmediate(dst);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.SaveAndReimport();
            }
        }

        private static void SaveTransparentLogoCutout(Texture2D src, string assetPath)
        {
            int w = src.width;
            int h = src.height;
            Color[] px = src.GetPixels();
            bool[] visited = new bool[w * h];
            Queue<int> q = new Queue<int>();

            void TrySeed(int x, int y)
            {
                int idx = y * w + x;
                if (!visited[idx] && IsDarkBg(px[idx]))
                {
                    visited[idx] = true;
                    q.Enqueue(idx);
                }
            }

            for (int x = 0; x < w; x++) { TrySeed(x, 0); TrySeed(x, h - 1); }
            for (int y = 0; y < h; y++) { TrySeed(0, y); TrySeed(w - 1, y); }

            int[] dx = { -1, 1, 0, 0 };
            int[] dy = { 0, 0, -1, 1 };
            while (q.Count > 0)
            {
                int cur = q.Dequeue();
                px[cur].a = 0f;
                int cx = cur % w;
                int cy = cur / w;
                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + dx[d];
                    int ny = cy + dy[d];
                    if (nx < 0 || nx >= w || ny < 0 || ny >= h) continue;
                    int nIdx = ny * w + nx;
                    if (!visited[nIdx] && IsDarkBg(px[nIdx]))
                    {
                        visited[nIdx] = true;
                        q.Enqueue(nIdx);
                    }
                }
            }

            Texture2D dst = new Texture2D(w, h, TextureFormat.RGBA32, false);
            dst.SetPixels(px);
            dst.Apply();

            Directory.CreateDirectory(Path.GetDirectoryName(assetPath));
            File.WriteAllBytes(assetPath, dst.EncodeToPNG());
            Object.DestroyImmediate(dst);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
        }

        private static bool IsDarkBg(Color c)
        {
            float maxC = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            return maxC < 0.085f;
        }
    }
}
