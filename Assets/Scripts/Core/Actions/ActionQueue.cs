using System;
using System.Collections.Generic;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core
{
    /// <summary>One indivisible rules step. Consequences are enqueued, not executed inline.</summary>
    interface IGameAction
    {
        void Execute(MatchContext context);
    }

    sealed class MatchContext
    {
        public MatchState State { get; }
        public ActionQueue Queue { get; } = new ActionQueue();
        public EventStream Events { get; } = new EventStream();
        public SynergySystem Synergies { get; }
        public WorldStateSystem Worlds { get; }

        public MatchContext(MatchState state)
        {
            State = state;
            Synergies = new SynergySystem(state, Events);
            Worlds = new WorldStateSystem(state, Events);
        }

        /// <summary>Brings the stats of every unit in step with who stands on the board now.</summary>
        public void RefreshStats()
        {
            Worlds.Refresh();
            Synergies.Refresh();
        }
    }

    /// <summary>
    /// Resolves actions depth-first: whatever an action enqueues runs, in order, before the actions
    /// that were already waiting. A bomb's whole chain therefore finishes before the next death. Synergies and world
    /// states follow every action, so the next one already meets the right stats.
    /// </summary>
    sealed class ActionQueue
    {
        const int MaxActionsPerRun = 1000;

        readonly List<IGameAction> _pending = new List<IGameAction>();
        readonly List<IGameAction> _spawned = new List<IGameAction>();

        public void Enqueue(IGameAction action) => _spawned.Add(action);

        /// <summary>Runs until empty, or until the match has a winner (the rest is discarded).</summary>
        public void Run(MatchContext context)
        {
            int executed = 0;
            FlushSpawned();
            while (_pending.Count > 0 && context.State.Winner == null)
            {
                if (++executed > MaxActionsPerRun)
                    throw new InvalidOperationException("Action loop: a trigger chain never settles.");

                var action = _pending[0];
                _pending.RemoveAt(0);
                action.Execute(context);
                context.RefreshStats();
                FlushSpawned();
            }
            _pending.Clear();
        }

        void FlushSpawned()
        {
            _pending.InsertRange(0, _spawned);
            _spawned.Clear();
        }
    }
}
