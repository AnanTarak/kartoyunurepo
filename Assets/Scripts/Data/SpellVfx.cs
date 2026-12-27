using UnityEngine;

namespace PatatesJoe.Data
{
    /// <summary>How something thrown moves through the air. Shared by spells and unit attacks.</summary>
    public struct Flight
    {
        public float Seconds, ArcHeight, Spin, TrailWidth, TrailTime;
        public bool AlignToPath;
        /// <summary>Axis of the spin, in the model's own space.</summary>
        public Vector3 SpinAxis;
        public Gradient TrailColor;
        /// <summary>Looping particles that ride along. Optional.</summary>
        public GameObject Effect;
    }

    /// <summary>How a spell looks and feels. Never affects the rules.</summary>
    [CreateAssetMenu(fileName = "SpellVfx", menuName = "Mashed!/Spell VFX")]
    public sealed class SpellVfx : ScriptableObject
    {
        [Header("Flight (projectiles)")]
        [Tooltip("Seconds from the thrower to the target.")]
        [SerializeField, Min(0.1f)] float flightTime = 1.15f;
        [SerializeField, Min(0)] float arcHeight = 2.4f;
        [Tooltip("On: the nose follows the flight path. Off: keeps facing the camera.")]
        [SerializeField] bool alignToPath;
        [Tooltip("Degrees per second around its own axis.")]
        [SerializeField] float spin;
        [SerializeField] Gradient trailColor = new Gradient();
        [SerializeField, Min(0)] float trailWidth = 0.35f;
        [SerializeField, Min(0)] float trailTime = 0.4f;
        [Tooltip("Looping particles that ride along: flames, drops, grains.")]
        [SerializeField] GameObject flightEffect;

        [Header("Cast (spells that are not thrown)")]
        [Tooltip("Shown over the target while the spell takes effect.")]
        [SerializeField] GameObject castModel;

        [Header("Impact")]
        [SerializeField] GameObject impactEffect;
        [SerializeField, Range(0, 0.5f)] float shake = 0.14f;
        [Tooltip("Seconds the game freezes on impact.")]
        [SerializeField, Range(0, 0.3f)] float hitStop = 0.07f;

        public Flight Flight => new Flight
        {
            Seconds = flightTime, ArcHeight = arcHeight, AlignToPath = alignToPath, Spin = spin,
            SpinAxis = alignToPath ? Vector3.forward : Vector3.up,
            TrailColor = trailColor, TrailWidth = trailWidth, TrailTime = trailTime, Effect = flightEffect
        };
        public GameObject CastModel => castModel;
        public GameObject ImpactEffect => impactEffect;
        public float Shake => shake;
        public float HitStop => hitStop;
    }
}
