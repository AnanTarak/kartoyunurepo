using System.Linq;
using PatatesJoe.Arena;
using PatatesJoe.Core;

namespace PatatesJoe.UI
{
    /// <summary>What the player has picked up or clicked: a unit card, a spell card or a unit on the board.</summary>
    public sealed class Selection
    {
        public UnitView UnitCard;
        public SpellView Spell;
        /// <summary>Slot of the attacking unit, or -1.</summary>
        public int AttackerSlot = -1;

        public bool IsAttack => AttackerSlot >= 0;
        public int CardId => UnitCard?.Id ?? Spell?.Id ?? 0;
    }

    /// <summary>What the pointer is over. Slot -1 means no slot.</summary>
    public struct HoverTarget
    {
        public PlayerSide Side;
        public int Slot;
        public bool OpponentNexus;
        /// <summary>Over the table, i.e. not over the hand or a button.</summary>
        public bool Board;

        public static HoverTarget Nothing => new HoverTarget { Slot = -1 };
        public bool Equals(HoverTarget other) =>
            Side == other.Side && Slot == other.Slot && OpponentNexus == other.OpponentNexus && Board == other.Board;
    }

    /// <summary>
    /// Works out the highlight of every slot from the board, the selection and the pointer. No scene access.
    /// Splash comes from <see cref="PlayerView.SplashSlots"/>, so the preview cannot disagree with the rules.
    /// </summary>
    public sealed class TargetingPreview
    {
        public readonly Highlight[] Mine;
        public readonly Highlight[] Theirs;
        public Highlight MyNexus;
        /// <summary>HP the own Nexus pays for the card that would land here. 0 for most.</summary>
        public int MyNexusCost;
        public Highlight TheirNexus;

        TargetingPreview(int slots)
        {
            Mine = new Highlight[slots];
            Theirs = new Highlight[slots];
        }

        public static TargetingPreview Compute(MatchView view, Selection selection, HoverTarget hover)
        {
            var result = new TargetingPreview(view.Self.Board.Count);
            bool overMine = hover.Slot >= 0 && hover.Side == view.Self.Side;
            bool overTheirs = hover.Slot >= 0 && !overMine;

            if (selection == null)
            {
                if (overMine && view.Self.Board[hover.Slot] != null) result.Mine[hover.Slot] = Highlight.Hover;
                if (overTheirs && view.Opponent.Board[hover.Slot] != null) result.Theirs[hover.Slot] = Highlight.Hover;
            }
            else if (selection.IsAttack)
            {
                MarkOccupied(view.Opponent, result.Theirs, true);
                if (overTheirs && Raise(result.Theirs, hover.Slot, Highlight.Target) && view.Self.Board[selection.AttackerSlot]?.SplashDamage > 0)
                    result.MarkSplash(view.Opponent, hover.Slot);
                if (!view.Opponent.NexusGuarded)
                    result.TheirNexus = hover.OpponentNexus ? Highlight.Target : Highlight.Available;
                result.Mine[selection.AttackerSlot] = Highlight.Selected;
            }
            else if (selection.UnitCard != null)
            {
                MarkOccupied(view.Self, result.Mine, false);
                if (overMine && Raise(result.Mine, hover.Slot, Highlight.Friendly)
                    && selection.UnitCard.Passive == PassiveType.BoardWipeSelfDamage)
                {
                    // From the view of now: the card in the hand may have been picked up when the Nexus had other HP.
                    result.MyNexusCost = view.Hand.FirstOrDefault(u => u.Id == selection.UnitCard.Id)?.SelfDamage ?? selection.UnitCard.SelfDamage;
                    if (result.MyNexusCost > 0) result.MyNexus = Highlight.Splash;
                    for (int i = 0; i < result.Theirs.Length; i++)
                        if (view.Opponent.Board[i] != null) result.Theirs[i] = Highlight.Splash;
                }
            }
            else
            {
                result.AddSpell(view, selection.Spell, hover, overMine, overTheirs);
            }
            return result;
        }

        void AddSpell(MatchView view, SpellView spell, HoverTarget hover, bool overMine, bool overTheirs)
        {
            switch (spell.Target)
            {
                case SpellTarget.EnemyUnit:
                    MarkOccupied(view.Opponent, Theirs, true);
                    if (overTheirs && Raise(Theirs, hover.Slot, Highlight.Target) && spell.HasSplash)
                        MarkSplash(view.Opponent, hover.Slot);
                    break;
                case SpellTarget.FriendlyUnit:
                    MarkOccupied(view.Self, Mine, true);
                    if (overMine) Raise(Mine, hover.Slot, Highlight.Friendly);
                    break;
                case SpellTarget.None:
                    MyNexus = hover.Board ? Highlight.Friendly : Highlight.Available;
                    break;
            }
        }

        void MarkSplash(PlayerView opponent, int target)
        {
            foreach (int slot in opponent.SplashSlots(target)) Theirs[slot] = Highlight.Splash;
        }

        static void MarkOccupied(PlayerView player, Highlight[] marks, bool occupied)
        {
            for (int i = 0; i < marks.Length; i++)
                if (player.Board[i] != null == occupied) marks[i] = Highlight.Available;
        }

        /// <summary>Only a valid choice can become the target.</summary>
        static bool Raise(Highlight[] marks, int slot, Highlight to)
        {
            if (marks[slot] != Highlight.Available) return false;
            marks[slot] = to;
            return true;
        }

    }
}
