using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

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
        public void TheRaritySetsThePriceOfUnitsAndSpells()
        {
            var untouched = ScriptableObject.CreateInstance<ShopRules>();
            Assert.AreEqual((200, 500, 1500, 3000, 700), (untouched.PriceOf(Rarity.Common), untouched.PriceOf(Rarity.Rare),
                untouched.PriceOf(Rarity.VeryRare), untouched.PriceOf(Rarity.Legendary), untouched.PotPrice));
            Assert.AreEqual((60, 60), (untouched.MedalsFor(true), untouched.MedalsFor(false)));
            foreach (var card in Cards) Assert.AreEqual(untouched.PriceOf(card.Rarity), untouched.PriceOf(card), card.Id);
            Object.DestroyImmediate(untouched);

            CardData special = Rules.Collection.Units[0], other = Rules.Collection.Units.First(u => u != special && u.Rarity == special.Rarity);
            var shop = Copy(Rules.Shop, s => Lines(s).Single(l => l.FindPropertyRelative("card").objectReferenceValue == special).FindPropertyRelative("price").intValue = 42);
            Assert.AreEqual(42, shop.PriceOf(special), "a price of its own");
            Assert.AreEqual(Rules.Shop.PriceOf(other), shop.PriceOf(other));
        }

        [Test]
        public void EveryCardHasExactlyOneLineAndTheTableHasNoMistakes()
        {
            var lines = new SerializedObject(Rules.Shop).FindProperty("cards");
            CollectionAssert.AreEquivalent(Cards, Enumerable.Range(0, lines.arraySize)
                .Select(i => lines.GetArrayElementAtIndex(i).FindPropertyRelative("card").objectReferenceValue), "run the menu 'Mashed! > 12'");
            CollectionAssert.IsEmpty(Rules.Shop.Problems());
        }

        [Test]
        public void OnlyTheFourExclusivesAreNeverForSale([Values] bool owned)
        {
            Saved = new SaveData
            {
                starterPotsOpened = Rules.Pots.StarterPots, medals = 1000000,
                unlocked = owned ? Rules.Collection.Units.Select(u => u.Id).ToList() : Player(0).unlocked
            };
            var progress = Open();
            CollectionAssert.AreEquivalent(new[] { "keskin_nisanci", "buyucu", "fritoz", "kurt_adam" },
                Rules.Collection.Units.Where(u => progress.Check(u) == BuyResult.PotOnly).Select(u => u.Id));
            foreach (var card in Cards.Where(c => Rules.Shop.SourceOf(c) == UnlockSource.ShopOrPot && !Rules.Unlocks.IsOpenAtStart(c)))
                Assert.AreEqual(BuyResult.Ok, progress.Check(card), card.Id);
        }

        [Test]
        public void APotOnlyUnitComesOutOfPotsUntilItIsFull()
        {
            var exclusives = Rules.Collection.Units.Where(u => Rules.Shop.SourceOf(u) == UnlockSource.PotOnly).ToArray();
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
            foreach (var card in exclusives)
            {
                Assert.AreEqual(1 + Rules.Economy.CopiesToTop(0), found.Count(u => u == card), card.Id);
                Assert.AreEqual(BuyResult.PotOnly, progress.Buy(card), card.Id + " as a copy");
            }
        }

        [Test]
        public void EveryOtherCardIsSoldForExactlyItsPriceSpellsOnce()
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

                poor.medals = price * 3;
                Saved = poor;
                Assert.AreEqual(BuyResult.Ok, Open().Buy(card), card.Id);
                Assert.IsTrue(Open().Unlocks.IsUnlocked(card), card.Id);
                Assert.AreEqual(price * 2, Open().Medals, card.Id);
                bool unit = card is PotatoCardData;
                Assert.AreEqual(unit ? BuyResult.Ok : BuyResult.AlreadyOwned, Open().Buy(card), card.Id);
                Assert.AreEqual(unit ? price : price * 2, Open().Medals, card.Id);
                if (unit) Assert.AreEqual(1, Open().ExtraCopies((PotatoCardData)card), card.Id);
                sold++;
            }
            Assert.Greater(sold, 0);
        }

        [Test]
        public void SpellsAreAlwaysForSaleBecauseNoPotHoldsThem()
        {
            var shop = Copy(Rules.Shop, s => { foreach (var line in Lines(s)) line.FindPropertyRelative("source").intValue = (int)UnlockSource.PotOnly; });
            foreach (var spell in Rules.Collection.Spells) Assert.AreEqual(UnlockSource.ShopOrPot, shop.SourceOf(spell), spell.Id);
            Assert.AreEqual(UnlockSource.Story, shop.SourceOf(Joe));
            foreach (var unit in Rules.Collection.Units.Where(u => u != Joe)) Assert.AreEqual(UnlockSource.PotOnly, shop.SourceOf(unit), unit.Id);
            Assert.AreEqual(Rules.Collection.Spells.Count, shop.Problems().Count(), "each spell is reported");
        }

        [Test]
        public void MistakesInTheTableAreReported()
        {
            CardData unit = Rules.Collection.Units[0], other = Rules.Collection.Units[1];
            var shop = Copy(Rules.Shop, s =>
            {
                foreach (string field in new[] { "potPrice", "rare", "medalsForWin", "medalsForLoss" }) s.FindProperty(field).intValue = 0;
                foreach (var line in Lines(s).Where(l => l.FindPropertyRelative("card").objectReferenceValue == other)) line.FindPropertyRelative("card").objectReferenceValue = unit;
                foreach (var line in Lines(s).Where(l => l.FindPropertyRelative("card").objectReferenceValue == unit))
                    line.FindPropertyRelative("source").intValue = (int)UnlockSource.ShopOrPot;
            });
            var problems = shop.Problems().ToArray();
            Assert.AreEqual(4, problems.Length, string.Join("\n", problems));
            Assert.AreEqual(1, problems.Count(p => p.Contains(unit.name)), "listed twice");
            Assert.Greater(shop.PriceOf(other), 0, "a card without a line costs what its rarity costs");
        }

        static IEnumerable<SerializedProperty> Lines(SerializedObject shop)
        {
            var cards = shop.FindProperty("cards");
            return Enumerable.Range(0, cards.arraySize).Select(i => cards.GetArrayElementAtIndex(i)).ToArray();
        }

        /// <summary>
        /// Prints how many matches a player who wins half of them needs until they own every card, and until the highest level.
        /// They upgrade whatever they can, and keep buying pots when they own everything. The numbers in the Inspector are free
        /// to change, so this only fails when it never ends. Run it after a change to see the new pace.
        /// </summary>
        [TestCase("pots only", 1.0)]
        [TestCase("chosen cards first", 0.0)]
        [TestCase("half and half", 0.5)]
        public void PaceOfAnAveragePlayer(string plan, double pots)
        {
            const int players = 8;
            var everyCard = Cards.ToArray();
            double first = 0, half = 0, all = 0, top = 0, copies = 0;
            for (int player = 0; player < players; player++)
            {
                System.IO.File.Delete(FilePath);
                var random = new SeededRandom((ulong)player);
                var progress = Open(seed: (ulong)player + 1000);
                progress.JoinStory();
                while (!progress.StarterDone) progress.OpenPot();

                int cards = everyCard.Length, start = Owned(), matches = 0;
                int? firstNew = null, halfDone = null, allDone = null, topDone = null;
                while (allDone == null || topDone == null)
                {
                    // Decides on something new, then plays until it is paid for.
                    var forSale = everyCard.Where(c => !progress.Unlocks.IsUnlocked(c) && progress.Check(c) != BuyResult.PotOnly).ToArray();
                    bool pot = progress.UnitsInPots.Any() && (forSale.Length == 0 || random.NextDouble() < pots);
                    var wish = pot || forSale.Length == 0 ? null : forSale[random.NextInt(forSale.Length)];
                    do
                    {
                        progress.RewardMatch(random.NextDouble() < 0.5);
                        Assert.Less(++matches, 10000, "a match has to pay something");
                        while (progress.OpenPot() != null) { } // Those of a new level.
                        foreach (var unit in Rules.Collection.Units) while (progress.Upgrade(unit, out _) == UpgradeResult.Ok) { }
                    } while (wish != null ? progress.Check(wish) == BuyResult.NotEnoughMedals : pot && progress.CheckPot() == BuyResult.NotEnoughMedals);
                    if (wish != null) progress.Buy(wish); // A pot of a new level may have held it already. Then it is a copy.
                    else if (pot && progress.BuyPot() == BuyResult.Ok) progress.OpenPot();

                    int owned = Owned();
                    if (owned > start) firstNew = firstNew ?? matches;
                    if (owned - start >= (cards - start + 1) / 2) halfDone = halfDone ?? matches;
                    if (owned == cards && allDone == null)
                    {
                        allDone = matches;
                        copies += Pieces(progress) - Rules.Collection.Units.Count;
                    }
                    if (progress.Level == Rules.Economy.MaxLevel) topDone = topDone ?? matches;
                }
                first += firstNew.Value;
                half += halfDone.Value;
                all += allDone.Value;
                top += topDone.Value;

                int Owned() => everyCard.Count(progress.Unlocks.IsUnlocked);
            }
            TestContext.WriteLine($"{plan}: first new card after {first / players:F0} matches, half after {half / players:F0}, every card after {all / players:F0} " +
                $"(with {copies / players:F0} copies), level {Rules.Economy.MaxLevel} after {top / players:F0}");
        }
    }
}
