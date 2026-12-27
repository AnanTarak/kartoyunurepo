using System;
using System.Collections.Generic;

namespace PatatesJoe.Core.Events
{
    /// <summary>
    /// Ordered record of everything that happened. UI should queue what it receives and animate at
    /// its own pace: the rules have already finished resolving by then.
    /// </summary>
    public sealed class EventStream
    {
        readonly List<GameEvent> _history = new List<GameEvent>();
        readonly Action<GameEvent>[] _listeners = new Action<GameEvent>[2];

        internal IReadOnlyList<GameEvent> History => _history;

        /// <summary>Receive events as one player sees them, with the opponent's secrets removed.</summary>
        public void Subscribe(PlayerSide viewer, Action<GameEvent> listener) => _listeners[(int)viewer] += listener;

        public void Unsubscribe(PlayerSide viewer, Action<GameEvent> listener) => _listeners[(int)viewer] -= listener;

        internal void Publish(GameEvent gameEvent)
        {
            _history.Add(gameEvent);
            _listeners[0]?.Invoke(gameEvent.VisibleTo(PlayerSide.One));
            _listeners[1]?.Invoke(gameEvent.VisibleTo(PlayerSide.Two));
        }
    }
}
