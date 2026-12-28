using CrazyRepair.Repair;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CrazyRepair.Editor
{
    public static class DiagnoseBrickGameInput
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/ReassembleScene.unity", OpenSceneMode.Single);
            Camera cam = Camera.main;
            GameObject dev = GameObject.Find("Device3DStage");
            if (cam == null || dev == null)
            {
                Debug.LogError($"[Diagnose] cam={cam}, dev={dev}");
                return;
            }

            Interactable3DObject obj = dev.GetComponent<Interactable3DObject>();
            BrickGameStateController state = dev.GetComponent<BrickGameStateController>();
            Collider[] cols = dev.GetComponentsInChildren<Collider>(true);
            Debug.Log($"[Diagnose] Interactable3DObject={(obj != null ? obj.Mode.ToString() : "NULL")}, StateCtrl={(state != null ? "OK" : "NULL")}, Colliders={cols.Length}");
            foreach (Collider c in cols)
                Debug.Log($"  - {c.name}: {c.GetType().Name}, enabled={c.enabled}, isTrigger={c.isTrigger}");

            Vector3 screenPt = cam.WorldToScreenPoint(dev.transform.position);
            Ray ray = cam.ScreenPointToRay(screenPt);
            Physics.SyncTransforms();
            if (Physics.Raycast(ray, out RaycastHit hit, 10f))
                Debug.Log($"[Diagnose] Raycast HIT: {hit.collider.name} (isChildOfDev={hit.transform.IsChildOf(dev.transform)})");
            else
                Debug.LogError($"[Diagnose] Raycast MISSED Device3DStage at screenPt={screenPt}!");
        }
    }
}
