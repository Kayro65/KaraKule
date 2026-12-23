using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Lightweight unscaled-friendly easing and tween helpers.
/// </summary>
public static class Ease
{
    public static float OutCubic(float t)
    {
        t = Mathf.Clamp01(t);
        float inv = 1f - t;
        return 1f - inv * inv * inv;
    }

    public static float OutBack(float t)
    {
        t = Mathf.Clamp01(t);
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float x = t - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }

    public static IEnumerator Tween(float duration, Action<float> apply, Func<float, float> ease = null, bool unscaled = true)
    {
        if (duration <= 0.001f)
        {
            apply?.Invoke(1f);
            yield break;
        }

        ease ??= OutCubic;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            apply?.Invoke(ease(t));
            yield return null;
        }
        apply?.Invoke(1f);
    }
}
