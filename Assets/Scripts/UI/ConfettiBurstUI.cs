using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CrazyRepair.UI
{
    /// <summary>
    /// Lightweight mobile-friendly UI confetti burst for Repair Complete popups.
    /// Spawns colorful cartoon confetti pieces that pop upward and flutter down cleanly.
    /// </summary>
    public class ConfettiBurstUI : MonoBehaviour
    {
        private static readonly Color[] Palette =
        {
            new Color(1.00f, 0.84f, 0.16f, 1f),
            new Color(0.20f, 0.86f, 0.34f, 1f),
            new Color(0.24f, 0.68f, 1.00f, 1f),
            new Color(1.00f, 0.36f, 0.52f, 1f),
            new Color(0.76f, 0.42f, 1.00f, 1f)
        };

        [SerializeField] private int pieceCount = 26;
        [SerializeField] private float duration = 1.25f;

        private readonly List<RectTransform> pieces = new List<RectTransform>();
        private Coroutine burstRoutine;

        public void PlayBurst()
        {
            if (!gameObject.activeInHierarchy) return;
            if (burstRoutine != null) StopCoroutine(burstRoutine);
            burstRoutine = StartCoroutine(BurstRoutine());
        }

        private IEnumerator BurstRoutine()
        {
            EnsurePool();

            Vector2[] velocities = new Vector2[pieces.Count];
            float[] rotSpeeds = new float[pieces.Count];
            Color[] baseColors = new Color[pieces.Count];

            for (int i = 0; i < pieces.Count; i++)
            {
                RectTransform p = pieces[i];
                p.gameObject.SetActive(true);
                p.anchoredPosition = new Vector2(Random.Range(-60f, 60f), Random.Range(-20f, 30f));
                p.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                p.localScale = Vector3.one * Random.Range(0.75f, 1.25f);

                float angle = Random.Range(35f, 145f) * Mathf.Deg2Rad;
                float speed = Random.Range(420f, 860f);
                velocities[i] = new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed);
                rotSpeeds[i] = Random.Range(-360f, 360f);

                Image img = p.GetComponent<Image>();
                baseColors[i] = Palette[i % Palette.Length];
                img.color = baseColors[i];
            }

            float gravity = -1250f;
            float t = 0f;
            while (t < duration)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                float fadeStart = duration * 0.65f;
                float alpha = t > fadeStart ? Mathf.Clamp01(1f - (t - fadeStart) / (duration - fadeStart)) : 1f;

                for (int i = 0; i < pieces.Count; i++)
                {
                    velocities[i].y += gravity * dt;
                    velocities[i].x *= (1f - 1.2f * dt);
                    pieces[i].anchoredPosition += velocities[i] * dt;
                    pieces[i].Rotate(0f, 0f, rotSpeeds[i] * dt);

                    Image img = pieces[i].GetComponent<Image>();
                    Color c = baseColors[i];
                    c.a = alpha;
                    img.color = c;
                }
                yield return null;
            }

            foreach (RectTransform p in pieces)
            {
                p.gameObject.SetActive(false);
            }
            burstRoutine = null;
        }

        private void EnsurePool()
        {
            while (pieces.Count < pieceCount)
            {
                GameObject go = new GameObject("Confetti_" + pieces.Count, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(transform, false);
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(18f, 12f);
                Image img = go.GetComponent<Image>();
                img.raycastTarget = false;
                go.SetActive(false);
                pieces.Add(rt);
            }
        }
    }
}
