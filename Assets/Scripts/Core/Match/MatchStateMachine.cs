using System;
using System.Collections.Generic;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core
{
    public enum MatchPhase
    {
        NotStarted,
        TurnStart,
        /// <summary>The only phase that accepts player commands.</summary>
        Main,
        Resolving,
        TurnEnd,
        GameOver
    }

    /// <summary>A player's deck: unit cards and spell cards are kept in separate hands.</summary>
    public sealed class PlayerDeck
    {
        public IReadOnlyList<UnitDefinition> Units { get; }
        public IReadOnlyList<SpellDefinition> Spells { get; }

        public PlayerDeck(IReadOnlyList<UnitDefinition> units, IReadOnlyList<SpellDefinition> spells)
        {
            Units = units ?? throw new ArgumentNullException(nameof(units));
            Spells = spells ?? throw new ArgumentNullException(nameof(spells));
        }
    }

    /// <summary>
    /// Entry point of the headless game. Feed it commands; read back <see cref="GetView"/> and
    /// <see cref="Events"/>. Each command resolves completely before the call returns.
    /// </summary>
    public sealed class MatchStateMachine
    {
        readonly MatchContext _context;
        readonly TurnSystem _turns;
        readonly CombatResolver _combat;
        int _nextCardId = 1;

        public MatchPhase Phase { get; private set; } = MatchPhase.NotStarted;
        public PlayerSide ActiveSide => State.ActiveSide;
        public PlayerSide? Winner => State.Winner;
        public EventStream Events => _context.Events;

        internal MatchContext Context => _context;
        internal MatchState State => _context.State;

        public MatchStateMachine(MatchConfig config, PlayerDeck one, PlayerDeck two, ulong seed)
            : this(config, one, two, new SeededRandom(seed)) { }

        public MatchStateMachine(MatchConfig config, PlayerDeck one, PlayerDeck two, IRandom random)
        {
            _context = new MatchContext(new MatchState(config, random));
            _turns = new TurnSystem(_context);
            _combat = new CombatResolver(_context);
            LoadDeck(State[PlayerSide.One], one);
            LoadDeck(State[PlayerSide.Two], two);
        }

        void LoadDeck(PlayerState player, PlayerDeck deck)
        {
            foreach (var unit in deck.Units)
                player.DrawQueue.Add(new UnitCard(_nextCardId++, unit, player.Side));
            foreach (var spell in deck.Spells)
                player.SpellHand.Add(new SpellCardInstance(_nextCardId++, spell));
        }

        /// <summary>Shuffles, deals the opening hands and starts the first turn.</summary>
        public void Start(PlayerSide firstPlayer = PlayerSide.One)
        {
            if (Phase != MatchPhase.NotStarted) throw new InvalidOperationException("Match already started.");

            State.ActiveSide = firstPlayer; // The views of the deal already tell who begins.
            foreach (var side in new[] { PlayerSide.One, PlayerSide.Two })
            {
                if (State.Config.ShuffleDecks) State.Random.Shuffle(State[side].DrawQueue);
                _turns.RefillHand(State[side]);
            }
            RunTurnStart(firstPlayer);
        }

        /// <summary>The match as one player may see it.</summary>
        public MatchView GetView(PlayerSide viewer) => new MatchView(State, Phase, viewer);

        /// <summary>
        /// Sandbox only: this card, wherever it is, gets other printed numbers, e.g. those of another upgrade. False when there
        /// is no such unit, when the definition is of another card, and outside of the <see cref="MatchPhase.Main"/> phase. On the
        /// board it keeps the damage it has taken, spell bonuses, shield, burn and poison. Not a move: it costs no turn, and
        /// either side's cards can be changed. <see cref="UnitRedefined"/> tells the views.
        /// </summary>
        public bool ReplaceDefinition(int unitId, UnitDefinition definition)
        {
            if (Phase != MatchPhase.Main || definition == null) return false;
            var standing = State.FindOnBoard(unitId);
            var unit = standing ?? FindOffBoard(unitId);
            if (unit == null || unit.Definition.Id != definition.Id) return false;

            unit.Redefine(definition, standing != null);
            _context.RefreshStats(); // First, so that the view of the last event is right.
            _context.Events.Publish(new UnitRedefined(unit.Owner, unit.Id,
                faceUp: standing != null || State[unit.Owner].Graveyard.Contains(unit)));
            return true;
        }

        UnitCard FindOffBoard(int unitId)
        {
            foreach (var side in new[] { PlayerSide.One, PlayerSide.Two })
                foreach (var zone in new[] { State[side].Hand, State[side].DrawQueue, State[side].Graveyard })
                {
                    var unit = zone.Find(u => u.Id == unitId);
                    if (unit != null) return unit;
                }
            return null;
        }

        // ---- Commands ----

        /// <summary>Plays a unit from hand. This ends the turn.</summary>
        public CommandResult PlayUnit(PlayerSide side, int unitId, int slot) =>
            Submit(side, endsTurn: true, () =>
            {
                var player = State[side];
                var unit = player.Hand.Find(u => u.Id == unitId);
                if (unit == null) return CommandResult.CardNotInHand;
                if (slot < 0 || slot >= player.Board.Length || player.Board[slot] != null)
                    return CommandResult.InvalidSlot;

                _context.Queue.Enqueue(new SummonAction(unit, slot));
                return CommandResult.Ok;
            });

        /// <summary>Casts a ready spell. Does not use up the turn.</summary>
        public CommandResult CastSpell(PlayerSide side, int spellId, int? targetId = null) =>
            Submit(side, endsTurn: false, () => _combat.CastSpell(side, spellId, targetId));

        public CommandResult AttackUnit(PlayerSide side, int attackerId, int targetId) =>
            Submit(side, endsTurn: false, () => _combat.AttackUnit(side, attackerId, targetId));

        public CommandResult AttackPlayer(PlayerSide side, int attackerId) =>
            Submit(side, endsTurn: false, () => _combat.AttackPlayer(side, attackerId));

        /// <summary>Passes without playing a unit, e.g. with a full board or an empty hand.</summary>
        public CommandResult EndTurn(PlayerSide side) =>
            Submit(side, endsTurn: true, () => CommandResult.Ok);

        CommandResult Submit(PlayerSide side, bool endsTurn, Func<CommandResult> command)
        {
            if (Phase == MatchPhase.NotStarted || Phase == MatchPhase.GameOver) return CommandResult.MatchNotRunning;
            if (Phase != MatchPhase.Main) return CommandResult.StillResolving;
            if (side != State.ActiveSide) return CommandResult.NotYourTurn;

            Phase = MatchPhase.Resolving;
            var result = command();
            if (result != CommandResult.Ok)
            {
                Phase = MatchPhase.Main;
                return result;
            }

            _context.Queue.Run(_context);
            if (State.Winner != null)
            {
                Phase = MatchPhase.GameOver;
            }
            else if (endsTurn)
            {
                Phase = MatchPhase.TurnEnd;
                _turns.EndTurn();
                RunTurnStart(side.Opponent());
            }
            else
            {
                Phase = MatchPhase.Main;
            }
            return CommandResult.Ok;
        }

        void RunTurnStart(PlayerSide side)
        {
            Phase = MatchPhase.TurnStart;
            _turns.BeginTurn(side);
            _context.Queue.Run(_context); // Burn and poison deaths and their chains.
            _turns.RefillHand(State.Active);
            Phase = MatchPhase.Main;
        }
    }
}
