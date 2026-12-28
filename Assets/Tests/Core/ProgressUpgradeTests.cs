using System.Linq;
using NUnit.Framework;
using PatatesJoe.Data;
using UnityEngine;

namespace PatatesJoe.Core.Tests
{
    /// <summary>Extra copies, what the upgrades cost and bring, and where the copies stop.</summary>
    public sealed class ProgressUpgradeTests : ProgressTestBase
    {
        PotatoCardData Unit => Rules.Collection.Units.First(u => Rules.Shop.SourceOf(u) == UnlockSource.ShopOrPot);

        /// <summary>Every unit once, and this one with copies.</summary>
        SaveData With(PotatoCardData unit, int extra, int elite = 0, int medals = 0) => new SaveData
        {
            starterPotsOpened = Rules.Pots.StarterPots, medals = medals, unlocked = Rules.Collection.Units.Select(u => u.Id).ToList(),
            copies = { new CardCopies { id = unit.Id, extra = extra, elite = elite } }
        };

        [Test]
        public void OneThenThreeThenFiveCopiesMakeTheCardStronger()
        {
            var unit = Unit;
            Saved = With(unit, 9);
            var expected = new (int elite, int left, float factor, int level, int xp)[] { (1, 8, 1.5f, 1, 150), (2, 5, 2, 1, 450), (3, 0, 2.5f, 2, 550) };
            foreach (var step in expected)
            {
                int told = 0;
                var progress = Open();
                progress.Changed += () => told++;
                Assert.AreEqual(UpgradeResult.Ok, progress.Upgrade(unit, out var gain));
                Assert.AreEqual(1, told);
                Assert.AreEqual(new[] { 150, 300, 600 }[step.elite - 1], gain.Xp);

                progress = Open(); // On disk.
                Assert.AreEqual((step.elite, step.left, step.level, step.xp), (progress.EliteOf(unit), progress.ExtraCopies(unit), progress.Level, progress.Xp));
                var deck = DeckData.Create(new[] { unit }, new SpellCardData[0]);
                var definition = deck.ToPlayerDeck(Rules.Economy, progress.EliteOf).Units.Single();
                Object.DestroyImmediate(deck);
                Assert.AreEqual((Mathf.RoundToInt(unit.Attack * step.factor), Mathf.RoundToInt(unit.MaxHp * step.factor), step.elite),
                    (definition.Attack, definition.MaxHp, definition.Elite), "in a match");
            }
            Assert.AreEqual((500, 1), (Open().Medals, Open().PotsWaiting), "XP of an upgrade can bring a new level");
            Assert.AreEqual(UpgradeResult.Highest, Open().Upgrade(unit, out _));
        }

        [TestCase(0, 0)]
        [TestCase(1, 2)]
        [TestCase(2, 4)]
        public void WithoutEnoughCopiesNothingHappens(int elite, int extra)
        {
            Saved = With(Unit, extra, elite);
            var progress = Open();
            Assert.AreEqual(UpgradeResult.NotEnoughCopies, progress.Upgrade(Unit, out var gain));
            Assert.AreEqual((elite, extra, 0, 0), (progress.EliteOf(Unit), progress.ExtraCopies(Unit), progress.Xp, gain.Xp));
        }

        [Test]
        public void ACardThatIsNotOwnedCannotBeUpgraded()
        {
            var save = With(Unit, 5);
            save.unlocked.Remove(Unit.Id);
            Saved = save;
            Assert.AreEqual(UpgradeResult.NotOwned, Open().Upgrade(Unit, out _));
        }

        [Test]
        public void AUnitIsSoldAndDrawnUntilItHasEveryCopy([Values(0, 1, 2, 3)] int elite)
        {
            var unit = Unit;
            int room = new[] { 9, 8, 5, 0 }[elite];
            Saved = With(unit, 0, elite, 1000000);
            var progress = Open();
            for (int i = 0; i < room; i++)
            {
                CollectionAssert.Contains(progress.UnitsInPots, unit);
                Assert.AreEqual(BuyResult.Ok, progress.Buy(unit), i + " copies");
            }
            int medals = progress.Medals;
            Assert.AreEqual(BuyResult.CopiesFull, progress.Buy(unit));
            Assert.AreEqual(medals, progress.Medals);
            CollectionAssert.DoesNotContain(progress.UnitsInPots, unit);

            while (progress.Upgrade(unit, out _) == UpgradeResult.Ok) Assert.AreNotEqual(BuyResult.Ok, progress.Check(unit), "used copies do not make room");
            Assert.AreEqual((3, 0), (progress.EliteOf(unit), progress.ExtraCopies(unit)));
        }

        [Test]
        public void ThePotOfANewLevelIsWorthMedalsWhenNothingIsLeft()
        {
            var save = With(Unit, 0);
            save.copies = Rules.Collection.Units.Select(Full).ToList();
            save.xp = Rules.Economy.XpToNext(1) - 1;
            Saved = save;
            var progress = Open();
            var reward = progress.RewardMatch(true);
            Assert.AreEqual(1, reward.Gain.LevelsGained);
            Assert.AreEqual((0, reward.Medals + reward.Gain.Medals + Rules.Shop.PotPrice), (Open().PotsWaiting, Open().Medals));
        }
    }
}
