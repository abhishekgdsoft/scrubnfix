using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CrazyRepair.Editor
{
    public static class WorkshopToolsImporter
    {
        private const string ModelsDir = "Assets/Models/Tools";
        private const string TexturesDir = "Assets/Textures/Tools";
        private const string MaterialsDir = "Assets/Materials/Tools";
        private const string PrefabsDir = "Assets/Prefabs/Tools";
        private const string PreviewScenePath = "Assets/Scenes/ToolsPreview.unity";
        private const string PreviewOutputPath = @"C:\Users\ASUS\.gemini\antigravity\brain\cea1ac61-a63f-4cc7-b537-63622096d960\scratch\previews\ToolsPreview_Render.png";

        private struct ToolSpec
        {
            public string GlbFile;
            public string PrefabName;
            public string DisplayName;
            public Vector3 PreviewPos;
            public Vector3 PreviewRot;
            public Vector3 LabelPos;
        }

        private static readonly ToolSpec[] Tools =
        {
            new ToolSpec
            {
                GlbFile = "workshop_screwdriver.glb",
                PrefabName = "Screwdriver_Prefab",
                DisplayName = "Screwdriver",
                PreviewPos = new Vector3(-0.14f, 0f, 0.11f),
                PreviewRot = new Vector3(0f, 22f, 0f),
                LabelPos = new Vector3(-0.14f, 0.002f, 0.025f)
            },
            new ToolSpec
            {
                GlbFile = "workshop_cleaning_sponge.glb",
                PrefabName = "CleaningSponge_Prefab",
                DisplayName = "Cleaning Sponge",
                PreviewPos = new Vector3(0.14f, 0f, 0.11f),
                PreviewRot = new Vector3(0f, -24f, 0f),
                LabelPos = new Vector3(0.14f, 0.002f, 0.025f)
            },
            new ToolSpec
            {
                GlbFile = "workshop_magnifying_glass.glb",
                PrefabName = "MagnifyingGlass_Prefab",
                DisplayName = "Magnifying Glass",
                PreviewPos = new Vector3(-0.14f, 0f, -0.09f),
                PreviewRot = new Vector3(0f, 18f, 0f),
                LabelPos = new Vector3(-0.14f, 0.002f, -0.195f)
            },
            new ToolSpec
            {
                GlbFile = "workshop_screw_bowl.glb",
                PrefabName = "ScrewBowl_Prefab",
                DisplayName = "Screw Bowl",
                PreviewPos = new Vector3(0.14f, 0f, -0.09f),
                PreviewRot = new Vector3(0f, -15f, 0f),
                LabelPos = new Vector3(0.14f, 0.002f, -0.195f)
            }
        };

        [MenuItem("Crazy Repair/Tools/2. Import Prefabs & Build ToolsPreview")]
        public static void RunAll()
        {
            EnsureDirectories();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            Dictionary<string, Material> materialCache = new Dictionary<string, Material>();
            List<string> createdPrefabs = new List<string>();

            foreach (ToolSpec spec in Tools)
            {
                string glbPath = $"{ModelsDir}/{spec.GlbFile}";
                GameObject sourcePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
                if (sourcePrefab == null)
                {
                    Debug.LogError($"[WorkshopTools] Missing or unimported GLB at: {glbPath}");
                    continue;
                }

                string prefabPath = BuildToolPrefab(spec, sourcePrefab, materialCache);
                if (!string.IsNullOrEmpty(prefabPath))
                    createdPrefabs.Add(prefabPath);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            BuildToolsPreviewScene();
            ValidateTools(createdPrefabs);
            RenderToolsPreviewScreenshot();
        }

        private static void EnsureDirectories()
        {
            foreach (string dir in new[] { ModelsDir, TexturesDir, MaterialsDir, PrefabsDir, "Assets/Scenes" })
            {
                if (!AssetDatabase.IsValidFolder(dir))
                {
                    string parent = Path.GetDirectoryName(dir).Replace('\\', '/');
                    string folder = Path.GetFileName(dir);
                    AssetDatabase.CreateFolder(parent, folder);
                }
            }
        }

        private static string BuildToolPrefab(ToolSpec spec, GameObject sourceModel, Dictionary<string, Material> materialCache)
        {
            GameObject root = new GameObject(spec.PrefabName);
            GameObject modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(sourceModel);
            modelInstance.name = sourceModel.name;
            modelInstance.transform.SetParent(root.transform, false);
            modelInstance.transform.localPosition = Vector3.zero;
            modelInstance.transform.localRotation = Quaternion.identity;
            modelInstance.transform.localScale = Vector3.one;

            // Unpack so prefab owns clean URP materials & hierarchy without glTFast runtime overrides
            PrefabUtility.UnpackPrefabInstance(modelInstance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            // Remap all renderer materials to clean URP/Lit assets in Assets/Materials/Tools/
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            foreach (MeshRenderer mr in renderers)
            {
                Material[] srcMats = mr.sharedMaterials;
                Material[] dstMats = new Material[srcMats.Length];
                for (int i = 0; i < srcMats.Length; i++)
                {
                    dstMats[i] = GetOrCreateUrpMaterial(srcMats[i], materialCache);
                }
                mr.sharedMaterials = dstMats;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
            }

            if (spec.PrefabName == "Screwdriver_Prefab")
            {
                ConfigureScrewdriverColliders(root.transform);
            }
            else
            {
                // Compute tight local bounds across all child meshes and attach a fitted BoxCollider on root
                Bounds localBounds = ComputeLocalBounds(root.transform);
                BoxCollider col = root.AddComponent<BoxCollider>();
                col.center = localBounds.center;
                col.size = localBounds.size;
            }

            string prefabPath = $"{PrefabsDir}/{spec.PrefabName}.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);

            Debug.Log($"[WorkshopTools] Created {prefabPath}");
            return prefabPath;
        }

        private static void ConfigureScrewdriverColliders(Transform root)
        {
            Rigidbody rb = root.gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            Vector3 tipWorldPointInRoot = new Vector3(-0.095f, 0.0162f, 0f);

            foreach (MeshFilter mf in filters)
            {
                if (mf.sharedMesh == null) continue;
                string n = mf.gameObject.name;
                Bounds b = mf.sharedMesh.bounds;

                if (n.Contains("Handle") && !n.Contains("Rings"))
                {
                    BoxCollider bc = mf.gameObject.AddComponent<BoxCollider>();
                    bc.center = b.center;
                    bc.size = new Vector3(b.size.x, 0.0324f, 0.0324f);
                    bc.isTrigger = false;
                }
                else if (n.Contains("Shaft"))
                {
                    CapsuleCollider cc = mf.gameObject.AddComponent<CapsuleCollider>();
                    cc.direction = 0; // X-axis
                    cc.center = b.center;
                    cc.radius = 0.0045f;
                    cc.height = b.size.x;
                    cc.isTrigger = false;
                }
                else if (n.Contains("Tip"))
                {
                    CapsuleCollider cc = mf.gameObject.AddComponent<CapsuleCollider>();
                    cc.direction = 0; // X-axis
                    cc.center = b.center;
                    cc.radius = 0.0045f;
                    cc.height = b.size.x;
                    cc.isTrigger = false;

                    Matrix4x4 m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                    tipWorldPointInRoot = m.MultiplyPoint3x4(new Vector3(b.min.x + 0.003f, b.center.y, b.center.z));
                }
            }

            GameObject tipZone = new GameObject("ScrewdriverTipZone");
            tipZone.transform.SetParent(root, false);
            tipZone.transform.localPosition = tipWorldPointInRoot;
            SphereCollider tipCol = tipZone.AddComponent<SphereCollider>();
            tipCol.isTrigger = true;
            tipCol.radius = 0.0048f;
            tipZone.AddComponent<CrazyRepair.Repair.ScrewdriverTipSensor>();
        }

        private static Material GetOrCreateUrpMaterial(Material srcMat, Dictionary<string, Material> cache)
        {
            string rawName = srcMat != null ? srcMat.name : "DefaultToolMat";
            string safeName = SanitizeFileName(rawName);
            if (cache.TryGetValue(safeName, out Material cached) && cached != null)
                return cached;

            string matPath = $"{MaterialsDir}/{safeName}.mat";
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                Debug.LogError("[WorkshopTools] Could not find shader 'Universal Render Pipeline/Lit'!");
                return srcMat;
            }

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

            // Read PBR properties from glTFast material (supports both glTFast ShaderGraph and URP Lit)
            Color baseColor = Color.white;
            if (srcMat != null)
            {
                if (srcMat.HasProperty("baseColorFactor")) baseColor = srcMat.GetColor("baseColorFactor");
                else if (srcMat.HasProperty("_BaseColor")) baseColor = srcMat.GetColor("_BaseColor");
                else if (srcMat.HasProperty("_Color")) baseColor = srcMat.GetColor("_Color");
            }

            Texture2D srcTex = null;
            if (srcMat != null)
            {
                if (srcMat.HasProperty("baseColorTexture")) srcTex = srcMat.GetTexture("baseColorTexture") as Texture2D;
                else if (srcMat.HasProperty("_BaseMap")) srcTex = srcMat.GetTexture("_BaseMap") as Texture2D;
                else if (srcMat.HasProperty("_MainTex")) srcTex = srcMat.GetTexture("_MainTex") as Texture2D;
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
                else if (srcMat.HasProperty("_Glossiness")) smoothness = srcMat.GetFloat("_Glossiness");
            }

            string renderType = srcMat != null ? srcMat.GetTag("RenderType", false, "Opaque") : "Opaque";
            bool isTransparent = renderType == "Transparent" ||
                                 (srcMat != null && srcMat.HasProperty("_Surface") && srcMat.GetFloat("_Surface") > 0.5f) ||
                                 (srcMat != null && srcMat.renderQueue >= (int)RenderQueue.Transparent) ||
                                 (baseColor.a > 0.01f && baseColor.a < 0.98f);

            if (!isTransparent && baseColor.a <= 0.01f)
                baseColor.a = 1f;

            Debug.Log($"[WorkshopTools Mat] {safeName} | srcShader={(srcMat != null ? srcMat.shader.name : "null")} | color={baseColor} | tex={(srcTex != null ? srcTex.name : "none")} | metal={metallic:F2} | smooth={smoothness:F2} | transparent={isTransparent}");

            if (srcTex != null)
            {
                Texture2D extractedTex = ExtractTextureAsset(srcTex, safeName);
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
            cache[safeName] = dst;
            return dst;
        }

        private static Texture2D ExtractTextureAsset(Texture2D srcTex, string matSafeName)
        {
            string texPath = $"{TexturesDir}/{matSafeName}_BaseMap.png";
            if (!File.Exists(texPath))
            {
                Texture2D readable = MakeReadableCopy(srcTex);
                byte[] png = readable.EncodeToPNG();
                File.WriteAllBytes(texPath, png);
                UnityEngine.Object.DestroyImmediate(readable);
                AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);

                TextureImporter importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
                if (importer != null)
                {
                    importer.sRGBTexture = true;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        }

        private static Texture2D MakeReadableCopy(Texture2D source)
        {
            RenderTexture rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(source, rt);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;

            Texture2D copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, false);
            copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            copy.Apply();

            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            return copy;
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

            return hasBounds ? total : new Bounds(Vector3.zero, Vector3.one * 0.05f);
        }

        private static void BuildToolsPreviewScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Lighting: Warm casual cartoon directional key + soft fill + ambient
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.76f, 0.80f, 0.90f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.58f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.38f, 0.30f, 0.25f);

            GameObject keyLightGo = new GameObject("Key Directional Light");
            Light keyLight = keyLightGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(1.0f, 0.96f, 0.88f);
            keyLight.intensity = 1.65f;
            keyLight.shadows = LightShadows.Soft;
            keyLight.shadowStrength = 0.65f;
            keyLight.shadowBias = 0.005f;
            keyLight.shadowNormalBias = 0.05f;
            keyLightGo.transform.rotation = Quaternion.Euler(50f, -32f, 0f);

            GameObject fillLightGo = new GameObject("Fill Light");
            Light fillLight = fillLightGo.AddComponent<Light>();
            fillLight.type = LightType.Directional;
            fillLight.color = new Color(0.80f, 0.88f, 1.0f);
            fillLight.intensity = 0.55f;
            fillLight.shadows = LightShadows.None;
            fillLightGo.transform.rotation = Quaternion.Euler(35f, 145f, 0f);

            // Camera framed clearly over the 2x2 workbench
            GameObject camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            Camera cam = camGo.GetComponent<Camera>();
            cam.orthographic = false;
            cam.fieldOfView = 36f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 20f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.24f, 0.20f, 0.32f, 1f);
            camGo.transform.position = new Vector3(0f, 0.58f, -0.54f);
            camGo.transform.LookAt(new Vector3(0f, 0.01f, -0.02f));

            // Clean Wooden Workbench (top surface at y = 0)
            GameObject bench = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bench.name = "WorkbenchTop";
            bench.transform.position = new Vector3(0f, -0.02f, -0.02f);
            bench.transform.localScale = new Vector3(0.68f, 0.04f, 0.56f);
            Material woodMat = CreateSolidUrpMat("Preview_WorkbenchWood", new Color(0.76f, 0.54f, 0.34f, 1f), 0f, 0.32f);
            bench.GetComponent<MeshRenderer>().sharedMaterial = woodMat;

            // Subtle blue repair mat inset on top (top surface at y = 0.002)
            GameObject matPad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            matPad.name = "WorkbenchMat";
            matPad.transform.position = new Vector3(0f, 0.001f, -0.02f);
            matPad.transform.localScale = new Vector3(0.58f, 0.002f, 0.46f);
            Material blueMat = CreateSolidUrpMat("Preview_WorkbenchMat", new Color(0.18f, 0.46f, 0.78f, 1f), 0f, 0.42f);
            matPad.GetComponent<MeshRenderer>().sharedMaterial = blueMat;

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(CrazyRepairFontAndTextPresets.LilitaSdfPath);

            // Instantiate 4 tool prefabs in a 2x2 grid with labels underneath
            foreach (ToolSpec spec in Tools)
            {
                string prefabPath = $"{PrefabsDir}/{spec.PrefabName}.prefab";
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (prefab == null) continue;

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                instance.transform.position = spec.PreviewPos + new Vector3(0f, 0.002f, 0f);
                instance.transform.rotation = Quaternion.Euler(spec.PreviewRot);

                CreateToolLabel(spec.DisplayName + "_Label", spec.DisplayName, spec.LabelPos, font);
            }

            EditorSceneManager.SaveScene(scene, PreviewScenePath);
            Debug.Log($"[WorkshopTools] Saved preview scene: {PreviewScenePath}");
        }

        private static Material CreateSolidUrpMat(string name, Color color, float metallic, float smoothness)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = urpLit;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void CreateToolLabel(string goName, string text, Vector3 pos, TMP_FontAsset font)
        {
            GameObject go = new GameObject(goName);
            go.transform.position = new Vector3(pos.x, 0.003f, pos.z);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            if (font != null) tmp.font = font;
            tmp.fontSize = 0.17f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = new Vector2(0.26f, 0.05f);
        }

        private static void ValidateTools(List<string> prefabPaths)
        {
            int errors = 0;
            foreach (string path in prefabPaths)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    Debug.LogError($"[WorkshopTools Validate] Prefab failed to load: {path}");
                    errors++;
                    continue;
                }

                Collider col = prefab.GetComponent<Collider>();
                if (col == null)
                {
                    Debug.LogError($"[WorkshopTools Validate] Missing Collider on {path}");
                    errors++;
                }

                MeshFilter[] filters = prefab.GetComponentsInChildren<MeshFilter>(true);
                MeshRenderer[] renderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
                if (filters.Length == 0 || renderers.Length == 0)
                {
                    Debug.LogError($"[WorkshopTools Validate] Missing MeshFilter/MeshRenderer on {path}");
                    errors++;
                }

                foreach (MeshRenderer mr in renderers)
                {
                    foreach (Material m in mr.sharedMaterials)
                    {
                        if (m == null || m.shader == null)
                        {
                            Debug.LogError($"[WorkshopTools Validate] Null material/shader on {path} -> {mr.name}");
                            errors++;
                        }
                    }
                }
            }

            Debug.Log($"[WorkshopTools Validate] Verified {prefabPaths.Count} prefab(s) with {errors} error(s).");
        }

        private static void RenderToolsPreviewScreenshot()
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            string dir = Path.GetDirectoryName(PreviewOutputPath);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

            int size = 1080;
            RenderTexture rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            tex.Apply();

            File.WriteAllBytes(PreviewOutputPath, tex.EncodeToPNG());

            cam.targetTexture = null;
            RenderTexture.active = prev;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);

            Debug.Log($"[WorkshopTools Preview] Saved {PreviewOutputPath}");
        }

        private static string SanitizeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name.Replace(' ', '_');
        }
    }
}
