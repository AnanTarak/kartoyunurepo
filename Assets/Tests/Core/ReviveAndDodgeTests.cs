using System;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core.Tests
{
    /// <summary>The wizard that comes back stronger, the bomb that hits three, and the ninja that is not there.</summary>
    public sealed class ReviveAndDodgeTests : MatchTestBase
    {
        static PassiveSpec Wizard(double multiplier = 1.5, bool ready = true) =>
            new PassiveSpec(PassiveType.ReviveLightningChance, reviveChance: 0.5, reviveMultiplier: multiplier, revivesReady: ready);
        static PassiveSpec Splasher(double share = 0.4, int explosion = 0) =>
            new PassiveSpec(PassiveType.ExplodeAlliesOnDeath, explosionDamage: explosion, attackSplash: share);
        static readonly PassiveSpec Ninja = new PassiveSpec(PassiveType.Dodge, dodgeChance: 0.3);
        static readonly PassiveSpec Charm = new PassiveSpec(PassiveType.MindControlOnKill);
        static readonly SpellDefinition Fireball =
            SpellDefinition.Projectile("alev_topu", Rarity.Rare, 2, 6, splashDamage: 2, burnDamage: 1, burnTurns: 2);
        static readonly SpellDefinition Venom = SpellDefinition.Spell("zehir", Rarity.Rare, 2, SpellEffect.PoisonArea, 3, 2, 2);

        /// <summary>One turn of One in which the unit of Two is killed, then the start of Two's turn.</summary>
        void KillAndPass(UnitCard victim)
        {
            var killer = Place(One, 0, attack: 2000000000);
            Ok(Match.AttackUnit(One, killer.Id, victim.Id));
            EndTurns(1);
        }

        // ---- Wizard ----

        [Test]
        public void TenRevivalsInARowMultiplyTheBaseStatsTenTimes()
        {
            var wizard = Place(Two, 0, 350, 200, Wizard());
            Random.Roll = 0;
            for (int i = 1; i <= 10; i++)
            {
                KillAndPass(wizard);
                double factor = Math.Pow(1.5, i);
                Assert.AreEqual(((int)(350 * factor), (int)(350 * factor), (int)(200 * factor)), (wizard.Hp, wizard.MaxHp, wizard.Attack), "revival " + i);
                Assert.AreEqual(i, EventsOf<UnitRevived>().Last().Stacks);
                Assert.AreEqual((i, 200, 350), (View(wizard).ReviveStacks, View(wizard).BaseAttack, View(wizard).BaseMaxHp));
                Assert.IsTrue(wizard.CanAttack);
                EndTurns(1);
            }
            Assert.AreEqual((20182, 11533), (wizard.MaxHp, wizard.Attack));
        }

        UnitView View(UnitCard unit) => Match.GetView(Two).Self.Board.Single(u => u?.Id == unit.Id);

        [Test]
        public void AbsurdRowsStayWithinTheNumbers([Values(60, 5000)] int revivals)
        {
            var wizard = new UnitCard(1, Unit("wizard", 350, 200, Wizard()), One);
            wizard.Reset(One, revivals);
            Assert.AreEqual((1000000000, 1000000000, 1000000000), (wizard.Hp, wizard.MaxHp, wizard.Attack));
            var harmless = new UnitCard(1, Unit("wizard", 350, 0, Wizard()), One);
            harmless.Reset(One, revivals);
            Assert.AreEqual(0, harmless.Attack);
        }

        [Test]
        public void TheRowEndsInTheDrawQueue()
        {
            var wizard = Place(Two, 0, 100, 10, Wizard());
            Random.Roll = 0;
            KillAndPass(wizard);
            Assert.AreEqual(150, wizard.MaxHp);
            EndTurns(1);
            Random.Roll = 0.9;
            KillAndPass(wizard);
            Assert.AreEqual(1, Match.GetView(One).Opponent.Graveyard.Single().ReviveStacks, "it can still go on");
            EndTurns(2);
            Assert.AreSame(wizard, Match.State[Two].DrawQueue.Last());
            Assert.AreEqual((100, 100, 10, 0), (wizard.Hp, wizard.MaxHp, wizard.Attack, wizard.ReviveStacks));
        }

        [Test]
        public void AFailedRollInBetweenDoesNotEndTheRow()
        {
            var wizard = Place(Two, 0, 100, 10, Wizard());
            Random.Roll = 0;
            KillAndPass(wizard);
            EndTurns(1);
            Random.Roll = 0.9;
            KillAndPass(wizard);
            EndTurns(1);
            Random.Roll = 0;
            EndTurns(1);
            Assert.AreEqual((225, 22), (wizard.Hp, wizard.Attack));
        }

        [Test]
        public void ItAttacksInTheTurnItComesBackUnlessTurnedOff([Values] bool ready)
        {
            var wizard = Place(Two, 0, 10, 4, Wizard(ready: ready));
            Random.Roll = 0;
            KillAndPass(wizard);
            Assert.AreEqual(ready ? CommandResult.Ok : CommandResult.AttackerExhausted, Match.AttackPlayer(Two, wizard.Id));
            Assert.AreEqual(ready ? 24 : 30, Match.State[One].PlayerHp);
        }

        [Test]
        public void AStolenWizardIsAsPrinted()
        {
            var wizard = Place(Two, 0, 100, 10, Wizard());
            Random.Roll = 0;
            KillAndPass(wizard);
            EndTurns(1);
            Ok(Match.AttackUnit(One, Place(One, 1, 5, 9999, Charm).Id, wizard.Id));
            Assert.AreEqual((One, 100, 10, 0), (wizard.Controller, wizard.Hp, wizard.Attack, wizard.ReviveStacks));
        }

        [Test]
        public void SynergiesComeOnTopOfARevivedUnit()
        {
            var group = new SynergyGroup("magic", new SynergyTier(1, new SynergyEffect(SynergyEffectType.BonusAttackPercent, 50),
                new SynergyEffect(SynergyEffectType.BonusMaxHp, 7)));
            var wizard = Place(Two, 0, Unit("wizard", 100, 10, Wizard(), group));
            Random.Roll = 0;
            KillAndPass(wizard);
            Assert.AreEqual((15 + 5, 157, 157), (wizard.Attack, wizard.Hp, wizard.MaxHp), "the percentage is of the printed attack");
        }

        [Test]
        public void MoonAndRevivalsMultiply()
        {
            var group = new SynergyGroup("beasts");
            Place(Two, 1, Unit("wolf", 10, 10, new PassiveSpec(PassiveType.FullMoon, moonGroup: "beasts"), group));
            var wizard = Place(Two, 0, Unit("wizard", 101, 11, Wizard(), group));
            EndTurns(4);
            Random.Roll = 0;
            KillAndPass(wizard);
            Assert.AreEqual((227, 227, 24), (wizard.Hp, wizard.MaxHp, wizard.Attack), "2.25 times, rounded down once");
        }

        // ---- Bomb ----

        [Test]
        public void ABombSplashesBothNeighboursOfItsTarget()
        {
            var bomb = Place(One, 0, 5, 499, Splasher());
            var board = new[] { 0, 1, 2, 4 }.Select(i => Place(Two, i, hp: 1000)).ToArray();
            Assert.AreEqual(199, Match.GetView(One).Self.Board[0].SplashDamage);
            Ok(Match.AttackUnit(One, bomb.Id, board[1].Id));
            CollectionAssert.AreEqual(new[] { 801, 501, 801, 1000 }, board.Select(u => u.Hp));
            CollectionAssert.AreEqual(new[] { DamageKind.Attack, DamageKind.Splash, DamageKind.Splash }, EventsOf<UnitDamaged>().Select(e => e.Kind));
        }

        [Test]
        public void BonusesDoNotSplashAndThePlayerAttackNeither()
        {
            var bomb = Place(One, 0, 5, 10, Splasher());
            var second = Place(One, 1, 5, 10, Splasher());
            bomb.BonusAttack = 100;
            var target = Place(Two, 1, hp: 1000);
            var neighbour = Place(Two, 2, hp: 1000);
            Ok(Match.AttackUnit(One, bomb.Id, target.Id));
            Assert.AreEqual((890, 996), (target.Hp, neighbour.Hp));
            Ok(Match.AttackPlayer(One, second.Id));
            Assert.AreEqual((890, 996, 20), (target.Hp, neighbour.Hp, Match.State[Two].PlayerHp));
        }

        [Test]
        public void ALoneTargetAndAZeroShareSplashNobody()
        {
            var target = Place(Two, 1, hp: 100);
            var far = Place(Two, 3, hp: 100);
            Ok(Match.AttackUnit(One, Place(One, 0, 5, 10, Splasher()).Id, target.Id));
            Place(Two, 2, hp: 100);
            Ok(Match.AttackUnit(One, Place(One, 1, 5, 10, Splasher(0)).Id, target.Id));
            Assert.AreEqual(100, far.Hp);
            Assert.IsFalse(EventsOf<UnitDamaged>().Any(e => e.Kind == DamageKind.Splash));
        }

        [Test]
        public void SplashOntoASecondBombSetsItOffOnce()
        {
            var attacker = Place(One, 0, 5, 100, Splasher());
            var target = Place(Two, 0, hp: 50);
            var bomb = Place(Two, 1, 40, 1, Splasher(explosion: 25));
            var last = Place(Two, 2, hp: 30);
            Ok(Match.AttackUnit(One, attacker.Id, target.Id));
            CollectionAssert.AreEqual(new[] { target.Id, bomb.Id }, EventsOf<UnitDied>().Select(e => e.UnitId));
            Assert.AreEqual(1, EventsOf<UnitExploded>().Count);
            Assert.AreEqual(5, last.Hp);
        }

        [Test]
        public void DyingNeighboursOfABombDoNotDieTwice()
        {
            var attacker = Place(One, 0, 5, 100, Splasher());
            var left = Place(Two, 0, 40, 1, Splasher(explosion: 25));
            var target = Place(Two, 1, 50, 1, Splasher(explosion: 25));
            var right = Place(Two, 2, 40, 1, Splasher(explosion: 25));
            var far = Place(Two, 3, hp: 60);
            Ok(Match.AttackUnit(One, attacker.Id, target.Id));
            Assert.AreEqual(3, EventsOf<UnitDied>().Count);
            Assert.AreEqual(35, far.Hp, "only the right one stands next to it");
            Assert.AreEqual(5, attacker.Hp);
            CollectionAssert.AreEquivalent(new[] { left, target, right }, Match.State[Two].Graveyard);
        }

        [Test]
        public void AMultipliedBaseSplashesMore()
        {
            var group = new SynergyGroup("beasts");
            var moon = new PassiveSpec(PassiveType.FullMoon, moonTurns: 1, moonGroup: "beasts");
            Place(One, 0, Unit("wolf", 5, 5, moon, group));
            var bomb = Place(One, 1, Unit("bomb", 5, 100, Splasher(), group));
            var target = Place(Two, 0, hp: 1000);
            var neighbour = Place(Two, 1, hp: 1000);
            EndTurns(2);
            Ok(Match.AttackUnit(One, bomb.Id, target.Id));
            Assert.AreEqual((850, 940), (target.Hp, neighbour.Hp));
        }

        // ---- Ninja ----

        [TestCase(0.29, true)]
        [TestCase(0.3, false)]
        public void ADodgedAttackTakesNothing(double roll, bool dodges)
        {
            var ninja = Place(Two, 0, 100, 5, Ninja);
            ninja.Shield = 10;
            Random.Roll = roll;
            Ok(Match.AttackUnit(One, Place(One, 0, attack: 30).Id, ninja.Id));
            Assert.AreEqual(dodges ? (100, 10) : (80, 0), (ninja.Hp, ninja.Shield));
            Assert.AreEqual(dodges ? 0 : 1, EventsOf<UnitDamaged>().Count);
            if (!dodges) return;
            var e = EventsOf<UnitDodged>().Single();
            Assert.AreEqual((ninja.Id, 30, DamageKind.Attack), (e.UnitId, e.Amount, e.Kind));
        }

        [Test]
        public void ADodgedFireballDoesNotBurnButTheOthersDo()
        {
            StartMatch(spellsOne: new[] { Fireball });
            var target = Place(Two, 0, hp: 20);
            var ninja = Place(Two, 1, 20, 5, Ninja);
            Random.Roll = 0;
            Cast(target);
            Assert.AreEqual((14, 2), (target.Hp, target.BurnTurns));
            Assert.AreEqual((20, 0), (ninja.Hp, ninja.BurnTurns));
            Assert.AreEqual(DamageKind.Splash, EventsOf<UnitDodged>().Single().Kind);
        }

        [Test]
        public void PoisonIsDodgedAsItLandsAndNotAfterwards()
        {
            StartMatch(spellsOne: new[] { Venom, Venom });
            var ninja = Place(Two, 0, 20, 5, Ninja);
            Random.Roll = 0;
            Cast(ninja);
            Assert.AreEqual((20, 0), (ninja.Hp, ninja.PoisonTurns));
            Random.Roll = 0.9;
            Cast(ninja);
            Assert.AreEqual((17, 2), (ninja.Hp, ninja.PoisonTurns));
            Random.Roll = 0;
            ninja.ApplyBurn(1, 1);
            EndTurns(1);
            Assert.AreEqual(14, ninja.Hp, "burn and poison tick");
            Assert.AreEqual(1, EventsOf<UnitDodged>().Count);
        }

        [Test]
        public void ExplosionsAndRetaliationCanBeDodgedTheBoardWipeCannot()
        {
            StartMatch(new MatchConfig(playerHp: 30, boardSlots: 5, defenderRetaliates: true));
            var ninja = Place(One, 0, 100, 50, Ninja);
            Random.Roll = 0;
            Ok(Match.AttackUnit(One, ninja.Id, Place(Two, 0, 50, 7).Id));
            var bomb = Place(One, 1, 5, 1, Bomb(40));
            EndTurns(1);
            Ok(Match.AttackUnit(Two, Place(Two, 1, attack: 10).Id, bomb.Id));
            Assert.AreEqual(100, ninja.Hp);
            CollectionAssert.AreEqual(new[] { DamageKind.Retaliation, DamageKind.Explosion }, EventsOf<UnitDodged>().Select(e => e.Kind));

            var fryer = GiveToHand(Two, Unit("fryer", passive: new PassiveSpec(PassiveType.BoardWipeSelfDamage, selfDamage: 1)));
            Ok(Match.PlayUnit(Two, fryer.Id, 3));
            Assert.Contains(ninja, Match.State[One].Graveyard);
        }

        [Test]
        public void ADodgedKillStealsNothing()
        {
            var ninja = Place(Two, 0, 5, 5, Ninja);
            Random.Roll = 0;
            Ok(Match.AttackUnit(One, Place(One, 0, 5, 500, Charm).Id, ninja.Id));
            Assert.AreEqual((Two, 5), (ninja.Controller, ninja.Hp));
        }

        sealed class CountingRandom : IRandom
        {
            public int Rolls;
            public int NextInt(int maxExclusive) => maxExclusive - 1;
            public double NextDouble() { Rolls++; return 0.99; }
        }

        [Test]
        public void OnlyAHitOnANinjaTakesARandomNumber()
        {
            var random = new CountingRandom();
            var units = Enumerable.Range(0, 8).Select(i => Unit("u" + i)).ToArray();
            Match = new MatchStateMachine(new MatchConfig(playerHp: 30, boardSlots: 5), new PlayerDeck(units, new SpellDefinition[0]),
                new PlayerDeck(units, new SpellDefinition[0]), random);
            Match.Start();
            var ninja = Place(Two, 2, 500, 5, Ninja);
            var plain = Place(Two, 0, hp: 500);
            Ok(Match.AttackUnit(One, Place(One, 0).Id, plain.Id));
            Ok(Match.AttackUnit(One, Place(One, 1, attack: 0).Id, ninja.Id));
            ninja.ApplyBurn(1, 1);
            Assert.AreEqual(0, random.Rolls, "an attack of 0 is no hit");
            Ok(Match.AttackUnit(One, Place(One, 2).Id, ninja.Id));
            Assert.AreEqual(1, random.Rolls);
            EndTurns(1);
            Assert.AreEqual(1, random.Rolls, "nor is a burn");
        }
    }
}
