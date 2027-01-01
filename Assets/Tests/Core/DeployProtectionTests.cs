using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core.Tests
{
    /// <summary>A unit that is new on the board is spared a share of every damage until its player's next turn starts.</summary>
    public sealed class DeployProtectionTests : MatchTestBase
    {
        static readonly PassiveSpec Vampire = new PassiveSpec(PassiveType.Lifesteal, lifestealShare: 0.5);
        static readonly PassiveSpec Charm = new PassiveSpec(PassiveType.MindControlOnKill);
        static readonly SpellDefinition Fireball =
            SpellDefinition.Projectile("alev_topu", Rarity.Rare, 9, 60, splashDamage: 20, burnDamage: 10, burnTurns: 3);
        static readonly SpellDefinition Venom = SpellDefinition.Spell("zehir", Rarity.Rare, 9, SpellEffect.PoisonArea, 30, 20, 3);

        void Begin(double share = 0.5, bool retaliates = false, params SpellDefinition[] spells) =>
            StartMatch(new MatchConfig(playerHp: 10000, boardSlots: 5, defenderRetaliates: retaliates, deployProtection: share), spells);

        /// <summary>One plays it, and it is Two's turn.</summary>
        UnitCard Play(int slot, int hp = 200, int attack = 10, PassiveSpec passive = null)
        {
            var unit = GiveToHand(One, Unit("new", hp, attack, passive));
            Ok(Match.PlayUnit(One, unit.Id, slot));
            Assert.AreEqual(Two, Match.ActiveSide);
            return unit;
        }

        /// <summary>Two plays it, and it is One's turn again.</summary>
        UnitCard PlayTheirs(int slot, int hp = 200, int attack = 10, PassiveSpec passive = null)
        {
            EndTurns(1);
            var unit = GiveToHand(Two, Unit("new", hp, attack, passive));
            Ok(Match.PlayUnit(Two, unit.Id, slot));
            Assert.AreEqual(One, Match.ActiveSide);
            return unit;
        }

        [TestCase(0, 0.5, 0)]
        [TestCase(1, 0.5, 1)]
        [TestCase(2, 0.5, 1)]
        [TestCase(3, 0.5, 2)]
        [TestCase(100, 0.5, 50)]
        [TestCase(100, 0.7, 30)]
        [TestCase(1000, 0.35, 650)]
        [TestCase(100, 0, 100)]
        [TestCase(100, 1, 1)]
        public void TheRestIsRoundedUpAndNeverNothing(int damage, double spared, int taken) => Assert.AreEqual(taken, DamageShare.Taken(damage, spared));

        [Test]
        public void TheSmallestDeadlyHitIsExact([Values(0, 0.1, 0.35, 0.5, 0.7, 0.95)] double spared)
        {
            for (int hp = 1; hp <= 400; hp++)
            {
                int needed = DamageShare.Needed(hp, spared);
                Assert.GreaterOrEqual(DamageShare.Taken(needed, spared), hp);
                if (needed > 1) Assert.Less(DamageShare.Taken(needed - 1, spared), hp, $"{hp} HP");
            }
        }

        [Test]
        public void WithoutAValueNothingIsSpared()
        {
            StartMatch(new MatchConfig(playerHp: 10000, boardSlots: 5));
            Assert.AreEqual(0, Match.State.Config.DeployProtection);
            var unit = Play(0);
            Ok(Match.AttackUnit(Two, Place(Two, 0, attack: 100).Id, unit.Id));
            Assert.AreEqual(100, unit.Hp);
        }

        [Test]
        public void AnAttackDoesHalfAndTheEventSaysSo()
        {
            Begin();
            var unit = Play(0);
            var view = Match.GetView(One).Self.Board[0];
            Assert.AreEqual((0.5, 50, 399), (view.Protection, view.Taken(100), view.DamageToKill));
            Ok(Match.AttackUnit(Two, Place(Two, 0, attack: 100).Id, unit.Id));
            Assert.AreEqual((150, 50, 150), (unit.Hp, EventsOf<UnitDamaged>().Single().Amount, EventsOf<UnitDamaged>().Single().HpLeft));
        }

        [Test]
        public void ItEndsExactlyWhenItsPlayersNextTurnStarts()
        {
            Begin();
            var unit = Play(0, hp: 1000);
            var killer = Place(Two, 0, attack: 100);
            Ok(Match.AttackUnit(Two, killer.Id, unit.Id));
            Assert.AreEqual((950, 0.5), (unit.Hp, unit.Protection), "the whole turn of the rival");
            double seen = -1;
            Match.Events.Subscribe(One, e => { if (e is TurnStarted turn && turn.Side == One) seen = Match.GetView(One).Self.Board[0].Protection; });
            EndTurns(1);
            Assert.AreEqual((0.0, 0.0), (seen, unit.Protection), "gone when the turn is announced");
            EndTurns(1);
            Ok(Match.AttackUnit(Two, killer.Id, unit.Id));
            Assert.AreEqual(850, unit.Hp);
        }

        [Test]
        public void OnlyTheNewUnitIsSpared()
        {
            Begin();
            var old = Place(One, 1, hp: 200);
            Play(0);
            Ok(Match.AttackUnit(Two, Place(Two, 0, attack: 100).Id, old.Id));
            Assert.AreEqual(100, old.Hp);
        }

        [Test]
        public void HalvedBeforeTheShieldTakesItsPart()
        {
            Begin();
            var unit = Play(0);
            unit.Shield = 30;
            Assert.AreEqual(459, Match.GetView(One).Self.Board[0].DamageToKill);
            Ok(Match.AttackUnit(Two, Place(Two, 0, attack: 100).Id, unit.Id));
            var hit = EventsOf<UnitDamaged>().Single();
            Assert.AreEqual((180, 0, 50, 30), (unit.Hp, unit.Shield, hit.Amount, hit.Absorbed));
        }

        [Test]
        public void RetaliationIsHalvedForTheNewUnitOnly()
        {
            Begin(retaliates: true);
            var unit = Play(0, attack: 40);
            var attacker = Place(Two, 0, hp: 200, attack: 100);
            Ok(Match.AttackUnit(Two, attacker.Id, unit.Id));
            Assert.AreEqual((150, 160), (unit.Hp, attacker.Hp), "what it deals is not touched");
            attacker.Protection = 0.5;
            attacker.CanAttack = true;
            Ok(Match.AttackUnit(Two, attacker.Id, unit.Id));
            Assert.AreEqual(140, attacker.Hp);
        }

        [Test]
        public void SpellSplashAreHalvedAndBurnTicksInFullOnceItIsOver()
        {
            Begin(spells: Fireball);
            var target = PlayTheirs(1);
            var beside = Place(Two, 2, hp: 200);
            beside.Protection = 0.5;
            Cast(target);
            Assert.AreEqual((170, 190), (target.Hp, beside.Hp));
            EndTurns(1);
            Assert.AreEqual(160, target.Hp, "burn comes with its owner's turn, when it is no longer new");
        }

        [Test]
        public void PoisonIsHalvedWhileItLasts()
        {
            Begin(spells: Venom);
            var target = PlayTheirs(1);
            Cast(target);
            Assert.AreEqual(185, target.Hp);
            EndTurns(1);
            Assert.AreEqual(165, target.Hp);
        }

        [Test]
        public void TheSplashOfAnAttackIsHalved()
        {
            Begin();
            var target = Play(1);
            var bomb = Place(Two, 0, attack: 100, passive: new PassiveSpec(PassiveType.ExplodeAlliesOnDeath, attackSplash: 0.4));
            var beside = Place(One, 2, hp: 200);
            Ok(Match.AttackUnit(Two, bomb.Id, target.Id));
            Assert.AreEqual((150, 160), (target.Hp, beside.Hp));
        }

        [Test]
        public void LifestealFollowsWhatWasReallyTaken()
        {
            Begin();
            var unit = Play(0);
            var vampire = Place(Two, 0, hp: 200, attack: 100, passive: Vampire);
            Ok(Match.AttackUnit(Two, vampire.Id, unit.Id));
            Assert.AreEqual((150, 225), (unit.Hp, vampire.Hp));
        }

        [Test]
        public void AUnitThatCameBackIsNewAgain()
        {
            Begin();
            var wizard = Place(Two, 0, 100, 10, new PassiveSpec(PassiveType.ReviveLightningChance, reviveChance: 0.5, revivesReady: true));
            Random.Roll = 0;
            Ok(Match.AttackUnit(One, Place(One, 0, hp: 500, attack: 1000).Id, wizard.Id));
            Assert.AreEqual(0, wizard.Protection);
            EndTurns(1);
            Assert.AreEqual(1, EventsOf<UnitRevived>().Count);
            Assert.AreEqual((0.5, true), (wizard.Protection, wizard.CanAttack));
            EndTurns(1);
            Assert.AreEqual(0.5, wizard.Protection, "the whole turn of the rival");
            Ok(Match.AttackUnit(One, Place(One, 1, attack: 60).Id, wizard.Id));
            Assert.AreEqual(70, wizard.Hp);
            EndTurns(1);
            Assert.AreEqual(0, wizard.Protection);
        }

        [Test]
        public void AMindControlledUnitIsNotNew()
        {
            Begin();
            var victim = Play(0, hp: 20);
            var charmer = Place(Two, 0, hp: 100, attack: 100, passive: Charm);
            Ok(Match.AttackUnit(Two, charmer.Id, victim.Id));
            Assert.AreEqual(1, EventsOf<UnitMindControlled>().Count);
            Assert.AreEqual((Two, 0.0), (victim.Controller, victim.Protection));
        }

        [Test]
        public void TheBoardWipeKillsItAllTheSame()
        {
            Begin();
            Play(0, hp: 5000);
            var fryer = GiveToHand(Two, Unit("fryer", 50, 10, new PassiveSpec(PassiveType.BoardWipeSelfDamage, selfDamageShare: 0.35)));
            Ok(Match.PlayUnit(Two, fryer.Id, 0));
            Assert.IsTrue(Match.State[One].Board.All(u => u == null));
        }

        [Test]
        public void ThePlayersThemselvesAreNeverSpared()
        {
            Begin();
            Play(0);
            Ok(Match.AttackPlayer(Two, Place(Two, 0, attack: 100).Id));
            Assert.AreEqual(9900, Match.State[One].PlayerHp);
        }

        /// <summary>The usual bot goes for the unit that falls first, and that is not always the one with the least HP.</summary>
        [Test]
        public void TheBotCountsWithIt()
        {
            Begin();
            Play(0, hp: 100);
            var old = Place(One, 1, hp: 150);
            Assert.AreEqual(old.Id, Match.GetView(Two).Opponent.Board.Where(u => u != null).OrderBy(u => u.DamageToKill).First().Id);
        }

        [Test]
        public void ADeckThatIsSetUpIsDrawnInItsOrder()
        {
            var units = Enumerable.Range(0, 12).Select(i => Unit("u" + i)).ToArray();
            var deck = new PlayerDeck(units, new SpellDefinition[0]);
            var match = new MatchStateMachine(new MatchConfig(shuffleDecks: false), deck, deck, 5);
            match.Start(One);
            CollectionAssert.AreEqual(new[] { "u0", "u1", "u2", "u3" }, match.GetView(One).Hand.Take(4).Select(u => u.DefinitionId));
        }
    }
}
