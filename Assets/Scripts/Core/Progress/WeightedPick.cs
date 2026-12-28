using System.Collections.Generic;

namespace PatatesJoe.Core
{
    /// <summary>A draw in which every entry has its own weight. Pots and rival decks both use it.</summary>
    public static class WeightedPick
    {
        /// <summary>Index of the drawn entry, or -1 when no weight is above zero. Weights need not add up to anything.</summary>
        public static int Index(IRandom random, IReadOnlyList<double> weights)
        {
            double total = 0;
            foreach (double weight in weights) total += System.Math.Max(0, weight);
            if (total <= 0) return -1;

            double left = random.NextDouble() * total;
            int last = -1;
            for (int i = 0; i < weights.Count; i++)
            {
                if (weights[i] <= 0) continue;
                last = i;
                left -= weights[i];
                if (left < 0) return i;
            }
            return last; // Rounding used up the very last bit.
        }
    }
}
