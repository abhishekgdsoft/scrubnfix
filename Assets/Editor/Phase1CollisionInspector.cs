using UnityEditor;
using UnityEngine;

namespace CrazyRepair.Editor
{
    public static class Phase1CollisionInspector
    {
        public static void InspectAll()
        {
            InspectPrefab("Assets/Prefabs/Devices/BrickGame_Dirty_Prefab.prefab");
            InspectPrefab("Assets/Prefabs/Devices/BrickGame_Clean_Prefab.prefab");
            InspectPrefab("Assets/Prefabs/Tools/Screwdriver_Prefab.prefab");
        }

        private static void InspectPrefab(string path)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogError("[Phase1Inspect] Missing prefab: " + path);
                return;
            }

            Debug.Log($"=== INSPECT {path} ===");
            Collider[] rootCols = prefab.GetComponentsInChildren<Collider>(true);
            foreach (Collider c in rootCols)
            {
                Debug.Log($"  [Collider] {c.gameObject.name} -> {c.GetType().Name}, isTrigger={c.isTrigger}");
            }

            MeshFilter[] filters = prefab.GetComponentsInChildren<MeshFilter>(true);
            foreach (MeshFilter mf in filters)
            {
                if (mf.sharedMesh == null) continue;
                Bounds b = mf.sharedMesh.bounds;
                Matrix4x4 m = prefab.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                Vector3 centerInRoot = m.MultiplyPoint3x4(b.center);
                Vector3 sizeInRoot = Vector3.Scale(b.size, mf.transform.lossyScale);
                Debug.Log($"  [Mesh] {mf.gameObject.name} | center={centerInRoot:F4} | size={sizeInRoot:F4} | min={centerInRoot - sizeInRoot * 0.5f:F4} | max={centerInRoot + sizeInRoot * 0.5f:F4}");
            }
        }
    }
}
