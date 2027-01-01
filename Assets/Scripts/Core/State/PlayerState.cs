using System;
using System.Collections.Generic;

namespace PatatesJoe.Core
{
    sealed class PlayerState
    {
        public PlayerSide Side { get; }
        public int PlayerHp { get; set; }

        /// <summary>Index 0 is drawn next.</summary>
        public List<UnitCard> DrawQueue { get; } = new List<UnitCard>();
        public List<UnitCard> Hand { get; } = new List<UnitCard>();
        public List<UnitCard> Graveyard { get; } = new List<UnitCard>();

        /// <summary>Fixed slots, null when empty. Slot index defines left/right neighbours.</summary>
        public UnitCard[] Board { get; }

        public List<SpellCardInstance> SpellHand { get; } = new List<SpellCardInstance>();
        public List<SpellCardInstance> SpellCooldown { get; } = new List<SpellCardInstance>();

        public PlayerState(PlayerSide side, MatchConfig config)
        {
            Side = side;
            PlayerHp = config.PlayerHpOf(side);
            Board = new UnitCard[config.BoardSlots];
        }

        public int SlotOf(UnitCard unit) => Array.IndexOf(Board, unit);

        public int FirstEmptySlot() => Array.IndexOf(Board, null);

        public UnitCard FirstOnBoard(PassiveType passive)
        {
            foreach (var unit in Board)
                if (unit != null && !unit.PendingDeath && unit.Has(passive))
                    return unit;
            return null;
        }

        public IEnumerable<UnitCard> Neighbours(int slot)
        {
            if (slot > 0 && Board[slot - 1] != null) yield return Board[slot - 1];
            if (slot < Board.Length - 1 && Board[slot + 1] != null) yield return Board[slot + 1];
        }
    }
}
