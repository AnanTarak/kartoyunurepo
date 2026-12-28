using System;
using System.Collections.Generic;
using System.Linq;

namespace PatatesJoe.Core
{
    /// <summary>Immutable rules data of a unit card, shared by all its instances.</summary>
    public sealed class UnitDefinition
    {
        public string Id { get; }
        public Rarity Rarity { get; }
        public int MaxHp { get; }
        public int Attack { get; }
        public PassiveSpec Passive { get; }
        /// <summary>Every synergy group the unit belongs to, each once.</summary>
        public IReadOnlyList<SynergyGroup> Synergies { get; }
        /// <summary>Upgrades of the card, 0 to 3. <see cref="Attack"/> and <see cref="MaxHp"/> already contain them.</summary>
        public int Elite { get; }

        public UnitDefinition(string id, Rarity rarity, int maxHp, int attack, PassiveSpec passive = null,
            IReadOnlyList<SynergyGroup> synergies = null, int elite = 0)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Card id is required.", nameof(id));
            if (maxHp <= 0) throw new ArgumentOutOfRangeException(nameof(maxHp));
            if (attack < 0) throw new ArgumentOutOfRangeException(nameof(attack));

            Id = id;
            Rarity = rarity;
            MaxHp = maxHp;
            Attack = attack;
            Passive = passive ?? PassiveSpec.None;
            Elite = elite;
            Synergies = synergies == null ? Array.Empty<SynergyGroup>() : synergies.GroupBy(g => g.Id).Select(g => g.First()).ToArray();
        }
    }
}
