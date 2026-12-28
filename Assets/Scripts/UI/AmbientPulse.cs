using UnityEngine;
using UnityEngine.UI;

namespace CrazyRepair.UI
{
    /// <summary>
    /// Gently pulses alpha/scale on ambient lighting or sparkle accents.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class AmbientPulse : MonoBehaviour
    {
        [SerializeField] private float speed = 1.6f;
        [SerializeField] private float minAlpha = 0.65f;
        [SerializeField] private float maxAlpha = 1.0f;

        private Image targetImage;
        private Color baseColor;

        private void Awake()
        {
            targetImage = GetComponent<Image>();
            baseColor = targetImage.color;
        }

        private void Update()
        {
            float t = (Mathf.Sin(Time.unscaledTime * speed) + 1f) * 0.5f;
            float a = Mathf.Lerp(minAlpha, maxAlpha, t);
            targetImage.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * a);
        }
    }
}
