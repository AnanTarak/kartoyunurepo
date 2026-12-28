using System;
using System.Collections.Generic;
using PatatesJoe.Data;
using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>How units enter the arena, dodge, throw fire around and come back. Only looks; never affects the rules.</summary>
    [CreateAssetMenu(fileName = "BattleStyle", menuName = "Mashed!/Battle Style")]
    public sealed class BattleStyle : ScriptableObject
    {
        [Serializable]
        public sealed class Entrance
        {
            [Tooltip("Shown on the slot before the unit comes down. Optional.")]
            public GameObject herald;
            [Tooltip("Seconds between the herald and the fall.")]
            [Min(0)] public float heraldSeconds;
            [Min(0)] public float dropHeight = 4;
            [Min(0.01f)] public float dropSeconds = 0.3f;
            [Tooltip("How flat the unit is pressed when it lands.")]
            [Range(0, 0.8f)] public float squash = 0.3f;
            [Tooltip("Shown the moment it touches the ground. Optional.")]
            public GameObject landing;
            [Range(0, 0.6f)] public float shake;
            [Tooltip("Seconds the game freezes on landing.")]
            [Range(0, 0.3f)] public float hitStop;
            [Tooltip("Stays around its feet as long as it stands. Optional.")]
            public GameObject ring;
            [Tooltip("Empty: silent.")]
            public AudioClip sound;
        }

        internal static readonly Entrance Plain = new Entrance();

        [Tooltip("The first for a unit without upgrades, the second for its first upgrade and so on.")]
        [SerializeField] List<Entrance> entrances = new List<Entrance>();
        [Header("Dodge. The smoke is the unit's passive effect.")]
        [Tooltip("Seconds it is gone.")]
        [SerializeField, Min(0)] float vanishSeconds = 0.3f;
        [Tooltip("Where it comes back, seen from its place: to the side and behind.")]
        [SerializeField] Vector2 dodgeStep = new Vector2(0.75f, 0.55f);
        [Header("Attack that also burns the target's neighbours")]
        [Tooltip("Flies from the target to each of them: cast model, flight, impact, shake and hit-stop are used.")]
        [SerializeField] SpellVfx splash;
        [Header("Revival, one after another")]
        [Tooltip("Lightning gets this much bigger with every revival in a row.")]
        [SerializeField, Min(0)] float boltGrowth = 0.12f;
        [SerializeField, Min(1)] float largestBolt = 1.6f;

        public float VanishSeconds => vanishSeconds;
        public Vector2 DodgeStep => dodgeStep;
        public SpellVfx Splash => splash;

        public Entrance EntranceOf(int elite) => entrances.Count == 0 ? Plain : entrances[Mathf.Clamp(elite, 0, entrances.Count - 1)];
        public float BoltSize(int stacks) => Mathf.Min(largestBolt, 1 + boltGrowth * (stacks - 1));
    }
}
