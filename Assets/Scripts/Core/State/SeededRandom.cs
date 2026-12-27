using System.Collections.Generic;

namespace PatatesJoe.Core
{
    public interface IRandom
    {
        /// <summary>Uniform integer in [0, maxExclusive).</summary>
        int NextInt(int maxExclusive);

        /// <summary>Uniform double in [0, 1).</summary>
        double NextDouble();
    }

    /// <summary>SplitMix64. Owned by the match, so the same seed and commands replay identically.</summary>
    public sealed class SeededRandom : IRandom
    {
        ulong _state;

        public SeededRandom(ulong seed) => _state = seed;

        ulong Next()
        {
            unchecked
            {
                _state += 0x9E3779B97F4A7C15UL;
                ulong z = _state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        public double NextDouble() => (Next() >> 11) * (1.0 / (1UL << 53));

        public int NextInt(int maxExclusive) => (int)(NextDouble() * maxExclusive);
    }

    static class RandomExtensions
    {
        /// <summary>Fisher-Yates.</summary>
        public static void Shuffle<T>(this IRandom random, IList<T> items)
        {
            for (int i = items.Count - 1; i > 0; i--)
            {
                int j = random.NextInt(i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
        }
    }
}
