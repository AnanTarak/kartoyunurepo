using System;
using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core
{
    /// <summary>
    /// Keeps every unit's synergy bonus in step with the board. Only the highest reached tier of a group counts; several
    /// groups add up. Percent attack is taken from the printed attack, all percentages summed first, rounded down.
    /// </summary>
    sealed class SynergySystem
    {
        /// <summary>What one unit gets from every group together.</summary>
        struct Bonus
        {
            public int Attack, AttackPercent, MaxHp, TurnStartShield, TurnStartHeal;

            public void Add(SynergyTier tier, bool isMember)
            {
                foreach (var effect in tier.Effects)
                {
                    if (effect.Scope == SynergyScope.Members && !isMember) continue;
                    switch (effect.Type)
                    {
                        case SynergyEffectType.BonusAttack: Attack += effect.Amount; break;
                        case SynergyEffectType.BonusAttackPercent: AttackPercent += effect.Amount; break;
                        case SynergyEffectType.BonusMaxHp: MaxHp += effect.Amount; break;
                        case SynergyEffectType.ShieldOnTurnStart: TurnStartShield += effect.Amount; break;
                        case SynergyEffectType.HealOnTurnStart: TurnStartHeal += effect.Amount; break;
                    }
                }
            }
        }

        static readonly PlayerSide[] Sides = { PlayerSide.One, PlayerSide.Two };

        readonly MatchState _state;
        readonly EventStream _events;
        /// <summary>Reached tier by group id, one map per side. Sorted, so a replay publishes in the same order.</summary>
        readonly SortedDictionary<string, int>[] _tiers =
        {
            new SortedDictionary<string, int>(StringComparer.Ordinal),
            new SortedDictionary<string, int>(StringComparer.Ordinal)
        };

        public SynergySystem(MatchState state, EventStream events)
        {
            _state = state;
            _events = events;
        }

        /// <summary>Groups on this board and how many different member cards each has. Two copies of a card count once.</summary>
        public static IEnumerable<(SynergyGroup group, int members)> Count(IEnumerable<UnitCard> board) => board
            .Where(u => u != null).GroupBy(u => u.Definition.Id).Select(copies => copies.First())
            .SelectMany(u => u.Definition.Synergies).GroupBy(g => g.Id)
            .Select(members => (members.First(), members.Count()));

        /// <summary>Brings stats up to date, then reports the tiers that changed. Does nothing if the board is the same.</summary>
        public void Refresh()
        {
            foreach (var side in Sides)
            {
                var board = _state[side].Board;
                var groups = Count(board).ToList();
                foreach (var unit in board)
                {
                    if (unit == null) continue;
                    var bonus = BonusOf(unit, groups);
                    unit.SetSynergy(bonus.Attack + unit.Definition.Attack * bonus.AttackPercent / 100, bonus.MaxHp);
                }
                PublishChanges(side, groups);
            }
        }

        void PublishChanges(PlayerSide side, List<(SynergyGroup group, int members)> groups)
        {
            var known = _tiers[(int)side];
            foreach (var id in known.Keys.Concat(groups.Select(g => g.group.Id)).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToList())
            {
                var (group, members) = groups.Find(g => g.group.Id == id);
                int before = known.TryGetValue(id, out int tier) ? tier : -1;
                int now = group?.TierAt(members) ?? -1;
                if (now == before) continue;
                known[id] = now;
                _events.Publish(new SynergyChanged(side, id, members, now, before));
                if (now > before && group.ShieldsAtOnce) ShieldAtOnce(side, group, group.Tiers[now]);
            }
        }

        /// <summary>Up to what this tier alone gives. The next turn start tops up to the sum of all groups.</summary>
        void ShieldAtOnce(PlayerSide side, SynergyGroup group, SynergyTier tier)
        {
            foreach (var unit in _state[side].Board)
            {
                if (unit == null || unit.PendingDeath) continue;
                var bonus = new Bonus();
                bonus.Add(tier, IsMember(unit, group));
                TopUpShield(unit, bonus.TurnStartShield);
            }
        }

        void TopUpShield(UnitCard unit, int amount)
        {
            int added = amount - unit.Shield;
            if (added <= 0) return;
            unit.Shield += added;
            _events.Publish(new UnitShielded(unit.Id, added, unit.Shield));
        }

        /// <summary>Shields up to the amount, heals up to max HP. Units that need neither get no event.</summary>
        public void ApplyTurnStart(PlayerState player)
        {
            var groups = Count(player.Board).ToList();
            foreach (var unit in player.Board)
            {
                if (unit == null) continue;
                var bonus = BonusOf(unit, groups);

                TopUpShield(unit, bonus.TurnStartShield);

                int heal = Math.Min(bonus.TurnStartHeal, unit.MaxHp - unit.Hp);
                if (heal > 0)
                {
                    unit.Hp += heal;
                    _events.Publish(new UnitHealed(unit.Id, unit.Hp));
                }
            }
        }

        static Bonus BonusOf(UnitCard unit, List<(SynergyGroup group, int members)> groups)
        {
            var bonus = new Bonus();
            foreach (var (group, members) in groups)
            {
                int tier = group.TierAt(members);
                if (tier < 0) continue;
                bonus.Add(group.Tiers[tier], IsMember(unit, group));
            }
            return bonus;
        }

        static bool IsMember(UnitCard unit, SynergyGroup group) => unit.Definition.Synergies.Any(g => g.Id == group.Id);
    }
}
