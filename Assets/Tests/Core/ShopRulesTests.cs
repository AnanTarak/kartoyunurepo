using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Data;
using UnityEditor;

namespace PatatesJoe.Core.Tests
{
    /// <summary>The real price table: what is for sale, what is not, and how long a player needs for it.</summary>
    public sealed class ShopRulesTests : ProgressTestBase
    {
        IEnumerable<CardData> Cards => Rules.Collection.InOrder();

        /// <summary>A player behind the first run who owns nothing but enough commons for a deck.</summary>
        SaveData Player(int medals) => new SaveData
        {
            starterPotsOpened = Rules.Pots.StarterPots, medals = medals,
            unlocked = Rules.Collection.Units.Where(u => Rules.Shop.SourceOf(u) == UnlockSource.ShopOrPot).OrderBy(u => u.Rarity)
                .Take(DeckRules.MinUnits).Select(u => u.Id).ToList()
        };

        [Test]
        public void EveryCardHasExactlyOneLineAndTheTableHasNoMistakes()
        {
            var lines = new SerializedObject(Rules.Shop).FindProperty("cards");
            CollectionAssert.AreEquivalent(Cards, Enumerable.Range(0, lines.arraySize)
                .Select(i => lines.GetArrayElementAtIndex(i).FindPropertyRelative("card").objectReferenceValue), "run the menu 'Mashed! > 12'");
            CollectionAssert.IsEmpty(Rules.Shop.Problems());
        }

        [Test]
        public void APotOnlyUnitIsNeverSoldButComesOutOfPots()
        {
            var exclusives = Rules.Collection.Units.Where(u => Rules.Shop.SourceOf(u) == UnlockSource.PotOnly).ToArray();
            CollectionAssert.IsNotEmpty(exclusives);
            Saved = Player(1000000);
            var progress = Open();
            foreach (var card in exclusives)
            {
                Assert.AreEqual(BuyResult.PotOnly, progress.Check(card), card.Id);
                Assert.AreEqual(BuyResult.PotOnly, progress.Buy(card), card.Id);
                Assert.IsFalse(progress.Unlocks.IsUnlocked(card), card.Id);
            }
            Assert.AreEqual(1000000, progress.Medals);

            var found = new List<PotatoCardData>();
            while (progress.BuyPot() == BuyResult.Ok) found.Add(progress.OpenPot());
            CollectionAssert.IsSubsetOf(exclusives, found);
            foreach (var card in exclusives) Assert.AreEqual(BuyResult.AlreadyOwned, progress.Buy(card), card.Id);
        }

        [Test]
        public void EveryOtherCardIsSoldOnceForExactlyItsPrice()
        {
            int sold = 0;
            foreach (var card in Cards.Where(c => Rules.Shop.SourceOf(c) == UnlockSource.ShopOrPot && !Rules.Unlocks.IsOpenAtStart(c)))
            {
                int price = Rules.Shop.PriceOf(card);
                var poor = Player(price - 1);
                poor.unlocked.Remove(card.Id);
                poor.unlocked.AddRange(Rules.Collection.Units.Where(u => u != card && !poor.unlocked.Contains(u.Id)).Take(1).Select(u => u.Id));
                Saved = poor;
                Assert.AreEqual(BuyResult.NotEnoughMedals, Open().Buy(card), card.Id);
                Assert.IsFalse(Open().Unlocks.IsUnlocked(card), card.Id);

                poor.medals = price * 2;
                Saved = poor;
                Assert.AreEqual(BuyResult.Ok, Open().Buy(card), card.Id);
                Assert.IsTrue(Open().Unlocks.IsUnlocked(card), card.Id);
                Assert.AreEqual(price, Open().Medals, card.Id);
                Assert.AreEqual(BuyResult.AlreadyOwned, Open().Buy(card), card.Id);
                Assert.AreEqual(price, Open().Medals, card.Id);
                sold++;
            }
            Assert.Greater(sold, 0);
        }

        [Test]
        public void SpellsAreAlwaysForSaleBecauseNoPotHoldsThem()
        {
            var shop = Copy(Rules.Shop, s => { foreach (var line in Lines(s)) line.FindPropertyRelative("source").intValue = (int)UnlockSource.PotOnly; });
            foreach (var spell in Rules.Collection.Spells) Assert.AreEqual(UnlockSource.ShopOrPot, shop.SourceOf(spell), spell.Id);
            foreach (var unit in Rules.Collection.Units) Assert.AreEqual(UnlockSource.PotOnly, shop.SourceOf(unit), unit.Id);
            Assert.AreEqual(Rules.Collection.Spells.Count, shop.Problems().Count(), "each spell is reported");
        }

        [Test]
        public void MistakesInTheTableAreReported()
        {
            CardData unit = Rules.Collection.Units[0], other = Rules.Collection.Units[1];
            var shop = Copy(Rules.Shop, s =>
            {
                s.FindProperty("potPrice").intValue = 0;
                foreach (var line in Lines(s).Where(l => l.FindPropertyRelative("card").objectReferenceValue == other)) line.FindPropertyRelative("card").objectReferenceValue = unit;
                foreach (var line in Lines(s).Where(l => l.FindPropertyRelative("card").objectReferenceValue == unit))
                {
                    line.FindPropertyRelative("price").intValue = 0;
                    line.FindPropertyRelative("source").intValue = (int)UnlockSource.ShopOrPot;
                }
            });
            var problems = shop.Problems().ToArray();
            Assert.AreEqual(3, problems.Length, string.Join("\n", problems));
            Assert.AreEqual(2, problems.Count(p => p.Contains(unit.name)), "listed twice, and free");
            Assert.Greater(shop.PriceOf(other), 0, "a card without a line costs what its rarity costs");
        }

        static IEnumerable<SerializedProperty> Lines(SerializedObject shop)
        {
            var cards = shop.FindProperty("cards");
            return Enumerable.Range(0, cards.arraySize).Select(i => cards.GetArrayElementAtIndex(i)).ToArray();
        }

        /// <summary>
        /// Prints how many matches a player who wins half of them needs. The numbers in the Inspector are free to change, so
        /// this only fails when the collection cannot be completed. Run it after a change to see the new pace.
        /// </summary>
        [TestCase("pots only", 1.0)]
        [TestCase("chosen cards only", 0.0)]
        [TestCase("half and half", 0.5)]
        public void PaceOfAnAveragePlayer(string plan, double pots)
        {
            const int players = 60;
            double first = 0, half = 0, all = 0, purchases = 0;
            for (int player = 0; player < players; player++)
            {
                System.IO.File.Delete(FilePath);
                var random = new SeededRandom((ulong)player);
                var progress = Open(seed: (ulong)player + 1000);
                while (!progress.StarterDone) progress.OpenPot();

                int missing = Cards.Count(c => !progress.Unlocks.IsUnlocked(c)), bought = 0, matches = 0;
                while (bought < missing)
                {
                    // Decides on something, then plays until it is paid for.
                    var forSale = Cards.Where(c => progress.Check(c) == BuyResult.Ok || progress.Check(c) == BuyResult.NotEnoughMedals).ToArray();
                    bool pot = progress.UnitsInPots.Any() && (forSale.Length == 0 || random.NextDouble() < pots);
                    var wish = pot ? null : forSale[random.NextInt(forSale.Length)];
                    while ((pot ? progress.BuyPot() : progress.Buy(wish)) != BuyResult.Ok)
                    {
                        progress.RewardMatch(random.NextDouble() < 0.5);
                        Assert.Less(++matches, 10000, "a match has to pay something");
                    }
                    if (pot) progress.OpenPot();
                    bought++;
                    if (bought == 1) first += matches;
                    if (bought == (missing + 1) / 2) half += matches;
                }
                all += matches;
                purchases += missing;
                Assert.IsTrue(Cards.All(progress.Unlocks.IsUnlocked));
            }
            TestContext.WriteLine($"{plan}: first card after {first / players:F1} matches, half after {half / players:F1}, " +
                $"all {purchases / players:F0} after {all / players:F1}, one card every {all / purchases:F1} matches");
        }
    }
}
