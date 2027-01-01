using System.Collections.Generic;
using PatatesJoe.Core;

namespace PatatesJoe.UI
{
    /// <summary>
    /// Gives the numbers from 0 to count - 1 in random order, each once before any comes again, and never the same twice in a
    /// row, also not where one round ends and the next begins.
    /// </summary>
    public sealed class ShuffleBag
    {
        readonly IRandom _random;
        readonly List<int> _left = new List<int>();
        int _count;

        /// <summary>What was drawn last, -1 before the first time.</summary>
        public int Last { get; private set; } = -1;

        public ShuffleBag(IRandom random) => _random = random;

        /// <summary>count: how many there are, at least 1. Another number than last time begins a new round.</summary>
        public int Next(int count)
        {
            if (count != _count) _left.Clear();
            _count = count;
            if (_left.Count == 0)
                for (int i = 0; i < count; i++) _left.Add(i);

            // The last one of the round before waits for at least one other.
            int barred = _left.Count > 1 ? _left.IndexOf(Last) : -1;
            int at = _random.NextInt(barred < 0 ? _left.Count : _left.Count - 1);
            if (barred >= 0 && at >= barred) at++;
            Last = _left[at];
            _left.RemoveAt(at);
            return Last;
        }
    }
}
