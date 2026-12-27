using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>Freezes the game for a few frames so a hit feels heavy. Always gives the old time scale back.</summary>
    public sealed class HitStop : MonoBehaviour
    {
        const float FrozenScale = 0.02f;

        float _before = 1;
        float _until;
        bool _frozen;

        public void Freeze(float seconds)
        {
            if (seconds <= 0 || Time.timeScale <= 0 || !isActiveAndEnabled) return;
            _until = Mathf.Max(_until, Time.unscaledTime + seconds);
            if (_frozen) return;
            _before = Time.timeScale;
            Time.timeScale = FrozenScale;
            _frozen = true;
        }

        void Update()
        {
            if (_frozen && Time.unscaledTime >= _until) Release();
        }

        void OnDisable() => Release();

        void Release()
        {
            if (!_frozen) return;
            _frozen = false;
            // Someone else (a pause menu, a test) may have changed the time scale meanwhile: leave theirs.
            if (Mathf.Approximately(Time.timeScale, FrozenScale)) Time.timeScale = _before;
        }
    }
}
