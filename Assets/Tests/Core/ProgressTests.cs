using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Range = NUnit.Framework.RangeAttribute;

namespace PatatesJoe.Core.Tests
{
    /// <summary>The first run, medals, bought pots and a save file that is damaged or older than the rules.</summary>
    public sealed class ProgressTests : ProgressTestBase
    {
        static readonly string[] StarterSpells = { "ketcap_roketi", "sifali_kompost" };

        /// <summary>Those that pots hold, so without Joe.</summary>
        IEnumerable<PotatoCardData> Units => Rules.Collection.Units.Where(u => u != Joe);
        SaveData AfterTheField => new SaveData { unlocked = { Joe.Id } };
        List<string> Ids(int units) => Units.Take(units).Select(u => u.Id).ToList();
        SaveData Veteran(int units, int medals = 0, int pots = 0) =>
            new SaveData { starterPotsOpened = Rules.Pots.StarterPots, unlocked = Ids(units), medals = medals, boughtPots = pots };

        static int Owned(PlayerProgress progress) => progress.Rules.Collection.Units.Count(progress.Unlocks.IsUnlocked);

        /// <summary>The menu sends a player who is not done to the pots, so there has to be one.</summary>
        static void AssertNoDeadEnd(PlayerProgress progress) =>
            Assert.IsTrue(progress.StarterDone || progress.PotsWaiting > 0, "the first run is not over, but there is no pot");

        static void BreakAll(PlayerProgress progress)
        {
            for (int i = 0; progress.PotsWaiting > 0; i++)
            {
                AssertNoDeadEnd(progress);
                Assert.IsNotNull(progress.OpenPot());
                Assert.Less(i, 1000, "it ends");
            }
            Assert.IsNull(progress.OpenPot());
            Assert.IsTrue(progress.StarterDone);
        }

        [Test]
        public void TheListOfCardsHoldsEveryCardInTheProject()
        {
            Assert.AreEqual(AssetDatabase.FindAssets("t:PotatoCardData").Length, Rules.Collection.Units.Count(u => u != null));
            Assert.AreEqual(AssetDatabase.FindAssets("t:SpellCardData").Length, Rules.Collection.Spells.Count(s => s != null));
        }

        // ---------- First run ----------

        [Test]
        public void TheFirstRunGivesDifferentUnitsKeepsTheSpellsAndEndsOnce([Range(1, 40)] int seed)
        {
            int pots = Rules.Pots.StarterPots;
            Saved = AfterTheField;
            var found = new HashSet<string>();
            for (int i = 0; i < pots; i++)
            {
                var progress = Open(seed: (ulong)(seed * 100 + i)); // The game is closed after every pot.
                Assert.IsFalse(progress.StarterDone);
                Assert.AreEqual(pots - i, progress.PotsWaiting);
                var card = progress.OpenPot();
                Assert.IsTrue(found.Add(card.Id), card.Id + " came twice");

                var again = Open();
                CollectionAssert.AreEquivalent(found, Units.Where(again.Unlocks.IsUnlocked).Select(u => u.Id));
                CollectionAssert.AreEquivalent(StarterSpells, Rules.Collection.Spells.Where(again.Unlocks.IsUnlocked).Select(s => s.Id));
                Assert.AreEqual(i == pots - 1, again.StarterDone);
            }

            var done = Open();
            Assert.AreEqual(0, done.PotsWaiting);
            Assert.IsNull(done.OpenPot());
            Assert.AreEqual(pots + 1, Owned(Open()));
            Assert.AreEqual(0, done.Medals);
            var deck = DeckData.Ready(Rules.Collection, done.Unlocks);
            Assert.IsTrue(deck.Check().IsValid);
            Assert.AreEqual((pots + 1, StarterSpells.Length), (deck.Units.Count, deck.Spells.Count));
            Object.DestroyImmediate(deck);
        }

        [Test]
        public void NoStarterPotRepeatsACardAndLaterPotsDo()
        {
            const int players = 200, later = 12;
            int copies = 0;
            for (int player = 0; player < players; player++)
            {
                Saved = AfterTheField;
                var progress = Open(seed: (ulong)player);
                var found = new List<PotatoCardData>();
                while (!progress.StarterDone) found.Add(progress.OpenPot());
                Assert.AreEqual(Rules.Pots.StarterPots, found.Count);
                CollectionAssert.AllItemsAreUnique(found, "player " + player);
                Assert.IsTrue(found.All(u => progress.ExtraCopies(u) == 0));

                var save = Saved;
                save.boughtPots = later;
                Saved = save;
                progress = Open(seed: (ulong)player);
                for (int i = 0; i < later; i++)
                {
                    var before = Units.Where(progress.Unlocks.IsUnlocked).ToArray();
                    var card = progress.OpenPot();
                    Assert.AreEqual(before.Contains(card), progress.ExtraCopies(card) > 0, "a copy is told from a new card");
                    if (before.Contains(card)) copies++;
                }
                Assert.AreEqual(1 + Rules.Pots.StarterPots + later, Pieces(Open()));
            }
            TestContext.WriteLine($"{copies} of {players * later} pots after the first run held a copy");
            Assert.Greater(copies, 0);
        }

        [Test]
        public void ChangingTheNumberOfStarterPotsNeitherRestartsNorBlocksAnybody()
        {
            var eight = With("pots", p => p.FindProperty("starterPots").intValue = 8);
            var twelve = With("pots", p => p.FindProperty("starterPots").intValue = 12);
            var fifty = With("pots", p => p.FindProperty("starterPots").intValue = 50);
            for (int i = 0; i < 5; i++) Open(eight).OpenPot();
            Assert.AreEqual(7, Open(twelve).PotsWaiting, "in the middle of it, more pots mean more pots");

            BreakAll(Open(eight));
            Assert.IsTrue(Open(twelve).StarterDone, "over is over");
            Assert.AreEqual(0, Open(twelve).PotsWaiting);

            File.Delete(FilePath);
            for (int i = 0; i < 10; i++) Open(twelve).OpenPot();
            Assert.IsTrue(Open(eight).StarterDone, "fewer pots than are broken already");

            File.Delete(FilePath);
            BreakAll(Open(fifty));
            Assert.AreEqual(Units.Count(), Owned(Open(fifty)), "more pots than units");
        }

        // ---------- Medals and pots ----------

        [Test]
        public void AMatchPaysAndTheMedalsAreStillThereAfterAReload()
        {
            Assert.AreEqual(Rules.Shop.MedalsFor(true), Open().RewardMatch(true).Medals);
            Assert.AreEqual(Rules.Shop.MedalsFor(false), Open().RewardMatch(false).Medals);
            Assert.AreEqual(Rules.Shop.MedalsFor(true) + Rules.Shop.MedalsFor(false), Open().Medals);
        }

        [Test]
        public void ABoughtPotWaitsUntilItIsBroken()
        {
            int price = Rules.Shop.PotPrice;
            Saved = Veteran(8, price - 1);
            Assert.AreEqual(BuyResult.NotEnoughMedals, Open().BuyPot());
            Assert.AreEqual((price - 1, 0), (Open().Medals, Open().PotsWaiting));

            Saved = Veteran(8, price * 2 + 5);
            int told = 0;
            var progress = Open();
            progress.Changed += () => told++;
            Assert.AreEqual(BuyResult.Ok, progress.BuyPot());
            Assert.AreEqual(BuyResult.Ok, progress.BuyPot());
            Assert.AreEqual(BuyResult.NotEnoughMedals, progress.BuyPot());
            Assert.AreEqual((5, 2, 2), (Open().Medals, Open().PotsWaiting, told));

            Assert.IsNotNull(Open().OpenPot());
            Assert.AreEqual((5, 1, 9), (Open().Medals, Open().PotsWaiting, Pieces(Open())));
            BreakAll(Open());
            Assert.AreEqual((5, 0, 10), (Open().Medals, Open().PotsWaiting, Pieces(Open())));
        }

        [Test]
        public void NoMorePotsAreSoldThanCanBeFilled()
        {
            int all = Units.Count();
            var almost = Veteran(all, 100000);
            almost.copies = Units.Select(Full).ToList();
            almost.copies[3].extra -= 2;
            Saved = almost;
            var progress = Open();
            Assert.AreEqual(BuyResult.Ok, progress.BuyPot());
            Assert.AreEqual(BuyResult.Ok, progress.BuyPot());
            Assert.AreEqual(BuyResult.CopiesFull, progress.BuyPot());
            CollectionAssert.AreEqual(new[] { Units.ElementAt(3) }, progress.UnitsInPots);
            BreakAll(progress);
            Assert.AreEqual(all * (1 + Rules.Economy.CopiesToTop(0)), Pieces(Open()));
            CollectionAssert.IsEmpty(Open().UnitsInPots);
            Assert.AreEqual(BuyResult.CopiesFull, Open().BuyPot());
            Assert.AreEqual(100000 - 2 * Rules.Shop.PotPrice, Open().Medals);
        }

        [Test]
        public void APotThatHasNothingLeftToGiveIsPaidBack()
        {
            var last = Units.First(u => Rules.Shop.SourceOf(u) == UnlockSource.ShopOrPot);
            Saved = new SaveData
            {
                starterPotsOpened = Rules.Pots.StarterPots, medals = Rules.Shop.PriceOf(last), boughtPots = 1,
                unlocked = Units.Select(u => u.Id).ToList(), copies = Units.Select(Full).ToList()
            };
            var save = Saved;
            save.copies.Single(c => c.id == last.Id).extra--;
            Saved = save;
            var progress = Open();
            Assert.AreEqual(1, progress.PotsWaiting);
            Assert.AreEqual(BuyResult.Ok, progress.Buy(last));
            Assert.AreEqual((Rules.Shop.PotPrice, 0), (progress.Medals, progress.PotsWaiting));
            Assert.AreEqual((Rules.Shop.PotPrice, 0), (Open().Medals, Saved.boughtPots), "once, and on disk");
        }

        // ---------- The file ----------

        [TestCase("")]
        [TestCase("{ \"medals\": 900, \"unlocked\": [\"ninja\"")]
        [TestCase("[]")]
        [TestCase("\0\0\0\0")]
        public void ABrokenFileIsKeptUnderAnotherName(string broken)
        {
            for (int i = 1; i <= 2; i++)
            {
                File.WriteAllText(FilePath, broken);
                LogAssert.Expect(LogType.Warning, new Regex("could not be read"));
                var progress = Open();
                Assert.AreEqual(broken, File.ReadAllText(FilePath), "reading alone changes nothing");
                Assert.IsFalse(progress.StarterDone);
                AssertNoDeadEnd(progress);
                progress.OpenPot();
                progress.OpenPot();
                Assert.AreEqual(2, Owned(Open()));
                Assert.AreEqual(broken, File.ReadAllText(Path.Combine(Folder, i == 1 ? "collection.bozuk.json" : "collection.bozuk2.json")));
            }
            Assert.AreEqual(3, Directory.GetFiles(Folder).Length, "nothing else is left behind");
        }

        [Test]
        public void ADiskThatCannotBeWrittenToDoesNotStopTheGame()
        {
            string blocked = Path.Combine(Folder, "file");
            File.WriteAllText(blocked, "not a folder");
            var progress = new PlayerProgress(Rules, Path.Combine(blocked, "collection.json"), new SeededRandom(1));
            LogAssert.Expect(LogType.Error, new Regex("could not be saved"));
            Assert.IsNotNull(progress.OpenPot());
            Assert.AreEqual(DeckRules.MinUnits - 1, progress.PotsWaiting, "without Joe there is a pot more");
        }

        [Test]
        public void AnOlderFileWithoutTheNewFieldsKeepsItsCards()
        {
            File.WriteAllText(FilePath, "{ \"version\": 1, \"unlockEverything\": false, \"unlocked\": [\"" + string.Join("\", \"", Ids(3)) + "\"] }");
            var progress = Open();
            Assert.AreEqual((3, 0, false, Rules.Pots.StarterPots), (Owned(progress), progress.Medals, progress.StarterDone, progress.PotsWaiting));
            BreakAll(progress);
            Assert.AreEqual(3 + Rules.Pots.StarterPots, Owned(Open()));
            Assert.AreEqual(SaveData.CurrentVersion, Saved.version);
        }

        [Test]
        public void NumbersAndIdsWrittenByHandDoNoHarm()
        {
            string id = Units.First().Id;
            File.WriteAllText(FilePath, "{ \"medals\": -500, \"starterPotsOpened\": -3, \"boughtPots\": -7," +
                $" \"unlocked\": [\"{id}\", \"{id}\", null, \"\", \"silinmis_kart\"] }}");
            var progress = Open();
            Assert.AreEqual((0, Rules.Pots.StarterPots, 1), (progress.Medals, progress.PotsWaiting, Owned(progress)));
            progress.RewardMatch(true);
            Assert.AreEqual(Rules.Shop.MedalsFor(true), Open().Medals);
            CollectionAssert.AreEqual(new[] { id, "silinmis_kart" }, Saved.unlocked, "a card that is gone may come back");

            var rough = Veteran(Units.Count() - 1, int.MaxValue, int.MaxValue);
            rough.copies = Units.Select(Full).ToList();
            Saved = rough;
            progress = Open();
            Assert.AreEqual(1, progress.PotsWaiting);
            int rich = progress.Medals;
            progress.RewardMatch(true);
            Assert.AreEqual(rich, progress.Medals, "full");
            Assert.Greater(rich, 0);
            BreakAll(progress);
        }

        [Test]
        public void OpeningEverythingForATestLeavesNoTrace([Values] bool inTheFile)
        {
            var everything = inTheFile ? Rules : With("unlocks", u => u.FindProperty("unlockEverything").boolValue = true);
            Saved = new SaveData { unlockEverything = inTheFile, starterPotsOpened = 3, unlocked = Ids(3).Append(Joe.Id).ToList(), boughtPots = 2 };
            var progress = Open(everything);
            Assert.IsTrue(progress.StarterDone);
            Assert.AreEqual((0, Rules.Collection.Units.Count), (progress.PotsWaiting, Owned(progress)));
            Assert.IsNull(progress.OpenPot());
            Assert.AreEqual(BuyResult.AlreadyOwned, progress.BuyPot());
            Assert.AreEqual(BuyResult.AlreadyOwned, progress.Buy(Units.Last()));
            int earned = progress.RewardMatch(false).Medals;

            var save = Saved;
            save.unlockEverything = false;
            Saved = save;
            progress = Open();
            Assert.IsFalse(progress.StarterDone);
            Assert.AreEqual((earned, 4, Rules.Pots.StarterPots - 3 + 2), (progress.Medals, Owned(progress), progress.PotsWaiting));
            BreakAll(progress);
            Assert.Greater(Owned(Open()), Rules.Pots.StarterPots);
            Assert.AreEqual(1 + Rules.Pots.StarterPots + 2, Pieces(Open()));
        }

        // ---------- Never a menu that sends to pots that are not there ----------

        [Test]
        public void ThereIsAlwaysAPotWhileTheFirstRunIsNotOver([Range(0, 9)] int cards, [Values(0, 3, 8, 20)] int opened, [Values(0, 2)] int bought)
        {
            var small = With("collection", c => c.FindProperty("units").arraySize = cards);
            foreach (int owned in new[] { 0, cards / 2, cards })
                foreach (bool everything in new[] { true, false })
                {
                    Saved = new SaveData { starterPotsOpened = opened, boughtPots = bought, unlockEverything = everything, unlocked = Ids(owned).Append(Joe.Id).ToList() };
                    var progress = Open(small);
                    AssertNoDeadEnd(progress);
                    progress.RewardMatch(true); // Writes the file while everything is open, too.
                    AssertNoDeadEnd(progress);

                    var save = Saved;
                    save.unlockEverything = false;
                    Saved = save;
                    BreakAll(Open(small));
                    AssertNoDeadEnd(Open(small));
                    Assert.IsTrue(Open(small).StarterDone);
                    Assert.GreaterOrEqual(Owned(Open(small)), Mathf.Min(cards, DeckRules.MinUnits));
                }
        }

        [Test]
        public void WhoLosesAUnitToADeletedCardGetsAPotAndCanPlayAgain()
        {
            Saved = Veteran(DeckRules.MinUnits);
            string lost = Saved.unlocked[0];
            var without = With("collection", c =>
            {
                var units = c.FindProperty("units");
                int index = Enumerable.Range(0, units.arraySize).First(i => ((PotatoCardData)units.GetArrayElementAtIndex(i).objectReferenceValue).Id == lost);
                units.GetArrayElementAtIndex(index).objectReferenceValue = null; // What a deleted asset leaves behind.
            });
            var progress = Open(without);
            Assert.AreEqual((false, 1), (progress.StarterDone, progress.PotsWaiting));
            BreakAll(progress);
            var deck = DeckData.Ready(without.Collection, Open(without).Unlocks);
            Assert.IsTrue(deck.Check().IsValid);
            Object.DestroyImmediate(deck);
            Assert.IsTrue(Open().Unlocks.IsUnlocked(Rules.Collection.Unit(lost)), "and the card is still owned when it comes back");
        }
    }
}
