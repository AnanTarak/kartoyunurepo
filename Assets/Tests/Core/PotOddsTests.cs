using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Data;
using UnityEngine;

namespace PatatesJoe.Core.Tests
{
    /// <summary>What comes out of a pot, measured over many pots with the real units.</summary>
    public sealed class PotOddsTests : ProgressTestBase
    {
        const int Pots = 200000;
        /// <summary>How far a measured share may be from the promised one. Four standard deviations of the widest share.</summary>
        const double Tolerance = 0.0041;
        static readonly Rarity[] Rarities = (Rarity[])Enum.GetValues(typeof(Rarity));

        PotatoCardData[] Units => Rules.Collection.Units.Where(u => u != Joe).ToArray();

        static Dictionary<PotatoCardData, int> Break(PotRules rules, IReadOnlyList<PotatoCardData> units, ulong seed)
        {
            var random = new SeededRandom(seed);
            var counts = units.ToDictionary(u => u, _ => 0);
            for (int i = 0; i < Pots; i++) counts[rules.Roll(random, units)]++;
            return counts;
        }

        /// <summary>Fails when chance alone would give a spread like this less than once in a thousand times.</summary>
        static void AssertFits(string what, IReadOnlyList<int> counts, IReadOnlyList<double> expected)
        {
            double chiSquare = counts.Select((n, i) => (n - expected[i]) * (n - expected[i]) / expected[i]).Sum();
            double degrees = counts.Count - 1;
            if (degrees == 0) return;
            double limit = degrees * Math.Pow(1 - 2 / (9 * degrees) + 3.09 * Math.Sqrt(2 / (9 * degrees)), 3); // Wilson-Hilferty.
            TestContext.WriteLine($"{what}: chi-square {chiSquare:F1}, limit {limit:F1}");
            Assert.Less(chiSquare, limit, what);
        }

        /// <summary>Measures the shares, prints them and compares them with these weights.</summary>
        static void AssertShares(PotRules rules, IReadOnlyList<PotatoCardData> units, Func<Rarity, double> weight, ulong seed)
        {
            var counts = Break(rules, units, seed);
            var present = Rarities.Where(r => weight(r) > 0 && units.Any(u => u.Rarity == r)).ToArray();
            double total = present.Sum(weight);
            var measured = present.Select(r => counts.Where(c => c.Key.Rarity == r).Sum(c => c.Value)).ToArray();
            for (int i = 0; i < present.Length; i++)
            {
                double expected = weight(present[i]) / total, share = measured[i] / (double)Pots;
                TestContext.WriteLine($"{present[i]}: {share * 100:F2} % of {Pots} pots, expected {expected * 100:F2} %");
                Assert.AreEqual(expected, share, Tolerance, present[i].ToString());
                Assert.AreEqual(share, rules.ChanceOf(present[i], units), Tolerance, "what the shop shows for " + present[i]);
            }
            Assert.AreEqual(Pots, measured.Sum(), "nothing else came out");
            AssertFits("Rarities", measured, present.Select(r => Pots * weight(r) / total).ToArray());
            for (int i = 0; i < present.Length; i++)
            {
                var cards = counts.Where(c => c.Key.Rarity == present[i]).Select(c => c.Value).ToArray();
                AssertFits($"{cards.Length} cards of {present[i]}", cards, cards.Select(_ => measured[i] / (double)cards.Length).ToArray());
            }
        }

        [Test]
        public void TheFirstPotGivesSeventyTwentyEightTwo()
        {
            var units = Open().UnitsInPots.ToArray();
            CollectionAssert.AreEquivalent(Units, units, "a new player can get every unit but Joe");
            CollectionAssert.AreEquivalent(Rarities, units.Select(u => u.Rarity).Distinct());
            var promised = new Dictionary<Rarity, double> { [Rarity.Common] = 70, [Rarity.Rare] = 20, [Rarity.VeryRare] = 8, [Rarity.Legendary] = 2 };
            var untouched = ScriptableObject.CreateInstance<PotRules>();
            AssertShares(untouched, units, r => promised[r], 2024);
            UnityEngine.Object.DestroyImmediate(untouched);
        }

        [Test]
        public void ThePotsInTheProjectFollowTheirWeights()
        {
            CollectionAssert.IsEmpty(Rules.Pots.Problems());
            AssertShares(Rules.Pots, Units, r => Rules.Pots.WeightOf(r), 7);
        }

        [TestCase(Rarity.Common)]
        [TestCase(Rarity.Legendary)]
        public void ARarityThatHasRunOutLeavesItsShareToTheOthers(Rarity gone)
        {
            var left = Units.Where(u => u.Rarity != gone).ToArray();
            Assert.AreEqual(0, Rules.Pots.ChanceOf(gone, left));
            AssertShares(Rules.Pots, left, r => Rules.Pots.WeightOf(r), 11);
        }

        [Test]
        public void ARarityWithoutAChanceComesOnlyWhenNothingElseIsLeft()
        {
            var pots = Copy(Rules.Pots, p => { p.FindProperty("common").floatValue = 0; p.FindProperty("legendary").floatValue = 0; });
            var units = Units;
            AssertShares(pots, units, r => pots.WeightOf(r), 3);

            var hopeless = units.Where(u => u.Rarity == Rarity.Common || u.Rarity == Rarity.Legendary).ToArray();
            Assert.AreEqual(1, pots.ChanceOf(Rarity.Common, hopeless));
            Assert.AreEqual(0, pots.ChanceOf(Rarity.Legendary, hopeless));
            Assert.IsTrue(Break(pots, hopeless, 5).All(c => c.Key.Rarity == Rarity.Common == c.Value > 0), "Roll and ChanceOf agree");
        }

        [Test]
        public void NothingLeftGivesNothing()
        {
            Assert.IsNull(Rules.Pots.Roll(new SeededRandom(1), new PotatoCardData[0]));
            foreach (var rarity in Rarities) Assert.AreEqual(0, Rules.Pots.ChanceOf(rarity, new PotatoCardData[0]));
        }

        [Test]
        public void ChancesThatAreAllZeroAreReported()
        {
            var pots = Copy(Rules.Pots, p =>
            {
                foreach (string rarity in new[] { "common", "rare", "veryRare", "legendary" }) p.FindProperty(rarity).floatValue = 0;
            });
            Assert.AreEqual(1, pots.Problems().Count());
        }
    }
}
