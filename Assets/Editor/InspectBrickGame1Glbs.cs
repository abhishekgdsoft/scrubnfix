using UnityEditor;
using UnityEngine;

namespace CrazyRepair.Editor
{
    public static class InspectBrickGame1Glbs
    {
        public static void Run()
        {
            string[] glbs =
            {
                "Assets/Models/Devices/BrickGame/game_console.glb",
                "Assets/Models/Devices/BrickGame/game_console_dirty.glb",
                "Assets/Models/Devices/BrickGame/game_console_exploded.glb",
                "Assets/Models/Devices/BrickGame/game_console_dirty_exploded.glb"
            };

            foreach (string path in glbs)
            {
                GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Debug.Log($"=== GLB: {path} (loaded={(go != null)}) ===");
                if (go == null) continue;
                MeshRenderer[] mrs = go.GetComponentsInChildren<MeshRenderer>(true);
                Debug.Log($"  MeshRenderer count: {mrs.Length}");
                foreach (MeshRenderer mr in mrs)
                {
                    string matNames = "";
                    foreach (Material m in mr.sharedMaterials)
                    {
                        if (m == null) matNames += "null ";
                        else matNames += $"{m.name}(q={m.renderQueue}) ";
                    }
                    MeshFilter mf = mr.GetComponent<MeshFilter>();
                    Vector3 bCenter = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.center : Vector3.zero;
                    Debug.Log($"  - {mr.gameObject.name} | bCenter={bCenter:F4} | mats={matNames}");
                }
            }

            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/Materials/Devices/BrickGame" });
            Debug.Log($"=== Extracted BrickGame Materials ({matGuids.Length}) ===");
            foreach (string g in matGuids)
            {
                string mp = AssetDatabase.GUIDToAssetPath(g);
                Material m = AssetDatabase.LoadAssetAtPath<Material>(mp);
                if (m == null) continue;
                float surf = m.HasProperty("_Surface") ? m.GetFloat("_Surface") : -1f;
                Color col = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.clear;
                Texture tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                Debug.Log($"  - {m.name} | surface={surf} | q={m.renderQueue} | color={col} | tex={(tex != null ? tex.name : "none")}");
            }
        }
    }
}
