using System;
using System.Collections;
using UnityEngine;

namespace ClimbPole
{
    /// <summary>Tiny coroutine tween helpers (no external dependencies).</summary>
    public static class Anim
    {
        public static float OutCubic(float t) { return 1f - Mathf.Pow(1f - t, 3f); }
        public static float InCubic(float t) { return t * t * t; }
        public static float InOutCubic(float t)
        {
            return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
        }
        public static float OutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }
        public static float OutElastic(float t)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            const float c4 = (2f * Mathf.PI) / 3f;
            return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
        }

        public static IEnumerator Ease(float duration, Action<float> onUpdate,
            Func<float, float> ease = null, bool unscaled = false)
        {
            if (duration <= 0f)
            {
                onUpdate?.Invoke(1f);
                yield break;
            }

            float t = 0f;
            while (t < duration)
            {
                t += unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
                float k = Mathf.Clamp01(t / duration);
                onUpdate?.Invoke(ease != null ? ease(k) : k);
                yield return null;
            }
            onUpdate?.Invoke(1f);
        }

        public static IEnumerator Delay(float seconds, bool unscaled = false)
        {
            if (seconds <= 0f) yield break;
            float t = 0f;
            while (t < seconds)
            {
                t += unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
                yield return null;
            }
        }

        public static IEnumerator MoveLocal(Transform tr, Vector3 from, Vector3 to, float dur,
            Func<float, float> ease = null)
        {
            return Ease(dur, k => { if (tr != null) tr.localPosition = Vector3.LerpUnclamped(from, to, k); }, ease);
        }

        public static IEnumerator Scale(Transform tr, Vector3 from, Vector3 to, float dur,
            Func<float, float> ease = null)
        {
            return Ease(dur, k => { if (tr != null) tr.localScale = Vector3.LerpUnclamped(from, to, k); }, ease);
        }

        public static IEnumerator FadeCanvas(CanvasGroup group, float from, float to, float dur)
        {
            return Ease(dur, k => { if (group != null) group.alpha = Mathf.Lerp(from, to, k); });
        }
    }
}
