using System;
using System.Collections;
using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>Minimal coroutine tween on scaled time. The last call always receives exactly 1.</summary>
    public static class Tween
    {
        public static IEnumerator Run(float seconds, Action<float> step)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                step(t / seconds);
                yield return null;
            }
            step(1);
        }

        public static float EaseOut(float t) => 1 - (1 - t) * (1 - t);
        public static float EaseIn(float t) => t * t;

        /// <summary>0 to 1 and back to 0.</summary>
        public static float Arc(float t) => 4 * t * (1 - t);

        /// <summary>Lands slightly past 1, then settles.</summary>
        public static float EaseOutBack(float t)
        {
            const float s = 1.7f;
            t -= 1;
            return 1 + (s + 1) * t * t * t + s * t * t;
        }
    }
}
