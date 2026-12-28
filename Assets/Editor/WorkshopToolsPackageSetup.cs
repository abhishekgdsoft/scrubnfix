using System.Threading;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace CrazyRepair.Editor
{
    public static class WorkshopToolsPackageSetup
    {
        [MenuItem("Crazy Repair/Tools/1. Install glTFast Package")]
        public static void InstallGltfFastPackage()
        {
            Debug.Log("[WorkshopTools] Requesting com.unity.cloud.gltfast via UPM...");
            AddRequest req = Client.Add("com.unity.cloud.gltfast");
            while (!req.IsCompleted)
            {
                Thread.Sleep(100);
            }

            if (req.Status == StatusCode.Success)
            {
                Debug.Log($"[WorkshopTools] Installed {req.Result.packageId} cleanly.");
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            }
            else
            {
                Debug.LogError($"[WorkshopTools] Failed to install glTFast: {req.Error?.message}");
            }
        }

        [MenuItem("Crazy Repair/Tools/Inspect Imported GLBs")]
        public static void InspectImportedGlbs()
        {
            string[] paths =
            {
                "Assets/Models/Tools/workshop_screwdriver.glb",
                "Assets/Models/Tools/workshop_cleaning_sponge.glb",
                "Assets/Models/Tools/workshop_magnifying_glass.glb",
                "Assets/Models/Tools/workshop_screw_bowl.glb"
            };

            foreach (string p in paths)
            {
                Object main = AssetDatabase.LoadMainAssetAtPath(p);
                Object[] all = AssetDatabase.LoadAllAssetsAtPath(p);
                Debug.Log($"[WorkshopTools] {p} -> Main={(main != null ? main.GetType().Name : "null")}, SubAssets={all.Length}");
                foreach (Object obj in all)
                {
                    if (obj == null) continue;
                    Debug.Log($"   - {obj.name} ({obj.GetType().Name})");
                }
            }
        }
    }
}
