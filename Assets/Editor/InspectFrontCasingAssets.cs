using UnityEditor;
using UnityEngine;

namespace CrazyRepair.Editor
{
    public static class InspectFrontCasingAssets
    {
        public static void Run()
        {
            GameObject dirtyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BrickGameAndMatImporter.DirtyConsolePrefabPath);
            GameObject cleanPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BrickGameAndMatImporter.CleanConsolePrefabPath);

            MeshFilter dirtyMf = FindFrontCasing(dirtyPrefab);
            MeshFilter cleanMf = FindFrontCasing(cleanPrefab);

            LogMeshInfo("DIRTY Front_Casing_Shell", dirtyMf);
            LogMeshInfo("CLEAN Front_Casing_Shell", cleanMf);

            if (dirtyMf != null && cleanMf != null && dirtyMf.sharedMesh != null && cleanMf.sharedMesh != null)
            {
                Mesh dm = dirtyMf.sharedMesh;
                Mesh cm = cleanMf.sharedMesh;

                bool sameCounts = dm.vertexCount == cm.vertexCount && dm.triangles.Length == cm.triangles.Length;
                Vector2[] duv = dm.uv;
                Vector2[] cuv = cm.uv;

                Debug.Log($"[FrontCasingCompare] SameVertexAndTriCount={sameCounts} | dirtyUVs={duv.Length} | cleanUVs={cuv.Length}");

                if (duv.Length > 0 && cuv.Length > 0 && duv.Length == cuv.Length)
                {
                    float maxUvDiff = 0f;
                    Vector3[] dv = dm.vertices;
                    Vector3[] cv = cm.vertices;
                    float maxPosDiff = 0f;
                    for (int i = 0; i < duv.Length; i++)
                    {
                        float d = Vector2.Distance(duv[i], cuv[i]);
                        if (d > maxUvDiff) maxUvDiff = d;
                        float pd = Vector3.Distance(dv[i], cv[i]);
                        if (pd > maxPosDiff) maxPosDiff = pd;
                    }
                    Debug.Log($"[FrontCasingCompare] maxPosDiff={maxPosDiff:F6}, maxUvDiff={maxUvDiff:F6}");
                }
                else
                {
                    Debug.Log("[FrontCasingCompare] UV arrays differ or one model has no UVs.");
                }
            }
        }

        private static MeshFilter FindFrontCasing(GameObject root)
        {
            if (root == null) return null;
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.gameObject.name.Contains("Front_Casing_Shell"))
                    return mf;
            }
            return null;
        }

        private static void LogMeshInfo(string label, MeshFilter mf)
        {
            if (mf == null || mf.sharedMesh == null)
            {
                Debug.LogError($"[{label}] Missing MeshFilter or sharedMesh!");
                return;
            }

            Mesh m = mf.sharedMesh;
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            Material mat = mr != null ? mr.sharedMaterial : null;
            Texture tex = mat != null && mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
            Color col = mat != null && mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.clear;

            Vector2[] uv = m.uv;
            Vector2 uvMin = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 uvMax = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < uv.Length; i++)
            {
                if (uv[i].x < uvMin.x) uvMin.x = uv[i].x;
                if (uv[i].y < uvMin.y) uvMin.y = uv[i].y;
                if (uv[i].x > uvMax.x) uvMax.x = uv[i].x;
                if (uv[i].y > uvMax.y) uvMax.y = uv[i].y;
            }

            Debug.Log($"[{label}] verts={m.vertexCount}, tris={m.triangles.Length / 3}, submeshes={m.subMeshCount}, bounds={m.bounds.size:F4}, uvCount={uv.Length}, uvRange=({uvMin:F3}..{uvMax:F3}), localPos={mf.transform.localPosition:F4}, localScale={mf.transform.localScale:F4}");
            Debug.Log($"[{label} Material] name={(mat != null ? mat.name : "null")}, shader={(mat != null ? mat.shader.name : "null")}, baseColor={col}, baseMap={(tex != null ? $"{tex.name} ({tex.width}x{tex.height})" : "none")}");
        }
    }
}
