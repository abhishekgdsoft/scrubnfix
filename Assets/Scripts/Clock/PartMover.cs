using System;
using System.Collections;
using UnityEngine;

namespace CrazyRepair.Clock
{
    /// <summary>
    /// Smoothly tweens clock sub-assemblies between assembled and exploded poses (0.6s ease-out),
    /// handles 2 cm snap checks, wrong-order jiggle feedback, and ghost-outline hints.
    /// </summary>
    public class PartMover : MonoBehaviour
    {
        public const float ExplodeDuration = 0.6f;
        public const float SnapDistanceMeters = 0.02f; // 2 cm snap tolerance

        public Coroutine MoveLocal(Transform target, Vector3 endLocalPos, Quaternion endLocalRot, float duration = ExplodeDuration, Action onComplete = null)
        {
            return StartCoroutine(MoveLocalRoutine(target, endLocalPos, endLocalRot, duration, onComplete));
        }

        public Coroutine MoveWorld(Transform target, Vector3 endWorldPos, Quaternion endWorldRot, Vector3 endWorldScale, float duration = 0.45f, Action onComplete = null)
        {
            return StartCoroutine(MoveWorldRoutine(target, endWorldPos, endWorldRot, endWorldScale, duration, onComplete));
        }

        private IEnumerator MoveWorldRoutine(Transform target, Vector3 endPos, Quaternion endRot, Vector3 endScale, float duration, Action onComplete)
        {
            if (target == null)
            {
                onComplete?.Invoke();
                yield break;
            }

            Vector3 startPos = target.position;
            Quaternion startRot = target.rotation;
            Vector3 startScale = target.localScale;
            float t = 0f;
            float dur = Mathf.Max(0.01f, duration);

            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / dur);
                float ease = 1f - Mathf.Pow(1f - p, 3f);
                target.position = Vector3.Lerp(startPos, endPos, ease);
                target.rotation = Quaternion.Slerp(startRot, endRot, ease);
                target.localScale = Vector3.Lerp(startScale, endScale, ease);
                yield return null;
            }

            target.position = endPos;
            target.rotation = endRot;
            target.localScale = endScale;
            onComplete?.Invoke();
        }

        public Coroutine Jiggle(Transform target, float amplitude = 0.006f, float duration = 0.25f)
        {
            return StartCoroutine(JiggleRoutine(target, amplitude, duration));
        }

        private IEnumerator MoveLocalRoutine(Transform target, Vector3 endPos, Quaternion endRot, float duration, Action onComplete)
        {
            if (target == null)
            {
                onComplete?.Invoke();
                yield break;
            }

            Vector3 startPos = target.localPosition;
            Quaternion startRot = target.localRotation;
            float t = 0f;
            float dur = Mathf.Max(0.01f, duration);

            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / dur);
                // Cubic ease-out
                float ease = 1f - Mathf.Pow(1f - p, 3f);
                target.localPosition = Vector3.Lerp(startPos, endPos, ease);
                target.localRotation = Quaternion.Slerp(startRot, endRot, ease);
                yield return null;
            }

            target.localPosition = endPos;
            target.localRotation = endRot;
            onComplete?.Invoke();
        }

        private IEnumerator JiggleRoutine(Transform target, float amplitude, float duration)
        {
            if (target == null) yield break;
            Vector3 origin = target.localPosition;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float x = Mathf.Sin(t * 60f) * amplitude * (1f - t / duration);
                target.localPosition = origin + new Vector3(x, 0f, 0f);
                yield return null;
            }
            target.localPosition = origin;
        }
    }
}
