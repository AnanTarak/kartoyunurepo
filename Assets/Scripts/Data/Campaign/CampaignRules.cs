using System;
using System.Collections.Generic;
using UnityEngine;

namespace PatatesJoe.Data
{
    // Serialized: append only.
    public enum Biome { Forest = 0, Bridge = 1, Valley = 2, Heights = 3 }

    /// <summary>The chapters of the campaign, first to last, and how strong the rival is in each.</summary>
    [CreateAssetMenu(fileName = "CampaignRules", menuName = "Mashed!/Campaign Rules")]
    public sealed class CampaignRules : ScriptableObject
    {
        [Serializable]
        public sealed class Chapter
        {
            public string title;
            public Biome biome;
            [Tooltip("What the player reads about the rival before the match.")]
            [TextArea] public string hint;
            [Min(1)] public int rivalHp = 2000;
            [Tooltip("Shown to the player.")]
            [Min(1)] public int rivalLevel = 1;
            [Tooltip("How the rival's deck is drawn. Empty: the rules on the Match Controller.")]
            public RivalDeckRules rival;
            [Tooltip("Chance of each unit of the rival to be upgraded, once per level up to the highest.")]
            [Range(0, 1)] public float eliteChance;
            [Range(0, 3)] public int highestElite;
            [Tooltip("A boss: a big red stop on the map and a stronger rival.")]
            public bool boss;
        }

        [SerializeField] List<Chapter> chapters = new List<Chapter>();

        [Tooltip("The first chapter of a new run is played like this until it is won. Empty: like any other.")]
        [SerializeField] TutorialRules tutorial;

        /// <summary>Null: none.</summary>
        public TutorialRules Tutorial => tutorial != null ? tutorial : null;
        public IReadOnlyList<Chapter> Chapters => chapters;
    }
}
