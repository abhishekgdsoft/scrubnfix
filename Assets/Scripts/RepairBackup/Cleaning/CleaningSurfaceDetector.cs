using UnityEngine;

namespace CrazyRepair.RepairBackup.Cleaning
{
    /// <summary>
    /// Provides exact mesh UV hit detection (RaycastHit.textureCoord) via a non-convex MeshCollider
    /// kept disabled at rest so it never interferes with Physics.ComputePenetration or other colliders.
    /// </summary>
    public class CleaningSurfaceDetector : MonoBehaviour
    {
        private MeshCollider surfaceCollider;

        public void Initialize(Mesh sourceMesh)
        {
            if (sourceMesh == null) return;

            Transform existing = transform.Find("CleaningSurfaceCollider");
            GameObject colGo = existing != null ? existing.gameObject : new GameObject("CleaningSurfaceCollider");
            colGo.transform.SetParent(transform, false);
            colGo.transform.localPosition = Vector3.zero;
            colGo.transform.localRotation = Quaternion.identity;
            colGo.transform.localScale = Vector3.one;

            surfaceCollider = colGo.GetComponent<MeshCollider>();
            if (surfaceCollider == null) surfaceCollider = colGo.AddComponent<MeshCollider>();
            surfaceCollider.convex = false;
            surfaceCollider.sharedMesh = sourceMesh;
            surfaceCollider.enabled = false;
        }

        public bool RaycastSurfaceUV(Ray ray, float maxDistance, out Vector2 uv, out Vector3 hitPoint, out Vector3 hitNormal)
        {
            uv = Vector2.zero;
            hitPoint = Vector3.zero;
            hitNormal = Vector3.up;

            if (surfaceCollider == null || surfaceCollider.sharedMesh == null)
                return false;

            surfaceCollider.enabled = true;
            bool hitOk = surfaceCollider.Raycast(ray, out RaycastHit hit, maxDistance);
            surfaceCollider.enabled = false;

            if (!hitOk) return false;

            uv = hit.textureCoord;
            hitPoint = hit.point;
            hitNormal = hit.normal;
            return true;
        }
    }
}
