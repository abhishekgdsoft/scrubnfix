using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrazyRepair.Editor
{
    public static class BrickGameAndMatImporter
    {
        private const string ModelsDir = "Assets/Models/Devices/BrickGame";
        private const string TexturesDir = "Assets/Textures/Devices/BrickGame";
        private const string MaterialsDir = "Assets/Materials/Devices/BrickGame";
        private const string PrefabsDir = "Assets/Prefabs/Devices";

        public const string WoodBenchPath = "Assets/Art/Backgrounds/Workbench_Wood_Only_HD.png";
        public const string LargeMatPath = "Assets/Art/Backgrounds/Large_Repair_Mat_HD.png";
        public const string DirtyConsolePrefabPath = "Assets/Prefabs/Devices/BrickGame_Dirty_Prefab.prefab";
        public const string CleanConsolePrefabPath = "Assets/Prefabs/Devices/BrickGame_Clean_Prefab.prefab";
        public const string DirtyExplodedPrefabPath = "Assets/Prefabs/Devices/BrickGame_DirtyExploded_Prefab.prefab";
        public const string CleanExplodedPrefabPath = "Assets/Prefabs/Devices/BrickGame_CleanExploded_Prefab.prefab";

        private struct DeviceSpec
        {
            public string GlbFile;
            public string PrefabName;
        }

        private static readonly DeviceSpec[] Devices =
        {
            new DeviceSpec { GlbFile = "game_console_dirty.glb", PrefabName = "BrickGame_Dirty_Prefab" },
            new DeviceSpec { GlbFile = "game_console.glb", PrefabName = "BrickGame_Clean_Prefab" },
            new DeviceSpec { GlbFile = "game_console_dirty_exploded.glb", PrefabName = "BrickGame_DirtyExploded_Prefab" },
            new DeviceSpec { GlbFile = "game_console_exploded.glb", PrefabName = "BrickGame_CleanExploded_Prefab" }
        };

        [MenuItem("Crazy Repair/Devices/Import Brick Game & Generate Large Mat")]
        public static void RunAll()
        {
            EnsureDirectories();
            GenerateWorkbenchWoodTexture();
            GenerateLargeBlueMatTexture();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            Dictionary<string, Material> matCache = new Dictionary<string, Material>();
            List<string> createdPrefabs = new List<string>();

            foreach (DeviceSpec spec in Devices)
            {
                string glbPath = $"{ModelsDir}/{spec.GlbFile}";
                GameObject sourceModel = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
                if (sourceModel == null)
                {
                    Debug.LogError($"[BrickGameImporter] Missing or unimported GLB: {glbPath}");
                    continue;
                }

                string prefabPath = BuildDevicePrefab(spec, sourceModel, matCache);
                if (!string.IsNullOrEmpty(prefabPath))
                    createdPrefabs.Add(prefabPath);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[BrickGameImporter] Finished! Created {createdPrefabs.Count} Brick Game prefab(s) + Large Repair Mat.");
        }

        public static void EnsureMatAndDevicesReady()
        {
            GameObject dirtyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DirtyConsolePrefabPath);
            Texture2D matTex = AssetDatabase.LoadAssetAtPath<Texture2D>(LargeMatPath);
            if (!File.Exists(WoodBenchPath) || matTex == null || matTex.height < 2200 || dirtyPrefab == null || dirtyPrefab.GetComponent<Collider>() == null)
                RunAll();
        }

        private static void EnsureDirectories()
        {
            foreach (string dir in new[] { "Assets/Art/Backgrounds", ModelsDir, TexturesDir, MaterialsDir, PrefabsDir })
            {
                if (!AssetDatabase.IsValidFolder(dir))
                {
                    string parent = Path.GetDirectoryName(dir).Replace('\\', '/');
                    string folder = Path.GetFileName(dir);
                    AssetDatabase.CreateFolder(parent, folder);
                }
            }
        }

        private static void GenerateWorkbenchWoodTexture()
        {
            int w = 1080;
            int h = 1024;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            Color32[] pixels = new Color32[w * h];

            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                // Warm cartoon oak wood with subtle plank seams & top/bottom bevel
                float plankBand = Mathf.Sin(ny * Mathf.PI * 6f);
                float plankSeam = Mathf.Clamp01(1f - Mathf.Abs(Mathf.Sin(ny * Mathf.PI * 3f)) * 45f);
                float topShadow = ny > 0.96f ? Mathf.Lerp(1f, 0.72f, (ny - 0.96f) / 0.04f) : 1f;
                float botEdge = ny < 0.04f ? Mathf.Lerp(0.68f, 1f, ny / 0.04f) : 1f;

                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / (w - 1);
                    float grain = Mathf.Sin(ny * 140f + Mathf.Sin(nx * 10f + ny * 4f) * 3.2f) * 0.032f
                                + Mathf.Sin(ny * 45f + nx * 3f) * 0.018f;
                    float vignetteX = 1f - Mathf.Pow(Mathf.Abs(nx - 0.5f) * 2f, 3.2f) * 0.12f;

                    float baseR = 0.87f + grain + plankBand * 0.015f - plankSeam * 0.16f;
                    float baseG = 0.62f + grain * 0.8f + plankBand * 0.012f - plankSeam * 0.14f;
                    float baseB = 0.36f + grain * 0.5f + plankBand * 0.008f - plankSeam * 0.10f;

                    float mul = topShadow * botEdge * vignetteX;
                    pixels[y * w + x] = new Color(
                        Mathf.Clamp01(baseR * mul),
                        Mathf.Clamp01(baseG * mul),
                        Mathf.Clamp01(baseB * mul),
                        1f);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(WoodBenchPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(WoodBenchPath, ImportAssetOptions.ForceUpdate);
            ConfigureSpriteImporter(WoodBenchPath);
        }

        private static void GenerateLargeBlueMatTexture()
        {
            int w = 1536;
            int h = 2304;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            Color32[] pixels = new Color32[w * h];

            float pad = 28f;
            float radius = 34f;
            float borderThick = 8f;
            float gridMarginX = 68f;
            float gridMarginY = 64f;
            float majorStep = 96f;
            float minorStep = 24f;

            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / (w - 1);

                    // Rounded rect SDF for mat + soft drop shadow underneath
                    float qx = Mathf.Abs(x - w * 0.5f) - (w * 0.5f - pad - radius);
                    float qy = Mathf.Abs(y - h * 0.5f) - (h * 0.5f - pad - radius);
                    float dist = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f))
                               + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;

                    // Soft drop shadow offset slightly downward
                    float sy = y + 10f;
                    float sqy = Mathf.Abs(sy - h * 0.5f) - (h * 0.5f - pad - radius);
                    float shadowDist = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(sqy, 0f) * Mathf.Max(sqy, 0f))
                                     + Mathf.Min(Mathf.Max(qx, sqy), 0f) - radius;

                    if (dist > 1.5f)
                    {
                        float shadowAlpha = Mathf.Clamp01(1f - shadowDist / 24f) * 0.42f;
                        pixels[y * w + x] = new Color(0.05f, 0.08f, 0.14f, shadowAlpha);
                        continue;
                    }

                    float edgeAlpha = Mathf.Clamp01(1f - dist / 1.5f);

                    // Rich blue cutting mat gradient
                    Color matCol = Color.Lerp(
                        new Color(0.09f, 0.36f, 0.72f, 1f),
                        new Color(0.14f, 0.48f, 0.86f, 1f),
                        ny * 0.75f + (1f - Mathf.Abs(nx - 0.5f)) * 0.25f);

                    // Outer dark-blue 3D bevel edge
                    if (dist > -borderThick)
                    {
                        Color bevelCol = ny > 0.5f
                            ? new Color(0.32f, 0.66f, 0.96f, 1f)
                            : new Color(0.06f, 0.24f, 0.54f, 1f);
                        matCol = Color.Lerp(matCol, bevelCol, 0.65f);
                    }

                    // Measurement grid inside margin
                    bool insideGrid = x >= gridMarginX && x <= (w - gridMarginX) &&
                                      y >= gridMarginY && y <= (h - gridMarginY);
                    if (insideGrid)
                    {
                        float gx = x - gridMarginX;
                        float gy = y - gridMarginY;
                        float dxMajor = Mathf.Min(gx % majorStep, majorStep - (gx % majorStep));
                        float dyMajor = Mathf.Min(gy % majorStep, majorStep - (gy % majorStep));
                        float dxMinor = Mathf.Min(gx % minorStep, minorStep - (gx % minorStep));
                        float dyMinor = Mathf.Min(gy % minorStep, minorStep - (gy % minorStep));

                        bool onOuterFrame = gx < 2.2f || (w - gridMarginX - x) < 2.2f ||
                                            gy < 2.2f || (h - gridMarginY - y) < 2.2f;
                        bool onMajor = dxMajor < 1.35f || dyMajor < 1.35f;
                        bool onMinor = dxMinor < 0.75f || dyMinor < 0.75f;

                        if (onOuterFrame)
                            matCol = Color.Lerp(matCol, new Color(0.86f, 0.95f, 1f, 1f), 0.78f);
                        else if (onMajor)
                            matCol = Color.Lerp(matCol, new Color(0.82f, 0.93f, 1f, 1f), 0.52f);
                        else if (onMinor)
                            matCol = Color.Lerp(matCol, new Color(0.75f, 0.90f, 1f, 1f), 0.20f);
                    }
                    else if (dist < -borderThick)
                    {
                        // Ruler tick marks along the outer border strip
                        float gx = x - gridMarginX;
                        float gy = y - gridMarginY;
                        if (x >= gridMarginX && x <= (w - gridMarginX) && (Mathf.Abs(y - gridMarginY) < 16f || Mathf.Abs(y - (h - gridMarginY)) < 16f))
                        {
                            float tick = Mathf.Min(gx % 12f, 12f - (gx % 12f));
                            bool bigTick = Mathf.Min(gx % 48f, 48f - (gx % 48f)) < 1.1f;
                            float tickLen = bigTick ? 13f : 7f;
                            float distFromGrid = Mathf.Min(Mathf.Abs(y - gridMarginY), Mathf.Abs(y - (h - gridMarginY)));
                            if (tick < 0.95f && distFromGrid < tickLen)
                                matCol = Color.Lerp(matCol, Color.white, 0.72f);
                        }
                        if (y >= gridMarginY && y <= (h - gridMarginY) && (Mathf.Abs(x - gridMarginX) < 16f || Mathf.Abs(x - (w - gridMarginX)) < 16f))
                        {
                            float tick = Mathf.Min(gy % 12f, 12f - (gy % 12f));
                            bool bigTick = Mathf.Min(gy % 48f, 48f - (gy % 48f)) < 1.1f;
                            float tickLen = bigTick ? 13f : 7f;
                            float distFromGrid = Mathf.Min(Mathf.Abs(x - gridMarginX), Mathf.Abs(x - (w - gridMarginX)));
                            if (tick < 0.95f && distFromGrid < tickLen)
                                matCol = Color.Lerp(matCol, Color.white, 0.72f);
                        }
                    }

                    matCol.a = edgeAlpha;
                    pixels[y * w + x] = matCol;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(LargeMatPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(LargeMatPath, ImportAssetOptions.ForceUpdate);
            ConfigureSpriteImporter(LargeMatPath);
        }

        private static void ConfigureSpriteImporter(string assetPath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
        }

        private static string BuildDevicePrefab(DeviceSpec spec, GameObject sourceModel, Dictionary<string, Material> matCache)
        {
            GameObject root = new GameObject(spec.PrefabName);
            GameObject modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(sourceModel);
            modelInstance.name = sourceModel.name;
            modelInstance.transform.SetParent(root.transform, false);
            modelInstance.transform.localPosition = Vector3.zero;
            modelInstance.transform.localRotation = Quaternion.identity;
            modelInstance.transform.localScale = Vector3.one;

            PrefabUtility.UnpackPrefabInstance(modelInstance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            foreach (MeshRenderer mr in renderers)
            {
                Material[] srcMats = mr.sharedMaterials;
                Material[] dstMats = new Material[srcMats.Length];
                for (int i = 0; i < srcMats.Length; i++)
                {
                    dstMats[i] = GetOrCreateUrpMaterial(srcMats[i], spec.PrefabName, matCache);
                }
                mr.sharedMaterials = dstMats;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
            }

            bool isExploded = spec.PrefabName.Contains("Exploded");
            if (isExploded)
            {
                Bounds localBounds = ComputeLocalBounds(root.transform);
                BoxCollider col = root.AddComponent<BoxCollider>();
                col.center = localBounds.center;
                col.size = localBounds.size;
            }
            else
            {
                ConfigureAssembledColliders(root.transform);
            }

            string prefabPath = $"{PrefabsDir}/{spec.PrefabName}.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);

            Debug.Log($"[BrickGameImporter] Created {prefabPath}");
            return prefabPath;
        }

        private static void ConfigureAssembledColliders(Transform root)
        {
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            int screwCount = 0;

            foreach (MeshFilter mf in filters)
            {
                if (mf.sharedMesh == null) continue;
                string n = mf.gameObject.name;
                Bounds b = mf.sharedMesh.bounds;

                if (n.Contains("Front_Casing_Shell") || n.Contains("Rear_Casing_Shell"))
                {
                    BoxCollider bc = mf.gameObject.AddComponent<BoxCollider>();
                    bc.center = b.center;
                    bc.size = b.size;
                    bc.isTrigger = false;
                }
                else if (n.Contains("Screw_"))
                {
                    GameObject zoneGo = new GameObject(n + "_Zone");
                    zoneGo.transform.SetParent(mf.transform, false);
                    // Screw head sits on the rear casing face (b.min.z = -0.0140)
                    zoneGo.transform.localPosition = new Vector3(b.center.x, b.center.y, b.min.z);
                    SphereCollider sc = zoneGo.AddComponent<SphereCollider>();
                    sc.isTrigger = true;
                    sc.radius = 0.0085f;

                    CrazyRepair.Repair.ScrewInteractionZone zone = zoneGo.AddComponent<CrazyRepair.Repair.ScrewInteractionZone>();
                    zone.Configure(n, mf.GetComponent<MeshRenderer>());
                    screwCount++;
                }
            }

            Debug.Log($"[BrickGameImporter] Configured compound shell colliders + {screwCount} ScrewInteractionZone(s).");
        }

        private static Bounds ComputeLocalBounds(Transform root)
        {
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            bool hasBounds = false;
            Bounds total = new Bounds(Vector3.zero, Vector3.zero);

            foreach (MeshFilter mf in filters)
            {
                if (mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;

                Vector3 c = mb.center;
                Vector3 e = mb.extents;
                for (int ix = -1; ix <= 1; ix += 2)
                for (int iy = -1; iy <= 1; iy += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    Vector3 pt = m.MultiplyPoint3x4(c + new Vector3(e.x * ix, e.y * iy, e.z * iz));
                    if (!hasBounds)
                    {
                        total = new Bounds(pt, Vector3.zero);
                        hasBounds = true;
                    }
                    else
                    {
                        total.Encapsulate(pt);
                    }
                }
            }

            return hasBounds ? total : new Bounds(Vector3.zero, new Vector3(0.08f, 0.14f, 0.03f));
        }

        private static Material GetOrCreateUrpMaterial(Material srcMat, string deviceTag, Dictionary<string, Material> cache)
        {
            string rawName = srcMat != null ? srcMat.name : "DefaultDeviceMat";
            Texture2D srcTex = null;
            if (srcMat != null)
            {
                if (srcMat.HasProperty("baseColorTexture")) srcTex = srcMat.GetTexture("baseColorTexture") as Texture2D;
                else if (srcMat.HasProperty("_BaseMap")) srcTex = srcMat.GetTexture("_BaseMap") as Texture2D;
                else if (srcMat.HasProperty("_MainTex")) srcTex = srcMat.GetTexture("_MainTex") as Texture2D;
            }

            // Include texture presence in key so dirty vs clean variants with same material name don't collide
            string texSuffix = srcTex != null ? "_" + SanitizeFileName(srcTex.name) : "";
            string key = SanitizeFileName(rawName) + (deviceTag.Contains("Dirty") ? "_Dirty" : "_Clean") + texSuffix;
            if (cache.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            string matPath = $"{MaterialsDir}/{key}.mat";
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Material dst = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (dst == null)
            {
                dst = new Material(urpLit);
                AssetDatabase.CreateAsset(dst, matPath);
            }
            else
            {
                dst.shader = urpLit;
            }

            Color baseColor = Color.white;
            if (srcMat != null)
            {
                if (srcMat.HasProperty("baseColorFactor")) baseColor = srcMat.GetColor("baseColorFactor");
                else if (srcMat.HasProperty("_BaseColor")) baseColor = srcMat.GetColor("_BaseColor");
                else if (srcMat.HasProperty("_Color")) baseColor = srcMat.GetColor("_Color");
            }

            float metallic = 0f;
            float smoothness = 0.5f;
            if (srcMat != null)
            {
                if (srcMat.HasProperty("metallicFactor")) metallic = srcMat.GetFloat("metallicFactor");
                else if (srcMat.HasProperty("_Metallic")) metallic = srcMat.GetFloat("_Metallic");

                if (srcMat.HasProperty("roughnessFactor")) smoothness = 1f - Mathf.Clamp01(srcMat.GetFloat("roughnessFactor"));
                else if (srcMat.HasProperty("_Roughness")) smoothness = 1f - Mathf.Clamp01(srcMat.GetFloat("_Roughness"));
                else if (srcMat.HasProperty("_Smoothness")) smoothness = srcMat.GetFloat("_Smoothness");
            }

            string renderType = srcMat != null ? srcMat.GetTag("RenderType", false, "Opaque") : "Opaque";
            bool isTransparent = renderType == "Transparent" ||
                                 (srcMat != null && srcMat.HasProperty("_Surface") && srcMat.GetFloat("_Surface") > 0.5f) ||
                                 (srcMat != null && srcMat.renderQueue >= (int)RenderQueue.Transparent) ||
                                 (baseColor.a > 0.01f && baseColor.a < 0.98f);

            if (!isTransparent && baseColor.a <= 0.01f)
                baseColor.a = 1f;

            if (srcTex != null)
            {
                Texture2D extractedTex = ExtractTextureAsset(srcTex, key);
                dst.SetTexture("_BaseMap", extractedTex);
                dst.SetColor("_BaseColor", isTransparent ? new Color(1f, 1f, 1f, baseColor.a) : Color.white);
            }
            else
            {
                dst.SetTexture("_BaseMap", null);
                dst.SetColor("_BaseColor", baseColor);
            }

            dst.SetFloat("_Metallic", metallic);
            dst.SetFloat("_Smoothness", smoothness);

            if (isTransparent)
            {
                dst.SetFloat("_Surface", 1f);
                dst.SetFloat("_Blend", 0f);
                dst.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                dst.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                dst.SetFloat("_ZWrite", 0f);
                dst.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                dst.SetOverrideTag("RenderType", "Transparent");
                dst.renderQueue = (int)RenderQueue.Transparent;
            }
            else
            {
                dst.SetFloat("_Surface", 0f);
                dst.SetFloat("_SrcBlend", (float)BlendMode.One);
                dst.SetFloat("_DstBlend", (float)BlendMode.Zero);
                dst.SetFloat("_ZWrite", 1f);
                dst.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                dst.SetOverrideTag("RenderType", "Opaque");
                dst.renderQueue = (int)RenderQueue.Geometry;
            }

            EditorUtility.SetDirty(dst);
            cache[key] = dst;
            return dst;
        }

        private static Texture2D ExtractTextureAsset(Texture2D srcTex, string key)
        {
            string texPath = $"{TexturesDir}/{key}_BaseMap.png";
            if (!File.Exists(texPath))
            {
                RenderTexture rt = RenderTexture.GetTemporary(srcTex.width, srcTex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(srcTex, rt);
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;

                Texture2D copy = new Texture2D(srcTex.width, srcTex.height, TextureFormat.RGBA32, false, false);
                copy.ReadPixels(new Rect(0, 0, srcTex.width, srcTex.height), 0, 0);
                copy.Apply();

                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);

                File.WriteAllBytes(texPath, copy.EncodeToPNG());
                Object.DestroyImmediate(copy);
                AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);

                TextureImporter importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
                if (importer != null)
                {
                    importer.sRGBTexture = true;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        }

        private static string SanitizeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name.Replace(' ', '_');
        }
    }
}
