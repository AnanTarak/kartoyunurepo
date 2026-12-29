using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>From "Oyna" over the choice of a mode and the map into a chapter, and back to the map.</summary>
    public sealed class CampaignFlowTests
    {
        MainMenu _menu;
        CampaignController _map;

        static ProgressionRules Rules => AssetDatabase.LoadAssetAtPath<ProgressionRules>("Assets/Cards/_Ilerleme.asset");
        static PlayerProgress Progress => GameFlow.Progress(Rules);
        static GameObject Selected => EventSystem.current.currentSelectedGameObject;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1;
            TestProfile.Use(new SaveData { unlockEverything = true });
        }

        static SaveData Won(int chapters) => new SaveData { unlockEverything = true, chaptersWon = chapters };

        /// <summary>A player who has only broken the first pots.</summary>
        static SaveData Beginner() => new SaveData { starterPotsOpened = 8, starterDone = true, unlocked = Rules.Collection.Units.Take(8).Select(u => u.Id).ToList() };

        /// <summary>With this run in the first slot, and loaded.</summary>
        IEnumerator OpenMenu(SaveData save)
        {
            TestProfile.UseSlot(save);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MainMenu.unity", new LoadSceneParameters(LoadSceneMode.Single));
            _menu = Object.FindAnyObjectByType<MainMenu>();
            yield return null;
        }

        IEnumerator OpenMap(SaveData save)
        {
            if (save != null) TestProfile.Use(save);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Campaign.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return FindMap();
        }

        IEnumerator FindMap()
        {
            yield return WaitFor<CampaignController>();
            _map = Object.FindAnyObjectByType<CampaignController>();
            yield return null;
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

        IEnumerator WaitForUnlock()
        {
            float deadline = Time.realtimeSinceStartup + 20;
            yield return null;
            while (_map.IsUnlocking)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "the stop never opens");
                yield return null;
            }
        }

        static IEnumerator WaitSeconds(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        void Press(MoveDirection direction) =>
            ExecuteEvents.Execute(Selected, new AxisEventData(EventSystem.current) { moveDir = direction }, ExecuteEvents.moveHandler);

        static void Submit() => ExecuteEvents.Execute(Selected, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);

        void AssertStates(int won)
        {
            for (int i = 0; i < _map.Stops.Count; i++)
                Assert.AreEqual(i < won ? StopState.Won : i == won ? StopState.Next : StopState.Locked, _map.Stops[i].State, "stop " + (i + 1));
        }

        // ---- Choice of a mode ----

        [UnityTest]
        public IEnumerator PlayAsksForTheModeAndTheCampaignForTheSlot()
        {
            yield return OpenMenu(Beginner());
            _menu.PlayButton.onClick.Invoke();
            Assert.IsTrue(_menu.ModeScreen.activeSelf);
            Assert.AreEqual(_menu.CampaignButton.gameObject, Selected);
            StringAssert.Contains("Macera", _menu.CampaignButton.GetComponentInChildren<Text>().text);
            Press(MoveDirection.Right);
            Assert.AreEqual(_menu.OnlineButton.gameObject, Selected);

            _menu.CloseModesButton.onClick.Invoke();
            Assert.IsFalse(_menu.ModeScreen.activeSelf);
            Assert.AreEqual(_menu.PlayButton.gameObject, Selected);

            _menu.PlayButton.onClick.Invoke();
            Submit();
            Assert.IsTrue(_menu.Slots.gameObject.activeSelf);
            Submit(); // The run that was played last has the focus.
            yield return WaitFor<HubController>();
            Submit(); // And in the hub it is the map.
            yield return FindMap();
            AssertStates(0);
        }

        [UnityTest]
        public IEnumerator TheStartScreenShowsLevelAndWaitingPots()
        {
            var save = Beginner();
            save.level = 2;
            save.xp = 750;
            yield return OpenMenu(save);
            var economy = Rules.Economy;
            Assert.AreEqual("Seviye 2", _menu.Level.LevelText);
            Assert.AreEqual(TurkishText.Number(economy.NexusHp(2)), _menu.Level.NexusText);
            StringAssert.Contains(TurkishText.Number(economy.XpToNext(2)), _menu.Level.XpText);
            Assert.IsFalse(_menu.Pots.gameObject.activeSelf, "nothing is waiting");

            save.boughtPots = 2;
            yield return OpenMenu(save);
            Assert.IsTrue(_menu.Pots.gameObject.activeSelf);
            StringAssert.Contains("2", _menu.Pots.Text);
            _menu.Pots.Button.onClick.Invoke();
            yield return WaitFor<HatchController>();
        }

        // ---- The map ----

        [UnityTest]
        public IEnumerator TheMapOpensAtThePlayersStop()
        {
            foreach (int won in new[] { 0, 7, 19, 20 })
            {
                yield return OpenMap(Won(won));
                Assert.AreEqual(20, _map.Stops.Count);
                AssertStates(won);
                int here = Mathf.Min(won, 19);
                Assert.AreEqual(_map.Stops[here].gameObject, Selected);
                var place = ((RectTransform)_map.Stops[here].transform).anchorMin;
                Assert.IsTrue(place.x > 0.05f && place.x < 0.95f && place.y > 0.15f && place.y < 0.8f, $"stop {here + 1} is in sight, at {place}");
                Assert.IsFalse(_map.IsUnlocking, "nothing new to show");
            }
        }

        [UnityTest]
        public IEnumerator LockedStopsCanBeReachedButNotOpened()
        {
            yield return OpenMap(Won(2));
            _map.Stops[3].onClick.Invoke();
            _map.Stops[19].onClick.Invoke();
            Assert.IsFalse(_map.Panel.IsOpen);

            EventSystem.current.SetSelectedGameObject(_map.Stops[2].gameObject);
            float before = _map.View.Focus;
            Press(MoveDirection.Up);
            Assert.AreEqual(_map.Stops[3].gameObject, Selected);
            Submit();
            Assert.IsFalse(_map.Panel.IsOpen);
            yield return WaitSeconds(1.2f);
            Assert.Greater(_map.View.Focus, before + 5, "the map follows the keyboard");
            Press(MoveDirection.Down);
            Press(MoveDirection.Down);
            Assert.AreEqual(_map.Stops[1].gameObject, Selected);
            Submit();
            Assert.IsTrue(_map.Panel.IsOpen, "won stops stay open");
        }

        [UnityTest]
        public IEnumerator TheChapterShowsBothSidesAndEscapeGoesBackStepByStep()
        {
            yield return OpenMap(Won(4));
            _map.Stops[4].onClick.Invoke();
            var chapter = Rules.Campaign.Chapters[4];
            StringAssert.Contains(chapter.title, _map.Panel.Text);
            StringAssert.Contains(chapter.hint, _map.Panel.Text);
            StringAssert.Contains(TurkishText.Number(chapter.rivalNexusHp), _map.Panel.Text);
            StringAssert.Contains(TurkishText.Number(Progress.NexusHp), _map.Panel.Text);
            Assert.AreEqual(_map.Panel.FightButton.gameObject, Selected);
            EventSystem.current.SetSelectedGameObject(null);
            yield return null;
            Assert.AreEqual(_map.Panel.FightButton.gameObject, Selected, "the focus is never lost");

            _map.Escape();
            Assert.IsFalse(_map.Panel.IsOpen);
            Assert.AreEqual(_map.Stops[4].gameObject, Selected);
            _map.Escape();
            yield return WaitFor<MainMenu>();
        }

        [UnityTest]
        public IEnumerator TheMapScrollsByHandAndStopsAtItsEnds()
        {
            yield return OpenMap(Won(5));
            var view = _map.View;
            Assert.Greater(view.Max, view.Min + 100, "it is much longer than the screen");
            var pointer = new PointerEventData(EventSystem.current) { position = new Vector2(Screen.width / 2f, Screen.height * 0.4f), delta = new Vector2(0, -Screen.height * 0.1f) };
            float before = view.Focus;
            _map.Handle.OnPointerDown(pointer);
            EventSystem.current.SetSelectedGameObject(null); // What a click on the map does.
            _map.Handle.OnDrag(pointer);
            Assert.Greater(view.Focus, before, "pulled down, the map shows what lies ahead");
            _map.Handle.OnPointerUp(pointer);
            yield return null;
            Assert.IsNotNull(Selected, "the focus is never lost");
            Assert.IsFalse(_map.Stops.Any(s => s.ShowsFocus), "the pointer needs no frame");

            foreach (int way in new[] { 1, -1 })
            {
                for (int i = 0; i < 60; i++)
                {
                    _map.Handle.OnScroll(new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0, 6 * way) });
                    yield return null;
                }
                yield return WaitSeconds(2);
                Assert.AreEqual(way > 0 ? view.Max : view.Min, view.Focus, 0.1f);
                yield return null;
                Assert.AreEqual((way > 0 ? _map.Stops.Last() : _map.Stops[0]).gameObject, Selected, "the focus went along");
            }
        }

        [UnityTest]
        public IEnumerator WaitingPotsCanBeBrokenFromTheMap()
        {
            var save = Beginner();
            save.boughtPots = 1;
            yield return OpenMap(save);
            Assert.IsTrue(_map.Pots.gameObject.activeSelf);
            _map.Pots.Button.onClick.Invoke();
            yield return WaitFor<HatchController>();
        }

        // ---- Winning ----

        [UnityTest]
        public IEnumerator AWonChapterOpensTheNextStopOnceAndARepeatOpensNothing()
        {
            yield return OpenMap(Won(3));
            Progress.RewardMatch(true, 3);
            yield return OpenMap(null);
            Assert.IsTrue(_map.IsUnlocking);
            Assert.AreEqual(StopState.Next, _map.Stops[3].State, "it starts as it was");
            int dashes = _map.Way.DoneCount;
            yield return WaitForUnlock();
            AssertStates(4);
            Assert.Greater(_map.Way.DoneCount, dashes);
            Assert.AreEqual(_map.Stops[4].gameObject, Selected);

            yield return OpenMap(null);
            Assert.IsFalse(_map.IsUnlocking, "once");
            AssertStates(4);

            Progress.RewardMatch(true, 1);
            Progress.RewardMatch(false, 4);
            yield return OpenMap(null);
            Assert.IsFalse(_map.IsUnlocking);
            AssertStates(4);
        }

        [UnityTest]
        public IEnumerator TheLastChapterEndsTheMapWithoutAnError()
        {
            yield return OpenMap(Won(19));
            Progress.RewardMatch(true, 19);
            yield return OpenMap(null);
            yield return WaitForUnlock();
            AssertStates(20);
            Assert.IsNotNull(Selected);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator AMatchLeadsBackToTheMapAndOnlyAWinCounts()
        {
            yield return OpenMap(Won(0));
            _map.Stops[0].onClick.Invoke();
            _map.Panel.FightButton.onClick.Invoke();
            yield return WaitFor<MatchController>();
            Assert.AreEqual(0, GameFlow.Chapter);
            var match = Object.FindAnyObjectByType<MatchController>();
            Assert.AreEqual(Rules.Campaign.Chapters[0].rivalNexusHp, match.Match.GetView(PlayerSide.One).Opponent.NexusMaxHp);

            // Given up: nothing changes.
            var pause = Object.FindAnyObjectByType<PauseMenu>();
            pause.Open();
            var leave = pause.GetComponentsInChildren<Button>().Single(b => b.name == "Leave");
            Assert.AreEqual("Haritaya dön", leave.GetComponentInChildren<Text>().text);
            leave.onClick.Invoke();
            yield return null;
            yield return FindMap();
            Assert.AreEqual(1, Time.timeScale);
            AssertStates(0);

            _map.Stops[0].onClick.Invoke();
            _map.Panel.FightButton.onClick.Invoke();
            yield return WaitFor<MatchController>();
            match = Object.FindAnyObjectByType<MatchController>();
            match.FixedNexusHp = 1;
            Time.timeScale = 15;
            var outcomes = new HashSet<bool>();
            for (int i = 0; i < 30 && !outcomes.Contains(true); i++)
            {
                match.Hud.PlayAgainButton.onClick.Invoke();
                yield return null;
                yield return PlayToTheEnd(match);
                bool won = match.Match.Winner == PlayerSide.One;
                outcomes.Add(won);
                Assert.AreEqual(won ? 1 : 0, Progress.ChaptersWon);
            }
            Assert.IsTrue(outcomes.Contains(true), "a win in 30 short matches");
            match.Hud.ToMenuButton.onClick.Invoke();
            yield return null;
            yield return FindMap();
            yield return WaitForUnlock();
            AssertStates(1);
        }

        static IEnumerator PlayToTheEnd(MatchController match)
        {
            var bot = new SimpleBot(PlayerSide.One, new SeededRandom(3));
            float deadline = Time.realtimeSinceStartup + 60;
            while (!match.Hud.ResultShown)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "playback is stuck");
                if (match.CanAct) match.Submit(bot.Act);
                yield return null;
            }
        }

        // ---- What must not break it ----

        [UnityTest]
        public IEnumerator AnInvalidDeckLeadsToTheDeckBuilder()
        {
            yield return OpenMap(Won(1));
            var units = Rules.Collection.Units.Take(8).ToArray();
            new DeckStorage().Save(DeckData.Create(units, new SpellCardData[0]));
            string path = SaveFile.PathOf("deck.json");
            File.WriteAllText(path, File.ReadAllText(path).Replace(units[0].Id, "silinmis_kart"));
            _map.Stops[0].onClick.Invoke();
            _map.Panel.FightButton.onClick.Invoke();
            yield return null;
            yield return WaitFor<HubController>();
            Assert.IsTrue(Object.FindAnyObjectByType<HubController>().DeckBuilder.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator TheMapLeadsBackIntoTheHubOfTheRun()
        {
            TestProfile.UseSlot(Won(2));
            yield return OpenMap(null);
            Assert.AreEqual("Eve dön", _map.BackButton.GetComponentInChildren<Text>().text);
            _map.Escape();
            yield return WaitFor<HubController>();
            Assert.IsTrue(Object.FindAnyObjectByType<HubController>().HomeScreen.activeSelf);
        }

        [UnityTest]
        public IEnumerator AnotherSlotHasItsOwnCampaign()
        {
            var save = Beginner();
            save.chaptersWon = 6;
            save.level = 3;
            TestProfile.UseSlot(save);
            TestProfile.Put(1, Beginner(), new RunInfo { introDone = true });
            yield return OpenMap(null);
            AssertStates(6);
            Assert.AreEqual(6, GameFlow.ChaptersShown);

            Assert.IsTrue(SaveSlots.Load(1));
            Assert.AreEqual((0, 1), (Progress.ChaptersWon, Progress.Level));
            Assert.IsNull(GameFlow.ChaptersShown);
            yield return OpenMap(null);
            AssertStates(0);
            Assert.IsFalse(_map.IsUnlocking, "nothing of the other run is shown as new");

            Assert.IsTrue(SaveSlots.Load(0));
            Assert.AreEqual((6, 3), (Progress.ChaptersWon, Progress.Level));
        }
    }
}
