using System;
using System.Collections.Generic;
using System.Linq;

namespace PatatesJoe.Core
{
    // Values are serialized into synergy assets: append new entries, never reorder.

    /// <summary>What an active synergy tier gives. Amount is flat unless the name says percent.</summary>
    public enum SynergyEffectType
    {
        None = 0,
        BonusAttack = 1,
        BonusAttackPercent = 2,
        /// <summary>Raises max HP, and current HP by the same amount.</summary>
        BonusMaxHp = 3,
        /// <summary>Own turn start: tops the shield up to the amount. Does not pile up.</summary>
        ShieldOnTurnStart = 4,
        /// <summary>Own turn start: heals up to max HP.</summary>
        HealOnTurnStart = 5
    }

    /// <summary>Who receives the effect.</summary>
    public enum SynergyScope
    {
        /// <summary>Only units of the group.</summary>
        Members = 0,
        /// <summary>Every unit on the same side.</summary>
        AllAllies = 1
    }

    public readonly struct SynergyEffect
    {
        public readonly SynergyEffectType Type;
        public readonly int Amount;
        public readonly SynergyScope Scope;

        public SynergyEffect(SynergyEffectType type, int amount, SynergyScope scope = SynergyScope.Members)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            Type = type;
            Amount = amount;
            Scope = scope;
        }
    }

    /// <summary>Active while at least <see cref="RequiredUnits"/> different members stand on one side.</summary>
    public sealed class SynergyTier
    {
        public int RequiredUnits { get; }
        public IReadOnlyList<SynergyEffect> Effects { get; }

        public SynergyTier(int requiredUnits, params SynergyEffect[] effects)
        {
            if (requiredUnits < 1) throw new ArgumentOutOfRangeException(nameof(requiredUnits));
            RequiredUnits = requiredUnits;
            Effects = effects ?? Array.Empty<SynergyEffect>();
        }
    }

    /// <summary>
    /// Immutable rules data of one synergy group. Only the highest reached tier counts, so each tier lists its full
    /// effect. Groups are told apart by <see cref="Id"/>.
    /// </summary>
    public sealed class SynergyGroup
    {
        public string Id { get; }
        /// <summary>Lowest threshold first.</summary>
        public IReadOnlyList<SynergyTier> Tiers { get; }
        /// <summary>The turn start shield of a tier is there the moment the tier is reached, not only from the next turn start on.</summary>
        public bool ShieldsAtOnce { get; }

        public SynergyGroup(string id, params SynergyTier[] tiers) : this(id, false, tiers) { }

        public SynergyGroup(string id, bool shieldsAtOnce, params SynergyTier[] tiers)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Synergy id is required.", nameof(id));
            Id = id;
            ShieldsAtOnce = shieldsAtOnce;
            Tiers = tiers.OrderBy(t => t.RequiredUnits).ToArray();
        }

        /// <summary>Index of the highest tier this many different members reach, or -1.</summary>
        public int TierAt(int count)
        {
            int reached = -1;
            for (int i = 0; i < Tiers.Count; i++)
                if (count >= Tiers[i].RequiredUnits) reached = i;
            return reached;
        }
    }
}
