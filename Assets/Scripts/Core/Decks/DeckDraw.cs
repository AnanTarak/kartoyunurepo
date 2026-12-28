using System;
using System.Collections.Generic;
using System.Linq;

namespace PatatesJoe.Core
{
    /// <summary>A card that may be drawn into a deck. Its weight counts among the cards of the same rarity.</summary>
    public readonly struct DeckCandidate
    {
        public readonly Rarity Rarity;
        public readonly double Weight;
        public readonly IReadOnlyCollection<string> Groups;

        public DeckCandidate(Rarity rarity, double weight, params string[] groups)
        {
            Rarity = rarity;
            Weight = Math.Max(0, weight);
            Groups = groups;
        }
    }

    /// <summary>What <see cref="DeckDraw.Cards"/> goes by.</summary>
    public sealed class DeckChances
    {
        /// <summary>Shared by the cards of the rarity that are left, as with the pots.</summary>
        public Func<Rarity, double> RarityWeight;
        /// <summary>From 0 to 1: how closely the deck keeps up with the rarer cards of the deck it plays against.</summary>
        public double Influence;
        /// <summary>Multiplies the chance of a card once for each of its groups that is in the deck already.</summary>
        public double Synergy = 1;
    }

    /// <summary>Puts a random deck together: how many cards, and which ones.</summary>
    public static class DeckDraw
    {
        /// <summary>
        /// A random size from <paramref name="least"/> to <paramref name="most"/>, as far as they lie within the limits.
        /// Otherwise the limit that comes closest.
        /// </summary>
        public static int Size(IRandom random, int least, int most, int min, int max)
        {
            least = Math.Clamp(least, min, max);
            return least + random.NextInt(Math.Clamp(most, least, max) - least + 1);
        }

        /// <summary>
        /// Positions of the drawn cards in the pool, none of them twice. A weight of zero keeps a card out, unless there would
        /// be fewer than <paramref name="minimum"/>. <paramref name="against"/> holds the rarities of the other deck.
        /// </summary>
        public static IReadOnlyList<int> Cards(IRandom random, IReadOnlyList<DeckCandidate> pool, int count, int minimum,
            DeckChances chances, IEnumerable<Rarity> against)
        {
            if (pool.Count < minimum) throw new ArgumentException($"A deck needs at least {minimum} different cards here, but there are only {pool.Count} to draw from.");

            var drawn = new List<int>();
            var groups = new HashSet<string>();
            var unmatched = against.ToList();
            while (drawn.Count < Math.Min(count, pool.Count))
            {
                var left = Enumerable.Range(0, pool.Count).Except(drawn).ToArray();
                var sums = left.GroupBy(i => pool[i].Rarity).ToDictionary(g => g.Key, g => g.Sum(i => pool[i].Weight));
                var shares = Shares(sums.Keys.Where(r => sums[r] > 0).ToArray(), chances, unmatched);
                int next = WeightedPick.Index(random, left.Select(i => pool[i]).Select(c => c.Weight <= 0 ? 0
                    : shares[c.Rarity] * c.Weight / sums[c.Rarity] * Math.Pow(chances.Synergy, c.Groups.Count(groups.Contains))).ToArray());
                if (next < 0)
                {
                    if (drawn.Count >= minimum) break;
                    next = random.NextInt(left.Length); // Only cards with a weight of zero are left.
                }
                var card = pool[left[next]];
                drawn.Add(left[next]);
                groups.UnionWith(card.Groups);
                unmatched.Remove(card.Rarity);
            }
            return drawn;
        }

        /// <summary>
        /// The weights say how rare a deck is at least. Where the other deck has a larger share of a rarer kind than that, its
        /// cards that are not matched yet raise the share, at the expense of the common cards.
        /// </summary>
        static Dictionary<Rarity, double> Shares(IReadOnlyCollection<Rarity> rarities, DeckChances chances, IReadOnlyCollection<Rarity> unmatched)
        {
            double Weight(Rarity r) => Math.Max(0, chances.RarityWeight(r));
            double weights = rarities.Sum(Weight);
            var shares = rarities.ToDictionary(r => r, r => weights > 0 ? Weight(r) / weights : 0);

            double matchable = unmatched.Count(rarities.Contains);
            double raised = 0;
            foreach (var rarity in rarities.Where(r => r != Rarity.Common && matchable > 0))
            {
                double more = chances.Influence * Math.Max(0, unmatched.Count(r => r == rarity) / matchable - shares[rarity]);
                shares[rarity] += more;
                raised += more;
            }
            if (shares.ContainsKey(Rarity.Common)) shares[Rarity.Common] = Math.Max(0, shares[Rarity.Common] - raised);
            return shares;
        }
    }
}
