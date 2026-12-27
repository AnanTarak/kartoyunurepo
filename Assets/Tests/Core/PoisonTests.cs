using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core.Tests
{
    public sealed class PoisonTests : MatchTestBase
    {
        static SpellDefinition Poison(int amount = 30, int perTurn = 20, int turns = 2) =>
            SpellDefinition.Spell("zehir_sisesi", Rarity.Rare, 2, SpellEffect.PoisonArea, amount, perTurn, turns);

        UnitCard[] PlaceRow(int count) => Enumerable.Range(0, count).Select(i => Place(Two, i, hp: 200)).ToArray();

        [Test]
        public void HitsTheTargetAndBothNeighboursEqually()
        {
            StartMatch(spellsOne: new[] { Poison() });
            var row = PlaceRow(5);
            Cast(row[2]);

            CollectionAssert.AreEqual(new[] { 200, 170, 170, 170, 200 }, row.Select(u => u.Hp));
            CollectionAssert.AreEqual(new[] { 0, 2, 2, 2, 0 }, row.Select(u => u.PoisonTurns));
            Assert.IsTrue(EventsOf<UnitDamaged>().All(e => e.Kind == DamageKind.Poison && e.Amount == 30));
            Assert.AreEqual(3, EventsOf<UnitPoisoned>().Count(e => e.DamagePerTurn == 20 && e.TurnsLeft == 2));
            Assert.AreEqual(One, Match.ActiveSide, "casting it does not end the turn");
        }

        [Test]
        public void HitsOnlyOccupiedNeighboursAtTheEdge()
        {
            StartMatch(spellsOne: new[] { Poison() });
            var edge = Place(Two, 0, hp: 200);
            var afterAGap = Place(Two, 2, hp: 200);
            Cast(edge);
            Assert.AreEqual((170, 200), (edge.Hp, afterAGap.Hp));
        }

        [Test]
        public void LastsExactlyTwoRounds()
        {
            StartMatch(spellsOne: new[] { Poison() });
            var row = PlaceRow(3);
            Cast(row[1]);
            var hp = new int[4];
            var turns = new int[4];
            for (int i = 0; i < 4; i++)
            {
                EndTurns(i == 0 ? 1 : 2); // Every turn start of its owner.
                Assert.AreEqual(Two, Match.ActiveSide);
                hp[i] = row[0].Hp;
                turns[i] = Match.GetView(Two).Self.Board[0].PoisonTurns;
            }
            CollectionAssert.AreEqual(new[] { 150, 130, 130, 130 }, hp);
            CollectionAssert.AreEqual(new[] { 1, 0, 0, 0 }, turns);
            Assert.AreEqual(0, row[0].PoisonDamage);
            CollectionAssert.AreEqual(new[] { 130, 130, 130 }, row.Select(u => u.Hp), "the same for all three");
        }

        [Test]
        public void TheCastersOwnTurnsDoNotTick()
        {
            StartMatch(spellsOne: new[] { Poison() });
            var target = Place(Two, 0, hp: 200);
            Cast(target);
            EndTurns(1);
            Assert.AreEqual(150, target.Hp);
            EndTurns(1);
            Assert.AreEqual(150, target.Hp);
        }

        [Test]
        public void ZeroLandingDamageStillPoisons()
        {
            StartMatch(spellsOne: new[] { Poison(amount: 0) });
            var target = Place(Two, 0, hp: 200);
            Cast(target);
            Assert.AreEqual((200, 2), (target.Hp, target.PoisonTurns));
            Assert.IsEmpty(EventsOf<UnitDamaged>());
            EndTurns(1);
            Assert.AreEqual(180, target.Hp);
        }

        [Test]
        public void SnipersNeverReactToIt()
        {
            StartMatch(spellsOne: new[] { Poison() });
            Random.Roll = 0; // Any roll would hit.
            var target = Place(Two, 0, hp: 200);
            Place(Two, 4, passive: new PassiveSpec(PassiveType.InterceptProjectile, interceptChance: 1));
            Cast(target);
            Assert.AreEqual(170, target.Hp);
            Assert.IsEmpty(EventsOf<ProjectileIntercepted>());
            Assert.IsEmpty(EventsOf<InterceptMissed>());
        }

        [Test]
        public void NeedsAnEnemyTarget()
        {
            StartMatch(spellsOne: new[] { Poison() });
            var ally = Place(One, 0);
            int spell = Match.GetView(One).SpellHand[0].Id;
            Assert.AreEqual(CommandResult.InvalidTarget, Match.CastSpell(One, spell, ally.Id));
            Assert.AreEqual(CommandResult.InvalidTarget, Match.CastSpell(One, spell));
            Assert.IsTrue(Match.GetView(One).SpellHand[0].HasSplash, "the preview marks the neighbours");
        }

        [Test]
        public void StrongerDamageAndLongerDurationWin()
        {
            StartMatch(spellsOne: new[] { Poison(0, 20, 1), Poison(0, 10, 3) });
            var target = Place(Two, 0, hp: 200);
            Cast(target);
            Cast(target);
            Assert.AreEqual((20, 3), (target.PoisonDamage, target.PoisonTurns));
        }

        [Test]
        public void KillsAtLandingInHitOrderAndPoisonsOnlySurvivors()
        {
            StartMatch(spellsOne: new[] { Poison() });
            var left = Place(Two, 0, hp: 10);
            var target = Place(Two, 1, hp: 10);
            var right = Place(Two, 2, hp: 200);
            Cast(target);
            CollectionAssert.AreEqual(new[] { target.Id, left.Id }, EventsOf<UnitDied>().Select(e => e.UnitId));
            Assert.IsTrue(EventsOf<UnitDied>().All(e => e.Kind == DamageKind.Poison));
            Assert.AreEqual(right.Id, EventsOf<UnitPoisoned>().Single().UnitId);
            Assert.AreEqual(0, target.PoisonTurns);
        }

        [Test]
        public void UnitThatDiesFromPoisonStillWaitsItsFullTime()
        {
            var victim = Place(Two, 0, hp: 1);
            victim.ApplyPoison(1, 2);
            EndTurns(1);
            Assert.Contains(victim, Match.State[Two].Graveyard);
            Assert.AreEqual(2, victim.WaitTurns);
            Assert.AreEqual(0, victim.PoisonTurns);
            EndTurns(2);
            Assert.Contains(victim, Match.State[Two].Graveyard);
            EndTurns(2);
            Assert.IsEmpty(Match.State[Two].Graveyard);
        }

        [Test]
        public void BurnThenPoisonHitSeparatelyThroughTheShield()
        {
            var unit = Place(Two, 0, hp: 100);
            unit.Shield = 25;
            unit.ApplyBurn(20, 2);
            unit.ApplyPoison(15, 2);
            EndTurns(1);

            var hits = EventsOf<UnitDamaged>();
            CollectionAssert.AreEqual(new[] { DamageKind.Burn, DamageKind.Poison }, hits.Select(h => h.Kind));
            CollectionAssert.AreEqual(new[] { 20, 5 }, hits.Select(h => h.Absorbed));
            CollectionAssert.AreEqual(new[] { 5, 0 }, hits.Select(h => h.ShieldLeft));
            CollectionAssert.AreEqual(new[] { 100, 90 }, hits.Select(h => h.HpLeft));

            EndTurns(2);
            Assert.AreEqual((55, 0, 0), (unit.Hp, unit.BurnTurns, unit.PoisonTurns));
        }

        [Test]
        public void ABurnDeathAndItsChainAreOverBeforeThePoisonActs()
        {
            var bomb = Place(Two, 0, hp: 5, passive: Bomb(30));
            var neighbour = Place(Two, 1, hp: 100);
            bomb.ApplyBurn(5, 1);
            bomb.ApplyPoison(5, 2);
            neighbour.ApplyPoison(10, 2);
            EndTurns(1);
            CollectionAssert.AreEqual(new[] { DamageKind.Burn, DamageKind.Explosion, DamageKind.Poison },
                EventsOf<UnitDamaged>().Select(e => e.Kind), "the dead bomb is not poisoned again");
            Assert.AreEqual(60, neighbour.Hp);
        }

        [Test]
        public void BotAimsAtTheUnitWithMostNeighbours()
        {
            StartMatch(spellsOne: new[] { Poison() });
            Place(Two, 0, hp: 50);
            var middle = Place(Two, 3, hp: 200);
            Place(Two, 2, hp: 200);
            Place(Two, 4, hp: 200);
            Ok(new SimpleBot(One, Random).Act(Match));
            Assert.AreEqual(middle.Id, EventsOf<SpellCast>().Single().TargetId);
        }
    }
}
