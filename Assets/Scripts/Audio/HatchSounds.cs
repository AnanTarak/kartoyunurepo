using System;
using System.Linq;
using PatatesJoe.Core;
using UnityEngine;

namespace PatatesJoe.Audio
{
    /// <summary>
    /// The sound slots for pots, medals and the shop. One asset (Assets/Audio/SaksiSesleri.asset) serves every scene. Empty
    /// slots are silent.
    /// </summary>
    [CreateAssetMenu(fileName = "SaksiSesleri", menuName = "Mashed!/Hatch Sounds")]
    public sealed class HatchSounds : ScriptableObject
    {
        [Serializable]
        struct ByRarity
        {
            [Tooltip("S")] public AudioClip common;
            [Tooltip("N")] public AudioClip rare;
            [Tooltip("ÇN")] public AudioClip veryRare;
            [Tooltip("E")] public AudioClip legendary;

            public AudioClip Of(Rarity rarity)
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

        [Header("Pot")]
        [SerializeField] AudioClip landing;
        [Tooltip("Every blow plays one of these.")]
        [SerializeField] AudioClip[] taps = new AudioClip[3];
        [Tooltip("How much higher a tap sounds on a pot that is about to break. 0.4 is almost half an octave.")]
        [SerializeField, Range(0, 1)] float tapPitchRise = 0.4f;
        [Tooltip("Played on top of the tap: first blow, second blow and so on. The last one serves all further blows.")]
        [SerializeField] AudioClip[] cracks = new AudioClip[4];

        [Header("What is inside, the rarer the grander")]
        [Tooltip("Tension before the pot bursts.")]
        [SerializeField] ByRarity charge;
        [SerializeField] ByRarity shatter;
        [Tooltip("The potato stands there.")]
        [SerializeField] ByRarity reveal;

        [Header("Medals and shop")]
        [SerializeField] AudioClip medalEarned;
        [SerializeField] AudioClip purchase;
        [Tooltip("Not enough medals.")]
        [SerializeField] AudioClip refused;

        public AudioClip Landing => landing;
        public AudioClip MedalEarned => medalEarned;
        public AudioClip Purchase => purchase;
        public AudioClip Refused => refused;

        /// <summary>Any of the filled tap slots.</summary>
        public AudioClip Tap()
        {
            var filled = taps.Where(c => c != null).ToArray();
            return filled.Length > 0 ? filled[UnityEngine.Random.Range(0, filled.Length)] : null;
        }

        /// <summary>Damage runs from 0 to 1.</summary>
        public float TapPitch(float damage) => 1 + tapPitchRise * Mathf.Clamp01(damage);

        /// <summary>The first blow is number 1.</summary>
        public AudioClip Crack(int blow) => cracks.Length > 0 ? cracks[Mathf.Clamp(blow, 1, cracks.Length) - 1] : null;

        public AudioClip Charge(Rarity rarity) => charge.Of(rarity);
        public AudioClip Shatter(Rarity rarity) => shatter.Of(rarity);
        public AudioClip Reveal(Rarity rarity) => reveal.Of(rarity);
    }
}
