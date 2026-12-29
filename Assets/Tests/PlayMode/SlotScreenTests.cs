using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>From the title into a run: three slots, a new game, going on, emptying one, and online only with a run.</summary>
    public sealed class SlotScreenTests
    {
        MainMenu _menu;

        static ProgressionRules Rules => AssetDatabase.LoadAssetAtPath<ProgressionRules>("Assets/Cards/_Ilerleme.asset");
        static PotatoCardData Joe => Rules.Collection.Units.Single(u => u.IsStoryCard);
        static GameObject Selected => EventSystem.current.currentSelectedGameObject;
        SlotScreen Slots => _menu.Slots;

        [TearDown]
        public void TearDown() => TestProfile.Use(new SaveData { unlockEverything = true });

        static SaveData Veteran(int chapters = 0) => new SaveData
        {
            starterPotsOpened = 7, starterDone = true, chaptersWon = chapters, medals = 1234, level = 2, xp = 100,
            unlocked = Rules.Collection.Units.Where(u => u != Joe).Take(9).Append(Joe).Select(u => u.Id).ToList()
        };

        static void Submit() => ExecuteEvents.Execute(Selected, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);

        IEnumerator OpenMenu()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MainMenu.unity", new LoadSceneParameters(LoadSceneMode.Single));
            _menu = Object.FindAnyObjectByType<MainMenu>();
            yield return null;
        }

        IEnumerator OpenSlots()
        {
            yield return OpenMenu();
            _menu.PlayButton.onClick.Invoke();
            _menu.CampaignButton.onClick.Invoke();
        }

        static IEnumerator WaitFor<T>() where T : Object
        {
            float deadline = Time.realtimeSinceStartup + 20;
            while (Object.FindAnyObjectByType<T>() == null)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, typeof(T).Name + " never appeared");
                yield return null;
            }
            yield return null;
        }

        /// <summary>The field is a scene of its own. Where it is not in the build list yet, the game says so and stays.</summary>
        static void ExpectTheField()
        {
            if (!Application.CanStreamedLevelBeLoaded(GameFlow.FarmScene)) LogAssert.Expect(LogType.Error, new Regex(GameFlow.FarmScene));
        }

        [UnityTest]
        public IEnumerator TheFirstStartOffersThreeEmptySlots()
        {
            TestProfile.UseNothing();
            yield return OpenMenu();
            Assert.AreEqual(Loc.T("slot.none"), _menu.RunStatus);
            Assert.IsFalse(_menu.Level.gameObject.activeSelf || _menu.Pots.gameObject.activeSelf, "nothing of a run without a run");
            _menu.PlayButton.onClick.Invoke();
            _menu.CampaignButton.onClick.Invoke();
            Assert.AreEqual(3, Slots.Slots.Count);
            foreach (var slot in Slots.Slots)
            {
                Assert.AreEqual((false, "Yeni Oyun"), (slot.ShowsDetails, slot.PlayText));
                Assert.IsFalse(slot.ClearButton.gameObject.activeSelf, "nothing to empty");
            }
            Assert.AreEqual(Slots.Slots[0].PlayButton.gameObject, Selected);
            CollectionAssert.IsEmpty(Directory.GetFileSystemEntries(SaveFile.Root), "looking writes nothing");
            Slots.Escape();
            Assert.IsTrue(_menu.ModeScreen.activeSelf);
        }

        [UnityTest]
        public IEnumerator ANewGameBeginsInTheField()
        {
            TestProfile.UseNothing();
            yield return OpenSlots();
            ExpectTheField();
            Slots.Slots[1].PlayButton.onClick.Invoke();
            Assert.AreEqual((GameFlow.FarmScene, 1), (GameFlow.LastScene, SaveSlots.Active.Value));
            Assert.IsFalse(SaveSlots.Run.introDone || SaveSlots.Run.joeKnown);
            Assert.IsFalse(GameFlow.Progress(Rules).Unlocks.IsUnlocked(Joe), "he comes at the end of the talk");
            Assert.AreEqual((SlotState.Empty, SlotState.Used, SlotState.Empty), (SaveSlots.StateOf(0), SaveSlots.StateOf(1), SaveSlots.StateOf(2)));

            // Closed in the field: it goes on there.
            TestProfile.Restart();
            SaveSlots.Unload();
            yield return OpenSlots();
            Assert.AreEqual("Devam Et", Slots.Slots[1].PlayText);
            Assert.AreEqual(Slots.Slots[1].PlayButton.gameObject, Selected, "the run played last has the focus");
            ExpectTheField();
            Submit();
            Assert.AreEqual((GameFlow.FarmScene, 1), (GameFlow.LastScene, SaveSlots.Active.Value));
        }

        [UnityTest]
        public IEnumerator TheEndOfTheIntroGivesJoeOnceAndLeadsToTheSevenPots()
        {
            TestProfile.UseSlot(new SaveData(), new RunInfo { playerName = "Işıl", joeKnown = true });
            yield return OpenMenu();
            GameFlow.FinishIntro(Rules);
            yield return WaitFor<HatchController>();
            Assert.AreEqual((true, 7), (SaveSlots.Run.introDone, GameFlow.Progress(Rules).PotsWaiting));
            Assert.IsTrue(GameFlow.Progress(Rules).Unlocks.IsUnlocked(Joe));
            StringAssert.Contains("1 / 7", Object.FindAnyObjectByType<HatchController>().CounterText);

            GameFlow.FinishIntro(Rules);
            yield return null;
            yield return WaitFor<HatchController>();
            var save = JsonUtility.FromJson<SaveData>(File.ReadAllText(SaveFile.PathOf("collection.json")));
            Assert.AreEqual((1, 0), (save.unlocked.Count(id => id == Joe.Id), save.copies.Count));

            // Closed before the pots: the slot leads back to them.
            TestProfile.Restart();
            yield return OpenSlots();
            Submit();
            yield return WaitFor<HatchController>();
            Assert.AreEqual(7, GameFlow.Progress(Rules).PotsWaiting);
        }

        [UnityTest]
        public IEnumerator ClosingTheGameBetweenJoeAndThePotsLosesNeither()
        {
            // introDone is on disk, the card is not: as if the disk had been full for a moment.
            TestProfile.UseSlot(new SaveData());
            SaveSlots.Unload();
            yield return OpenSlots();
            Submit();
            yield return WaitFor<HatchController>();
            Assert.IsTrue(GameFlow.Progress(Rules).Unlocks.IsUnlocked(Joe));
            Assert.AreEqual(7, GameFlow.Progress(Rules).PotsWaiting);
        }

        [UnityTest]
        public IEnumerator ARunInUseShowsWhatIsInItAndGoesOnInItsHub()
        {
            TestProfile.UseSlot(Veteran(5), new RunInfo { playerName = "Çiğdem", introDone = true, joeKnown = true, lastPlayedAt = "2026-01-02T12:00:00.0000000Z" });
            SaveSlots.Unload();
            yield return OpenSlots();
            var card = Slots.Slots[0];
            Assert.IsTrue(card.ShowsDetails);
            Assert.AreEqual("Devam Et", card.PlayText);
            int all = Rules.Collection.InOrder().Count();
            foreach (string part in new[] { "Çiğdem", (int)(60 * 5 / 20.0 + 40.0 * 12 / all) + "", "12", all + "", "1.234", "100", "2026" })
                StringAssert.Contains(part, card.Text);
            card.PlayButton.onClick.Invoke();
            yield return WaitFor<HubController>();
            Assert.AreEqual(0, SaveSlots.Active);
        }

        [UnityTest]
        public IEnumerator EmptyingASlotIsAskedAndTheFilesAreKept()
        {
            TestProfile.UseSlot(Veteran(), new RunInfo { playerName = "Can", introDone = true });
            yield return OpenSlots();
            var card = Slots.Slots[0];
            card.ClearButton.onClick.Invoke();
            Assert.IsTrue(Slots.Asks);
            Assert.AreEqual(Slots.NoButton.gameObject, Selected, "a second Enter must not empty anything");
            Assert.IsFalse(card.PlayButton.IsInteractable());
            Submit();
            Assert.IsFalse(Slots.Asks);
            Assert.AreEqual(card.ClearButton.gameObject, Selected);
            Assert.AreEqual(SlotState.Used, SaveSlots.StateOf(0));

            card.ClearButton.onClick.Invoke();
            Slots.Escape();
            Assert.IsFalse(Slots.Asks);
            Assert.IsTrue(Slots.gameObject.activeSelf, "Escape answers no first");

            card.ClearButton.onClick.Invoke();
            string saved = File.ReadAllText(SaveFile.PathOf("collection.json"));
            Slots.YesButton.onClick.Invoke();
            Assert.AreEqual((SlotState.Empty, "Yeni Oyun"), (SaveSlots.StateOf(0), card.PlayText));
            Assert.IsNull(SaveSlots.Active, "the run is no longer loaded");
            Assert.AreEqual(card.PlayButton.gameObject, Selected);
            Assert.AreEqual(saved, File.ReadAllText(Path.Combine(SaveFile.FolderOf(0) + ".onceki", "collection.json")));
        }

        [UnityTest]
        public IEnumerator ABrokenSlotCanOnlyBePutAway()
        {
            TestProfile.UseSlot(Veteran());
            SaveFile.Write(Path.Combine(SaveFile.FolderOf(2), "collection.json"), "{ \"med");
            yield return OpenSlots();
            var card = Slots.Slots[2];
            Assert.AreEqual(Loc.T("slot.unreadable"), card.NoteText);
            Assert.IsFalse(card.PlayButton.gameObject.activeSelf);
            card.ClearButton.onClick.Invoke();
            Slots.YesButton.onClick.Invoke();
            Assert.AreEqual("Yeni Oyun", card.PlayText);
        }

        [UnityTest]
        public IEnumerator TheOldSaveIsWaitingInTheFirstSlot()
        {
            TestProfile.Use(Veteran(3));
            string old = File.ReadAllText(Path.Combine(SaveFile.Root, "collection.json"));
            yield return OpenSlots();
            Assert.AreEqual("Devam Et", Slots.Slots[0].PlayText);
            StringAssert.Contains(Loc.T("slot.noName"), Slots.Slots[0].Text);
            Submit();
            yield return WaitFor<HubController>();
            Assert.AreEqual(3, GameFlow.Progress(Rules).ChaptersWon);
            Assert.AreEqual(old, File.ReadAllText(Path.Combine(SaveFile.Root, "collection.json")));
        }

        [UnityTest]
        public IEnumerator OnlineNeedsARunAndSaysThatThereIsNoServer()
        {
            TestProfile.UseSlot(Veteran());
            SaveSlots.Unload();
            yield return OpenMenu();
            _menu.PlayButton.onClick.Invoke();
            _menu.OnlineButton.onClick.Invoke();
            Assert.IsTrue(_menu.Online.IsOpen);
            StringAssert.Contains(Loc.T("online.needsRun"), _menu.Online.Text);
            _menu.Escape();
            Assert.IsFalse(_menu.Online.IsOpen);
            Assert.IsTrue(_menu.ModeScreen.activeSelf, "one step at a time");
            Assert.AreEqual(_menu.OnlineButton.gameObject, Selected);

            _menu.OnlineButton.onClick.Invoke();
            _menu.Online.StartButton.onClick.Invoke();
            Assert.IsTrue(_menu.Slots.gameObject.activeSelf, "the way to a run");

            SaveSlots.Load(0);
            yield return OpenMenu();
            StringAssert.Contains(TestName, _menu.RunStatus);
            _menu.PlayButton.onClick.Invoke();
            _menu.OnlineButton.onClick.Invoke();
            StringAssert.Contains(Loc.T("online.honest"), _menu.Online.Text);
            _menu.Online.StartButton.onClick.Invoke();
            yield return WaitFor<MatchController>();
            Assert.IsNull(GameFlow.Chapter);
        }

        const string TestName = "Ada";
    }
}
