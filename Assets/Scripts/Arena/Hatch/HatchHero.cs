using PatatesJoe.Data;
using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>The potato that comes out: leaps from the earth, lands on the stand and shows itself to the camera.</summary>
    public sealed class HatchHero : MonoBehaviour
    {
        const float Depth = 0.9f; // How far under the earth the leap starts.

        PotatoFigure _figure;
        HatchClock _clock;
        Transform _camera;
        Vector3 _stand;
        float _size;
        HatchStyle.Tier _tier;
        bool _landed;
        float _since, _nextCheer = 0.25f;
        float _leaving;

        /// <summary>As large as size, and smaller only if it would not fit into this box with its hat or its tail.</summary>
        public static HatchHero Spawn(PotatoCardData card, PotatoRig defaultRig, ArenaEffects effects, HatchClock clock,
            Transform camera, Transform stand, float size, Vector2 box, HatchStyle.Tier tier)
        {
            var figure = PotatoFigure.Spawn(card, defaultRig, effects, stand, stand.position, Quaternion.identity, size);
            var hero = figure.gameObject.AddComponent<HatchHero>();
            (hero._figure, hero._clock, hero._camera, hero._stand, hero._tier) = (figure, clock, camera, stand.position, tier);
            var reach = new Vector2(0.01f, 0.01f);
            foreach (var part in figure.GetComponentsInChildren<Renderer>())
            {
                if (part is ParticleSystemRenderer) continue;
                var far = part.bounds.max - stand.position;
                reach = Vector2.Max(reach, new Vector2(Mathf.Max(far.x, stand.position.x - part.bounds.min.x), far.y));
            }
            hero._size = size * Mathf.Min(1, Mathf.Min(box.x / reach.x, box.y / reach.y));
            hero.Fly(0);
            return hero;
        }

        /// <summary>The leap from 0 to 1: up out of the earth, perhaps floating for a while, and down onto the stand.</summary>
        public void Fly(float t)
        {
            float up = (1 - _tier.hover) * 0.45f, down = up + _tier.hover;
            float height = t < up ? Mathf.Lerp(-Depth, _tier.height, Tween.EaseOut(t / up))
                : t < down ? _tier.height + 0.06f * Mathf.Sin((t - up) * 20)
                : _tier.height * (1 - Tween.EaseIn((t - down) / (1 - down)));
            float stretch = t < up ? 0.16f * (1 - t / up) : t > down ? 0.1f * (t - down) / (1 - down) : 0;
            float grown = Mathf.Lerp(0.45f, 1, Tween.EaseOut(Mathf.Clamp01(t / up)));
            transform.position = _stand + Vector3.up * height;
            transform.rotation = Quaternion.Euler(0, 360 * _tier.turns * (1 - Tween.EaseOut(t)), 0) * Facing;
            transform.localScale = new Vector3(1 - stretch, 1 + stretch, 1 - stretch) * (_size * grown);
        }

        public void Land()
        {
            Fly(1);
            _landed = true;
            _since = 0;
        }

        /// <summary>Hops away and is gone, whatever it is doing right now.</summary>
        public void Leave(float seconds) => _leaving = Mathf.Max(seconds, 0.01f);

        Quaternion Facing
        {
            get
            {
                var toCamera = _camera.position - _stand;
                return Quaternion.LookRotation(new Vector3(toCamera.x, 0, toCamera.z));
            }
        }

        void Update()
        {
            float dt = _clock.Delta;
            if (_leaving > 0)
            {
                transform.position += Vector3.up * (dt * 5);
                transform.Rotate(0, dt * 900, 0);
                transform.localScale *= Mathf.Clamp01(1 - dt / _leaving);
                if ((_leaving -= dt) <= 0) Destroy(gameObject);
                return;
            }
            if (!_landed) return;

            _since += dt;
            float squash = 0.24f * Mathf.Exp(-7 * _since) * Mathf.Cos(_since * 22);
            transform.localScale = new Vector3(1 + squash, 1 - squash, 1 + squash) * _size;
            transform.rotation = Facing * Quaternion.Euler(0, 7 * Mathf.Sin(_since * 1.1f), 0);
            if (_since < _nextCheer) return;
            _nextCheer = _since + Random.Range(3.5f, 6);
            StartCoroutine(_figure.Cheer());
        }
    }
}
