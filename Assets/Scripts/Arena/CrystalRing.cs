using System.Collections;
using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>Crystals that push out of the ground around a slot, and sink back into it. Destroys itself when they are gone.</summary>
    public sealed class CrystalRing : MonoBehaviour
    {
        [SerializeField] Transform[] crystals;
        [SerializeField] Light glow;
        [Tooltip("Soil that breaks open.")]
        [SerializeField] ParticleSystem soil;
        [Tooltip("What is left of them in the air.")]
        [SerializeField] ParticleSystem shards;
        [SerializeField, Min(0.05f)] float growSeconds = 0.45f;
        [Tooltip("Between one crystal and the next.")]
        [SerializeField, Min(0)] float stagger = 0.06f;
        [SerializeField, Min(0.05f)] float sinkSeconds = 0.55f;

        Vector3[] _sizes;
        float _glow, _grown;
        bool _sinking;

        void Awake()
        {
            _sizes = System.Array.ConvertAll(crystals, c => c.localScale);
            _glow = glow.intensity;
            Pose(0);
        }

        public void Grow() => StartCoroutine(Growing());

        IEnumerator Growing()
        {
            soil.Play();
            float length = growSeconds + stagger * (crystals.Length - 1);
            yield return Tween.Run(length, t =>
            {
                for (int i = 0; i < crystals.Length; i++) Scale(i, Mathf.Clamp01((t * length - i * stagger) / growSeconds));
                _grown = t;
            });
        }

        public void Sink()
        {
            if (_sinking) return;
            _sinking = true;
            StopAllCoroutines();
            StartCoroutine(Sinking());
        }

        IEnumerator Sinking()
        {
            shards.Play();
            var from = System.Array.ConvertAll(crystals, c => c.localScale);
            float before = _grown;
            yield return Tween.Run(sinkSeconds, t =>
            {
                float rest = 1 - Tween.EaseIn(t);
                for (int i = 0; i < crystals.Length; i++) crystals[i].localScale = Vector3.Scale(from[i], new Vector3(0.4f + 0.6f * rest, rest, 0.4f + 0.6f * rest));
                _grown = before * rest;
            });
            foreach (var crystal in crystals) crystal.gameObject.SetActive(false);
            Destroy(gameObject, 0.9f); // The shards still fly.
        }

        void Pose(float grown)
        {
            for (int i = 0; i < crystals.Length; i++) Scale(i, grown);
            _grown = grown;
            glow.intensity = _glow * grown;
        }

        void Scale(int i, float grown)
        {
            // Up first, then it swells.
            float up = Mathf.Max(0.001f, Tween.EaseOutBack(grown)), wide = Mathf.Lerp(0.45f, 1, grown);
            crystals[i].localScale = Vector3.Scale(_sizes[i], new Vector3(wide, up, wide));
        }

        void Update() => glow.intensity = _glow * _grown * (0.85f + 0.15f * Mathf.Sin(Time.time * 2.3f + transform.position.x));
    }
}
