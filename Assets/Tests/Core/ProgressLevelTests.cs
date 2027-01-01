using System.IO;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;
using Range = NUnit.Framework.RangeAttribute;

namespace PatatesJoe.Core.Tests
{
    /// <summary>Account levels: thresholds, player HP and rewards, and save files from before there were any.</summary>
    public sealed class ProgressLevelTests : ProgressTestBase
    {
        EconomyConfig Economy => Rules.Economy;

        SaveData Veteran(int level, int xp) => new SaveData
        {
            starterPotsOpened = Rules.Pots.StarterPots, level = level, xp = xp,
            unlocked = Rules.Collection.Units.Take(DeckRules.MinUnits).Select(u => u.Id).ToList()
        };

        [Test]
        public void ANewEconomyHasTheNumbersOfTheDesign()
        {
            var economy = ScriptableObject.CreateInstance<EconomyConfig>();
            CollectionAssert.IsEmpty(economy.Problems());
            CollectionAssert.AreEqual(new[] { 500, 1500, 5000, 10000, 15000, 20000, 25000, 30000, 0 }, Enumerable.Range(1, 9).Select(economy.XpToNext));
            CollectionAssert.AreEqual(new[] { 1000, 1500, 2000, 2500, 3000, 3500, 4000, 4500, 5000 }, Enumerable.Range(1, 9).Select(economy.PlayerHp));
            Assert.AreEqual((9, 5000), (economy.MaxLevel, economy.PlayerHp(50)));
            Assert.AreEqual((250, 75), (economy.XpFor(true), economy.XpFor(false)), "100 and 30, times 2.5");
            Assert.AreEqual(0.5, economy.DeployProtection);
            CollectionAssert.AreEqual(new[] { 500, 1000, 1500, 2000, 2500, 3000, 3500, 4000 }, Enumerable.Range(1, 8).Select(economy.MedalsForLevel));
            CollectionAssert.AreEqual(new[] { 1f, 1.5f, 2f, 2.5f, 2.5f }, Enumerable.Range(0, 5).Select(economy.StatMultiplier));
            CollectionAssert.AreEqual(new[] { (1, 150), (3, 300), (5, 600) }, Enumerable.Range(0, 3).Select(i => (economy.StepAfter(i).copies, economy.StepAfter(i).xp)));
            Assert.IsNull(economy.StepAfter(3));
            Object.DestroyImmediate(economy);
        }

        [Test]
        public void TheEconomyInTheProjectHasNoMistakes() => CollectionAssert.IsEmpty(Economy.Problems());

        [Test]
        public void ANewPlayerStartsAtLevelOne()
        {
            var progress = Open();
            Assert.AreEqual((1, 0, Economy.PlayerHp(1)), (progress.Level, progress.Xp, progress.PlayerHp));
        }

        [Test]
        public void ALevelIsReachedExactlyAtItsThreshold([Range(1, 8)] int level)
        {
            int needed = Economy.XpToNext(level), loss = Economy.XpFor(false);
            Saved = Veteran(level, needed - loss - 1);
            var gain = Open().RewardMatch(false).Gain;
            Assert.AreEqual((level, needed - 1, 0), (Open().Level, Open().Xp, gain.LevelsGained), "one point short");
            Assert.AreEqual((Rules.Shop.MedalsFor(false), 0), (Open().Medals, Open().PotsWaiting));

            Saved = Veteran(level, needed - loss);
            var reward = Open().RewardMatch(false);
            Assert.AreEqual((level + 1, 0, Economy.PlayerHp(level + 1)), (Open().Level, Open().Xp, Open().PlayerHp));
            Assert.AreEqual((loss, 1, level * 500, 1), (reward.Gain.Xp, reward.Gain.LevelsGained, reward.Gain.Medals, reward.Gain.Pots));
            Assert.AreEqual((Rules.Shop.MedalsFor(false) + level * 500, 1), (Open().Medals, Open().PotsWaiting));
            Assert.IsNotNull(Open().OpenPot(), "the pot is real");
        }

        [Test]
        public void SeveralLevelsAtOnceEachPayTheirReward()
        {
            var generous = With("economy", e =>
            {
                e.FindProperty("xpForWin").intValue = 500 + 1500 + 7;
                e.FindProperty("matchXpMultiplier").floatValue = 1;
            });
            Saved = Veteran(1, 0);
            var gain = Open(generous).RewardMatch(true).Gain;
            Assert.AreEqual((2, 500 + 1000, 2), (gain.LevelsGained, gain.Medals, gain.Pots));
            Assert.AreEqual((3, 7, 2), (Open(generous).Level, Open(generous).Xp, Open(generous).PotsWaiting));
        }

        [Test]
        public void TheHighestLevelEndsItAndPaysOnlyOnce()
        {
            var flood = With("economy", e => e.FindProperty("xpForWin").intValue = 1000000000);
            Saved = Veteran(1, 0);
            var gain = Open(flood).RewardMatch(true).Gain;
            Assert.AreEqual((8, 18000, 8), (gain.LevelsGained, gain.Medals, gain.Pots));
            for (int i = 0; i < 3; i++) Assert.AreEqual(0, Open(flood).RewardMatch(true).Gain.LevelsGained);
            Assert.AreEqual((9, 0, 5000, 8), (Open().Level, Open().Xp, Open().PlayerHp, Open().PotsWaiting));
            Assert.AreEqual(18000 + 4 * Rules.Shop.MedalsFor(true), Open().Medals);
        }

        [Test, Timeout(10000)]
        public void ThresholdsOfZeroNeitherHangNorPayForNothing()
        {
            var broken = With("economy", e =>
            {
                e.FindProperty("xpForLoss").intValue = 0;
                var steps = e.FindProperty("xpToNext");
                for (int i = 0; i < steps.arraySize; i++) steps.GetArrayElementAtIndex(i).intValue = i % 2 == 0 ? 0 : -50;
            });
            Assert.AreEqual(8, broken.Economy.Problems().Count());
            Saved = Veteran(1, 0);
            Assert.AreEqual(0, Open(broken).RewardMatch(false).Gain.LevelsGained);
            Assert.AreEqual(8, Open(broken).RewardMatch(true).Gain.LevelsGained);
            Assert.AreEqual((9, 0), (Open(broken).Level, Open(broken).Xp));
        }

        [Test]
        public void EmptyTablesAreReportedAndHarmless()
        {
            var empty = With("economy", e =>
            {
                e.FindProperty("xpToNext").arraySize = 0;
                e.FindProperty("eliteSteps").arraySize = 0;
                e.FindProperty("startPlayerHp").intValue = 9000;
                e.FindProperty("xpForLoss").intValue = 1000;
            });
            Assert.AreEqual(4, empty.Economy.Problems().Count());
            var unit = Rules.Collection.Units[0];
            var save = Veteran(1, 0);
            save.copies.Add(new CardCopies { id = unit.Id, elite = 2, extra = 4 });
            Saved = save;
            var progress = Open(empty);
            Assert.AreEqual(0, progress.RewardMatch(true).Gain.LevelsGained);
            Assert.AreEqual((1, 5000), (progress.Level, progress.PlayerHp));
            Assert.AreEqual(1, empty.Economy.StatMultiplier(2));
            Assert.AreEqual((0, UpgradeResult.Highest), (progress.EliteOf(unit), progress.CheckUpgrade(unit)));
            Assert.AreEqual(BuyResult.CopiesFull, progress.Check(unit));
        }

        [Test]
        public void LowerThresholdsLiftAPlayerWhoHasEnoughAlready()
        {
            Saved = Veteran(2, 1400);
            var easier = With("economy", e => e.FindProperty("xpToNext").GetArrayElementAtIndex(1).intValue = 1000);
            Assert.AreEqual((3, 400, 1), (Open(easier).Level, Open(easier).Xp, Open(easier).PotsWaiting));
        }

        [Test]
        public void AFileFromBeforeLevelsKeepsEverythingAndStartsAtLevelOne()
        {
            var owned = Rules.Collection.Units.Take(9).Select(u => u.Id).Append("alev_topu").ToArray();
            File.WriteAllText(FilePath, "{ \"version\": 2, \"unlockEverything\": false, \"unlocked\": [\"" + string.Join("\", \"", owned) + "\"]," +
                " \"medals\": 77, \"starterPotsOpened\": 8, \"boughtPots\": 2, \"starterDone\": true }");
            var progress = Open();
            Assert.AreEqual((1, 0, Economy.PlayerHp(1), 0), (progress.Level, progress.Xp, progress.PlayerHp, progress.ChaptersWon));
            Assert.AreEqual((77, 2, true, 9), (progress.Medals, progress.PotsWaiting, progress.StarterDone, Pieces(progress)));
            Assert.IsTrue(progress.Unlocks.IsUnlocked(Rules.Collection.Spell("alev_topu")));
            progress.RewardMatch(true);
            Assert.AreEqual(SaveData.CurrentVersion, Saved.version);
            CollectionAssert.AreEqual(owned, Saved.unlocked);
            CollectionAssert.IsEmpty(Saved.copies);
        }

        [TestCase(-4, 1)]
        [TestCase(0, 1)]
        [TestCase(99, 9)]
        public void ANonsenseLevelIsPutBackIntoRange(int written, int level)
        {
            Saved = Veteran(written, -900);
            Assert.AreEqual((level, 0), (Open().Level, Open().Xp));
        }

        [Test]
        public void NonsenseCopiesAreRepaired()
        {
            string a = Rules.Collection.Units[0].Id, b = Rules.Collection.Units[1].Id;
            string unlocked = string.Join("\", \"", Veteran(1, 0).unlocked);
            File.WriteAllText(FilePath, $"{{ \"starterPotsOpened\": 8, \"unlocked\": [\"{unlocked}\"], \"chaptersWon\": -2, \"copies\": [" +
                $"{{ \"id\": \"{a}\", \"extra\": 2, \"elite\": 1 }}, {{ \"id\": \"{a}\", \"extra\": -8, \"elite\": 99 }}, null, {{ \"id\": \"\", \"extra\": 4 }}," +
                $" {{ \"id\": \"{b}\", \"extra\": -3, \"elite\": -1 }}, {{ \"id\": \"silinmis_kart\", \"extra\": 6, \"elite\": 1 }}] }}");
            var progress = Open();
            Assert.AreEqual((2, 3, 0, 0), (progress.ExtraCopies(Rules.Collection.Units[0]), progress.EliteOf(Rules.Collection.Units[0]),
                progress.ExtraCopies(Rules.Collection.Units[1]), progress.EliteOf(Rules.Collection.Units[1])));
            Assert.AreEqual(0, progress.ChaptersWon);
            progress.RewardMatch(false);
            CollectionAssert.AreEqual(new[] { a, b, "silinmis_kart" }, Saved.copies.Select(c => c.id), "a card that is gone may come back");

            File.WriteAllText(FilePath, "{ \"starterPotsOpened\": 8, \"unlocked\": null, \"copies\": null }");
            Assert.AreEqual((DeckRules.MinUnits, 0), (Open().PotsWaiting, Pieces(Open())));
        }

        /// <summary>Level 7 was the top, and kept no XP.</summary>
        [Test]
        public void WhoWasAtTheOldTopGoesOnToTheNewLevels()
        {
            Saved = Veteran(7, 0);
            Assert.AreEqual((7, 0, Economy.PlayerHp(7)), (Open().Level, Open().Xp, Open().PlayerHp));
            Assert.AreEqual(0, Open().PotsWaiting, "loading pays nothing");
            Saved = Veteran(7, Economy.XpToNext(7) - 1);
            Assert.AreEqual(1, Open().RewardMatch(true).Gain.LevelsGained);
            Saved = Veteran(8, Economy.XpToNext(8) - 1);
            Open().RewardMatch(true);
            Assert.AreEqual((9, 0, 5000), (Open().Level, Open().Xp, Open().PlayerHp));
        }

        [TestCase(2.5f, 100, 250)]
        [TestCase(2.5f, 31, 78)]
        [TestCase(1.1f, 30, 33)]
        [TestCase(0, 100, 0)]
        [TestCase(1000000, 1000000000, 1000000000)]
        public void MatchXpIsMultipliedAndRounded(float multiplier, int win, int xp)
        {
            var rules = With("economy", e =>
            {
                e.FindProperty("xpForWin").intValue = win;
                e.FindProperty("matchXpMultiplier").floatValue = multiplier;
            });
            Assert.AreEqual(xp, rules.Economy.XpFor(true));
            Assert.AreEqual(multiplier <= 0, rules.Economy.Problems().Any(p => p.Contains("çarpan")));
            Assert.AreEqual(150, rules.Economy.StepAfter(0).xp, "upgrades pay what they say");
        }

        [Test]
        public void OnlyTheNextChapterOpensAnother()
        {
            Saved = Veteran(1, 0);
            Open().RewardMatch(false, 0);
            Open().RewardMatch(true, 1);
            Open().RewardMatch(true);
            Assert.AreEqual(0, Open().ChaptersWon);
            Open().RewardMatch(true, 0);
            Open().RewardMatch(true, 0);
            Assert.AreEqual(1, Open().ChaptersWon);
        }
    }
}
