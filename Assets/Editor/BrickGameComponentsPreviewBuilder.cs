using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrazyRepair.Editor
{
    public static class BrickGameComponentsPreviewBuilder
    {
        private const string PreviewScenePath = "Assets/Scenes/BrickGameComponentsPreview.unity";
        private const string PreviewImagePath = @"C:\Users\ASUS\.gemini\antigravity\brain\cea1ac61-a63f-4cc7-b537-63622096d960\scratch\previews\BrickGameComponents_Preview.png";

        [MenuItem("Crazy Repair/Devices/Build BrickGame Components Preview")]
        public static void BuildAndRender()
        {
            BrickGameAndMatImporter.EnsureMatAndDevicesReady();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.80f, 0.84f, 0.92f);
            RenderSettings.ambientEquatorColor = new Color(0.65f, 0.62f, 0.58f);
            RenderSettings.ambientGroundColor = new Color(0.40f, 0.34f, 0.28f);

            GameObject keyLightGo = new GameObject("Key Directional Light");
            Light keyLight = keyLightGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(1f, 0.96f, 0.90f);
            keyLight.intensity = 1.6f;
            keyLight.shadows = LightShadows.Soft;
            keyLightGo.transform.rotation = Quaternion.Euler(45f, -35f, 0f);

            GameObject camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            Camera cam = camGo.GetComponent<Camera>();
            cam.orthographic = false;
            cam.fieldOfView = 35f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 20f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.14f, 0.16f, 0.24f, 1f);
            camGo.transform.position = new Vector3(0.18f, 0.22f, -0.34f);
            camGo.transform.LookAt(new Vector3(0f, 0f, -0.02f));

            GameObject explodedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BrickGameAndMatImporter.DirtyExplodedPrefabPath);
            if (explodedPrefab == null)
            {
                Debug.LogError("[ComponentsPreview] Missing BrickGame_DirtyExploded_Prefab!");
                return;
            }

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(explodedPrefab);
            inst.name = "BrickGame_DirtyExploded_Inspect";
            inst.transform.position = Vector3.zero;
            inst.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            EditorSceneManager.SaveScene(scene, PreviewScenePath);

            // Render screenshot for visual verification
            string dir = Path.GetDirectoryName(PreviewImagePath);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            RenderTexture rt = new RenderTexture(1080, 1080, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(1080, 1080, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, 1080, 1080), 0, 0);
            tex.Apply();
            File.WriteAllBytes(PreviewImagePath, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = prev;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);

            Debug.Log("[ComponentsPreview] Built and rendered: " + PreviewImagePath);
        }
    }
}
