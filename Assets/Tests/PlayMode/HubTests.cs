using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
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
    /// <summary>The home of a run and everything that leads into and out of it, a match beside the campaign included.</summary>
    public sealed class HubTests
    {
        HubController _hub;

        static ProgressionRules Rules => AssetDatabase.LoadAssetAtPath<ProgressionRules>("Assets/Cards/_Ilerleme.asset");
        static PotatoCardData Joe => Rules.Collection.Units.Single(u => u.IsStoryCard);
        static PlayerProgress Progress => GameFlow.Progress(Rules);
        static GameObject Selected => EventSystem.current.currentSelectedGameObject;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1;
            MatchNarrative.Reset();
            TestProfile.Use(new SaveData { unlockEverything = true });
        }

        static SaveData Veteran() => new SaveData
        {
            starterPotsOpened = 7, starterDone = true, medals = 1234, level = 2,
            unlocked = Rules.Collection.Units.Where(u => u != Joe).Take(9).Append(Joe).Select(u => u.Id).ToList()
        };

        IEnumerator OpenHub()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Hub.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return FindHub();
        }

        IEnumerator FindHub()
        {
            yield return WaitFor<HubController>();
            _hub = Object.FindAnyObjectByType<HubController>();
        }

        static IEnumerator WaitFor<T>() where T : Object
        {
            yield return null; // The scene that is left is gone only then.
            float deadline = Time.realtimeSinceStartup + 20;
            while (Object.FindAnyObjectByType<T>() == null)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, typeof(T).Name + " never appeared");
                yield return null;
            }
            yield return null;
        }

        static IEnumerator WaitForMyTurn(MatchController match)
        {
            float deadline = Time.realtimeSinceStartup + 30;
            while (!match.CanAct && !match.Hud.ResultShown)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "playback is stuck");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ItShowsTheRunAndLeadsEverywhereAndBack()
        {
            TestProfile.UseSlot(Veteran(), new RunInfo { playerName = "Şule", introDone = true, joeKnown = true });
            yield return OpenHub();
            Assert.AreEqual("Şule", _hub.NameText);
            Assert.AreEqual("1.234", _hub.MedalText);
            Assert.AreEqual("Seviye 2", _hub.Level.LevelText);
            Assert.IsFalse(_hub.Pots.gameObject.activeSelf);
            Assert.AreEqual(_hub.MapButton.gameObject, Selected);

            _hub.ShopButton.onClick.Invoke();
            Assert.IsTrue(_hub.Shop.gameObject.activeSelf && !_hub.HomeScreen.activeSelf);
            _hub.Shop.Escape();
            Assert.IsTrue(_hub.HomeScreen.activeSelf);
            Assert.AreEqual(_hub.ShopButton.gameObject, Selected);
            _hub.DeckButton.onClick.Invoke();
            Assert.IsTrue(_hub.DeckBuilder.gameObject.activeSelf);
            _hub.DeckBuilder.BackButton.onClick.Invoke();
            Assert.AreEqual(_hub.DeckButton.gameObject, Selected);
            _hub.ModesButton.onClick.Invoke();
            Assert.IsTrue(_hub.ModeScreen.activeSelf);
            Assert.AreEqual(_hub.CampaignButton.gameObject, Selected);
            _hub.Escape();
            Assert.IsTrue(_hub.HomeScreen.activeSelf);
            Assert.AreEqual(_hub.ModesButton.gameObject, Selected);

            _hub.MapButton.onClick.Invoke();
            yield return WaitFor<CampaignController>();
            Object.FindAnyObjectByType<CampaignController>().Escape();
            yield return FindHub();

            if (!Application.CanStreamedLevelBeLoaded(GameFlow.FarmScene)) LogAssert.Expect(LogType.Error, new Regex(GameFlow.FarmScene));
            _hub.FieldButton.onClick.Invoke();
            Assert.AreEqual(GameFlow.FarmScene, GameFlow.LastScene);
            yield return OpenHub();
            _hub.Escape();
            yield return WaitFor<MainMenu>();
            Assert.AreEqual(0, SaveSlots.Active, "the run stays loaded for online");
        }

        /// <summary>Every way can be taken with the arrow keys alone.</summary>
        [UnityTest]
        public IEnumerator EveryButtonAtHomeIsReachedWithTheArrowKeys()
        {
            var save = Veteran();
            save.boughtPots = 2;
            TestProfile.UseSlot(save);
            yield return OpenHub();
            foreach (var screen in new[] { _hub.HomeScreen, _hub.ModeScreen })
            {
                if (screen == _hub.ModeScreen) _hub.OpenModes();
                yield return null;
                var reached = new HashSet<Selectable>();
                var open = new Queue<Selectable>();
                open.Enqueue(Selected.GetComponent<Selectable>());
                while (open.Count > 0)
                {
                    var next = open.Dequeue();
                    if (next == null || !next.IsActive() || !next.IsInteractable() || !reached.Add(next)) continue;
                    foreach (var other in new[] { next.FindSelectableOnUp(), next.FindSelectableOnDown(), next.FindSelectableOnLeft(), next.FindSelectableOnRight() }) open.Enqueue(other);
                }
                CollectionAssert.IsSubsetOf(screen.GetComponentsInChildren<Button>().Where(b => b.IsInteractable()), reached, screen.name);
            }
        }

        [UnityTest]
        public IEnumerator JoeIsInTheAlmanacAndTheDeckButNotInTheShopAndHasNoUpgrade()
        {
            TestProfile.UseSlot(Veteran());
            yield return OpenHub();
            _hub.OpenShop();
            Assert.IsFalse(_hub.Shop.Cards.Any(c => c.Card == Joe));
            _hub.Shop.Choose(Joe);
            Assert.IsFalse(_hub.Shop.BuyButton.interactable && _hub.Shop.Page.Text.Contains(Joe.DisplayName), "he cannot even be asked for");

            _hub.OpenDeckBuilder();
            Assert.IsFalse(_hub.DeckBuilder.Cards.Single(c => c.Card == Joe).IsLocked);
            _hub.DeckBuilder.OpenAlmanac(Joe);
            var almanac = _hub.DeckBuilder.Almanac;
            int all = Rules.Collection.InOrder().Count();
            StringAssert.StartsWith($"12 / {all}", almanac.CountText);
            Assert.IsFalse(almanac.Page.IsLocked);
            StringAssert.Contains(Joe.DisplayName, almanac.Page.Text);
            Assert.IsFalse(almanac.Page.Upgrade.UpgradeButton.gameObject.activeInHierarchy && almanac.Page.Upgrade.UpgradeButton.interactable);
            Assert.AreEqual(Loc.T("hub.upgrade.storyWhy"), almanac.Page.Upgrade.NoteText);
        }

        [UnityTest]
        public IEnumerator WhoHasNotMetJoeIsToldWhereHeIs()
        {
            // The old single save, opened directly in the editor.
            var save = Veteran();
            save.unlocked.Remove(Joe.Id);
            TestProfile.Use(save);
            yield return OpenHub();
            _hub.OpenDeckBuilder();
            _hub.DeckBuilder.OpenAlmanac(Joe);
            Assert.IsTrue(_hub.DeckBuilder.Almanac.Page.IsLocked);
            StringAssert.Contains(CardSource.HowToGet(Joe, Rules.Shop), _hub.DeckBuilder.Almanac.Page.Text);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator AnOnlineMatchIsPlayedWithTheRunsDeckAndPaysLikeAnyOther()
        {
            TestProfile.UseSlot(Veteran());
            TestProfile.Put(1, Veteran(), new RunInfo { playerName = "Başka", introDone = true });
            var other = Directory.GetFiles(SaveFile.FolderOf(1)).ToDictionary(f => f, File.ReadAllText);
            var mine = DeckData.Create(Rules.Collection.Units.Where(u => u != Joe).Take(8).Append(Joe), new SpellCardData[0]);
            new DeckStorage().Save(mine);
            yield return OpenHub();
            _hub.OpenModes();
            _hub.OnlineButton.onClick.Invoke();
            StringAssert.Contains(Loc.T("online.honest"), _hub.Online.Text);
            _hub.Online.StartButton.onClick.Invoke();
            yield return WaitFor<MatchController>();
            var match = Object.FindAnyObjectByType<MatchController>();
            CollectionAssert.AreEquivalent(mine.Units, GameFlow.PlayerDeck.Units);
            Assert.IsFalse(match.RivalDeck.Units.Contains(Joe));
            match.FixedPlayerHp = 1;
            match.Hud.PlayAgainButton.onClick.Invoke();
            Time.timeScale = 15;
            yield return null;
            var bot = new SimpleBot(PlayerSide.One, new SeededRandom(3));
            float deadline = Time.realtimeSinceStartup + 120;
            while (!match.Hud.ResultShown)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "playback is stuck");
                if (match.CanAct) match.Submit(bot.Act);
                yield return null;
            }
            bool won = match.Match.Winner == PlayerSide.One;
            Assert.AreEqual((1234 + Rules.Shop.MedalsFor(won), 0), (Progress.Medals, Progress.ChaptersWon));
            Assert.AreEqual("Eve dön", match.Hud.ToMenuButton.GetComponentInChildren<Text>().text);
            match.Hud.ToMenuButton.onClick.Invoke();
            yield return FindHub();
            Assert.IsTrue(_hub.ModeScreen.activeSelf);
            foreach (var file in other) Assert.AreEqual(file.Value, File.ReadAllText(file.Key), "the other run is untouched");
        }

        // ---- The hook for the dialogue ----

        [UnityTest, Timeout(300000)]
        public IEnumerator TheMatchTellsWhatHappensAndWaitsWhileSomebodyTalks()
        {
            TestProfile.UseSlot(new SaveData { unlockEverything = true, chaptersWon = 2 });
            var cues = new List<MatchCueInfo>();
            MatchNarrative.Cue += cues.Add;
            MatchNarrative.Cue += cue => { if (cue.Cue == MatchCue.Started) MatchNarrative.Hold(); };
            Time.timeScale = 15;
            GameFlow.StartMatch(DeckData.Create(Rules.Collection.Units.Take(8), new SpellCardData[0]), 2);
            yield return WaitFor<MatchController>();
            var match = Object.FindAnyObjectByType<MatchController>();
            var shown = new List<PatatesJoe.Core.Events.GameEvent>();
            match.StepPlayed += shown.Add;
            float deadline = Time.realtimeSinceStartup + 30;
            while (cues.Count == 0)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "it never started");
                yield return null;
            }
            for (int i = 0; i < 60; i++) yield return null;
            Assert.AreEqual(1, cues.Count, "it waits");
            Assert.AreEqual((MatchCue.Started, 2), (cues[0].Cue, cues[0].Chapter.Value));
            CollectionAssert.IsEmpty(shown, "nothing is shown behind the talk");
            Assert.IsFalse(match.CanAct);

            MatchNarrative.Release();
            yield return WaitForMyTurn(match);
            Assert.AreEqual((MatchCue.MyTurn, PlayerSide.One), (cues.Last().Cue, cues.Last().Side));

            // A summon is told once it stands on the board, and the next turn waits for the talk about it.
            MatchNarrative.Cue += cue => { if (cue.Cue == MatchCue.UnitSummoned && cue.Side == PlayerSide.One) MatchNarrative.Hold(); };
            string card = match.Match.GetView(PlayerSide.One).Hand[0].DefinitionId;
            match.Submit(m => m.PlayUnit(PlayerSide.One, m.GetView(PlayerSide.One).Hand[0].Id, 0));
            while (!MatchNarrative.IsTalking) yield return null;
            Assert.AreEqual((MatchCue.UnitSummoned, card), (cues.Last().Cue, cues.Last().CardId));
            int heard = cues.Count;
            for (int i = 0; i < 60; i++) yield return null;
            Assert.AreEqual((heard, false), (cues.Count, match.CanAct));

            // Leaving in the middle of a talk must not freeze the next match.
            GameFlow.LeaveMatch();
            yield return WaitFor<CampaignController>();
            Assert.IsFalse(MatchNarrative.IsTalking);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator EveryTurnSummonDeathAndTheResultAreToldInOrder()
        {
            TestProfile.UseSlot(new SaveData { unlockEverything = true });
            var cues = new List<MatchCueInfo>();
            MatchNarrative.Cue += cues.Add;
            Time.timeScale = 15;
            GameFlow.StartMatch(DeckData.Create(Rules.Collection.Units.Take(8), new SpellCardData[0]));
            yield return WaitFor<MatchController>();
            var match = Object.FindAnyObjectByType<MatchController>();
            var shown = new List<PatatesJoe.Core.Events.GameEvent>();
            match.StepPlayed += shown.Add;
            match.FixedPlayerHp = 2500;
            cues.Clear();
            match.StartMatch(5);
            shown.Clear();
            var bot = new SimpleBot(PlayerSide.One, new SeededRandom(3));
            float deadline = Time.realtimeSinceStartup + 200;
            while (!match.Hud.ResultShown)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "playback is stuck");
                if (match.CanAct) match.Submit(bot.Act);
                yield return null;
            }
            var expected = shown.Select(e => e is PatatesJoe.Core.Events.TurnStarted t ? (t.Side == PlayerSide.One ? MatchCue.MyTurn : MatchCue.RivalTurn)
                : e is PatatesJoe.Core.Events.UnitSummoned ? MatchCue.UnitSummoned : e is PatatesJoe.Core.Events.UnitDied ? MatchCue.UnitDied
                : e is PatatesJoe.Core.Events.BoardWiped ? MatchCue.BoardWiped : (MatchCue?)null).Where(c => c != null).Select(c => c.Value).ToList();
            expected.Insert(0, MatchCue.Started);
            expected.Add(match.Match.Winner == PlayerSide.One ? MatchCue.Won : MatchCue.Lost);
            CollectionAssert.AreEqual(expected, cues.Select(c => c.Cue));
            CollectionAssert.Contains(expected, MatchCue.UnitSummoned);
            Assert.IsTrue(cues.Where(c => c.Cue == MatchCue.UnitSummoned || c.Cue == MatchCue.UnitDied).All(c => c.CardId != null), "it is said which one");
        }
    }
}
