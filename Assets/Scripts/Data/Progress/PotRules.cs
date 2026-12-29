using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core;
using UnityEngine;

namespace PatatesJoe.Data
{
    /// <summary>What comes out of a pot. First the rarity is drawn, then a card of that rarity.</summary>
    [CreateAssetMenu(fileName = "PotRules", menuName = "Mashed!/Pot Rules")]
    public sealed class PotRules : ScriptableObject
    {
        [Tooltip("Pots a new player breaks before anything else, and no two hold the same card. With Patates Joe they make the 8 units of a deck. A player who still owns too few units gets the missing pots on top.")]
        [SerializeField, Min(1)] int starterPots = DeckRules.MinUnits - 1;
        [Header("Chances, as weights")]
        [SerializeField, Min(0)] float common = 70;
        [SerializeField, Min(0)] float rare = 20;
        [SerializeField, Min(0)] float veryRare = 8;
        [SerializeField, Min(0)] float legendary = 2;

        public int StarterPots => starterPots;

        public float WeightOf(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Common: return common;
                case Rarity.Rare: return rare;
                case Rarity.VeryRare: return veryRare;
                default: return legendary;
            }
        }

        /// <summary>
        /// Draws one of these cards. Which cards may still come is up to <see cref="PlayerProgress.UnitsInPots"/>: a rarity
        /// that has run out leaves its share to the others in proportion. Null when there is nothing left to draw.
        /// </summary>
        public PotatoCardData Roll(IRandom random, IEnumerable<PotatoCardData> available)
        {
            var pools = Pools(available);
            int drawn = WeightedPick.Index(random, pools.Select(p => p.weight).ToArray());
            return drawn < 0 ? null : pools[drawn].cards[random.NextInt(pools[drawn].cards.Length)];
        }

        /// <summary>The chance, 0 to 1, that <see cref="Roll"/> draws this rarity from these cards.</summary>
        public float ChanceOf(Rarity rarity, IEnumerable<PotatoCardData> available)
        {
            var pools = Pools(available);
            double total = pools.Sum(p => p.weight);
            return total > 0 ? (float)(pools.Where(p => p.cards[0].Rarity == rarity).Sum(p => p.weight) / total) : 0;
        }

        /// <summary>The cards by rarity, each rarity with its weight.</summary>
        (PotatoCardData[] cards, double weight)[] Pools(IEnumerable<PotatoCardData> available)
        {
            var pools = available.GroupBy(c => c.Rarity).OrderBy(g => g.Key)
                .Select(g => (cards: g.ToArray(), weight: (double)Mathf.Max(0, WeightOf(g.Key)))).ToArray();
            // Only cards that should never come are left. A pot is paid for and must not be empty, so the lowest rarity it is.
            if (pools.Length > 0 && pools.All(p => p.weight <= 0)) pools[0].weight = 1;
            return pools;
        }

        /// <summary>What is wrong with the numbers in the Inspector, in the designer's language.</summary>
        internal IEnumerable<string> Problems()
        {
            if (common <= 0 && rare <= 0 && veryRare <= 0 && legendary <= 0)
                yield return "Saksı şanslarının hepsi 0. En az bir nadirliğe şans ver.";
        }

        void OnValidate()
        {
            foreach (string problem in Problems()) Debug.LogWarning($"{name}: {problem}", this);
        }
    }
}
