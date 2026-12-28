using UnityEngine;

namespace CrazyRepair.CameraLevel
{
    public enum CameraFixType
    {
        Clean,
        Replace,
        Reattach,
        Reset,
        Straighten,
        Reseat,
        CloseAndLatch
    }

    /// <summary>
    /// Extensible ScriptableObject describing a single repairable fault on a device.
    /// Axis is stored in data so glTFast Z-axis flips can be tuned per part without code changes.
    /// </summary>
    [CreateAssetMenu(fileName = "CameraFault_", menuName = "ScrubNFix/Camera/Fault Data")]
    public class CameraFaultData : ScriptableObject
    {
        public string id;
        public string displayName;
        public string brokenNodeName;
        public string correctNodeName;
        public CameraFixType fixType = CameraFixType.Replace;
        public bool requiresFlashReveal;
        public string hint;
        public Vector3 localAxis = Vector3.forward;
        public float holdDuration = 1.0f;
    }
}
