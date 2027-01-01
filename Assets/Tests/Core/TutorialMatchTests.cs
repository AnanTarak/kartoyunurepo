using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core.Events;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;

namespace PatatesJoe.Core.Tests
{
    /// <summary>The fixed match of the tutorial as it is in the project: its decks, how hard it is, and the order of the lessons.</summary>
    public sealed class TutorialMatchTests
    {
        const PlayerSide Me = PlayerSide.One, Rival = PlayerSide.Two;

        ProgressionRules _rules;
        TutorialRules _tutorial;
        CardCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            _rules = AssetDatabase.LoadAssetAtPath<ProgressionRules>("Assets/Cards/_Ilerleme.asset");
            _tutorial = _rules.Campaign.Tutorial;
            Assert.IsNotNull(_tutorial, "run the menu 'Mashed! > 21'");
        }

        /// <summary>As MatchController sets it up. Only the moves differ from one seed to the next.</summary>
        MatchStateMachine Begin()
        {
            var economy = _rules.Economy;
            var match = new MatchStateMachine(new MatchConfig(_tutorial.PlayerHp ?? economy.PlayerHp(1), boardSlots: 4,
                    playerHpTwo: _tutorial.RivalHp ?? _rules.Campaign.Chapters[0].rivalHp, deployProtection: economy.DeployProtection, shuffleDecks: false),
                _tutorial.PlayerDeck.ToPlayerDeck(economy, _ => 0), _tutorial.RivalDeck.ToPlayerDeck(economy, _ => 0), (ulong)_tutorial.Seed);
            match.Start(_tutorial.First);
            return match;
        }

        [Test]
        public void TheDecksHoldWhatTheTutorialTalksAbout()
        {
            Assert.IsTrue(_tutorial.IsReady);
            CollectionAssert.IsEmpty(_tutorial.Problems());
            var hand = _tutorial.PlayerDeck.Units.Take(4).ToArray();
            Assert.AreEqual("Canlı Kalkan", hand[0].DisplayName);
            Assert.AreEqual(PassiveType.GuardPlayer, hand[0].ToDefinition().Passive.Type);
            var pairs = hand.SelectMany(u => u.SynergyGroups.Where(g => g.Tiers[0].requiredUnits == 2)).GroupBy(g => g).Where(g => g.Count() > 1);
            Assert.IsNotEmpty(pairs, "a synergy in the opening hand");
            Assert.GreaterOrEqual(_tutorial.PlayerDeck.Units.Count(u => u.ToDefinition().Passive.Type != PassiveType.None), 3);
            Assert.GreaterOrEqual(_tutorial.PlayerDeck.Spells.Count, 2);
            Assert.IsTrue(_tutorial.PlayerDeck.Spells.Any(s => s.ToDefinition().Target == SpellTarget.EnemyUnit));
            Assert.IsEmpty(_tutorial.RivalDeck.Spells);
            Assert.IsTrue(_tutorial.RivalDeck.Units.All(u => u.Rarity == Rarity.Common));
            Assert.IsFalse(_tutorial.PlayerDeck.Units.Concat(_tutorial.RivalDeck.Units).Any(u => u.IsStoryCard));
        }

        [Test]
        public void TheFirstDrawsAreTheSameEveryTime()
        {
            for (int i = 0; i < 5; i++)
            {
                var view = Begin().GetView(Me);
                Assert.AreEqual(Me, view.ActiveSide);
                CollectionAssert.AreEqual(_tutorial.PlayerDeck.Units.Take(4).Select(u => u.Id), view.Hand.Take(4).Select(u => u.DefinitionId));
            }
        }

        /// <summary>
        /// The usual bot, and somebody who does worse: plays any card, attacks anything, and ends a third of the turns without
        /// doing a thing.
        /// </summary>
        [TestCase(0, 0.95)]
        [TestCase(0.33, 0.85)]
        public void AlsoABadPlayerWins(double idles, double atLeast)
        {
            const int matches = 300;
            int won = 0, turns = 0;
            for (int seed = 0; seed < matches; seed++)
            {
                var match = Begin();
                var random = new SeededRandom((ulong)seed + 500);
                var me = new SimpleBot(Me, new SeededRandom((ulong)seed));
                var rival = new SimpleBot(Rival, new SeededRandom((ulong)seed + 1000));
                for (int step = 0; step < 2000 && match.Winner == null; step++)
                {
                    if (match.ActiveSide == Rival)
                    {
                        if (_tutorial.RivalIdles(match.GetView(Rival), random)) match.EndTurn(Rival);
                        else rival.Act(match);
                    }
                    else if (random.NextDouble() < idles) match.EndTurn(Me);
                    else me.Act(match);
                }
                if (match.Winner == Me) won++;
                turns += match.State.TurnNumber;
            }
            TestContext.WriteLine($"Idles {idles:P0}: wins {won * 100 / matches} percent, {turns / (float)matches:0.0} turns each.");
            Assert.GreaterOrEqual(won / (double)matches, atLeast);
        }

        // ---- The order of the lessons, without a scene ----

        /// <summary>Follows every lesson as it comes; the ones to read are clicked away. All of them come up, in order, before the match ends.</summary>
        [Test]
        public void WhoeverFollowsHearsEverythingOnce()
        {
            var said = Follow(new TutorialCourse(), out var match, out _);
            TestContext.WriteLine(string.Join(", ", said) + $"; turn {match.State.TurnNumber}, winner {match.Winner}");
            CollectionAssert.AreEquivalent(TutorialCourse.All, said, "each of them, and none twice");
            Assert.AreEqual(new[] { Lesson.Goal, Lesson.Hand, Lesson.Place, Lesson.Protection }, said.Take(4).ToArray());
            Assert.AreEqual(Lesson.Farewell, said.Last());
        }

        List<Lesson> Follow(TutorialCourse course, out MatchStateMachine match, out int steps)
        {
            var said = new List<Lesson>();
            var game = match = Begin();
            course.Partner = Pair;
            match.Events.Subscribe(Me, e => course.Hear(e, game.GetView(Me)));
            var rival = new SimpleBot(Rival, new SeededRandom(3));
            for (steps = 0; steps < 400 && match.Winner == null && !course.IsOver; steps++)
            {
                var view = match.GetView(Me);
                bool mine = match.ActiveSide == Me;
                if (course.Next(view, mine) is Lesson lesson)
                {
                    // The pair of the synergy takes two turns when neither of them stands yet.
                    if (lesson != Lesson.Synergy || !said.Contains(lesson)) said.Add(lesson);
                    if (TutorialCourse.IsRead(lesson)) course.Finish(lesson);
                    else
                    {
                        Do(lesson, match, view);
                        Assert.IsTrue(lesson == Lesson.Synergy || course.IsDone(lesson), lesson + " was done and is still asked for");
                    }
                }
                else if (!mine) rival.Act(match);
                else if (match.PlayUnit(Me, view.Hand.Select(u => u.Id).FirstOrDefault(), view.Self.Board.ToList().IndexOf(null)) != CommandResult.Ok) match.EndTurn(Me);
            }
            return said;
        }

        void Do(Lesson lesson, MatchStateMachine match, MatchView view)
        {
            var ready = view.Self.Board.FirstOrDefault(u => u != null && u.CanAttack);
            int free = view.Self.Board.ToList().IndexOf(null);
            var result = lesson == Lesson.Place ? match.PlayUnit(Me, view.Hand.First(u => u.Passive == PassiveType.GuardPlayer).Id, free)
                : lesson == Lesson.AttackUnit ? match.AttackUnit(Me, ready.Id, view.Opponent.Board.First(u => u != null).Id)
                : lesson == Lesson.AttackPlayer ? match.AttackPlayer(Me, ready.Id)
                : lesson == Lesson.Spell ? match.CastSpell(Me, TutorialCourse.SpellToCast(view).Id, view.Opponent.Board.First(u => u != null).Id)
                : match.PlayUnit(Me, Pair(view).ToPlay.Id, free);
            Assert.AreEqual(CommandResult.Ok, result, lesson.ToString());
        }

        /// <summary>As the guide finds it.</summary>
        SynergyPair Pair(MatchView view) => TutorialGuide.FindPair(view, id => _rules.Collection.Unit(id));

        /// <summary>Somebody who does whatever comes to mind and reads nothing. The lessons never repeat and come to an end.</summary>
        [Test]
        public void AnyOrderOfPlayIsSurvived()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var course = new TutorialCourse { Partner = Pair };
                var match = Begin();
                match.Events.Subscribe(Me, e => course.Hear(e, match.GetView(Me)));
                var me = new SimpleBot(Me, new SeededRandom((ulong)seed));
                var rival = new SimpleBot(Rival, new SeededRandom((ulong)seed + 1000));
                int done = 0;
                for (int step = 0; step < 2000 && match.Winner == null; step++)
                {
                    bool mine = match.ActiveSide == Me;
                    var shown = course.Next(match.GetView(Me), mine);
                    if (mine) me.Act(match);
                    else rival.Act(match);
                    if (shown is Lesson lesson) course.PlayedOn(lesson);
                    Assert.GreaterOrEqual(course.DoneCount, done);
                    done = course.DoneCount;
                }
                Assert.IsNull(course.Next(match.GetView(Me), true), "nothing to teach after the end");
                Assert.IsTrue(course.IsDone(Lesson.Goal) && course.IsDone(Lesson.Place));
            }
        }

        [Test]
        public void SkippingEndsAllOfIt()
        {
            var course = new TutorialCourse { Partner = Pair };
            course.FinishAll();
            Assert.IsTrue(course.IsOver);
            Assert.IsNull(course.Next(Begin().GetView(Me), true));
        }
    }
}
