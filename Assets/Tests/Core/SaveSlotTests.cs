using System;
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
    /// <summary>Three runs beside each other, the copy of the old save into the first, and files that are broken or half there.</summary>
    public sealed class SaveSlotTests
    {
        ProgressionRules _rules;
        string _root;

        static string Saves => Path.Combine(SaveFile.Root, SaveFile.SlotsFolder);
        static string InSlot(int slot, string file) => Path.Combine(SaveFile.FolderOf(slot), file);
        PotatoCardData Joe => _rules.Collection.Units.Single(u => u.IsStoryCard);
        PlayerProgress Open() => new PlayerProgress(_rules);

        [SetUp]
        public void SetUp()
        {
            _rules = AssetDatabase.LoadAssetAtPath<ProgressionRules>("Assets/Cards/_Ilerleme.asset");
            _root = Path.Combine(Path.GetTempPath(), "mashed_slots_" + Guid.NewGuid());
            Directory.CreateDirectory(_root);
            SaveFile.TestFolder = _root;
            SaveSlots.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            SaveSlots.Reset();
            SaveFile.TestFolder = null;
            Directory.Delete(_root, true);
        }

        /// <summary>Every file under the test folder with its bytes.</summary>
        Dictionary<string, string> Files(string under = null) => Directory.GetFiles(under ?? _root, "*", SearchOption.AllDirectories)
            .ToDictionary(f => f, f => Convert.ToBase64String(File.ReadAllBytes(f)));

        void Write(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text);
        }

        /// <summary>A save from before the slots, with a deck.</summary>
        void OldSave(SaveData save, int deckUnits = 8)
        {
            Write(Path.Combine(_root, "collection.json"), JsonUtility.ToJson(save));
            new DeckStorage().Save(DeckData.Create(_rules.Collection.Units.Where(u => u != Joe).Take(deckUnits), new SpellCardData[0]));
        }

        SaveData Veteran(int units, int medals = 0) => new SaveData
        {
            starterPotsOpened = 8, starterDone = true, medals = medals,
            unlocked = _rules.Collection.Units.Where(u => u != Joe).Take(units).Select(u => u.Id).ToList()
        };

        // ---- One run and another ----

        [Test]
        public void ThreeEmptySlotsWaitAndNothingIsWrittenByLooking()
        {
            for (int slot = 0; slot < SaveSlots.Count; slot++)
            {
                Assert.AreEqual(SlotState.Empty, SaveSlots.Describe(slot, _rules).State);
                Assert.IsFalse(SaveSlots.Load(slot));
            }
            Assert.IsNull(SaveSlots.Active);
            Assert.AreEqual("", SaveSlots.Run.playerName);
            Assert.IsFalse(SaveSlots.SaveRun(), "nothing to write to");
            CollectionAssert.IsEmpty(Files());
            Assert.Throws<ArgumentOutOfRangeException>(() => SaveSlots.StateOf(3));
            Assert.Throws<ArgumentOutOfRangeException>(() => SaveSlots.Load(-1));
        }

        [Test]
        public void NothingOfARunReachesAnother()
        {
            var units = _rules.Collection.Units.Where(u => u != Joe).ToArray();
            for (int slot = 0; slot < SaveSlots.Count; slot++)
            {
                Assert.IsTrue(SaveSlots.Begin(slot));
                SaveSlots.Run.playerName = "Oyuncu " + slot;
                SaveSlots.SaveRun();
                var progress = Open();
                for (int i = 0; i <= slot; i++) progress.RewardMatch(true, i);
                new DeckStorage().Save(DeckData.Create(units.Skip(slot).Take(8), new SpellCardData[0]));
            }
            for (int slot = 0; slot < SaveSlots.Count; slot++)
            {
                Assert.IsTrue(SaveSlots.Load(slot));
                Assert.AreEqual((slot, "Oyuncu " + slot), (SaveSlots.Active.Value, SaveSlots.Run.playerName));
                int forLevels = Enumerable.Range(1, Open().Level - 1).Sum(_rules.Economy.MedalsForLevel);
                Assert.AreEqual((slot + 1, (slot + 1) * _rules.Shop.MedalsFor(true) + forLevels), (Open().ChaptersWon, Open().Medals));
                CollectionAssert.AreEqual(units.Skip(slot).Take(8), new DeckStorage().Load(_rules.Collection).Units);
            }

            // Playing one leaves every byte of the others alone.
            SaveSlots.Load(1);
            var before = Files();
            Open().RewardMatch(true);
            new DeckStorage().Save(DeckData.Create(units.Take(9), new SpellCardData[0]));
            var after = Files();
            CollectionAssert.AreEquivalent(before.Keys, after.Keys);
            var changed = before.Where(f => after[f.Key] != f.Value).Select(f => f.Key).ToArray();
            CollectionAssert.AreEquivalent(new[] { InSlot(1, "collection.json"), InSlot(1, "deck.json"), InSlot(1, "run.json") }, changed);
        }

        [Test]
        public void ASlotInUseIsNeitherBegunAgainNorIsAnEmptyOneLoaded()
        {
            Assert.IsTrue(SaveSlots.Begin(0));
            Open().RewardMatch(true);
            int session = SaveSlots.Session;
            var before = Files();
            Assert.IsFalse(SaveSlots.Begin(0));
            Assert.IsFalse(SaveSlots.Load(2));
            Assert.AreEqual((0, session), (SaveSlots.Active.Value, SaveSlots.Session), "the loaded run stays");
            CollectionAssert.AreEquivalent(before, Files());
            SaveSlots.Unload();
            Assert.IsNull(SaveSlots.Active);
            Assert.AreNotEqual(session, SaveSlots.Session);
        }

        [Test]
        public void EverySaveOfTheRunTellsWhenItWasPlayed()
        {
            SaveSlots.Begin(0);
            foreach (var play in new Action[]
            {
                () => Open().RewardMatch(false),
                () => new DeckStorage().Save(DeckData.Create(_rules.Collection.Units.Take(8), new SpellCardData[0])),
                () => SaveSlots.SaveRun()
            })
            {
                SaveSlots.Run.lastPlayedAt = "";
                play();
                var read = JsonUtility.FromJson<RunInfo>(File.ReadAllText(InSlot(0, "run.json")));
                Assert.Less(Math.Abs((DateTime.UtcNow - DateTime.Parse(read.lastPlayedAt).ToUniversalTime()).TotalSeconds), 60);
                Assert.Less(Math.Abs((DateTime.Now - SaveSlots.Describe(0, _rules).LastPlayed.Value).TotalSeconds), 60, "shown in local time");
            }
        }

        [Test]
        public void TheSummarySaysWhatIsInTheRun()
        {
            var save = Veteran(9, 1234);
            save.unlocked.Add(Joe.Id);
            save.chaptersWon = 10;
            save.level = 3;
            save.xp = 50;
            Write(InSlot(1, "collection.json"), JsonUtility.ToJson(save));
            Write(InSlot(1, "run.json"), JsonUtility.ToJson(new RunInfo { playerName = "Çağrı", introDone = true, lastPlayedAt = "2026-01-02T03:04:05.0000000Z" }));
            var before = Files();
            var summary = SaveSlots.Describe(1, _rules);
            Assert.AreEqual((SlotState.Used, "Çağrı", true, 3, 50, 1234), (summary.State, summary.PlayerName, summary.IntroDone, summary.Level, summary.Xp, summary.Medals));
            Assert.AreEqual((12, _rules.Collection.InOrder().Count()), (summary.Cards, summary.AllCards), "ten units and the two spells of the start");
            Assert.AreEqual((int)(60 * 10 / 20.0 + 40.0 * 12 / summary.AllCards), summary.Percent);
            Assert.AreEqual(_rules.Economy.XpToNext(3), summary.XpNeeded);
            Assert.AreEqual(new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc).ToLocalTime(), summary.LastPlayed);
            CollectionAssert.AreEquivalent(before, Files(), "looking changes nothing");
            Assert.IsNull(SaveSlots.Active);
        }

        [TestCase(0, 0, 0)]
        [TestCase(20, 32, 100)]
        [TestCase(20, 31, 98)]
        [TestCase(19, 32, 97)]
        [TestCase(20, 0, 60)]
        [TestCase(0, 32, 40)]
        [TestCase(25, 40, 100)]
        public void AHundredPercentMeansThatNothingIsLeft(int chapters, int cards, int percent) =>
            Assert.AreEqual(percent, SaveSlots.PercentOf(chapters, 20, cards, 32));

        // ---- Clearing ----

        [Test]
        public void AClearedSlotIsEmptyAndItsFilesAreKept()
        {
            for (int i = 1; i <= 3; i++)
            {
                Assert.IsTrue(SaveSlots.Begin(0));
                SaveSlots.Run.playerName = "Tur " + i;
                SaveSlots.SaveRun();
                Open().RewardMatch(true);
                var files = Files(SaveFile.FolderOf(0)).ToDictionary(f => Path.GetFileName(f.Key), f => f.Value);
                Assert.IsTrue(SaveSlots.Clear(0));
                Assert.IsNull(SaveSlots.Active, "the run is left");
                Assert.AreEqual(SlotState.Empty, SaveSlots.StateOf(0));
                string kept = SaveFile.FolderOf(0) + ".onceki" + (i == 1 ? "" : i.ToString());
                CollectionAssert.AreEquivalent(files, Files(kept).ToDictionary(f => Path.GetFileName(f.Key), f => f.Value));
            }
            Assert.IsTrue(SaveSlots.Clear(0), "an empty one is empty already");
        }

        [Test]
        public void ClearingLeavesTheLoadedRunAloneWhenItIsAnother()
        {
            SaveSlots.Begin(0);
            SaveSlots.Begin(1);
            var before = Files(SaveFile.FolderOf(1));
            Assert.IsTrue(SaveSlots.Clear(0));
            Assert.AreEqual(1, SaveSlots.Active);
            CollectionAssert.AreEquivalent(before, Files(SaveFile.FolderOf(1)));
        }

        // ---- The save from before the slots ----

        [Test]
        public void TheOldSaveBecomesSlotOneWithJoeAndStaysWhereItIs()
        {
            OldSave(Veteran(12, 555));
            var before = Files();
            Assert.IsTrue(SaveSlots.Migrate(_rules));
            foreach (var file in before) Assert.AreEqual(file.Value, Files()[file.Key], file.Key + " is untouched");
            Assert.AreEqual((SlotState.Used, SlotState.Empty, SlotState.Empty), (SaveSlots.StateOf(0), SaveSlots.StateOf(1), SaveSlots.StateOf(2)));
            Assert.IsNull(SaveSlots.Active, "the player chooses");

            Assert.IsTrue(SaveSlots.Load(0));
            Assert.IsTrue(SaveSlots.Run.introDone && SaveSlots.Run.joeKnown);
            var progress = Open();
            Assert.AreEqual((555, 0, true), (progress.Medals, progress.PotsWaiting, progress.StarterDone));
            Assert.AreEqual(13, _rules.Collection.Units.Count(progress.Unlocks.IsUnlocked));
            Assert.IsTrue(progress.Unlocks.IsUnlocked(Joe));
            Assert.AreEqual(8, new DeckStorage().Load(_rules.Collection).Units.Count);

            // Once. A cleared slot does not come back, and the old file is not read again.
            Assert.IsFalse(SaveSlots.Migrate(_rules));
            Assert.IsTrue(SaveSlots.Clear(0));
            Assert.IsFalse(SaveSlots.Migrate(_rules));
            Assert.AreEqual(SlotState.Empty, SaveSlots.StateOf(0));
        }

        [Test]
        public void WithoutAnOldSaveNothingIsMade()
        {
            Assert.IsFalse(SaveSlots.Migrate(_rules));
            Assert.IsFalse(Directory.Exists(Saves));
        }

        [Test]
        public void AnOldSaveInTheMiddleOfItsPotsCanBeFinished([Range(0, 8)] int broken)
        {
            Write(Path.Combine(_root, "collection.json"), JsonUtility.ToJson(new SaveData
            {
                starterPotsOpened = broken, unlocked = _rules.Collection.Units.Where(u => u != Joe).Take(broken).Select(u => u.Id).ToList()
            }));
            Assert.IsTrue(SaveSlots.Migrate(_rules));
            Assert.IsTrue(SaveSlots.Load(0));
            var progress = Open();
            Assert.AreEqual(Mathf.Max(0, 7 - broken), progress.PotsWaiting, "with Joe seven are enough");
            while (progress.OpenPot() != null) { }
            Assert.IsTrue(progress.StarterDone);
            Assert.AreEqual(Mathf.Max(7, broken) + 1, _rules.Collection.Units.Count(progress.Unlocks.IsUnlocked));
            var deck = DeckData.Ready(_rules.Collection, progress.Unlocks);
            Assert.IsTrue(deck.Check().IsValid);
            UnityEngine.Object.DestroyImmediate(deck);
        }

        [Test]
        public void ACopyThatWasInterruptedIsMadeAgain()
        {
            OldSave(Veteran(10, 42));
            // Closed in the middle: only a part of the copy is there, in the folder beside.
            Write(Path.Combine(Saves + ".new", "slot1", "collection.json"), "{ \"med");
            Assert.AreEqual(SlotState.Empty, SaveSlots.StateOf(0), "half a copy is no slot");
            Assert.IsTrue(SaveSlots.Migrate(_rules));
            Assert.AreEqual((SlotState.Used, 42), (SaveSlots.StateOf(0), SaveSlots.Describe(0, _rules).Medals));
            Assert.IsFalse(Directory.Exists(Saves + ".new"));
        }

        [Test]
        public void ABrokenOldSaveIsCopiedAsItIsAndSaysSo()
        {
            Write(Path.Combine(_root, "collection.json"), "{ \"medals\": 900, ");
            Assert.IsTrue(SaveSlots.Migrate(_rules));
            Assert.AreEqual(SlotState.Unreadable, SaveSlots.StateOf(0));
            Assert.AreEqual("{ \"medals\": 900, ", File.ReadAllText(InSlot(0, "collection.json")));
        }

        // ---- Broken files ----

        [TestCase("")]
        [TestCase("{ \"medals\": 900, ")]
        [TestCase("\0\0\0\0")]
        public void ABrokenCollectionIsNeitherLoadedNorOverwrittenAndDoesNotBlockTheOthers(string broken)
        {
            Write(InSlot(1, "collection.json"), broken);
            SaveSlots.Begin(0);
            var before = Files(SaveFile.FolderOf(1));
            var summary = SaveSlots.Describe(1, _rules);
            Assert.AreEqual((SlotState.Unreadable, 0), (summary.State, summary.Percent));
            Assert.IsFalse(SaveSlots.Load(1));
            Assert.IsFalse(SaveSlots.Begin(1));
            Assert.AreEqual(0, SaveSlots.Active);
            CollectionAssert.AreEquivalent(before, Files(SaveFile.FolderOf(1)));
            Assert.IsTrue(SaveSlots.Clear(1));
            Assert.IsTrue(SaveSlots.Begin(1), "put away, the slot is free again");
            CollectionAssert.AreEquivalent(before.Values, Files(SaveFile.FolderOf(1) + ".onceki").Values);
        }

        [Test]
        public void WithoutAReadableRunFileTheCardsAreStillThere([Values(null, "", "{ \"player")] string run)
        {
            Write(InSlot(0, "collection.json"), JsonUtility.ToJson(Veteran(9, 77)));
            if (run != null) Write(InSlot(0, "run.json"), run);
            Assert.IsTrue(SaveSlots.Load(0));
            Assert.AreEqual(("", true, 77), (SaveSlots.Run.playerName, SaveSlots.Run.introDone, Open().Medals), "nobody is sent back to the farm");
            Open().RewardMatch(true);
            Assert.IsTrue(JsonUtility.FromJson<RunInfo>(File.ReadAllText(InSlot(0, "run.json"))).introDone);
            if (run != null) Assert.AreEqual(run, File.ReadAllText(InSlot(0, "run.bozuk.json")));
        }

        [Test]
        public void ARunThatHasOnlyBegunIsInUse()
        {
            SaveSlots.Begin(2);
            SaveSlots.Unload();
            var summary = SaveSlots.Describe(2, _rules);
            Assert.AreEqual((SlotState.Used, false, 1), (summary.State, summary.IntroDone, summary.Level));
            Assert.IsTrue(SaveSlots.Load(2));
            Assert.IsFalse(SaveSlots.Run.introDone);
        }

        [Test]
        public void WithoutASlotTheOldFilesAreUsedAndNoSlotIsWritten()
        {
            // As when a scene is opened directly in the editor.
            Open().RewardMatch(true);
            new DeckStorage().Save(DeckData.Create(_rules.Collection.Units.Take(8), new SpellCardData[0]));
            CollectionAssert.AreEquivalent(new[] { Path.Combine(_root, "collection.json"), Path.Combine(_root, "deck.json") }, Files().Keys);
        }

        [Test]
        public void ADiskThatCannotBeWrittenToIsSaidAndLosesNothing()
        {
            Write(Path.Combine(_root, SaveFile.SlotsFolder), "a file where the folder should be");
            LogAssert.Expect(LogType.Error, new Regex("could not be saved"));
            Assert.IsFalse(SaveSlots.Begin(0));
            Assert.IsNull(SaveSlots.Active);
        }
    }
}
