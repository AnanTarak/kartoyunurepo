using System;
using PatatesJoe.Core;
using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>How the breaking of a pot looks and how long it takes, one tier per rarity. Everything to tune is here.</summary>
    public sealed class HatchStyle : ScriptableObject
    {
        /// <summary>The course of one reveal: charge, held breath, blow, a pause, the leap, and a moment to look.</summary>
        [Serializable]
        public sealed class Tier
        {
            [Tooltip("Colour of the rarity in the menus. The light is a brighter version of it.")]
            public Color color = Color.gray;

            [Header("Before it breaks")]
            [Tooltip("Seconds in which the pot trembles and light leaks through the cracks. 0 breaks at once.")]
            [Min(0)] public float charge;
            [Tooltip("Seconds of silence at the end of the charge: the light goes out as if nothing would come.")]
            [Min(0)] public float heldBreath;
            [Tooltip("How strongly the pot trembles at the end of the charge, in units.")]
            [Range(0, 0.15f)] public float tremble;
            [Tooltip("How far the camera moves in during the charge, in units.")]
            [Range(0, 3)] public float pushIn;
            [Tooltip("How dark the room becomes. 1 is night.")]
            [Range(0, 1)] public float darkness;

            [Header("The blow")]
            [Tooltip("Seconds the picture stands still when the pot breaks.")]
            [Min(0)] public float hitStop;
            [Tooltip("Speed of shards and sparks after that. 1 is normal.")]
            [Range(0.05f, 1)] public float slowMotion = 1;
            [Tooltip("Seconds the slow motion lasts.")]
            [Min(0)] public float slowSeconds;
            [Tooltip("How fast the shards fly.")]
            [Range(1, 12)] public float shardSpeed = 4;
            [Range(0, 0.6f)] public float shake = 0.1f;
            [Tooltip("Strength of the white flash over the whole picture.")]
            [Range(0, 1)] public float flash;
            [Tooltip("Flash, sparks and shockwave.")]
            public GameObject burst;

            [Header("The potato")]
            [Tooltip("Seconds between the blow and the leap.")]
            [Min(0)] public float pause = 0.05f;
            [Tooltip("Seconds in the air.")]
            [Min(0.1f)] public float leap = 0.4f;
            [Tooltip("Height of the leap, in units.")]
            [Range(0, 4)] public float height = 0.8f;
            [Tooltip("Share of the leap spent floating at the top.")]
            [Range(0, 0.6f)] public float hover;
            [Tooltip("Turns around itself in the air.")]
            [Range(0, 5)] public int turns = 1;
            [Tooltip("A second blow of light this many seconds into the leap. 0 for none.")]
            [Min(0)] public float secondWave;
            public GameObject secondBurst;
            [Tooltip("Seconds from the landing until the page may show.")]
            [Min(0)] public float settle = 0.35f;

            [Header("Light behind it")]
            [Range(0, 1)] public float glow = 0.4f;
            [Range(0, 1)] public float rays;
            [Tooltip("Column of light the potato rises in.")]
            [Range(0, 1)] public float column;
            [Tooltip("Falls or floats around the potato until the next pot. Optional.")]
            public GameObject afterglow;

            /// <summary>Seconds from the last tap until the page may show.</summary>
            public float Length => charge + heldBreath + hitStop + pause + leap + settle;

            /// <summary>The rarity's colour as light: as bright as it gets, and paler.</summary>
            public Color Light => Color.Lerp(color / Mathf.Max(color.maxColorComponent, 0.01f), Color.white, 0.22f);
        }

        [Header("Every pot")]
        [Tooltip("Taps until a pot breaks: at least, and at most.")]
        [SerializeField, Range(2, 8)] int minTaps = 3;
        [SerializeField, Range(2, 8)] int maxTaps = 4;
        [Tooltip("Seconds the last potato takes to leave.")]
        [SerializeField, Min(0)] float leaveSeconds = 0.28f;
        [Tooltip("Seconds a new pot falls.")]
        [SerializeField, Min(0.05f)] float dropSeconds = 0.34f;
        [Tooltip("Degrees the pot rocks at the first tap and at the last.")]
        [SerializeField] Vector2 wobble = new Vector2(7, 15);
        [Tooltip("Camera shake at the first tap and at the last.")]
        [SerializeField] Vector2 tapShake = new Vector2(0.025f, 0.075f);
        [SerializeField, Range(0, 0.6f)] float landShake = 0.09f;
        [SerializeField] GameObject landEffect;
        [Tooltip("Chips, crumbs and dust. Flies to the right, and turned around when the pot is hit on the left.")]
        [SerializeField] GameObject tapEffect;
        [Tooltip("Earth, leaves, chips and dust when the pot breaks. The coloured part is in the tiers.")]
        [SerializeField] GameObject breakEffect;
        [Tooltip("Dust under the feet of the potato.")]
        [SerializeField] GameObject stepEffect;

        [Header("One per rarity")]
        [SerializeField] Tier common = new Tier();
        [SerializeField] Tier rare = new Tier();
        [SerializeField] Tier veryRare = new Tier();
        [SerializeField] Tier legendary = new Tier();

        public int DrawTaps() => UnityEngine.Random.Range(minTaps, Mathf.Max(minTaps, maxTaps) + 1);
        public float LeaveSeconds => leaveSeconds;
        public float DropSeconds => dropSeconds;
        public float WobbleAt(float damage) => Mathf.Lerp(wobble.x, wobble.y, damage);
        public float ShakeAt(float damage) => Mathf.Lerp(tapShake.x, tapShake.y, damage);
        public float LandShake => landShake;
        public GameObject LandEffect => landEffect;
        public GameObject TapEffect => tapEffect;
        public GameObject BreakEffect => breakEffect;
        public GameObject StepEffect => stepEffect;

        public Tier Of(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Rare: return rare;
                case Rarity.VeryRare: return veryRare;
                case Rarity.Legendary: return legendary;
                default: return common;
            }
        }
    }
}
