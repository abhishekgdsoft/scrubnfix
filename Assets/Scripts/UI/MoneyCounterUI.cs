using System.Collections;
using CrazyRepair.Managers;
using TMPro;
using UnityEngine;

namespace CrazyRepair.UI
{
    /// <summary>
    /// Animates the money display with a bounce when the money amount changes.
    /// </summary>
    public class MoneyCounterUI : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI moneyText;
        [SerializeField] private float popScale = 1.15f;
        [SerializeField] private float popDuration = 0.25f;

        private Vector3 baseScale;
        private Coroutine popRoutine;

        private void Awake()
        {
            baseScale = transform.localScale;
        }

        private void OnEnable()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnMoneyChanged += HandleMoneyChanged;
                UpdateLabel(GameManager.Instance.CurrentMoney);
            }
        }

        private void OnDisable()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnMoneyChanged -= HandleMoneyChanged;
            }
        }

        private void HandleMoneyChanged(int newAmount)
        {
            UpdateLabel(newAmount);
            if (popRoutine != null) StopCoroutine(popRoutine);
            popRoutine = StartCoroutine(PopAnimation());
        }

        private void UpdateLabel(int amount)
        {
            if (moneyText != null)
            {
                moneyText.text = "$" + amount;
            }
        }

        private IEnumerator PopAnimation()
        {
            float half = popDuration * 0.5f;
            float t = 0f;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                transform.localScale = Vector3.Lerp(baseScale, baseScale * popScale, t / half);
                yield return null;
            }

            t = 0f;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                transform.localScale = Vector3.Lerp(baseScale * popScale, baseScale, t / half);
                yield return null;
            }

            transform.localScale = baseScale;
            popRoutine = null;
        }
    }
}
