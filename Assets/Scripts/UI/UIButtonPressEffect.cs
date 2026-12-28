using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CrazyRepair.UI
{
    /// <summary>
    /// Adds a smooth press-down and springy cartoon bounce animation to every UI Button click.
    /// </summary>
    public class UIButtonPressEffect : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerClickHandler
    {
        [SerializeField] private float pressedScale = 0.91f;
        [SerializeField] private float overshootScale = 1.07f;
        [SerializeField] private float pressSpeed = 20f;
        [SerializeField] private float bounceDuration = 0.22f;

        private Vector3 baseScale;
        private bool isPressed;
        private bool initialized;
        private Coroutine bounceRoutine;

        private void Awake()
        {
            baseScale = transform.localScale;
            initialized = true;
        }

        private void OnEnable()
        {
            if (initialized)
                transform.localScale = baseScale;
            isPressed = false;
        }

        private void Update()
        {
            if (!initialized || bounceRoutine != null)
                return;

            Vector3 target = isPressed ? baseScale * pressedScale : baseScale;
            transform.localScale = Vector3.Lerp(transform.localScale, target, Time.unscaledDeltaTime * pressSpeed);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (bounceRoutine != null)
            {
                StopCoroutine(bounceRoutine);
                bounceRoutine = null;
            }
            isPressed = true;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            isPressed = false;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            isPressed = false;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            isPressed = false;
            if (gameObject.activeInHierarchy)
            {
                if (bounceRoutine != null) StopCoroutine(bounceRoutine);
                bounceRoutine = StartCoroutine(ClickBounceRoutine());
            }
        }

        private IEnumerator ClickBounceRoutine()
        {
            float half = bounceDuration * 0.45f;
            float rest = bounceDuration - half;

            Vector3 start = transform.localScale;
            Vector3 peak = baseScale * overshootScale;
            float t = 0f;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / half);
                float eased = 1f - Mathf.Pow(1f - p, 2f);
                transform.localScale = Vector3.Lerp(start, peak, eased);
                yield return null;
            }

            t = 0f;
            while (t < rest)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / rest);
                float eased = 1f - Mathf.Pow(1f - p, 3f);
                transform.localScale = Vector3.Lerp(peak, baseScale, eased);
                yield return null;
            }

            transform.localScale = baseScale;
            bounceRoutine = null;
        }
    }
}
