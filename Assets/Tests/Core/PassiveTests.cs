using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core.Tests
{
    public sealed class PassiveTests : MatchTestBase
    {
        static readonly PassiveSpec Revive = new PassiveSpec(PassiveType.ReviveLightningChance, reviveChance: 0.5);
        static readonly PassiveSpec Fryer = new PassiveSpec(PassiveType.BoardWipeSelfDamage, selfDamage: 10);
        static readonly PassiveSpec Sniper = new PassiveSpec(PassiveType.InterceptProjectile);
        static readonly PassiveSpec Guard = new PassiveSpec(PassiveType.GuardPlayer);
        static readonly PassiveSpec MindControl = new PassiveSpec(PassiveType.MindControlOnKill);
        static readonly SpellDefinition Fireball =
            SpellDefinition.Projectile("alev_topu", Rarity.Rare, 2, 6, splashDamage: 2, burnDamage: 1, burnTurns: 2);

        // ---- 1. Revive ----

        [Test]
        public void WizardRevivesOnOwnTurnStartWithoutAnAttack()
        {
            var killer = Place(One, 0, attack: 9);
            var wizard = Place(Two, 3, passive: Revive);
            Ok(Match.AttackUnit(One, killer.Id, wizard.Id));

            Random.Roll = 0;
            EndTurns(1);
            Assert.IsTrue(Match.State.IsOnBoard(wizard));
            Assert.AreEqual(5, wizard.Hp);
            Assert.IsFalse(wizard.CanAttack);
            Assert.IsEmpty(Match.State[Two].Graveyard);

            EndTurns(2);
            Assert.IsTrue(wizard.CanAttack);
        }

        [Test]
        public void WizardThatFailsItsRollsReturnsToTheQueueNormally()
        {
            var killer = Place(One, 0, attack: 9);
            var wizard = Place(Two, 0, passive: Revive);
            Ok(Match.AttackUnit(One, killer.Id, wizard.Id));
            EndTurns(3);
            Assert.AreSame(wizard, Match.State[Two].DrawQueue.Last());
        }

        // ---- 2. Board wipe ----

        [Test]
        public void FryerHurtsItsOwnerWipesTheEnemyBoardAndEndsTheTurn()
        {
            Place(Two, 0);
            Place(Two, 1, hp: 50);
            var ally = Place(One, 0);
            var fryer = GiveToHand(One, Unit("fryer", passive: Fryer));
            Ok(Match.PlayUnit(One, fryer.Id, 1));

            Assert.AreEqual(20, Match.State[One].PlayerHp);
            Assert.IsTrue(Match.State[Two].Board.All(u => u == null));
            Assert.IsTrue(Match.State.IsOnBoard(ally));
            Assert.IsTrue(Match.State.IsOnBoard(fryer));
            Assert.AreEqual(Two, Match.ActiveSide);
        }

        [Test]
        public void BoardWipeResolvesEachBombChainBeforeTheNextDeath()
        {
            var bomb = Place(Two, 1, passive: Bomb(9));
            var left = Place(Two, 0, hp: 5);
            var right = Place(Two, 2, hp: 5);
            var far = Place(Two, 4, hp: 5);
            var fryer = GiveToHand(One, Unit("fryer", passive: Fryer));
            Ok(Match.PlayUnit(One, fryer.Id, 0));

            var deaths = EventsOf<UnitDied>();
            CollectionAssert.AreEqual(new[] { left.Id, bomb.Id, right.Id, far.Id }, deaths.Select(d => d.UnitId));
            CollectionAssert.AreEqual(
                new[] { DamageKind.BoardWipe, DamageKind.BoardWipe, DamageKind.Explosion, DamageKind.BoardWipe },
                deaths.Select(d => d.Kind));
            Assert.AreEqual(4, Match.State[Two].Graveyard.Count);
        }

        [Test]
        public void LethalOilLosesTheMatchBeforeTheWipe()
        {
            var survivor = Place(Two, 0);
            Match.State[One].PlayerHp = 10;
            var fryer = GiveToHand(One, Unit("fryer", passive: Fryer));
            Ok(Match.PlayUnit(One, fryer.Id, 0));
            Assert.AreEqual(Two, Match.Winner);
            Assert.IsTrue(Match.State.IsOnBoard(survivor));
        }

        // ---- 3. Intercept ----

        [Test]
        public void SniperCancelsProjectilesButTheSpellIsSpent()
        {
            StartMatch(spellsOne: new[] { SpellDefinition.Projectile("rocket", Rarity.Rare, 2, 4) });
            var target = Place(Two, 0);
            var sniper = Place(Two, 4, passive: Sniper);
            Ok(Match.CastSpell(One, Match.GetView(One).SpellHand[0].Id, target.Id));

            Assert.AreEqual(5, target.Hp);
            Assert.AreEqual(sniper.Id, EventsOf<ProjectileIntercepted>().Single().InterceptorId);
            Assert.AreEqual(1, Match.State[One].SpellCooldown.Count);
        }

        [Test]
        public void ProjectileHitsWithoutASniperAndNeedsAnEnemyTarget()
        {
            StartMatch(spellsOne: new[] { SpellDefinition.Projectile("rocket", Rarity.Rare, 2, 4) });
            var spell = Match.GetView(One).SpellHand[0].Id;
            var ally = Place(One, 0, passive: Sniper);
            var target = Place(Two, 0);
            Assert.AreEqual(CommandResult.InvalidTarget, Match.CastSpell(One, spell, ally.Id));
            Assert.AreEqual(CommandResult.InvalidTarget, Match.CastSpell(One, spell));
            Ok(Match.CastSpell(One, spell, target.Id));
            Assert.AreEqual(1, target.Hp);
        }

        // ---- 4. Alev Topu (ProjectileSpell) ----

        [Test]
        public void FireballHitsNeighboursAndBurnsForItsDuration()
        {
            StartMatch(spellsOne: new[] { Fireball });
            var left = Place(Two, 0, hp: 10);
            var target = Place(Two, 1, hp: 10);
            var right = Place(Two, 2, hp: 10);
            var far = Place(Two, 3, hp: 10);
            Ok(Match.CastSpell(One, Match.GetView(One).SpellHand[0].Id, target.Id));
            Assert.IsTrue(Match.State[One].Board.All(u => u == null), "it never lands on the board");
            Assert.AreEqual(One, Match.ActiveSide, "throwing it does not end the turn");
            CollectionAssert.AreEqual(new[] { 8, 4, 8, 10 }, new[] { left.Hp, target.Hp, right.Hp, far.Hp });

            EndTurns(1);
            Assert.AreEqual(3, target.Hp);
            EndTurns(2);
            Assert.AreEqual(2, target.Hp);
            EndTurns(2);
            Assert.AreEqual(2, target.Hp, "burn is over");
            Assert.AreEqual(6, left.Hp);
        }

        [Test]
        public void UnitThatBurnsToDeathStillWaitsItsFullTime()
        {
            var victim = Place(Two, 0, hp: 1);
            victim.ApplyBurn(1, 2);
            EndTurns(1);
            Assert.Contains(victim, Match.State[Two].Graveyard);
            Assert.AreEqual(2, victim.WaitTurns);
            Assert.AreEqual(0, victim.BurnTurns);
        }

        // ---- 5. Mind control ----

        [Test]
        public void KilledUnitSwitchesSidesAtFullHpThenReturnsToItsOwner()
        {
            var charmer = Place(One, 0, attack: 9, passive: MindControl);
            var victim = Place(Two, 2, hp: 7);
            Ok(Match.AttackUnit(One, charmer.Id, victim.Id));

            Assert.AreEqual(One, victim.Controller);
            Assert.AreEqual(7, victim.Hp);
            Assert.IsFalse(victim.CanAttack);
            Assert.IsEmpty(EventsOf<UnitDied>());
            Assert.IsEmpty(Match.State[Two].Graveyard);

            EndTurns(1);
            var avenger = Place(Two, 0, attack: 9);
            Ok(Match.AttackUnit(Two, avenger.Id, victim.Id));
            Assert.Contains(victim, Match.State[Two].Graveyard);
            Assert.AreEqual(Two, victim.Controller);
            Assert.AreEqual(2, victim.WaitTurns);
        }

        [Test]
        public void MindControlReplacesDeathSoAStolenBombExplodesOnlyLater()
        {
            var charmer = Place(One, 0, hp: 20, attack: 9, passive: MindControl);
            var neighbour = Place(Two, 1);
            var bomb = Place(Two, 0, passive: Bomb(4));
            Ok(Match.AttackUnit(One, charmer.Id, bomb.Id));
            Assert.AreEqual(5, neighbour.Hp);

            EndTurns(1);
            var avenger = Place(Two, 3, attack: 9);
            Ok(Match.AttackUnit(Two, avenger.Id, bomb.Id));
            Assert.AreEqual(16, charmer.Hp, "now it hurts the thief's side");
            Assert.AreEqual(5, neighbour.Hp);
        }

        [Test]
        public void MindControlWithAFullBoardIsANormalKill()
        {
            var charmer = Place(One, 0, attack: 9, passive: MindControl);
            for (int i = 1; i < 5; i++) Place(One, i);
            var victim = Place(Two, 0);
            Ok(Match.AttackUnit(One, charmer.Id, victim.Id));
            Assert.Contains(victim, Match.State[Two].Graveyard);
        }

        // ---- 6. Guard ----

        [Test]
        public void GuardBlocksThePlayerUntilItDies()
        {
            var first = Place(One, 0, attack: 9);
            var second = Place(One, 1, attack: 9);
            var guard = Place(Two, 2, passive: Guard);
            Assert.AreEqual(CommandResult.PlayerGuarded, Match.AttackPlayer(One, first.Id));
            Assert.IsTrue(first.CanAttack, "a refused attack is not spent");
            Ok(Match.AttackUnit(One, first.Id, guard.Id));
            Ok(Match.AttackPlayer(One, second.Id));
            Assert.AreEqual(21, Match.State[Two].PlayerHp);
        }

        // ---- 7. Bomb ----

        [Test]
        public void BombsChainThroughAdjacentAllies()
        {
            var attacker = Place(One, 0, attack: 9);
            var first = Place(Two, 0, passive: Bomb(9));
            Place(Two, 1, passive: Bomb(9));
            Place(Two, 2, passive: Bomb(3));
            var last = Place(Two, 3);
            Ok(Match.AttackUnit(One, attacker.Id, first.Id));

            Assert.AreEqual(3, EventsOf<UnitExploded>().Count);
            Assert.AreEqual(2, last.Hp);
            Assert.AreEqual(5, attacker.Hp);
        }

        // ---- Retaliation option ----

        [Test]
        public void RetaliationIsOffByDefaultAndSimultaneousWhenOn()
        {
            var a = Place(One, 0);
            Ok(Match.AttackUnit(One, a.Id, Place(Two, 0).Id));
            Assert.AreEqual(5, a.Hp);

            StartMatch(new MatchConfig(defenderRetaliates: true));
            var charmer = Place(One, 0, attack: 9, passive: MindControl);
            var victim = Place(Two, 0, attack: 9);
            Ok(Match.AttackUnit(One, charmer.Id, victim.Id));
            Assert.Contains(charmer, Match.State[One].Graveyard);
            Assert.Contains(victim, Match.State[Two].Graveyard, "a dead charmer steals nothing");
        }
    }
}
