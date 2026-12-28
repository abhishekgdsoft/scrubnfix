using System;
using CrazyRepair.Managers;
using UnityEngine;

namespace CrazyRepair.Clock
{
    /// <summary>
    /// Tracks 0..1 cleaning progress on an individual clock part.
    /// - Rear_Shell: fades clock_dirt_overlay_casing alpha to 0 and blends to clean red material.
    /// - Other dirty parts: crossfade broken material to the matching correct material.
    /// Fires OnCleanThresholdReached at 95%.
    /// </summary>
    public class WipeCleaner : MonoBehaviour
    {
        public const float CleanThreshold = 0.95f;

        [SerializeField] private Renderer targetRenderer;
        [SerializeField] private Material brokenMaterial;
        [SerializeField] private Material cleanMaterial;
        [SerializeField] private Material dirtOverlayMaterial;
        [SerializeField] private bool isCasingWithOverlay;

        private float cleanAmount;
        private bool completed;

        public float CleanAmount => cleanAmount;
        public bool IsCleaned => completed;

        public event Action<WipeCleaner> OnCleanCompleted;
        public event Action<WipeCleaner, float> OnCleanProgress;

        public void Initialize(Renderer rend, Material brokenMat, Material cleanMat, Material overlayMat = null)
        {
            targetRenderer = rend;
            brokenMaterial = brokenMat;
            cleanMaterial = cleanMat;
            dirtOverlayMaterial = overlayMat;
            isCasingWithOverlay = overlayMat != null;
        }

        public void AddScrubAmount(float delta)
        {
            if (completed || delta <= 0f) return;
            cleanAmount = Mathf.Clamp01(cleanAmount + delta);

            if (targetRenderer != null && brokenMaterial != null && cleanMaterial != null)
            {
                targetRenderer.material.Lerp(brokenMaterial, cleanMaterial, cleanAmount);
            }

            if (isCasingWithOverlay && dirtOverlayMaterial != null && dirtOverlayMaterial.HasProperty("_BaseColor"))
            {
                Color c = dirtOverlayMaterial.GetColor("_BaseColor");
                c.a = Mathf.Clamp01(1f - cleanAmount);
                dirtOverlayMaterial.SetColor("_BaseColor", c);
            }

            OnCleanProgress?.Invoke(this, cleanAmount);

            if (cleanAmount >= CleanThreshold && !completed)
            {
                completed = true;
                cleanAmount = 1f;
                if (targetRenderer != null && cleanMaterial != null)
                    targetRenderer.sharedMaterial = cleanMaterial;
                if (Application.isPlaying)
                {
                    RepairAudioManager.EnsureInstance().PlayCleanCompleteDing();
                    HapticFeedbackManager.EnsureInstance().PlaySnap();
                }
                OnCleanCompleted?.Invoke(this);
            }
        }
    }
}
