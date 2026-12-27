using UnityEngine;

namespace PatatesJoe.Data
{
    // Values are serialized into UnitVfx assets: append new entries, never reorder.

    /// <summary>How an attack reaches its target.</summary>
    public enum AttackStyle
    {
        /// <summary>Runs up and hits with whatever it holds.</summary>
        Strike = 0,
        /// <summary>Jumps high and comes down on the target.</summary>
        Slam = 1,
        /// <summary>Stays in place and throws the projectile.</summary>
        Throw = 2,
        /// <summary>Stays in place and fires: a line that is there at once.</summary>
        Shoot = 3,
        /// <summary>Stays in place and holds a line on the target for a moment.</summary>
        Beam = 4
    }

    public enum DeathStyle
    {
        Fall = 0,
        /// <summary>Swells and pops.</summary>
        Burst = 1,
        /// <summary>Sinks into a puddle.</summary>
        Melt = 2,
        /// <summary>Is thrown up and away, spinning.</summary>
        FlyOff = 3,
        /// <summary>Is gone in a puff.</summary>
        Vanish = 4
    }

    /// <summary>
    /// How one unit attacks, dies and shows its passive. Never affects the rules. Assign it on the card, or per passive
    /// in the <see cref="UnitVfxLibrary"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "UnitVfx", menuName = "Mashed!/Unit VFX")]
    public sealed class UnitVfx : ScriptableObject
    {
        [Header("Attack")]
        [SerializeField] AttackStyle attackStyle;
        [Tooltip("How often it hits in one attack. Only the picture: the damage is dealt once.")]
        [SerializeField, Range(1, 5)] int hits = 1;
        [Tooltip("On the attacker as it attacks: muzzle flash, magic glow.")]
        [SerializeField] GameObject launchEffect;
        [Tooltip("On the target when the attack lands.")]
        [SerializeField] GameObject hitEffect;
        [SerializeField, Min(0.1f)] float hitScale = 1;
        [SerializeField, Range(0, 0.5f)] float shake = 0.06f;
        [Tooltip("Seconds the game freezes when the attack lands.")]
        [SerializeField, Range(0, 0.3f)] float hitStop = 0.04f;

        [Header("Attack: Throw")]
        [SerializeField] GameObject projectile;
        [SerializeField, Min(0.05f)] float flightTime = 0.45f;
        [SerializeField, Min(0)] float arcHeight = 1;
        [Tooltip("Degrees per second.")]
        [SerializeField] float spin;
        [SerializeField] Vector3 spinAxis = Vector3.right;
        [SerializeField] Gradient trailColor = new Gradient();
        [SerializeField, Min(0)] float trailWidth = 0.2f;
        [SerializeField] GameObject flightEffect;

        [Header("Attack: Shoot and Beam")]
        [SerializeField] Color lineColor = Color.white;
        [SerializeField, Min(0)] float lineWidth = 0.1f;
        [Tooltip("Above zero the line is a lightning bolt.")]
        [SerializeField, Min(0)] float lineJitter;

        [Header("Death")]
        [SerializeField] DeathStyle deathStyle;
        [SerializeField] GameObject deathEffect;

        [Header("Passive")]
        [Tooltip("On the unit whose passive acts.")]
        [SerializeField] GameObject passiveEffect;
        [Tooltip("On everything the passive touches: wiped slots, neighbours of a bomb, a charmed unit, a shot-down spell.")]
        [SerializeField] GameObject passiveTargetEffect;
        [Tooltip("Line from the unit to what it touches. A revive draws it from the sky.")]
        [SerializeField] Color passiveLineColor = Color.white;
        [SerializeField, Min(0)] float passiveLineWidth;
        [SerializeField, Min(0)] float passiveLineJitter;

        public AttackStyle AttackStyle => attackStyle;
        public int Hits => hits;
        public GameObject LaunchEffect => launchEffect;
        public GameObject HitEffect => hitEffect;
        public float HitScale => hitScale;
        public float Shake => shake;
        public float HitStop => hitStop;
        public GameObject Projectile => projectile;
        public Color LineColor => lineColor;
        public float LineWidth => lineWidth;
        public float LineJitter => lineJitter;
        public DeathStyle DeathStyle => deathStyle;
        public GameObject DeathEffect => deathEffect;
        public GameObject PassiveEffect => passiveEffect;
        public GameObject PassiveTargetEffect => passiveTargetEffect;
        public Color PassiveLineColor => passiveLineColor;
        public float PassiveLineWidth => passiveLineWidth;
        public float PassiveLineJitter => passiveLineJitter;

        public Flight Flight => new Flight
        {
            Seconds = flightTime, ArcHeight = arcHeight, AlignToPath = true, Spin = spin, SpinAxis = spinAxis,
            TrailColor = trailColor, TrailWidth = trailWidth, TrailTime = 0.22f, Effect = flightEffect
        };
    }
}
