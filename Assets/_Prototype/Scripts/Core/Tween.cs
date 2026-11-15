using System.Collections;
using UnityEngine;

namespace Prototype
{
    /// <summary>Tiny coroutine tweens so the prototype needs no tween library.</summary>
    public static class Tween
    {
        public static float Smooth(float x) => x * x * (3f - 2f * x);

        public static IEnumerator Move(Transform t, Vector3 to, float duration, float arc = 0f, bool local = false)
        {
            Vector3 from = local ? t.localPosition : t.position;
            for (float time = 0f; time < duration; time += Time.deltaTime)
            {
                float k = Smooth(time / duration);
                Vector3 p = Vector3.Lerp(from, to, k) + Vector3.up * (arc * 4f * k * (1f - k));
                if (local) t.localPosition = p; else t.position = p;
                yield return null;
            }
            if (local) t.localPosition = to; else t.position = to;
        }

        public static IEnumerator Scale(Transform t, Vector3 to, float duration)
        {
            Vector3 from = t.localScale;
            for (float time = 0f; time < duration; time += Time.deltaTime)
            {
                t.localScale = Vector3.LerpUnclamped(from, to, Smooth(time / duration));
                yield return null;
            }
            t.localScale = to;
        }

        /// <summary>Grow from zero with a small overshoot.</summary>
        public static IEnumerator Pop(Transform t, Vector3 target, float duration = 0.45f)
        {
            t.localScale = Vector3.zero;
            for (float time = 0f; time < duration; time += Time.deltaTime)
            {
                float x = time / duration;
                float k = 1f + 2.2f * Mathf.Pow(x - 1f, 3f) + 1.2f * Mathf.Pow(x - 1f, 2f);
                t.localScale = target * k;
                yield return null;
            }
            t.localScale = target;
        }
    }
}
