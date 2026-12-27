using System.Collections;
using PatatesJoe.Data;
using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>Particle bursts, spell impacts and short-lived lines.</summary>
    public sealed class ArenaEffects : MonoBehaviour
    {
        [SerializeField] ParticleSystem burstPrefab;
        [SerializeField] GameObject flamesPrefab;
        [SerializeField] GameObject defaultProjectile;
        [Tooltip("Must support vertex colours.")]
        [SerializeField] Material lineMaterial;

        [Header("Spells")]
        [SerializeField] SpellVfx defaultVfx;
        [Tooltip("Ribbon behind projectiles.")]
        [SerializeField] Material trailMaterial;
        [Header("Units")]
        [SerializeField] UnitVfxLibrary unitVfx;
        [Header("Figure outline")]
        [SerializeField] Material highlightMask;
        [SerializeField] Material highlightOutline;

        public GameObject DefaultProjectile => defaultProjectile;
        public SpellVfx DefaultVfx => defaultVfx;
        public Material TrailMaterial => trailMaterial;
        public UnitVfxLibrary UnitVfx => unitVfx;
        public Material HighlightMask => highlightMask;
        public Material HighlightOutline => highlightOutline;

        /// <summary>Plays a one-shot effect prefab. Does nothing without one.</summary>
        public void Impact(GameObject prefab, Vector3 position, float scale = 1)
        {
            if (prefab == null) return;
            var effect = Instantiate(prefab, position, prefab.transform.rotation, transform);
            effect.transform.localScale = prefab.transform.localScale * scale;
            Destroy(effect, 2.5f);
        }

        public GameObject CreateFlames(Transform parent) => Instantiate(flamesPrefab, parent, false);

        public void Burst(Vector3 position, Color color, float size = 1, int count = 24)
        {
            var burst = Instantiate(burstPrefab, position, Quaternion.identity, transform);
            burst.transform.localScale = Vector3.one * size;
            var main = burst.main;
            main.startColor = color;
            burst.Emit(count);
            Destroy(burst.gameObject, main.startLifetime.constantMax + 0.1f);
        }

        /// <summary>A line that fades out. Jitter above zero makes it a lightning bolt.</summary>
        public IEnumerator Line(Vector3 from, Vector3 to, Color color, float width, float jitter = 0, float seconds = 0.25f)
        {
            var line = new GameObject("Line").AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.sharedMaterial = lineMaterial;
            line.startColor = line.endColor = color;

            int points = jitter > 0 ? 9 : 2;
            line.positionCount = points;
            for (int i = 0; i < points; i++)
            {
                bool isEnd = i == 0 || i == points - 1;
                var offset = isEnd ? Vector3.zero : Random.insideUnitSphere * jitter;
                line.SetPosition(i, Vector3.Lerp(from, to, i / (points - 1f)) + offset);
            }

            yield return Tween.Run(seconds, t => line.widthMultiplier = width * (1 - t * t));
            Destroy(line.gameObject);
        }

        public void Clear()
        {
            foreach (Transform child in transform) Destroy(child.gameObject);
        }
    }
}
