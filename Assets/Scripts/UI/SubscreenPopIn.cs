using System.Collections;
using UnityEngine;

namespace CrazyRepair.UI
{
    /// <summary>
    /// Smoothly fades and pops in a subscreen or modal panel when enabled.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class SubscreenPopIn : MonoBehaviour
    {
        [SerializeField] private float duration = 0.20f;
        [SerializeField] private float startScale = 0.92f;

        private CanvasGroup canvasGroup;
        private Coroutine animRoutine;

        private void Awake()
        {
            canvasGroup = GetComponent<CanvasGroup>();
        }

        private void OnEnable()
        {
            if (CrazyRepair.Managers.ScreenTransitionManager.Instance != null &&
                CrazyRepair.Managers.ScreenTransitionManager.Instance.IsTransitioning)
            {
                return;
            }

            if (canvasGroup == null)
                canvasGroup = GetComponent<CanvasGroup>();

            if (animRoutine != null)
                StopCoroutine(animRoutine);

            animRoutine = StartCoroutine(PopInRoutine());
        }

        private IEnumerator PopInRoutine()
        {
            float t = 0f;
            Vector3 fromScale = Vector3.one * startScale;
            transform.localScale = fromScale;
            canvasGroup.alpha = 0f;

            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / duration);
                float eased = 1f - Mathf.Pow(1f - p, 3f);
                canvasGroup.alpha = eased;
                transform.localScale = Vector3.Lerp(fromScale, Vector3.one, eased);
                yield return null;
            }

            canvasGroup.alpha = 1f;
            transform.localScale = Vector3.one;
            animRoutine = null;
        }
    }
}
