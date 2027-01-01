using System.Collections.Generic;
using System.Linq;

namespace PatatesJoe.Core
{
    /// <summary>Snapshot of a match for one player. The opponent's hands appear only as counts.</summary>
    public sealed class MatchView
    {
        public PlayerSide Viewer { get; }
        public MatchPhase Phase { get; }
        public PlayerSide ActiveSide { get; }
        public int TurnNumber { get; }
        public PlayerSide? Winner { get; }

        public IReadOnlyList<UnitView> Hand { get; }
        public IReadOnlyList<SpellView> SpellHand { get; }
        public PlayerView Self { get; }
        public PlayerView Opponent { get; }
        /// <summary>What hangs over the arena, e.g. the full moon. None most of the time.</summary>
        public WorldStateKind World { get; }

        internal MatchView(MatchState state, MatchPhase phase, PlayerSide viewer)
        {
            Viewer = viewer;
            Phase = phase;
            ActiveSide = state.ActiveSide;
            TurnNumber = state.TurnNumber;
            Winner = state.Winner;
            World = state.World;
            Hand = state[viewer].Hand.Select(u => new UnitView(u, state)).ToArray();
            SpellHand = state[viewer].SpellHand.Select(s => new SpellView(s)).ToArray();
            Self = new PlayerView(state[viewer], state);
            Opponent = new PlayerView(state[viewer.Opponent()], state);
        }
    }

    /// <summary>What both players can see about one player.</summary>
    public sealed class PlayerView
    {
        public PlayerSide Side { get; }
        public int PlayerHp { get; }
        public int PlayerMaxHp { get; }
        public int HandCount { get; }
        public int SpellHandCount { get; }
        public int DrawQueueCount { get; }

        /// <summary>One entry per slot, null when empty.</summary>
        public IReadOnlyList<UnitView> Board { get; }
        public IReadOnlyList<UnitView> Graveyard { get; }
        public IReadOnlyList<SpellView> SpellCooldown { get; }

        /// <summary>True while a guard blocks direct attacks on this player.</summary>
        public bool PlayerGuarded { get; }

        /// <summary>Every group with at least one member on the board, active or not. Active ones first.</summary>
        public IReadOnlyList<SynergyView> Synergies { get; }

        internal PlayerView(PlayerState player, MatchState state)
        {
            Synergies = SynergyView.Of(player.Board);
            Side = player.Side;
            PlayerHp = player.PlayerHp;
            PlayerMaxHp = state.Config.PlayerHpOf(player.Side);
            PlayerGuarded = player.FirstOnBoard(PassiveType.GuardPlayer) != null;
            HandCount = player.Hand.Count;
            SpellHandCount = player.SpellHand.Count;
            DrawQueueCount = player.DrawQueue.Count;
            Board = player.Board.Select(u => u == null ? null : new UnitView(u, state)).ToArray();
            Graveyard = player.Graveyard.Select(u => new UnitView(u, state)).ToArray();
            SpellCooldown = player.SpellCooldown.Select(s => new SpellView(s)).ToArray();
        }

        /// <summary>Occupied slots a splash on this slot also hits, by a spell or an attack. The same neighbours the rules use.</summary>
        public IEnumerable<int> SplashSlots(int slot)
        {
            if (slot > 0 && Board[slot - 1] != null) yield return slot - 1;
            if (slot < Board.Count - 1 && Board[slot + 1] != null) yield return slot + 1;
        }
    }

    /// <summary>How far one side is in one synergy group.</summary>
    public sealed class SynergyView
    {
        public string GroupId { get; }
        /// <summary>Different member cards on the board. Two copies of one card count once.</summary>
        public int Count { get; }
        /// <summary>Index into the group's tiers, -1 while none is reached.</summary>
        public int Tier { get; }
        /// <summary>Members the next tier needs; the highest threshold once it is reached. 0 without tiers.</summary>
        public int Required { get; }
        public bool IsActive => Tier >= 0;

        SynergyView(SynergyGroup group, int count)
        {
            GroupId = group.Id;
            Count = count;
            Tier = group.TierAt(count);
            Required = group.Tiers.Count == 0 ? 0 : group.Tiers[System.Math.Min(Tier + 1, group.Tiers.Count - 1)].RequiredUnits;
        }

        internal static IReadOnlyList<SynergyView> Of(IEnumerable<UnitCard> board) => SynergySystem.Count(board)
            .Select(c => new SynergyView(c.group, c.members))
            .OrderByDescending(s => s.Tier).ThenByDescending(s => s.Count).ThenBy(s => s.GroupId, System.StringComparer.Ordinal)
            .ToArray();
    }

    public sealed class UnitView
    {
        public int Id { get; }
        public string DefinitionId { get; }
        public PassiveType Passive { get; }
        public PlayerSide Owner { get; }
        /// <summary>May be above <see cref="MaxHp"/>: lifesteal knows no maximum.</summary>
        public int Hp { get; }
        public int MaxHp { get; }
        public int Attack { get; }
        public bool CanAttack { get; }
        public int BurnTurns { get; }
        /// <summary>On top of <see cref="Hp"/>; damage takes it first.</summary>
        public int Shield { get; }
        /// <summary>
        /// Share of every damage it is spared at the moment, because it is new on the board. 0 for most. It ends when its
        /// player's next turn starts.
        /// </summary>
        public double Protection { get; }
        public int PoisonDamage { get; }
        public int PoisonTurns { get; }
        public int WaitTurns { get; }
        /// <summary>Upgrades of this card, 0 to 3. Its printed numbers already contain them.</summary>
        public int Elite { get; }
        /// <summary>Printed numbers of this very card: with its upgrades, without anything from the match.</summary>
        public int BaseAttack { get; }
        public int BaseMaxHp { get; }
        /// <summary>Revivals in a row that its base stats are multiplied for. Also in the graveyard, where the row can go on.</summary>
        public int ReviveStacks { get; }
        /// <summary>What a world state multiplies its base stats by at the moment. 1 without one.</summary>
        public double Aura { get; }
        /// <summary>The full moon hangs there because of this unit.</summary>
        public bool MoonLit { get; }
        /// <summary>Own turn starts until it brings the moon. 0 when it has, and for every other unit.</summary>
        public int TurnsUntilMoon { get; }
        /// <summary>What an attack of this unit deals to both neighbours of its target. 0 for most.</summary>
        public int SplashDamage { get; }
        /// <summary>What playing it costs the player of its owner right now; a share of its HP follows them. 0 for most.</summary>
        public int SelfDamage { get; }

        internal UnitView(UnitCard unit, MatchState state)
        {
            Id = unit.Id;
            DefinitionId = unit.Definition.Id;
            Passive = unit.Passive.Type;
            Owner = unit.Owner;
            Hp = unit.Hp;
            MaxHp = unit.MaxHp;
            Attack = unit.Attack;
            CanAttack = unit.CanAttack;
            BurnTurns = unit.BurnTurns;
            Shield = unit.Shield;
            Protection = unit.Protection;
            PoisonDamage = unit.PoisonDamage;
            PoisonTurns = unit.PoisonTurns;
            WaitTurns = unit.WaitTurns;
            Elite = unit.Definition.Elite;
            BaseAttack = unit.Definition.Attack;
            BaseMaxHp = unit.Definition.MaxHp;
            ReviveStacks = unit.ReviveStacks;
            Aura = unit.Aura;
            MoonLit = unit.MoonLit;
            TurnsUntilMoon = unit.Has(PassiveType.FullMoon) ? System.Math.Max(0, unit.Passive.MoonTurns - unit.MoonTurnsLived) : 0;
            SplashDamage = unit.SplashDamage;
            SelfDamage = unit.Passive.WipeCost(state[unit.Owner].PlayerHp);
        }

        /// <summary>What it would take of this much damage right now, shield included. For previews: the rules count the same way.</summary>
        public int Taken(int damage) => DamageShare.Taken(damage, Protection);

        /// <summary>The smallest hit that would kill it right now.</summary>
        public int DamageToKill => DamageShare.Needed(Hp + Shield, Protection);
    }

    public sealed class SpellView
    {
        public int Id { get; }
        public string DefinitionId { get; }
        public CardType Type { get; }
        /// <summary>Ignore it for projectiles.</summary>
        public SpellEffect Effect { get; }
        public SpellTarget Target { get; }
        public int CooldownLeft { get; }
        /// <summary>True if casting it also hits the target's neighbours.</summary>
        public bool HasSplash { get; }

        internal SpellView(SpellCardInstance spell)
        {
            Id = spell.Id;
            DefinitionId = spell.Definition.Id;
            Type = spell.Definition.Type;
            Effect = spell.Definition.Effect;
            Target = spell.Definition.Target;
            CooldownLeft = spell.CooldownLeft;
            HasSplash = spell.Definition.HitsNeighbours;
        }
    }
}
