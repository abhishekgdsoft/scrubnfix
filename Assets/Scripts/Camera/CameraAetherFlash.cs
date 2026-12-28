using System;
using System.Collections;
using System.Collections.Generic;
using CrazyRepair.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CrazyRepair.CameraLevel
{
    /// <summary>
    /// Fantasy "Aether Flash" reveal mechanic for Level 4 Camera:
    /// - Triggered via the round Flash HUD button or tapping Flash_Unit directly.
    /// - Flashes screen white for 0.15s + pop sound, pulses HDR cyan emission on the 4 Glow_*
    ///   damage reveal nodes for 4s then fades out, with an 8s cooldown countdown.
    /// - Unlocks Flash-gated faults (Lens_Glass_Front, Shutter_Spring, Advance_Gear_2).
    /// </summary>
    public class CameraAetherFlash : MonoBehaviour
    {
        [SerializeField] private float whiteFlashDuration = 0.15f;
        [SerializeField] private float revealDuration = 4.0f;
        [SerializeField] private float cooldownDuration = 8.0f;

        private readonly List<Renderer> glowRenderers = new List<Renderer>();
        private readonly List<Material> glowMaterials = new List<Material>();
        private CameraController cameraCtrl;
        private Image whiteOverlay;
        private Button flashButton;
        private Image flashCooldownFill;
        private TextMeshProUGUI flashCooldownText;
        private float cooldownRemaining;
        private bool hasFiredOnce;
        private Coroutine revealRoutine;

        public bool HasFiredOnce => hasFiredOnce;
        public float CooldownRemaining => cooldownRemaining;
        public bool IsReady => cooldownRemaining <= 0f;

        public event Action OnFlashRevealed;

        public void Initialize(CameraController ctrl, Button btn, Image cooldownFill, TextMeshProUGUI cooldownLbl)
        {
            cameraCtrl = ctrl;
            flashButton = btn;
            flashCooldownFill = cooldownFill;
            flashCooldownText = cooldownLbl;

            CacheGlowNodes();
            EnsureWhiteOverlay();

            if (flashButton != null)
            {
                flashButton.onClick.RemoveListener(TriggerFlash);
                flashButton.onClick.AddListener(TriggerFlash);
            }
            UpdateCooldownUI();
        }

        private void CacheGlowNodes()
        {
            glowRenderers.Clear();
            glowMaterials.Clear();
            if (cameraCtrl == null) return;

            for (int i = 0; i < CameraController.GlowNodeNames.Length; i++)
            {
                Transform t = cameraCtrl.GetNode(CameraController.GlowNodeNames[i]);
                if (t == null) continue;
                Renderer r = t.GetComponent<Renderer>();
                if (r == null) continue;
                Material m = r.material;
                m.EnableKeyword("_EMISSION");
                glowRenderers.Add(r);
                glowMaterials.Add(m);
                r.enabled = false;
            }
        }

        private void EnsureWhiteOverlay()
        {
            if (whiteOverlay != null) return;
            GameObject canvasGo = GameObject.Find("CameraHUDCanvas");
            Canvas canvas = canvasGo != null ? canvasGo.GetComponent<Canvas>() : FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            GameObject go = new GameObject("AetherWhiteFlashOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(canvas.transform, false);
            go.transform.SetAsLastSibling();
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            whiteOverlay = go.GetComponent<Image>();
            whiteOverlay.color = new Color(0.92f, 0.99f, 1f, 0f);
            whiteOverlay.raycastTarget = false;
            go.SetActive(false);
        }

        public void TriggerFlash()
        {
            if (!IsReady) return;
            cooldownRemaining = cooldownDuration;
            hasFiredOnce = true;

            if (Application.isPlaying)
            {
                try
                {
                    RepairAudioManager.EnsureInstance().PlayScrewPop();
                    HapticFeedbackManager.EnsureInstance().PlaySnap();
                }
                catch { }
            }

            if (revealRoutine != null) StopCoroutine(revealRoutine);
            revealRoutine = StartCoroutine(FlashAndRevealRoutine());
            OnFlashRevealed?.Invoke();
        }

        public void PlayShutterFlashCut(float duration = 0.22f)
        {
            EnsureWhiteOverlay();
            if (whiteOverlay == null) return;
            StartCoroutine(QuickWhiteFlashRoutine(duration));
        }

        private IEnumerator FlashAndRevealRoutine()
        {
            EnsureWhiteOverlay();
            if (whiteOverlay != null)
            {
                whiteOverlay.gameObject.SetActive(true);
                whiteOverlay.transform.SetAsLastSibling();
                float ft = 0f;
                while (ft < whiteFlashDuration)
                {
                    ft += Time.unscaledDeltaTime;
                    float a = 1f - Mathf.Clamp01(ft / whiteFlashDuration);
                    whiteOverlay.color = new Color(0.90f, 0.99f, 1f, a * 0.92f);
                    yield return null;
                }
                whiteOverlay.color = new Color(0.90f, 0.99f, 1f, 0f);
                whiteOverlay.gameObject.SetActive(false);
            }

            for (int i = 0; i < glowRenderers.Count; i++)
                if (glowRenderers[i] != null) glowRenderers[i].enabled = true;

            float t = 0f;
            Color cyanHdr = new Color(0.18f, 0.95f, 1.0f, 1f);
            while (t < revealDuration)
            {
                t += Time.unscaledDeltaTime;
                float fadeOut = t > revealDuration - 0.8f ? Mathf.Clamp01((revealDuration - t) / 0.8f) : 1f;
                float pulse = (0.65f + 0.35f * Mathf.Sin(t * 7.5f)) * fadeOut;
                Color emis = cyanHdr * (pulse * 3.2f);
                for (int i = 0; i < glowMaterials.Count; i++)
                {
                    Material m = glowMaterials[i];
                    if (m == null) continue;
                    if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emis);
                    Color baseCol = new Color(0.25f, 0.96f, 1f, pulse);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
                    m.color = baseCol;
                }
                yield return null;
            }

            for (int i = 0; i < glowRenderers.Count; i++)
                if (glowRenderers[i] != null) glowRenderers[i].enabled = false;
            revealRoutine = null;
        }

        private IEnumerator QuickWhiteFlashRoutine(float dur)
        {
            whiteOverlay.gameObject.SetActive(true);
            whiteOverlay.transform.SetAsLastSibling();
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float a = 1f - Mathf.Clamp01(t / dur);
                whiteOverlay.color = new Color(1f, 1f, 1f, a);
                yield return null;
            }
            whiteOverlay.color = new Color(1f, 1f, 1f, 0f);
            whiteOverlay.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (cooldownRemaining > 0f)
            {
                cooldownRemaining = Mathf.Max(0f, cooldownRemaining - Time.unscaledDeltaTime);
                UpdateCooldownUI();
            }
        }

        private void UpdateCooldownUI()
        {
            if (flashButton != null) flashButton.interactable = IsReady;
            if (flashCooldownFill != null)
                flashCooldownFill.fillAmount = cooldownDuration > 0f ? Mathf.Clamp01(cooldownRemaining / cooldownDuration) : 0f;
            if (flashCooldownText != null)
                flashCooldownText.text = IsReady ? "FLASH" : $"{Mathf.CeilToInt(cooldownRemaining)}s";
        }
    }
}
