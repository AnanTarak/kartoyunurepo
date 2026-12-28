using System;
using System.Collections;
using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>
    /// Time on the pot stage. Hit-stops and slow motion bend Time.timeScale, which shards and particles follow. The
    /// choreography runs on <see cref="Delta"/>, which they do not touch, so a reveal takes as long as its style says.
    /// A bend always ends by itself, also when whoever asked for it is gone.
    /// </summary>
    public sealed class HatchClock : MonoBehaviour
    {
        const float Frozen = 0.02f;

        float _normal = 1;
        float _bent;
        float _left;

        /// <summary>A bend is on and nobody else has set the time scale since.</summary>
        bool IsBent => _left > 0 && Mathf.Approximately(Time.timeScale, _bent);

        /// <summary>Seconds since the last frame. Follows a time scale set by others, but never stands still.</summary>
        public float Delta => Mathf.Min(Time.unscaledDeltaTime, 0.1f) * (IsBent ? _normal : Time.timeScale > 0 ? Time.timeScale : 1);

        public void Freeze(float seconds) => Slow(Frozen, seconds);

        /// <summary>Factor on the normal speed for some seconds. Replaces a bend that is still on.</summary>
        public void Slow(float factor, float seconds)
        {
            Release();
            if (seconds <= 0 || factor >= 1 || Time.timeScale <= 0 || !isActiveAndEnabled) return;
            _normal = Time.timeScale;
            _left = seconds;
            Time.timeScale = _normal * factor;
            _bent = Time.timeScale;
        }

        public void Release()
        {
            if (IsBent) Time.timeScale = _normal; // Otherwise it is somebody else's by now: leave theirs.
            _left = 0;
        }

        void Update()
        {
            if (_left <= 0) return;
            float delta = Delta;
            if (delta >= _left) Release();
            else _left -= delta;
        }

        void OnDisable() => Release();

        /// <summary>Like <see cref="Tween.Run"/>, on this clock. The last call always receives exactly 1.</summary>
        public IEnumerator Run(float seconds, Action<float> step)
        {
            for (float t = 0; t < seconds; t += Delta)
            {
                step(t / seconds);
                yield return null;
            }
            step(1);
        }
    }
}
