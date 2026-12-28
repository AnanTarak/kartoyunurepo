using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core.Tests
{
    /// <summary>The werewolf's full moon, and the auras behind it.</summary>
    public sealed class WorldStateTests : MatchTestBase
    {
        static readonly SynergyGroup Beasts = new SynergyGroup("beasts");
        static readonly PassiveSpec Moon = new PassiveSpec(PassiveType.FullMoon, moonGroup: "beasts");
        static readonly PassiveSpec Charm = new PassiveSpec(PassiveType.MindControlOnKill);

        static UnitDefinition Wolf => Unit("wolf", 100, 20, Moon, Beasts);
        static UnitDefinition Beast(string id = "beast", int hp = 50) => Unit(id, hp, 11, null, Beasts);

        static (int, int, int) Stats(UnitCard unit) => (unit.Attack, unit.Hp, unit.MaxHp);
        WorldStateKind World => Match.GetView(One).World;

        UnitView View(UnitCard unit) => Match.GetView(One).Self.Board.Concat(Match.GetView(One).Opponent.Board).Single(u => u?.Id == unit.Id);

        /// <summary>What a counter card would do. There is none yet.</summary>
        void Dispel()
        {
            Match.Context.Queue.Enqueue(new DispelWorldStateAction(WorldStateKind.FullMoon));
            Match.Context.Queue.Run(Match.Context);
        }

        // ---- Rising ----

        [Test]
        public void TheMoonRisesAtTheSecondOwnTurnStart()
        {
            var card = GiveToHand(One, Wolf);
            Ok(Match.PlayUnit(One, card.Id, 0));
            Assert.AreEqual((2, false), (View(card).TurnsUntilMoon, View(card).MoonLit));
            EndTurns(1);
            Assert.AreEqual(1, View(card).TurnsUntilMoon);
            EndTurns(1);
            Assert.AreEqual(1, View(card).TurnsUntilMoon, "the rival's turns do not count");
            Assert.AreEqual(WorldStateKind.None, World);

            WorldStateKind seen = default;
            Match.Events.Subscribe(One, e => { if (e is WorldStateChanged) seen = World; });
            EndTurns(1);
            Assert.AreEqual(WorldStateKind.FullMoon, World);
            Assert.AreEqual(WorldStateKind.FullMoon, seen, "the view that goes with the event is already right");
            Assert.AreEqual((40, 200, 200), Stats(card));
            Assert.AreEqual((20, 100, 0, true, 2.0), (View(card).BaseAttack, View(card).BaseMaxHp, View(card).TurnsUntilMoon, View(card).MoonLit, View(card).Aura));

            var e1 = EventsOf<WorldStateChanged>().Single();
            Assert.AreEqual((true, card.Id, One, WorldStateEnd.None, WorldStateKind.FullMoon), (e1.Began, e1.SourceId, e1.Side, e1.End, e1.Remaining));
            EndTurns(4);
            Assert.AreEqual(1, EventsOf<WorldStateChanged>().Count, "it rises once");
            Assert.AreEqual((40, 200, 200), Stats(card));
        }

        [Test]
        public void AWolfThatBurnsToDeathInThatTurnBringsNoMoon()
        {
            var wolf = Place(One, 0, Wolf);
            EndTurns(2);
            wolf.Hp = 5;
            wolf.ApplyBurn(5, 1);
            EndTurns(2);
            Assert.Contains(wolf, Match.State[One].Graveyard);
            Assert.IsEmpty(EventsOf<WorldStateChanged>());
        }

        [Test]
        public void OnlyTheGroupOnTheWolfsSideProfits()
        {
            var wolf = Place(One, 0, Wolf);
            var ally = Place(One, 1, Beast());
            var stranger = Place(One, 2, Unit("stranger", 50, 11));
            var enemy = Place(Two, 0, Beast());
            EndTurns(4);
            Assert.AreEqual((40, 200, 200), Stats(wolf));
            Assert.AreEqual((16, 75, 75), Stats(ally), "11 x 1.5 rounded down");
            Assert.AreEqual((11, 50, 50), Stats(stranger));
            Assert.AreEqual((11, 50, 50), Stats(enemy));
        }

        [Test]
        public void AnAllyPlayedUnderTheMoonGetsItAtOnce()
        {
            Place(One, 0, Wolf);
            EndTurns(4);
            var late = GiveToHand(One, Beast());
            Ok(Match.PlayUnit(One, late.Id, 1));
            Assert.AreEqual((16, 75, 75), Stats(late));
        }

        [Test]
        public void BuffsAndSynergiesAreAddedAndNotMultiplied()
        {
            var pack = new SynergyGroup("beasts", new SynergyTier(2, new SynergyEffect(SynergyEffectType.BonusAttackPercent, 50),
                new SynergyEffect(SynergyEffectType.BonusAttack, 3), new SynergyEffect(SynergyEffectType.BonusMaxHp, 10)));
            var wolf = Place(One, 0, Unit("wolf", 100, 20, Moon, pack));
            var ally = Place(One, 1, Unit("ally", 50, 11, null, pack));
            wolf.BonusAttack = 7;
            EndTurns(4);
            Assert.AreEqual(20 * 2 + 7 + 10 + 3, wolf.Attack);
            Assert.AreEqual((210, 210), (wolf.Hp, wolf.MaxHp));
            Assert.AreEqual(16 + 5 + 3, ally.Attack);
            Assert.AreEqual(85, ally.MaxHp);
        }

        // ---- HP ----

        [Test]
        public void TheEndOnlyCutsHpDownToTheMaximum()
        {
            var wolf = Place(One, 0, Wolf);
            var low = Place(One, 1, Beast());
            var high = Place(One, 2, Beast("other"));
            EndTurns(4);
            low.Hp = 3;
            high.Hp = 60;
            wolf.Hp = 1;
            Dispel();
            Assert.AreEqual((20, 1, 100), Stats(wolf));
            Assert.AreEqual((11, 3, 50), Stats(low), "nobody dies of it");
            Assert.AreEqual((11, 50, 50), Stats(high));
            Assert.IsEmpty(EventsOf<UnitDied>());
        }

        [Test]
        public void AMoonThatComesAndGoesHealsNobody()
        {
            var wolf = Place(One, 0, Wolf);
            var ally = Place(One, 1, Beast());
            EndTurns(4); // 200 and 75.
            wolf.Hp = 60;
            ally.Hp = 30;
            for (int i = 0; i < 3; i++)
            {
                Dispel();
                Assert.AreEqual((60, 30), (wolf.Hp, ally.Hp));
                EndTurns(4);
                Assert.AreEqual(WorldStateKind.FullMoon, World);
                Assert.AreEqual((60, 200, 30, 75), (wolf.Hp, wolf.MaxHp, ally.Hp, ally.MaxHp));
            }
        }

        // ---- Ending ----

        [Test]
        public void TheMoonSetsWithItsWolfWhichStartsOverAfterwards()
        {
            var wolf = Place(One, 0, Wolf);
            var ally = Place(One, 1, Beast());
            EndTurns(5);
            Ok(Match.AttackUnit(Two, Place(Two, 0, attack: 500).Id, wolf.Id));

            Assert.AreEqual(WorldStateKind.None, World);
            Assert.AreEqual((11, 50, 50), Stats(ally));
            Assert.AreEqual((20, 100, 100), Stats(wolf), "in the graveyard as printed");
            var end = EventsOf<WorldStateChanged>().Last();
            Assert.AreEqual((false, wolf.Id, One, WorldStateEnd.SourceLost, WorldStateKind.None), (end.Began, end.SourceId, end.Side, end.End, end.Remaining));

            Match.State[One].Graveyard.Remove(wolf);
            Match.State[One].Hand.Add(wolf);
            EndTurns(1);
            Ok(Match.PlayUnit(One, wolf.Id, 0));
            Assert.AreEqual(2, View(wolf).TurnsUntilMoon);
            EndTurns(3);
            Assert.AreEqual(WorldStateKind.FullMoon, World);
        }

        [Test]
        public void ABoardWipeEndsItToo()
        {
            Place(One, 0, Wolf);
            EndTurns(5);
            var fryer = GiveToHand(Two, Unit("fryer", passive: new PassiveSpec(PassiveType.BoardWipeSelfDamage, selfDamage: 1)));
            Ok(Match.PlayUnit(Two, fryer.Id, 0));
            Assert.AreEqual(WorldStateKind.None, World);
        }

        [Test]
        public void DispelClearsItAndTheWolfCountsAnew()
        {
            var wolf = Place(One, 0, Wolf);
            EndTurns(4);
            Dispel();
            Assert.AreEqual((WorldStateKind.None, 2, false), (World, View(wolf).TurnsUntilMoon, View(wolf).MoonLit));
            Assert.AreEqual((20, 100, 100), Stats(wolf));
            Assert.AreEqual(WorldStateEnd.Dispelled, EventsOf<WorldStateChanged>().Last().End);
            EndTurns(2);
            Assert.AreEqual(WorldStateKind.None, World);
            EndTurns(2);
            Assert.AreEqual((40, 200, 200), Stats(wolf));
        }

        [Test]
        public void DispellingNothingChangesNothing()
        {
            var wolf = Place(One, 0, Wolf);
            EndTurns(2);
            Dispel();
            Assert.IsEmpty(EventsOf<WorldStateChanged>());
            Assert.AreEqual(1, View(wolf).TurnsUntilMoon, "a wolf that has not howled yet goes on counting");
        }

        [Test]
        public void AStolenWolfTakesNoMoonAlongAndCountsAnew()
        {
            var wolf = Place(One, 0, Wolf);
            var left = Place(One, 1, Beast());
            var theirs = Place(Two, 1, Beast());
            EndTurns(5);
            Assert.AreEqual((40, 200, 200), Stats(wolf));
            Ok(Match.AttackUnit(Two, Place(Two, 0, Unit("charmer", 50, 500, Charm)).Id, wolf.Id));

            Assert.AreEqual(Two, wolf.Controller);
            Assert.AreEqual((20, 100, 100), Stats(wolf));
            Assert.AreEqual(WorldStateKind.None, World);
            Assert.AreEqual((11, 50, 50), Stats(left));
            EndTurns(2);
            Assert.AreEqual(1, View(wolf).TurnsUntilMoon);
            EndTurns(2);
            Assert.AreEqual((WorldStateKind.FullMoon, Two), (World, EventsOf<WorldStateChanged>().Last().Side));
            Assert.AreEqual((16, 75, 75), Stats(theirs));
            Assert.AreEqual((11, 50, 50), Stats(left));
        }

        // ---- More than one ----

        [Test]
        public void BothSidesHaveTheirOwnAuraAndTheNightEndsWithTheLast()
        {
            var mine = Place(One, 0, Wolf);
            var ally = Place(One, 1, Beast());
            var theirs = Place(Two, 0, Wolf);
            var enemy = Place(Two, 1, Beast());
            EndTurns(4);
            Assert.AreEqual(2, EventsOf<WorldStateChanged>().Count(e => e.Began));
            Assert.AreEqual(((40, 200, 200), (40, 200, 200)), (Stats(mine), Stats(theirs)), "never four times");
            Assert.AreEqual((16, 75, 75), Stats(ally));

            Ok(Match.AttackUnit(One, Place(One, 2, attack: 500).Id, theirs.Id));
            Assert.AreEqual(WorldStateKind.FullMoon, World);
            Assert.AreEqual(WorldStateKind.FullMoon, EventsOf<WorldStateChanged>().Last().Remaining);
            Assert.AreEqual((11, 50, 50), Stats(enemy));
            Assert.AreEqual((16, 75, 75), Stats(ally));

            EndTurns(1);
            Ok(Match.AttackUnit(Two, Place(Two, 2, attack: 500).Id, mine.Id));
            Assert.AreEqual((WorldStateKind.None, WorldStateKind.None), (World, EventsOf<WorldStateChanged>().Last().Remaining));
            Assert.AreEqual((11, 50, 50), Stats(ally));
        }

        [Test]
        public void TwoWolvesOfOneSideDoNotMultiplyEachOther()
        {
            var first = Place(One, 0, Wolf);
            EndTurns(2);
            var second = Place(One, 1, Wolf);
            var ally = Place(One, 2, Beast());
            EndTurns(2);
            Assert.AreEqual((30, 150, 150), Stats(second), "an ally of the first until its own moon rises");
            EndTurns(2);
            Assert.AreEqual(((40, 200, 200), (40, 200, 200), (16, 75, 75)), (Stats(first), Stats(second), Stats(ally)));

            EndTurns(1);
            Ok(Match.AttackUnit(Two, Place(Two, 0, attack: 500).Id, first.Id));
            Assert.AreEqual((WorldStateKind.FullMoon, (16, 75, 75)), (World, Stats(ally)), "the second moon still shines");
        }

        [Test]
        public void DispelClearsBothSidesAndTellsWhatRemainsEachTime()
        {
            Place(One, 0, Wolf);
            Place(Two, 0, Wolf);
            EndTurns(4);
            Dispel();
            CollectionAssert.AreEqual(new[] { WorldStateKind.FullMoon, WorldStateKind.None },
                EventsOf<WorldStateChanged>().Where(e => !e.Began).Select(e => e.Remaining));
        }

        [Test]
        public void AWolfWithoutAGroupOnlyHelpsItself()
        {
            var wolf = Place(One, 0, 10, 10, new PassiveSpec(PassiveType.FullMoon));
            var ally = Place(One, 1, Beast());
            EndTurns(4);
            Assert.AreEqual(((20, 20, 20), (11, 50, 50)), (Stats(wolf), Stats(ally)));
        }
    }
}
