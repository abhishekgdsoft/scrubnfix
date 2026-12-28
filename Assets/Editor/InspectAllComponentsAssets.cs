using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CrazyRepair.Editor
{
    public static class InspectAllComponentsAssets
    {
        [MenuItem("CrazyRepair/Debug/Inspect All BrickGame Components")]
        public static void Run()
        {
            GameObject dirtyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BrickGameAndMatImporter.DirtyConsolePrefabPath);
            GameObject cleanPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BrickGameAndMatImporter.CleanConsolePrefabPath);

            Debug.Log($"[InspectAll] DirtyPrefab={(dirtyPrefab != null ? dirtyPrefab.name : "NULL")} | CleanPrefab={(cleanPrefab != null ? cleanPrefab.name : "NULL")}");
            if (dirtyPrefab == null || cleanPrefab == null) return;

            var dirtyMfs = dirtyPrefab.GetComponentsInChildren<MeshFilter>(true);
            var cleanMfs = cleanPrefab.GetComponentsInChildren<MeshFilter>(true);

            var cleanByName = new Dictionary<string, MeshFilter>();
            foreach (var cmf in cleanMfs)
            {
                if (!cleanByName.ContainsKey(cmf.gameObject.name))
                    cleanByName[cmf.gameObject.name] = cmf;
            }

            Debug.Log($"[InspectAll] DirtyMeshCount={dirtyMfs.Length} | CleanMeshCount={cleanMfs.Length}");

            foreach (var dmf in dirtyMfs)
            {
                string name = dmf.gameObject.name;
                cleanByName.TryGetValue(name, out MeshFilter cmf);

                Mesh dm = dmf.sharedMesh;
                Mesh cm = cmf != null ? cmf.sharedMesh : null;

                MeshRenderer dmr = dmf.GetComponent<MeshRenderer>();
                MeshRenderer cmr = cmf != null ? cmf.GetComponent<MeshRenderer>() : null;

                string geomMatch = "N/A";
                string uvMatch = "N/A";
                string dUvInfo = "none";
                string cUvInfo = "none";

                if (dm != null && cm != null)
                {
                    bool sameCounts = dm.vertexCount == cm.vertexCount && dm.triangles.Length == cm.triangles.Length && dm.subMeshCount == cm.subMeshCount;
                    Vector2[] duv = dm.uv;
                    Vector2[] cuv = cm.uv;

                    dUvInfo = DescribeUVs(duv);
                    cUvInfo = DescribeUVs(cuv);

                    if (sameCounts)
                    {
                        float maxPosDiff = 0f;
                        Vector3[] dv = dm.vertices;
                        Vector3[] cv = cm.vertices;
                        for (int i = 0; i < dv.Length; i++)
                        {
                            float pd = Vector3.Distance(dv[i], cv[i]);
                            if (pd > maxPosDiff) maxPosDiff = pd;
                        }
                        geomMatch = $"SameCounts(v={dm.vertexCount},t={dm.triangles.Length / 3},sub={dm.subMeshCount}) maxPosDiff={maxPosDiff:F5}";
                    }
                    else
                    {
                        geomMatch = $"MISMATCH D(v={dm.vertexCount},t={dm.triangles.Length / 3},sub={dm.subMeshCount}) vs C(v={cm.vertexCount},t={cm.triangles.Length / 3},sub={cm.subMeshCount})";
                    }

                    if (duv.Length > 0 && cuv.Length > 0 && duv.Length == cuv.Length)
                    {
                        float maxUvDiff = 0f;
                        for (int i = 0; i < duv.Length; i++)
                        {
                            float ud = Vector2.Distance(duv[i], cuv[i]);
                            if (ud > maxUvDiff) maxUvDiff = ud;
                        }
                        uvMatch = $"SameLen({duv.Length}) maxUvDiff={maxUvDiff:F5}";
                    }
                    else
                    {
                        uvMatch = $"DIFF D_uv={duv.Length} C_uv={cuv.Length}";
                    }
                }
                else
                {
                    geomMatch = dm == null ? "DirtyMesh=NULL" : "CleanMesh=NULL";
                }

                string dMatStr = DescribeMaterials(dmr);
                string cMatStr = DescribeMaterials(cmr);

                Debug.Log(
                    $"[COMP] {name}\n" +
                    $"  Geom: {geomMatch}\n" +
                    $"  UV:   {uvMatch} | D:{dUvInfo} | C:{cUvInfo}\n" +
                    $"  DMat: {dMatStr}\n" +
                    $"  CMat: {cMatStr}");
            }
        }

        private static string DescribeUVs(Vector2[] uv)
        {
            if (uv == null || uv.Length == 0) return "len=0";
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < uv.Length; i++)
            {
                if (uv[i].x < min.x) min.x = uv[i].x;
                if (uv[i].y < min.y) min.y = uv[i].y;
                if (uv[i].x > max.x) max.x = uv[i].x;
                if (uv[i].y > max.y) max.y = uv[i].y;
            }
            bool zeroArea = Vector2.Distance(min, max) < 0.001f;
            return $"len={uv.Length} ({min.x:F3},{min.y:F3})..({max.x:F3},{max.y:F3}){(zeroArea ? " [DEGENERATE]" : "")}";
        }

        private static string DescribeMaterials(MeshRenderer mr)
        {
            if (mr == null) return "NoRenderer";
            Material[] mats = mr.sharedMaterials;
            if (mats == null || mats.Length == 0) return "NoMats";
            var parts = new List<string>();
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null)
                {
                    parts.Add($"[{i}]NULL");
                    continue;
                }
                Texture baseMap = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                Color baseCol = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.clear;
                float smooth = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : -1f;
                float metal = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : -1f;
                Texture bump = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
                parts.Add($"[{i}]{m.name}({m.shader.name}) col=({baseCol.r:F2},{baseCol.g:F2},{baseCol.b:F2}) map={(baseMap != null ? $"{baseMap.name}({baseMap.width}x{baseMap.height})" : "none")} met={metal:F2} sm={smooth:F2} bump={(bump != null ? bump.name : "none")}");
            }
            return string.Join(" | ", parts);
        }
    }
}
