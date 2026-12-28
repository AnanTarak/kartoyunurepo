using System;
using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>
    /// The pot itself: falls onto the stand, rocks when it is hit, cracks further with every blow, trembles and shines
    /// before it breaks. Every movement is a sum of what is going on right now, so a new blow never waits for the last.
    /// </summary>
    public sealed class PotView : MonoBehaviour
    {
        const float DropHeight = 5.5f;

        [SerializeField] HatchClock clock;
        [Tooltip("Moves and rocks. Its origin is the bottom of the pot.")]
        [SerializeField] Transform body;
        [Tooltip("What disappears when the pot breaks.")]
        [SerializeField] GameObject[] whole;
        [SerializeField] Transform sprout;
        [Tooltip("One complete picture per stage, from a few hairlines to about to fall apart.")]
        [SerializeField] Renderer[] cracks;
        [SerializeField] Renderer letters;
        [Tooltip("Light that shoots out of the cracks while the pot charges. Each turns away from the middle by itself.")]
        [SerializeField] Renderer[] beams;
        [SerializeField] ShardBurst shards;
        [Tooltip("Earth that is left on the stand.")]
        [SerializeField] GameObject heap;

        Action _landed;
        float _wait, _fallSeconds, _fall;
        bool _falls;

        float _tilt, _swing, _carry, _sinceHit = 9, _side = 1;
        float _squash, _sinceSquash = 9;
        float _tremble, _phase;
        int _stage = -1;
        Color _light;
        float _glow;

        /// <summary>It stands there and can be hit.</summary>
        public bool Stands { get; private set; }
        public Vector3 Middle => transform.position + Vector3.up * 0.72f;
        public ShardBurst Shards => shards;

        void Awake()
        {
            if (_falls || Stands) return;
            Hide();
            heap.SetActive(false);
        }

        void Hide()
        {
            foreach (var part in whole) part.SetActive(false);
            sprout.gameObject.SetActive(false);
            Shine(Color.black, 0);
            Paint();
            Stands = false;
        }

        /// <summary>A whole pot falls after this long. Whatever is left of the last one goes now.</summary>
        public void Drop(float wait, float seconds, Action landed)
        {
            Hide();
            heap.SetActive(false);
            shards.Gather();
            (_wait, _fallSeconds, _fall, _falls, _landed) = (wait, seconds, 0, true, landed);
            (_tilt, _swing, _carry, _squash, _tremble, _stage) = (0, 0, 0, 0, 0, -1);
            // Every pot stands a little differently, with the side that cracks in view.
            transform.localRotation = Quaternion.Euler(0, UnityEngine.Random.Range(-16f, 16f), 0);
        }

        /// <summary>A blow from the left (-1) or the right (1). Damage is 0 to 1, the last blow is 1.</summary>
        public void Hit(float side, float damage, float degrees)
        {
            _carry = _tilt;
            _side = -side;
            _swing = degrees;
            _sinceHit = 0;
            Squash(0.05f + 0.05f * damage);
            // One stage further with every blow. The last stage is reached with the third, even if it takes a fourth to break.
            _stage = Mathf.Clamp(Mathf.CeilToInt(damage * cracks.Length - 0.01f) - 1, 0, cracks.Length - 1);
        }

        void Squash(float amount) => (_squash, _sinceSquash) = (amount, 0);

        /// <summary>How strongly it trembles, in units.</summary>
        public void Tremble(float amount) => _tremble = amount;

        /// <summary>Light in cracks and letters, 0 to 1 and a little more.</summary>
        public void Shine(Color light, float amount) => (_light, _glow) = (light, amount);

        public void Shatter(float speed)
        {
            _falls = false;
            _tilt = _swing = _carry = _tremble = _squash = 0;
            Hide();
            Pose();
            heap.SetActive(true);
            shards.Burst(Middle + Vector3.down * 0.25f, speed);
        }

        void Update()
        {
            float dt = clock.Delta;
            if (_falls) Fall(dt);
            _sinceHit += dt;
            _sinceSquash += dt;
            _phase += dt * (18 + 40 * Mathf.Clamp01(_tremble * 12));
            _tilt = _carry * Mathf.Exp(-22 * _sinceHit) + _side * _swing * Mathf.Exp(-4.6f * _sinceHit) * Mathf.Sin(_sinceHit * 19);
            Pose();
            Paint();
        }

        void Fall(float dt)
        {
            if ((_wait -= dt) > 0) return;
            if (!whole[0].activeSelf)
            {
                foreach (var part in whole) part.SetActive(true);
                sprout.gameObject.SetActive(true);
            }
            _fall += dt / _fallSeconds;
            if (_fall < 1) return;
            _falls = false;
            Stands = true;
            Squash(0.24f);
            _landed?.Invoke();
        }

        void Pose()
        {
            float height = _falls ? DropHeight * (1 - Mathf.Clamp01(_fall) * Mathf.Clamp01(_fall)) : 0;
            var tremor = new Vector3(Mathf.PerlinNoise(_phase, 0) - 0.5f, 0, Mathf.PerlinNoise(0, _phase) - 0.5f) * (2 * _tremble);
            body.localPosition = tremor + Vector3.up * height;
            body.rotation = Quaternion.Euler(0, 0, _tilt + (Mathf.PerlinNoise(_phase, 7) - 0.5f) * _tremble * 90) * transform.rotation;
            float s = _falls ? -0.08f : _squash * Mathf.Exp(-7 * _sinceSquash) * Mathf.Cos(_sinceSquash * 24);
            body.localScale = new Vector3(1 + s, 1 - s, 1 + s);
            // The plant is soft and lags behind.
            float lag = _swing * Mathf.Exp(-3 * _sinceHit) * Mathf.Sin(_sinceHit * 15 - 0.9f) * Mathf.Clamp01(_sinceHit * 12);
            sprout.localRotation = Quaternion.Euler(0, 0, _side * lag * 1.6f + Mathf.Sin(_phase * 0.12f) * 2);
        }

        void Paint()
        {
            bool shown = whole[0].activeSelf;
            var ink = new Color(0.115f, 0.055f, 0.04f);
            for (int i = 0; i < cracks.Length; i++)
            {
                cracks[i].gameObject.SetActive(shown && i == _stage);
                if (shown && i == _stage) PotGlow.Set(cracks[i], Color.Lerp(ink, _light, _glow * 1.5f), 1 + 2.2f * _glow, 1);
            }
            PotGlow.Set(letters, _light, shown ? _glow * 1.6f : 0);
            for (int i = 0; i < beams.Length; i++)
            {
                // Flickers, each at its own pace, and the longer the brighter.
                float flicker = Mathf.PerlinNoise(_phase * 0.22f, i * 3.7f), strength = shown ? Mathf.Clamp01(_glow * 1.7f - i * 0.09f) : 0;
                beams[i].transform.localScale = new Vector3(0.3f + 0.25f * flicker, 0.5f + (1.1f + 1.3f * flicker) * strength, 1);
                PotGlow.Set(beams[i], _light, strength * (0.35f + 0.6f * flicker));
            }
        }
    }
}
