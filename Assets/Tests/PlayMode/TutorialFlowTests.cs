using System.Collections;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core;
using PatatesJoe.Core.Events;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using static PatatesJoe.PlayMode.Tests.NarrativeKeys;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>The first match of a new run in the real scenes: how one gets into it and out of it, its cards, and the guide.</summary>
    public sealed class TutorialFlowTests
    {
        MatchController _match;

        static ProgressionRules Rules => AssetDatabase.LoadAssetAtPath<ProgressionRules>("Assets/Cards/_Ilerleme.asset");
        static TutorialRules Tutorial => Rules.Campaign.Tutorial;
        static PlayerProgress Progress => GameFlow.Progress(Rules);
        TutorialGuide Guide => _match.Guide;

        /// <summary>Joe and seven others, all pots broken.</summary>
        static SaveData Hatched(int chapters = 0) => new SaveData
        {
            starterPotsOpened = 7, starterDone = true, chaptersWon = chapters,
            unlocked = Rules.Collection.Units.Where(u => !u.IsStoryCard).Reverse().Take(7).Concat(Rules.Collection.Units.Where(u => u.IsStoryCard)).Select(u => u.Id).ToList()
        };

        static RunInfo Run(TutorialState tutorial) => new RunInfo { playerName = "Ada", joeKnown = true, introDone = true, tutorial = tutorial };

        [SetUp]
        public void SetUp()
        {
            DialogueSettings.Prefix = "test.dialogue.";
            DialogueSettings.Speed = TextSpeed.Instant;
            Time.timeScale = 15;
        }

        [TearDown]
        public void TearDown()
        {
            DialogueSettings.Forget();
            DialogueSettings.Prefix = "dialogue.";
            MatchNarrative.ReleaseAll();
            Time.timeScale = 1;
            TestProfile.Use(new SaveData { unlockEverything = true });
        }

        static IEnumerator Find<T>(System.Action<T> found) where T : Object
        {
            yield return null;
            T one = null;
            yield return Until(() => (one = Object.FindAnyObjectByType<T>()) != null, typeof(T).Name + " never appeared", 40);
            yield return null;
            found(one);
        }

        /// <summary>Through the slot, as "Devam et" does it.</summary>
        IEnumerator Continue()
        {
            Assert.IsTrue(GameFlow.ContinueRun(0, Rules));
            Assert.AreEqual(GameFlow.MatchScene, GameFlow.LastScene);
            yield return Find<MatchController>(m => _match = m);
        }

        IEnumerator SkipTalk()
        {
            yield return Until(() => Guide.IsTalking && DialogueBox.Get().IsOpen, "Joe says nothing", 40);
            DialogueBox.Get().SkipButton.onClick.Invoke();
            yield return Until(() => _match.Guide == null || !Guide.IsTalking, "he never stops");
            Time.timeScale = 15;
        }

        IEnumerator Shows(Lesson lesson)
        {
            yield return Until(() => Guide.Shown == lesson, $"{lesson} never came, there is {Guide.Shown}", 40);
            yield return null;
            Assert.IsNotEmpty(Guide.BodyText);
            StringAssert.DoesNotContain("tutorial.", Guide.BodyText);
            StringAssert.DoesNotContain("{", Guide.BodyText);
            Assert.AreEqual(TutorialCourse.IsRead(lesson), Guide.NextButton.gameObject.activeSelf);
        }

        MatchView View => _match.Match.GetView(PlayerSide.One);

        /// <summary>The same match from the start with 1 player HP on each side: the first blow decides it.</summary>
        IEnumerator PlayToTheEnd(PlayerSide winner)
        {
            _match.FixedPlayerHp = 1;
            _match.StartMatch(1);
            _match.FixedPlayerHp = null;
            float deadline = Time.realtimeSinceStartup + 60;
            while (!_match.Hud.ResultShown)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, $"playback is stuck, he shows {Guide.Shown}");
                if (Guide.IsTalking && DialogueBox.Get().IsOpen) DialogueBox.Get().SkipButton.onClick.Invoke();
                if (Guide.Shown != null) Guide.SkipButton.onClick.Invoke();
                if (_match.CanAct)
                {
                    var ready = View.Self.Board.FirstOrDefault(u => u != null && u.CanAttack);
                    if (winner == PlayerSide.Two) _match.Submit(m => m.EndTurn(PlayerSide.One));
                    else if (ready != null) _match.Submit(m => m.AttackPlayer(PlayerSide.One, ready.Id));
                    else _match.Submit(m => m.PlayUnit(PlayerSide.One, View.Hand[0].Id, View.Self.Board.ToList().IndexOf(null)));
                }
                yield return null;
            }
        }

        // ---- The way in and out ----

        [UnityTest, Timeout(600000)]
        public IEnumerator TheLastPotLeadsToTheTableWithABorrowedDeck()
        {
            var save = Hatched();
            save.starterPotsOpened = 6;
            save.starterDone = false;
            save.unlocked.RemoveAt(0);
            TestProfile.UseSlot(save, Run(TutorialState.Due));
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Hatch.unity", new LoadSceneParameters(LoadSceneMode.Single));
            HatchController hatch = null;
            yield return Find<HatchController>(h => hatch = h);
            yield return Until(() =>
            {
                if (!hatch.PageOpen && hatch.Stage.CanTap) HatchController.Submit();
                return hatch.PageOpen;
            }, "the pot never broke", 60);
            yield return Until(() => hatch.NextButton.interactable, "the button never woke up");
            Assert.AreEqual(Loc.T("hatch.tutorial"), hatch.NextText);
            hatch.NextButton.onClick.Invoke();
            yield return Find<MatchController>(m => _match = m);

            Assert.AreEqual(0, GameFlow.Chapter);
            yield return Until(() => Guide.IsTalking && DialogueBox.Get().IsOpen, "Joe says nothing");
            Assert.IsFalse(_match.CanAct, "the match waits for him");
            Assert.AreEqual("tutorial.talk.borrowed_1", DialogueBox.Get().CurrentKey);
            StringAssert.Contains("Ada", DialogueBox.Get().LineText);
            Assert.AreEqual("Bu senin desten değil, hancıdan ödünç aldım.", Loc.T("tutorial.talk.borrowed_2"));
            yield return SkipTalk();

            yield return Until(() => _match.CanAct, "the match never began", 40);
            CollectionAssert.AreEqual(Tutorial.PlayerDeck.Units.Take(4).Select(u => u.Id), View.Hand.Take(4).Select(u => u.DefinitionId));
            Assert.AreEqual(Tutorial.RivalDeck, _match.RivalDeck);
            Assert.AreEqual((1000, Tutorial.RivalHp ?? Rules.Campaign.Chapters[0].rivalHp), (View.Self.PlayerHp, View.Opponent.PlayerMaxHp));
            Assert.IsFalse(MatchNarrative.IsTalking, "nobody else has a remark");

            // Neither the deck nor the cards of the run have changed.
            Assert.IsFalse(new DeckStorage().Exists);
            Assert.AreEqual(8, Rules.Collection.Units.Count(Progress.Unlocks.IsUnlocked));
            CollectionAssert.AreNotEquivalent(Tutorial.PlayerDeck.Units, GameFlow.PlayerDeck.Units);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator AWinOpensTheSecondChapterAndEndsTheTutorial()
        {
            TestProfile.UseSlot(Hatched(), Run(TutorialState.Due));
            yield return Continue();
            yield return SkipTalk();
            yield return PlayToTheEnd(PlayerSide.One);
            Assert.AreEqual((PlayerSide.One, 1), (_match.Match.Winner.Value, Progress.ChaptersWon));
            Assert.AreEqual(TutorialState.Played, SaveSlots.Run.tutorial);
            Assert.AreEqual(250, Progress.Xp, "it pays like any other match");

            // Once more is a match with the player's own deck.
            _match.Hud.PlayAgainButton.onClick.Invoke();
            yield return null;
            Assert.IsNull(_match.Guide);
            CollectionAssert.IsSubsetOf(View.Hand.Select(u => u.DefinitionId), GameFlow.PlayerDeck.Units.Select(u => u.Id));
            Assert.AreEqual(Rules.Campaign.Chapters[0].rivalHp, View.Opponent.PlayerMaxHp);
            bool greeted = false;
            yield return Until(() =>
            {
                greeted |= MatchNarrative.IsTalking;
                return _match.CanAct;
            }, "the match never began", 40);
            Assert.IsFalse(greeted, "nobody calls it the first match");

            GameFlow.LeaveMatch();
            CampaignController map = null;
            yield return Find<CampaignController>(m => map = m);
            yield return Until(() => map.Stops[1].State != StopState.Locked, "chapter 2 stays closed");

            TestProfile.Restart();
            Assert.IsTrue(GameFlow.ContinueRun(0, Rules));
            Assert.AreEqual(GameFlow.HubScene, GameFlow.LastScene);
            yield return Find<HubController>(_ => { });
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ALossCanBeRepeatedAndEndsTheObligation()
        {
            TestProfile.UseSlot(Hatched(), Run(TutorialState.Due));
            yield return Continue();
            yield return SkipTalk();
            yield return PlayToTheEnd(PlayerSide.Two);
            Assert.AreEqual((PlayerSide.Two, 0, TutorialState.Played), (_match.Match.Winner.Value, Progress.ChaptersWon, SaveSlots.Run.tutorial));

            _match.Hud.PlayAgainButton.onClick.Invoke();
            yield return Until(() => Guide != null && Guide.IsTalking && DialogueBox.Get().IsOpen, "no second try");
            Assert.AreEqual("tutorial.talk.again_1", DialogueBox.Get().CurrentKey);
            yield return SkipTalk();
            yield return Until(() => _match.CanAct, "the match never began", 40);
            Assert.AreEqual(Tutorial.PlayerDeck.Units[0].Id, View.Hand[0].DefinitionId);

            TestProfile.Restart();
            Assert.IsTrue(GameFlow.ContinueRun(0, Rules));
            Assert.AreEqual(GameFlow.HubScene, GameFlow.LastScene, "nobody is led into it any more");
            yield return Find<HubController>(_ => { });
            Assert.IsTrue(GameFlow.StartMatch(new DeckStorage().Current(Progress, out var _), 0));
            yield return Find<MatchController>(m => _match = m);
            Assert.IsNotNull(_match.Guide, "but chapter 1 stays the tutorial until it is won");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator LeavingInTheMiddleLeadsToTheMapAndContinuingBackToTheTable()
        {
            TestProfile.UseSlot(Hatched(), Run(TutorialState.Due));
            yield return Continue();
            yield return Until(() => Guide.IsTalking, "Joe says nothing");
            var pause = Object.FindAnyObjectByType<PauseMenu>();
            pause.Open(); // Even while he talks.
            pause.GetComponentsInChildren<Button>().Single(b => b.name == "Leave").onClick.Invoke();
            yield return Find<CampaignController>(_ => { });
            Assert.IsFalse(MatchNarrative.IsTalking);
            Assert.AreEqual((1f, 0, TutorialState.Due), (Time.timeScale, Progress.ChaptersWon, SaveSlots.Run.tutorial));

            TestProfile.Restart();
            Time.timeScale = 15;
            yield return Continue();
            yield return SkipTalk();
            yield return Shows(Lesson.Goal);
            pause = Object.FindAnyObjectByType<PauseMenu>();
            pause.Open();
            yield return null;
            Assert.IsFalse(Guide.Visible, "the pause menu has the screen");
            pause.Close();
            yield return null;
            Assert.IsTrue(Guide.Visible);
            _match.Hud.Inspect.ShowUnit(View.Hand[0].Id);
            yield return null;
            Assert.IsFalse(Guide.Visible, "the page of a card opens in his corner");
            _match.Hud.Inspect.Close();
            yield return null;
            Assert.IsTrue(Guide.Visible);
            pause.Open();
            pause.GetComponentsInChildren<Button>().Single(b => b.name == "Leave").onClick.Invoke();
            yield return Find<CampaignController>(_ => { });
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ARunFromBeforeTheTutorialNeverSeesIt()
        {
            TestProfile.UseSlot(Hatched(), Run(TutorialState.None));
            Assert.IsTrue(GameFlow.ContinueRun(0, Rules));
            Assert.AreEqual(GameFlow.HubScene, GameFlow.LastScene);
            yield return Find<HubController>(_ => { });
            Assert.IsTrue(GameFlow.StartMatch(new DeckStorage().Current(Progress, out var _), 0));
            yield return Find<MatchController>(m => _match = m);
            Assert.IsNull(_match.Guide);

            TestProfile.UseSlot(Hatched(1), Run(TutorialState.Due));
            Assert.IsNull(GameFlow.Tutorial(Rules), "chapter 1 is won");
        }

        [Test]
        public void ANewRunHasItAheadAndAnOldFileDoesNot()
        {
            TestProfile.UseNothing();
            Assert.IsTrue(SaveSlots.Begin(1));
            Assert.AreEqual(TutorialState.Due, SaveSlots.Run.tutorial);
            Assert.AreEqual(TutorialState.None, JsonUtility.FromJson<RunInfo>("{ \"version\": 1, \"playerName\": \"Ada\", \"introDone\": true }").tutorial);
        }

        // ---- The guide ----

        [UnityTest, Timeout(600000)]
        public IEnumerator TheLessonsFollowWhatThePlayerDoes()
        {
            TestProfile.UseSlot(Hatched(), Run(TutorialState.Due));
            yield return Continue();
            yield return SkipTalk();

            yield return Shows(Lesson.Goal);
            Assert.IsTrue(Guide.Marker.gameObject.activeSelf);
            Guide.NextButton.onClick.Invoke();
            yield return Shows(Lesson.Hand);
            Guide.NextButton.onClick.Invoke();
            yield return Shows(Lesson.Place);
            StringAssert.Contains("Canlı Kalkan", Guide.BodyText);
            string before = Guide.BodyText;
            var guard = _match.Hud.Hand.VisibleCards.First(c => c.Unit.Passive == PassiveType.GuardPlayer);
            _match.ClickCard(guard);
            yield return null;
            Assert.AreNotEqual(before, Guide.BodyText, "now it is about the slot");
            _match.Submit(m => m.PlayUnit(PlayerSide.One, guard.Id, 1));

            // The rival waits until it has been read.
            yield return Shows(Lesson.Protection);
            StringAssert.Contains("%50", Guide.BodyText);
            Assert.IsTrue(Guide.Holds);
            yield return new WaitForSecondsRealtime(1);
            Assert.AreEqual((Lesson.Protection, 2), (Guide.Shown.Value, View.TurnNumber));
            Assert.AreEqual(Loc.T("badge.protection", 50), BadgeText(), "the sign on the unit");
            Guide.NextButton.onClick.Invoke();
            Assert.IsFalse(MatchNarrative.IsTalking);

            yield return Until(() =>
            {
                if (Guide.Shown == Lesson.Guard) Guide.NextButton.onClick.Invoke();
                return Guide.Shown == Lesson.AttackUnit;
            }, "no attack", 40);
            _match.SelectAttacker(1);
            yield return null;
            Assert.IsTrue(Guide.Marker.gameObject.activeSelf);
            int target = View.Opponent.Board.First(u => u != null).Id;
            _match.Submit(m => m.AttackUnit(PlayerSide.One, View.Self.Board[1].Id, target));
            Assert.IsTrue(Guide.Course.IsDone(Lesson.Place));

            yield return Until(() =>
            {
                if (Guide.Shown == Lesson.Guard) Guide.NextButton.onClick.Invoke();
                return Guide.Shown == Lesson.Spell;
            }, "no spell", 40);
            _match.Hud.Hand.Toggle.onClick.Invoke();
            yield return null;
            StringAssert.Contains(Loc.T("tutorial.spell.card"), Guide.BodyText);
            var spell = TutorialCourse.SpellToCast(View);
            _match.Submit(m => m.CastSpell(PlayerSide.One, spell.Id, View.Opponent.Board.First(u => u != null).Id));
            yield return Shows(Lesson.Cooldown);
        }

        string BadgeText() => Object.FindObjectsByType<UnitBadge>(FindObjectsInactive.Exclude).Select(b => b.ProtectionText).FirstOrDefault(t => t.Length > 0);

        [UnityTest, Timeout(600000)]
        public IEnumerator SkippingEndsItForThisMatch()
        {
            TestProfile.UseSlot(Hatched(), Run(TutorialState.Due));
            yield return Continue();
            yield return SkipTalk();
            yield return Shows(Lesson.Goal);
            Guide.SkipButton.onClick.Invoke();
            Assert.IsFalse(Guide.Visible);
            _match.Submit(m => m.PlayUnit(PlayerSide.One, View.Hand[0].Id, 0));
            yield return Until(() => _match.CanAct && View.TurnNumber == 3, "the match goes on without a stop", 40);
            Assert.IsNull(Guide.Shown);
            yield return PlayToTheEnd(PlayerSide.One);
            Assert.AreEqual(1, Progress.ChaptersWon);
        }

        /// <summary>Plays on as if nobody was talking, with the bot. Nothing waits for longer than the guide may hold it.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator WhoeverIgnoresHimIsNeverStuck()
        {
            TestProfile.UseSlot(Hatched(), Run(TutorialState.Due));
            yield return Continue();
            yield return SkipTalk();
            Time.timeScale = 30;
            var bot = new SimpleBot(PlayerSide.One, new SeededRandom(8));
            float deadline = Time.realtimeSinceStartup + 240;
            while (!_match.Hud.ResultShown)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, $"stuck at {Guide.Shown}");
                if (Guide.IsTalking && DialogueBox.Get().IsOpen) DialogueBox.Get().SkipButton.onClick.Invoke();
                if (_match.CanAct) _match.Submit(bot.Act);
                yield return null;
            }
            Assert.IsNull(Guide.Shown);
        }

        /// <summary>Only the two buttons take the pointer, so nothing he says can be in the way of a card.</summary>
        [Test]
        public void OnlyHisButtonsTakeClicks()
        {
            var prefab = Resources.Load<TutorialGuide>("TutorialGuide");
            var catching = prefab.GetComponentsInChildren<Graphic>(true).Where(g => g.raycastTarget);
            Assert.IsTrue(catching.All(g => g.GetComponentInParent<Button>(true) != null), string.Join(", ", catching.Select(g => g.name)));
            Assert.Less(prefab.GetComponent<Canvas>().sortingOrder, 10, "below the pause menu");
        }
    }
}
