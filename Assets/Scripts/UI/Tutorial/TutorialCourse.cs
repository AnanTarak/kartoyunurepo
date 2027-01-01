using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Core.Events;

namespace PatatesJoe.UI
{
    /// <summary>What the tutorial teaches, in the order in which it is offered.</summary>
    public enum Lesson
    {
        Goal, Hand, Place, Protection, AttackUnit, Guard, AttackPlayer, Spell, Cooldown, EndTurn, Synergy, SynergyWorks, Farewell
    }

    /// <summary>
    /// Which lesson comes next, worked out from the match alone. A lesson is over when the player has done what it is about,
    /// also when that happened before anyone asked for it, and one that does not fit at the moment makes room for the next. So
    /// no order of play can bring it to a stop. No scene access.
    /// </summary>
    public sealed class TutorialCourse
    {
        const PlayerSide Me = PlayerSide.One;

        public static readonly IReadOnlyList<Lesson> All = (Lesson[])System.Enum.GetValues(typeof(Lesson));

        readonly HashSet<Lesson> _done = new HashSet<Lesson>();
        readonly HashSet<int> _guards = new HashSet<int>();
        bool _guardWasHit;

        public bool IsOver => _done.Count == All.Count;
        public int DoneCount => _done.Count;
        public bool IsDone(Lesson lesson) => _done.Contains(lesson);
        public void Finish(Lesson lesson) => _done.Add(lesson);
        public void FinishAll() => _done.UnionWith(All);

        /// <summary>Only something to read. The others wait for a move.</summary>
        public static bool IsRead(Lesson lesson) => lesson != Lesson.Place && lesson != Lesson.AttackUnit && lesson != Lesson.AttackPlayer
            && lesson != Lesson.Spell && lesson != Lesson.Synergy;

        /// <summary>An event is about to be shown, together with the match of that moment.</summary>
        public void Hear(GameEvent gameEvent, MatchView view)
        {
            switch (gameEvent)
            {
                case UnitSummoned summoned when summoned.Side == Me:
                    Finish(Lesson.Place);
                    break;
                case AttackDeclared attack when view != null && view.ActiveSide == Me:
                    Finish(attack.TargetId == null ? Lesson.AttackPlayer : Lesson.AttackUnit);
                    break;
                case AttackDeclared attack:
                    _guardWasHit |= attack.TargetId is int target && _guards.Contains(target);
                    break;
                case SpellCast cast when cast.Side == Me: Finish(Lesson.Spell); break;
                case SynergyChanged change when change.Side == Me && change.Tier >= 0: Finish(Lesson.Synergy); break;
            }
            if (view == null) return;
            foreach (var unit in view.Self.Board)
                if (unit != null && unit.Passive == PassiveType.GuardPlayer) _guards.Add(unit.Id);
        }

        /// <summary>
        /// The player has made a move while this was on the screen. Whoever plays on has read it, or does not want to.
        /// </summary>
        public void PlayedOn(Lesson shown)
        {
            if (IsRead(shown)) Finish(shown);
        }

        /// <summary>Null: nothing to say right now.</summary>
        public Lesson? Next(MatchView view, bool canAct)
        {
            if (view == null || view.Winner != null) return null;
            foreach (var lesson in All)
                if (!_done.Contains(lesson) && Fits(lesson, view, canAct)) return lesson;
            return null;
        }

        bool Fits(Lesson lesson, MatchView view, bool canAct)
        {
            switch (lesson)
            {
                // These two answer something that is happening, whoever's turn it is.
                case Lesson.Protection: return view.Self.Board.Any(u => u != null && u.Protection > 0);
                case Lesson.Guard when _guardWasHit: return view.Self.PlayerGuarded;
            }
            if (!canAct) return false;
            switch (lesson)
            {
                case Lesson.Goal: return true;
                case Lesson.Hand: return view.Hand.Count > 0;
                case Lesson.Place: return view.Hand.Count > 0 && HasRoom(view);
                case Lesson.AttackUnit: return CanAttack(view) && view.Opponent.Board.Any(u => u != null);
                case Lesson.AttackPlayer: return CanAttack(view) && !view.Opponent.PlayerGuarded;
                case Lesson.Spell: return SpellToCast(view) != null;
                case Lesson.Cooldown: return view.Self.SpellCooldown.Count > 0;
                case Lesson.EndTurn: return view.TurnNumber > 2;
                case Lesson.Synergy: return HasRoom(view) && Partner(view) != null;
                case Lesson.SynergyWorks: return view.Self.Synergies.Any(s => s.IsActive);
                case Lesson.Farewell: return _done.Count == All.Count - 1 || view.TurnNumber > LastTurn;
                case Lesson.Guard: return view.TurnNumber > 2 && view.Self.PlayerGuarded; // Nobody has run into it yet.
                default: return false;
            }
        }

        /// <summary>Whoever is still playing by then has understood it, even if a lesson never came up.</summary>
        const int LastTurn = 16;

        static bool HasRoom(MatchView view) => view.Self.Board.Any(u => u == null);
        static bool CanAttack(MatchView view) => view.Self.Board.Any(u => u != null && u.CanAttack);

        /// <summary>One at an enemy first: those are the easiest to see.</summary>
        public static SpellView SpellToCast(MatchView view) => view.SpellHand.Where(s =>
                s.Target == SpellTarget.EnemyUnit ? view.Opponent.Board.Any(u => u != null)
                : s.Target == SpellTarget.FriendlyUnit && view.Self.Board.Any(u => u != null))
            .OrderByDescending(s => s.Target == SpellTarget.EnemyUnit).FirstOrDefault();

        /// <summary>
        /// The group a card in the hand would share, and the two cards: one that is on the board already comes before a pair that
        /// is still in the hand. Set by whoever knows the cards.
        /// </summary>
        public System.Func<MatchView, SynergyPair> Partner { private get; set; } = _ => null;
        internal SynergyPair PartnerIn(MatchView view) => Partner(view);
    }

    /// <summary>Two cards that make a synergy, and which of them is to be played next.</summary>
    public sealed class SynergyPair
    {
        public UnitView ToPlay, Other;
        public string GroupId;
    }
}
