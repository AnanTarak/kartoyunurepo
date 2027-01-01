using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core.Tests
{
    public sealed class ShieldTests : MatchTestBase
    {
        static SpellDefinition Shield(int amount) =>
            SpellDefinition.Spell("koruma_kalkani", Rarity.Rare, 2, SpellEffect.ShieldUnit, amount);

        [TestCase(200)]
        [TestCase(50)]
        public void ShieldComesOnTopWhateverTheHp(int hp)
        {
            StartMatch(spellsOne: new[] { Shield(100) });
            var unit = Place(One, 0, hp: 200);
            unit.Hp = hp;
            Cast(unit);

            var view = Match.GetView(One).Self.Board[0];
            Assert.AreEqual(hp, view.Hp, "a shield does not heal");
            Assert.AreEqual(200, view.MaxHp);
            Assert.AreEqual(100, view.Shield);
            Assert.AreEqual(100, Match.GetView(Two).Opponent.Board[0].Shield, "the opponent sees it too");
            var shielded = EventsOf<UnitShielded>().Single();
            Assert.AreEqual((unit.Id, 100, 100), (shielded.UnitId, shielded.Added, shielded.Shield));
        }

        [Test]
        public void ShieldsAddUpAndNeedAFriendlyTarget()
        {
            StartMatch(spellsOne: new[] { Shield(60), Shield(60) });
            var unit = Place(One, 0);
            var enemy = Place(Two, 0);
            Assert.AreEqual(CommandResult.InvalidTarget, Match.CastSpell(One, Match.GetView(One).SpellHand[0].Id, enemy.Id));
            Cast(unit);
            Cast(unit);
            Assert.AreEqual(120, unit.Shield);
            Assert.AreEqual(120, EventsOf<UnitShielded>().Last().Shield);
        }

        [Test]
        public void DamageTakesTheShieldFirstThenHp()
        {
            var attacker = Place(One, 0, attack: 30);
            var second = Place(One, 1, attack: 30);
            var target = Place(Two, 0, hp: 100);
            target.Shield = 40;

            Ok(Match.AttackUnit(One, attacker.Id, target.Id));
            Assert.AreEqual((100, 10), (target.Hp, target.Shield));
            Ok(Match.AttackUnit(One, second.Id, target.Id));
            Assert.AreEqual((80, 0), (target.Hp, target.Shield));

            var hits = EventsOf<UnitDamaged>();
            Assert.AreEqual((30, 30, 10, 100), (hits[0].Amount, hits[0].Absorbed, hits[0].ShieldLeft, hits[0].HpLeft));
            Assert.AreEqual((30, 10, 0, 80), (hits[1].Amount, hits[1].Absorbed, hits[1].ShieldLeft, hits[1].HpLeft));
        }

        [Test]
        public void ShieldTakesSplashBurnAndExplosionToo()
        {
            StartMatch(spellsOne: new[]
            {
                SpellDefinition.Projectile("alev_topu", Rarity.Rare, 2, 30, splashDamage: 20, burnDamage: 10, burnTurns: 1)
            });
            var bomb = Place(Two, 0, hp: 25, passive: Bomb(15));
            var neighbour = Place(Two, 1, hp: 100);
            neighbour.Shield = 40;
            Cast(bomb); // Splash 20, then the bomb goes off for 15.
            Assert.AreEqual((100, 5), (neighbour.Hp, neighbour.Shield));

            EndTurns(1); // Burn 10.
            Assert.AreEqual((95, 0), (neighbour.Hp, neighbour.Shield));
            CollectionAssert.AreEqual(new[] { 20, 15, 5 },
                EventsOf<UnitDamaged>().Where(e => e.UnitId == neighbour.Id).Select(e => e.Absorbed));
        }

        [Test]
        public void ShieldHoldsAKillingBlowButNotTheBoardWipe()
        {
            var attacker = Place(One, 0, attack: 100);
            var target = Place(Two, 0, hp: 10);
            target.Shield = 95;
            Ok(Match.AttackUnit(One, attacker.Id, target.Id));
            Assert.AreEqual(5, target.Hp);

            target.Shield = 1000;
            var fryer = GiveToHand(One, Unit("fritoz", passive: new PassiveSpec(PassiveType.BoardWipeSelfDamage, selfDamage: 1)));
            Ok(Match.PlayUnit(One, fryer.Id, 1));
            Assert.Contains(target, Match.State[Two].Graveyard);
            Assert.AreEqual(0, target.Shield, "a dead card carries nothing over");
        }

        [Test]
        public void MindControlTakesTheShieldAndThePoisonAway()
        {
            var charmer = Place(One, 0, attack: 50, passive: new PassiveSpec(PassiveType.MindControlOnKill));
            var victim = Place(Two, 0, hp: 20);
            victim.Shield = 10;
            victim.ApplyPoison(5, 2);
            Ok(Match.AttackUnit(One, charmer.Id, victim.Id));
            Assert.AreEqual(One, victim.Controller);
            Assert.AreEqual((20, 0, 0), (victim.Hp, victim.Shield, victim.PoisonTurns));
        }

        [Test]
        public void HealingStopsAtMaxHpAndLeavesTheShieldAlone()
        {
            StartMatch(spellsOne: new[] { SpellDefinition.Spell("heal", Rarity.Common, 2, SpellEffect.HealUnit, 500) });
            var unit = Place(One, 0, hp: 100);
            unit.Hp = 40;
            unit.Shield = 30;
            Cast(unit);
            Assert.AreEqual((100, 30), (unit.Hp, unit.Shield));
        }

        [Test]
        public void BotShieldsItsGuardFirst()
        {
            StartMatch(spellsOne: new[] { Shield(10) });
            Place(One, 0, hp: 500, attack: 90);
            var guard = Place(One, 1, hp: 50, passive: new PassiveSpec(PassiveType.GuardPlayer));
            Ok(new SimpleBot(One, Random).Act(Match));
            Assert.AreEqual(10, guard.Shield);
        }
    }
}
