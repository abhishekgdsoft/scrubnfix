using UnityEngine;

namespace CrazyRepair.RepairBackup
{
    /// <summary>
    /// Exclusively manages the four Brick Game visual states under Device3DStage:
    /// DirtyAssembled, DirtyExploded, CleanExploded, and CleanAssembled.
    /// Guarantees only one model is active at any time with identical local transforms (zero overlap).
    /// </summary>
    public class BrickGameStateController : MonoBehaviour
    {
        public enum ConsoleVisualState
        {
            DirtyAssembled = 0,
            DirtyExploded = 1,
            CleanExploded = 2,
            CleanAssembled = 3
        }

        [Header("State Prefabs (Identical Transform)")]
        [SerializeField] private GameObject dirtyAssembledPrefab;
        [SerializeField] private GameObject dirtyExplodedPrefab;
        [SerializeField] private GameObject cleanExplodedPrefab;
        [SerializeField] private GameObject cleanAssembledPrefab;

        [SerializeField] private ConsoleVisualState initialState = ConsoleVisualState.DirtyAssembled;

        private readonly GameObject[] instances = new GameObject[4];
        private ConsoleVisualState currentState;
        private bool initialized;

        public ConsoleVisualState CurrentState => currentState;
        public GameObject CleanAssembledPrefab => cleanAssembledPrefab;
        public GameObject ActiveModelInstance
        {
            get
            {
                EnsureInitialized();
                int idx = (int)currentState;
                return idx >= 0 && idx < instances.Length ? instances[idx] : null;
            }
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        public void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;

            // DestroyImmediate so EditMode preview child is gone before InitializeGadget scans
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                DestroyImmediate(transform.GetChild(i).gameObject);
            }

            SetState(initialState);
        }

        public void SetState(ConsoleVisualState state)
        {
            currentState = state;
            int targetIdx = (int)state;

            EnsureInstance(0, dirtyAssembledPrefab, "BrickGame_DirtyAssembled");
            EnsureInstance(1, dirtyExplodedPrefab, "BrickGame_DirtyExploded");
            EnsureInstance(2, cleanExplodedPrefab, "BrickGame_CleanExploded");
            EnsureInstance(3, cleanAssembledPrefab, "BrickGame_CleanAssembled");

            for (int i = 0; i < instances.Length; i++)
            {
                if (instances[i] != null)
                    instances[i].SetActive(i == targetIdx);
            }
        }

        private void EnsureInstance(int index, GameObject prefab, string instanceName)
        {
            if (instances[index] != null || prefab == null) return;

            GameObject inst = Instantiate(prefab, transform, false);
            inst.name = instanceName;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            inst.SetActive(false);
            instances[index] = inst;
        }
    }
}
