using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core
{
    /// <summary>A mood over the arena, the unit it comes from and what it does to whom. Ends with its source.</summary>
    sealed class ActiveWorldState
    {
        public WorldStateKind Kind { get; }
        public UnitCard Source { get; }
        /// <summary>The side the source stood on when it began.</summary>
        public PlayerSide Side { get; }
        readonly AuraModifier[] _modifiers;

        public ActiveWorldState(WorldStateKind kind, UnitCard source, params AuraModifier[] modifiers)
        {
            Kind = kind;
            Source = source;
            Side = source.Controller;
            _modifiers = modifiers;
        }

        public IEnumerable<double> MultipliersFor(UnitCard unit) => _modifiers.Where(m => Reaches(m, unit)).Select(m => m.Multiplier);

        bool Reaches(AuraModifier modifier, UnitCard unit) => modifier.Target == AuraTarget.Source
            ? unit == Source
            : unit != Source && unit.Controller == Side && unit.Definition.Synergies.Any(g => g.Id == modifier.GroupId);
    }

    /// <summary>
    /// What hangs over the arena, one state per source, and the auras it gives. The strongest multiplier that reaches a unit
    /// counts; they are never multiplied with one another. A new kind of state needs an entry in
    /// <see cref="WorldStateKind"/> and an action that calls <see cref="Begin"/>.
    /// </summary>
    sealed class WorldStateSystem
    {
        static readonly PlayerSide[] Sides = { PlayerSide.One, PlayerSide.Two };

        readonly MatchState _state;
        readonly EventStream _events;
        /// <summary>Oldest first. The latest one sets the mood.</summary>
        readonly List<ActiveWorldState> _active = new List<ActiveWorldState>();

        public WorldStateSystem(MatchState state, EventStream events)
        {
            _state = state;
            _events = events;
        }

        public void Begin(ActiveWorldState state)
        {
            _active.Add(state);
            Settle();
            _events.Publish(new WorldStateChanged(state.Kind, true, state.Source.Id, state.Side, WorldStateEnd.None, _state.World));
        }

        /// <summary>Clears every state of the kind, on both sides. A unit that brought the moon has to wait its turns anew.</summary>
        public void Dispel(WorldStateKind kind)
        {
            foreach (var state in _active.Where(s => s.Kind == kind).ToArray())
            {
                state.Source.MoonTurnsLived = 0;
                End(state, WorldStateEnd.Dispelled);
            }
        }

        /// <summary>Ends what has lost its source and gives everyone on the board the aura that reaches them.</summary>
        public void Refresh()
        {
            foreach (var state in _active.Where(s => s.Source.Controller != s.Side || !_state.IsOnBoard(s.Source)).ToArray())
                End(state, WorldStateEnd.SourceLost);
            Settle();
        }

        void End(ActiveWorldState state, WorldStateEnd reason)
        {
            _active.Remove(state);
            Settle();
            _events.Publish(new WorldStateChanged(state.Kind, false, state.Source.Id, state.Side, reason, _state.World));
        }

        /// <summary>Before the event goes out, so that the view that belongs to it is already right.</summary>
        void Settle()
        {
            _state.World = _active.Count > 0 ? _active[_active.Count - 1].Kind : WorldStateKind.None;
            foreach (var side in Sides)
                foreach (var unit in _state[side].Board)
                    unit?.SetAura(_active.SelectMany(s => s.MultipliersFor(unit)).DefaultIfEmpty(1).Max());
        }
    }
}
