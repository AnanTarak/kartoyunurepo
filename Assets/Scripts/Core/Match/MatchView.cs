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

        internal MatchView(MatchState state, MatchPhase phase, PlayerSide viewer)
        {
            Viewer = viewer;
            Phase = phase;
            ActiveSide = state.ActiveSide;
            TurnNumber = state.TurnNumber;
            Winner = state.Winner;
            Hand = state[viewer].Hand.Select(u => new UnitView(u)).ToArray();
            SpellHand = state[viewer].SpellHand.Select(s => new SpellView(s)).ToArray();
            Self = new PlayerView(state[viewer], state.Config);
            Opponent = new PlayerView(state[viewer.Opponent()], state.Config);
        }
    }

    /// <summary>What both players can see about one player.</summary>
    public sealed class PlayerView
    {
        public PlayerSide Side { get; }
        public int NexusHp { get; }
        public int NexusMaxHp { get; }
        public int HandCount { get; }
        public int SpellHandCount { get; }
        public int DrawQueueCount { get; }

        /// <summary>One entry per slot, null when empty.</summary>
        public IReadOnlyList<UnitView> Board { get; }
        public IReadOnlyList<UnitView> Graveyard { get; }
        public IReadOnlyList<SpellView> SpellCooldown { get; }

        /// <summary>True while a guard blocks direct attacks on this player's Nexus.</summary>
        public bool NexusGuarded { get; }

        /// <summary>Every group with at least one member on the board, active or not. Active ones first.</summary>
        public IReadOnlyList<SynergyView> Synergies { get; }

        internal PlayerView(PlayerState player, MatchConfig config)
        {
            Synergies = SynergyView.Of(player.Board);
            Side = player.Side;
            NexusHp = player.NexusHp;
            NexusMaxHp = config.NexusHp;
            NexusGuarded = player.FirstOnBoard(PassiveType.GuardNexus) != null;
            HandCount = player.Hand.Count;
            SpellHandCount = player.SpellHand.Count;
            DrawQueueCount = player.DrawQueue.Count;
            Board = player.Board.Select(u => u == null ? null : new UnitView(u)).ToArray();
            Graveyard = player.Graveyard.Select(u => new UnitView(u)).ToArray();
            SpellCooldown = player.SpellCooldown.Select(s => new SpellView(s)).ToArray();
        }

        /// <summary>Occupied slots a splash on this slot also hits. The same neighbours the rules use.</summary>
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
        public int Hp { get; }
        public int MaxHp { get; }
        public int Attack { get; }
        public bool CanAttack { get; }
        public int BurnTurns { get; }
        /// <summary>On top of <see cref="Hp"/>; damage takes it first.</summary>
        public int Shield { get; }
        public int PoisonDamage { get; }
        public int PoisonTurns { get; }
        public int WaitTurns { get; }

        internal UnitView(UnitCard unit)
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
            PoisonDamage = unit.PoisonDamage;
            PoisonTurns = unit.PoisonTurns;
            WaitTurns = unit.WaitTurns;
        }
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
