using System;
using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core;
using UnityEngine;

namespace PatatesJoe.Data
{
    /// <summary>
    /// One synergy group, tuned entirely in the Inspector. Units join it through the Synergy Groups list on their card.
    /// </summary>
    [CreateAssetMenu(fileName = "SynergyGroup", menuName = "Mashed!/Synergy Group")]
    public sealed class SynergyGroupSO : ScriptableObject
    {
        [Tooltip("Stable key. Do not change after release.")]
        [SerializeField] string id;
        [SerializeField] string displayName;
        [SerializeField, TextArea] string description;
        [SerializeField] Sprite icon;
        [SerializeField] Color color = Color.white;
        [Tooltip("The turn start shield of a tier is also given the moment the tier is reached.")]
        [SerializeField] bool shieldsAtOnce;
        [Tooltip("Only the highest reached tier counts, so write the full bonus into each.")]
        [SerializeField] List<Tier> tiers = new List<Tier>();

        [Serializable]
        public sealed class Tier
        {
            [Tooltip("Different members needed on one side of the board.")]
            [Min(1)] public int requiredUnits = 2;
            [Tooltip("Shown to the player. Empty: written from the effects.")]
            public string description;
            public List<Effect> effects = new List<Effect>();
            /// <summary>Told by the group, so that whoever describes a tier does not need the group as well.</summary>
            public bool ShieldsAtOnce { get; internal set; }
        }

        [Serializable]
        public struct Effect
        {
            public SynergyEffectType type;
            [Min(0)] public int amount;
            public SynergyScope scope;
        }

        public string Id => id;
        public string DisplayName => displayName;
        public string Description => description;
        public Sprite Icon => icon;
        public Color Color => color;
        /// <summary>Lowest threshold first, like the tier index in views and events.</summary>
        public IReadOnlyList<Tier> Tiers
        {
            get
            {
                foreach (var tier in tiers) tier.ShieldsAtOnce = shieldsAtOnce;
                return tiers.OrderBy(t => t.requiredUnits).ToArray();
            }
        }

        public SynergyGroup ToDefinition() => new SynergyGroup(id, shieldsAtOnce, tiers.Select(t => new SynergyTier(t.requiredUnits,
            t.effects.Select(e => new SynergyEffect(e.type, e.amount, e.scope)).ToArray())).ToArray());

        void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(id)) id = name;
        }
    }
}
