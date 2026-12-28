using UnityEngine;

namespace CrazyRepair.RepairBackup
{
    /// <summary>
    /// Trigger zone placed at an individual back-cover screw head on the Brick Game console.
    /// Visualizes a debug highlight when touched by the ScrewdriverTipSensor (no animation).
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public class ScrewInteractionZone : MonoBehaviour
    {
        [SerializeField] private string screwId = "Screw_1";
        [SerializeField] private MeshRenderer screwRenderer;
        [SerializeField] private Color highlightEmissionColor = new Color(0.15f, 0.95f, 0.35f, 1f);

        private bool isTipInside;
        private bool firstScrewGuide;
        private MaterialPropertyBlock propBlock;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private Color originalBaseColor = new Color(0.705f, 0.729f, 0.769f, 1f);
        private bool cachedBaseColor;

        public string ScrewId => screwId;
        public bool IsTipInside => isTipInside;

        public void Configure(string id, MeshRenderer targetRenderer)
        {
            screwId = id;
            screwRenderer = targetRenderer;
        }

        private void Awake()
        {
            SphereCollider col = GetComponent<SphereCollider>();
            if (col != null)
            {
                col.isTrigger = true;
                if (col.radius < 0.022f) col.radius = 0.022f;
            }
            propBlock = new MaterialPropertyBlock();
            if (screwRenderer != null && screwRenderer.sharedMaterial != null && screwRenderer.sharedMaterial.HasProperty(BaseColorId))
            {
                originalBaseColor = screwRenderer.sharedMaterial.GetColor(BaseColorId);
                cachedBaseColor = true;
            }
        }

        /// <summary>
        /// Enables a one-time pulsing cyan/amber guide on the first screw so new players immediately see where to place the screwdriver tip.
        /// Automatically clears once the tip engages or the first screw is removed.
        /// </summary>
        public void SetFirstScrewGuide(bool active)
        {
            if (firstScrewGuide == active) return;
            firstScrewGuide = active;
            if (!active && !isTipInside)
                ApplyVisualColor(false, Color.black, 0f);
        }

        private void Update()
        {
            if (!firstScrewGuide || isTipInside || screwRenderer == null) return;
            float pulse = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4.5f));
            ApplyVisualColor(true, new Color(0.20f, 0.90f, 1.0f, 1f), pulse * 0.85f);
        }

        /// <summary>
        /// Highlights the screw head bright green when the screwdriver tip enters its trigger sphere.
        /// </summary>
        public void SetTipHighlighted(bool active)
        {
            if (isTipInside == active) return;
            isTipInside = active;

            if (active)
                ApplyVisualColor(true, highlightEmissionColor, 0.6f);
            else
                ApplyVisualColor(false, Color.black, 0f);
        }

        private void ApplyVisualColor(bool highlighted, Color emissionColor, float emissionIntensity)
        {
            if (screwRenderer == null) return;
            if (propBlock == null) propBlock = new MaterialPropertyBlock();

            screwRenderer.GetPropertyBlock(propBlock);
            if (highlighted)
            {
                propBlock.SetColor(BaseColorId, Color.Lerp(originalBaseColor, emissionColor, 0.75f));
                propBlock.SetColor(EmissionColorId, emissionColor * emissionIntensity);
            }
            else
            {
                propBlock.SetColor(BaseColorId, cachedBaseColor ? originalBaseColor : Color.white);
                propBlock.SetColor(EmissionColorId, Color.black);
            }
            screwRenderer.SetPropertyBlock(propBlock);
        }

        private void OnDrawGizmos()
        {
            SphereCollider col = GetComponent<SphereCollider>();
            if (col == null) return;
            Gizmos.color = isTipInside ? Color.green : new Color(0.1f, 0.85f, 1f, 0.85f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireSphere(col.center, col.radius);
        }
    }
}
