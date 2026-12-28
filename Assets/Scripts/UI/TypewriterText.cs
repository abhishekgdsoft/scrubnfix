using System.Collections;
using TMPro;
using UnityEngine;

namespace CrazyRepair.UI
{
    /// <summary>
    /// Reveals TextMeshPro text character by character while preserving rich text tags.
    /// </summary>
    [RequireComponent(typeof(TextMeshProUGUI))]
    public class TypewriterText : MonoBehaviour
    {
        [SerializeField] private float charactersPerSecond = 38f;
        [SerializeField] private float startDelay = 0.25f;

        private TextMeshProUGUI tmpText;
        private Coroutine typingRoutine;

        private void Awake()
        {
            tmpText = GetComponent<TextMeshProUGUI>();
        }

        private void OnEnable()
        {
            PlayTypewriter();
        }

        public void PlayTypewriter()
        {
            if (tmpText == null)
                tmpText = GetComponent<TextMeshProUGUI>();

            if (typingRoutine != null)
                StopCoroutine(typingRoutine);

            typingRoutine = StartCoroutine(TypeRoutine());
        }

        private IEnumerator TypeRoutine()
        {
            tmpText.ForceMeshUpdate();
            int totalVisible = tmpText.textInfo.characterCount;
            tmpText.maxVisibleCharacters = 0;

            if (startDelay > 0f)
                yield return new WaitForSeconds(startDelay);

            float delay = 1f / Mathf.Max(1f, charactersPerSecond);
            for (int i = 1; i <= totalVisible; i++)
            {
                tmpText.maxVisibleCharacters = i;
                yield return new WaitForSeconds(delay);
            }

            tmpText.maxVisibleCharacters = int.MaxValue;
            typingRoutine = null;
        }
    }
}
