using System.Collections;
using UnityEngine;

namespace CrazyRepair.UI
{
    /// <summary>
    /// Staggered pop-in entrance animation for HomeScene mode cards.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class HomeCardPopIn : MonoBehaviour
    {
        [SerializeField] private float delay = 0f;
        [SerializeField] private float duration = 0.36f;

        private CanvasGroup cg;
        private Vector3 baseScale;

        private void Awake()
        {
            cg = GetComponent<CanvasGroup>();
            baseScale = transform.localScale;
        }

        private void OnEnable()
        {
            StopAllCoroutines();
            StartCoroutine(AnimateIn());
        }

        private IEnumerator AnimateIn()
        {
            cg.alpha = 0f;
            transform.localScale = baseScale * 0.80f;

            if (delay > 0f)
                yield return new WaitForSecondsRealtime(delay);

            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / duration);
                // Smooth overshoot curve
                float s = 1f + 0.06f * Mathf.Sin(p * Mathf.PI);
                float eased = 1f - Mathf.Pow(1f - p, 3f);
                cg.alpha = eased;
                transform.localScale = baseScale * Mathf.Lerp(0.80f, s, eased);
                yield return null;
            }

            cg.alpha = 1f;
            transform.localScale = baseScale;
        }
    }
}
