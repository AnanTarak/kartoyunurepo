using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core.Tests
{
    /// <summary>The astronaut's shield for everyone, and the futuristic group whose shield is there at once.</summary>
    public sealed class TeamShieldTests : MatchTestBase
    {
        static readonly PassiveSpec Astronaut = new PassiveSpec(PassiveType.ShieldAlliesOnTurnStart, allyShield: 25);

        static readonly SynergyGroup Future = new SynergyGroup("future", true,
            new SynergyTier(2, new SynergyEffect(SynergyEffectType.ShieldOnTurnStart, 40)),
            new SynergyTier(3, new SynergyEffect(SynergyEffectType.ShieldOnTurnStart, 60)));
        static readonly SynergyGroup Slow = new SynergyGroup("slow", new SynergyTier(2, new SynergyEffect(SynergyEffectType.ShieldOnTurnStart, 40)));

        static UnitDefinition Member(string id, SynergyGroup group, PassiveSpec passive = null) => Unit(id, 100, 10, passive, group);

        // ---- Astronaut ----

        [Test]
        public void EveryOwnTurnStartAddsAShieldToTheWholeSide()
        {
            var astronaut = Place(One, 0, 100, 10, Astronaut);
            var ally = Place(One, 3, 100);
            var enemy = Place(Two, 0, 100);
            EndTurns(1);
            Assert.AreEqual((0, 0, 0), (astronaut.Shield, ally.Shield, enemy.Shield), "not at the rival's turn start");
            EndTurns(1);
            Assert.AreEqual((25, 25, 0), (astronaut.Shield, ally.Shield, enemy.Shield));
            EndTurns(20);
            Assert.AreEqual((275, 275, 0), (astronaut.Shield, ally.Shield, enemy.Shield), "without a maximum");
            var last = EventsOf<UnitShielded>().Last();
            Assert.AreEqual((ally.Id, 25, 275), (last.UnitId, last.Added, last.Shield));
        }

        [Test]
        public void TwoAstronautsAddTwice()
        {
            var a = Place(One, 0, 100, 10, Astronaut);
            var b = Place(One, 1, 100, 10, new PassiveSpec(PassiveType.ShieldAlliesOnTurnStart, allyShield: 30));
            var ally = Place(One, 2, 100);
            EndTurns(2);
            Assert.AreEqual((55, 55, 55), (a.Shield, b.Shield, ally.Shield));
        }

        [Test]
        public void ItComesAfterTheSynergyHasToppedUp()
        {
            var a = Place(One, 0, Member("a", Slow, Astronaut));
            var b = Place(One, 1, Member("b", Slow));
            EndTurns(2);
            Assert.AreEqual((65, 65), (a.Shield, b.Shield));
            EndTurns(2);
            Assert.AreEqual((90, 90), (a.Shield, b.Shield), "the synergy has nothing to top up any more");
            a.Shield = 0;
            EndTurns(2);
            Assert.AreEqual((65, 115), (a.Shield, b.Shield));
        }

        [Test]
        public void ItAlreadyTakesThisTurnsBurn()
        {
            Place(One, 0, 100, 10, Astronaut);
            var burning = Place(One, 1, 10);
            burning.ApplyBurn(30, 1);
            EndTurns(2);
            Assert.AreEqual((5, 0), (burning.Hp, burning.Shield));
        }

        [Test]
        public void AStolenOneWorksForItsNewSide()
        {
            var charmer = Place(One, 0, 100, 500, new PassiveSpec(PassiveType.MindControlOnKill));
            var astronaut = Place(Two, 0, 100, 10, Astronaut);
            var former = Place(Two, 1, 100);
            Ok(Match.AttackUnit(One, charmer.Id, astronaut.Id));
            EndTurns(1);
            Assert.AreEqual((0, 0, 0), (charmer.Shield, astronaut.Shield, former.Shield));
            EndTurns(1);
            Assert.AreEqual((25, 25, 0), (charmer.Shield, astronaut.Shield, former.Shield));
        }

        [Test]
        public void ADeadOneGivesNothing()
        {
            var astronaut = Place(One, 0, 100, 10, Astronaut);
            var ally = Place(One, 1, 100);
            EndTurns(1);
            Ok(Match.AttackUnit(Two, Place(Two, 0, 5, 500).Id, astronaut.Id));
            EndTurns(1);
            Assert.AreEqual(0, ally.Shield);
        }

        // ---- Futuristic ----

        [Test]
        public void TheUnitThatCompletesItBringsTheShield()
        {
            var a = Place(One, 0, Member("a", Future));
            var stranger = Place(One, 1, 100);
            var b = GiveToHand(One, Member("b", Future));
            Ok(Match.PlayUnit(One, b.Id, 2));
            Assert.AreEqual((40, 40, 0), (a.Shield, b.Shield, stranger.Shield));

            var history = Match.Events.History.ToList();
            int summoned = history.FindIndex(e => e is UnitSummoned);
            CollectionAssert.AreEqual(new[] { typeof(UnitSummoned), typeof(SynergyChanged), typeof(UnitShielded), typeof(UnitShielded), typeof(TurnEnded) },
                history.Skip(summoned).Take(5).Select(e => e.GetType()));

            a.Shield = 10;
            EndTurns(1);
            Assert.AreEqual((40, 40), (a.Shield, b.Shield), "the next turn start tops up as before");
        }

        [Test]
        public void ItOnlyTopsUp()
        {
            var a = Place(One, 0, Member("a", Future));
            var b = Place(One, 1, Member("b", Slow));
            a.Shield = 90;
            var c = GiveToHand(One, Member("c", Future));
            Ok(Match.PlayUnit(One, c.Id, 2));
            Assert.AreEqual((90, 0, 40), (a.Shield, b.Shield, c.Shield));
            Assert.AreEqual(1, EventsOf<UnitShielded>().Count, "no event for a unit that has more");

            a.Shield = 50;
            EndTurns(1);
            var d = GiveToHand(One, Member("d", Future));
            Ok(Match.PlayUnit(One, d.Id, 3));
            Assert.AreEqual((60, 60, 60), (a.Shield, c.Shield, d.Shield), "a higher tier tops up to its own amount");
        }

        [Test]
        public void OtherGroupsWaitForTheTurnStart()
        {
            var a = Place(One, 0, Member("a", Slow));
            var b = GiveToHand(One, Member("b", Slow));
            Ok(Match.PlayUnit(One, b.Id, 1));
            Assert.AreEqual((0, 0), (a.Shield, b.Shield));
            EndTurns(1);
            Assert.AreEqual((40, 40), (a.Shield, b.Shield));
        }

        [Test]
        public void LosingATierGivesNothing()
        {
            var a = Place(One, 0, Member("a", Future));
            var b = Place(One, 1, Member("b", Future));
            var c = Place(One, 2, Member("c", Future));
            EndTurns(2);
            a.Shield = b.Shield = 0;
            c.Shield = 0;
            EndTurns(1);
            Ok(Match.AttackUnit(Two, Place(Two, 0, 5, 500).Id, c.Id));
            Assert.AreEqual((0, 0), (a.Shield, b.Shield));
        }

        [Test]
        public void ARevivalThatCompletesItCounts()
        {
            var wizard = Place(Two, 0, Member("wizard", Future, new PassiveSpec(PassiveType.ReviveLightningChance, reviveChance: 0.5)));
            var friend = Place(Two, 1, Member("friend", Future));
            Ok(Match.AttackUnit(One, Place(One, 0, attack: 500).Id, wizard.Id));
            friend.Shield = 0;
            Random.Roll = 0;
            int before = Match.Events.History.Count;
            EndTurns(1);
            Assert.AreEqual((40, 40), (wizard.Shield, friend.Shield), "topped up at once and once only");
            var events = Match.Events.History.Skip(before).ToList();
            int changed = events.FindIndex(e => e is SynergyChanged);
            Assert.Less(events.FindIndex(e => e is UnitRevived), changed);
            CollectionAssert.AreEqual(new[] { typeof(UnitShielded), typeof(UnitShielded) }, events.Skip(changed + 1).Take(2).Select(e => e.GetType()));
            Assert.AreEqual(2, events.Count(e => e is UnitShielded));
        }

        [Test]
        public void MindControlCompletesItForTheThief()
        {
            var charmer = Place(One, 0, Unit("charmer", 100, 500, new PassiveSpec(PassiveType.MindControlOnKill), Future));
            var victim = Place(Two, 0, Member("victim", Future));
            var left = Place(Two, 1, Member("left", Future));
            EndTurns(2); // Two has its tier and One has not.
            charmer.Shield = victim.Shield = 0;
            left.Shield = 0;
            Ok(Match.AttackUnit(One, charmer.Id, victim.Id));
            Assert.AreEqual((40, 40, 0), (charmer.Shield, victim.Shield, left.Shield));
        }

        [Test]
        public void TheRivalGetsItToo()
        {
            var a = Place(Two, 0, Member("a", Future));
            var b = GiveToHand(Two, Member("b", Future));
            EndTurns(1);
            Ok(Match.PlayUnit(Two, b.Id, 1));
            Assert.AreEqual((40, 40), (a.Shield, b.Shield));
        }

        [Test]
        public void AnAstronautThatCompletesItAddsItsOwnOnTopNextTurn()
        {
            var cyborg = Place(One, 0, Member("cyborg", Future));
            var astronaut = GiveToHand(One, Member("astronaut", Future, Astronaut));
            Ok(Match.PlayUnit(One, astronaut.Id, 1));
            Assert.AreEqual((40, 40), (cyborg.Shield, astronaut.Shield));
            EndTurns(1);
            Assert.AreEqual((65, 65), (cyborg.Shield, astronaut.Shield));
        }
    }
}
