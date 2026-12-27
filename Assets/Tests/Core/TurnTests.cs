using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core.Tests
{
    public sealed class TurnTests : MatchTestBase
    {
        static SpellDefinition Heal => SpellDefinition.Spell("heal", Rarity.Common, 2, SpellEffect.HealNexus, 5);

        [Test]
        public void StartsWithFourUnitsInHandAndTheRestQueued()
        {
            var view = Match.GetView(One);
            Assert.AreEqual(4, view.Hand.Count);
            Assert.AreEqual(4, view.Self.DrawQueueCount);
            Assert.AreEqual(MatchPhase.Main, Match.Phase);
        }

        [Test]
        public void PlayingAUnitEndsTheTurnAndItAttacksNextTurn()
        {
            var card = Match.GetView(One).Hand[0];
            Ok(Match.PlayUnit(One, card.Id, 0));
            Assert.AreEqual(Two, Match.ActiveSide);
            Assert.IsFalse(Match.GetView(One).Self.Board[0].CanAttack);

            EndTurns(1);
            Assert.IsTrue(Match.GetView(One).Self.Board[0].CanAttack);
            Assert.AreEqual(4, Match.GetView(One).Hand.Count, "hand refills at own turn start");
        }

        [Test]
        public void RefusedCommandsChangeNothing()
        {
            var mine = Match.GetView(One).Hand[0].Id;
            Place(One, 0);
            Assert.AreEqual(CommandResult.InvalidSlot, Match.PlayUnit(One, mine, 0));
            Assert.AreEqual(CommandResult.InvalidSlot, Match.PlayUnit(One, mine, 99));
            Assert.AreEqual(CommandResult.CardNotInHand, Match.PlayUnit(One, 12345, 1));
            Assert.AreEqual(CommandResult.NotYourTurn, Match.EndTurn(Two));
            Assert.AreEqual(One, Match.ActiveSide);
            Assert.AreEqual(4, Match.GetView(One).Hand.Count);
        }

        [Test]
        public void UnitAttacksOncePerTurn()
        {
            var attacker = Place(One, 0);
            Ok(Match.AttackNexus(One, attacker.Id));
            Assert.AreEqual(27, Match.GetView(One).Opponent.NexusHp);
            Assert.AreEqual(CommandResult.AttackerExhausted, Match.AttackNexus(One, attacker.Id));
            EndTurns(2);
            Ok(Match.AttackNexus(One, attacker.Id));
        }

        [Test]
        public void SpellsDoNotEndTheTurnAndReturnAfterCooldown()
        {
            StartMatch(spellsOne: new[] { Heal, Heal });
            foreach (var spell in Match.GetView(One).SpellHand) Ok(Match.CastSpell(One, spell.Id));
            Assert.AreEqual(One, Match.ActiveSide);
            Assert.AreEqual(0, Match.GetView(One).SpellHand.Count);

            EndTurns(2);
            Assert.AreEqual(0, Match.GetView(One).SpellHand.Count);
            EndTurns(2);
            Assert.AreEqual(2, Match.GetView(One).SpellHand.Count);
        }

        [Test]
        public void DeadUnitWaitsTwoOwnTurnsThenRejoinsTheQueue()
        {
            var killer = Place(One, 0, attack: 9);
            var victim = Place(Two, 0);
            Ok(Match.AttackUnit(One, killer.Id, victim.Id));
            Assert.AreEqual(2, victim.WaitTurns);

            EndTurns(1);
            Assert.Contains(victim, Match.State[Two].Graveyard);
            EndTurns(2);
            Assert.IsEmpty(Match.State[Two].Graveyard);
            Assert.AreSame(victim, Match.State[Two].DrawQueue.Last());
        }

        [Test]
        public void EmptyDrawQueueDoesNotLockTheGame()
        {
            StartMatch(unitsPerDeck: 1);
            Ok(Match.PlayUnit(One, Match.GetView(One).Hand[0].Id, 0));
            EndTurns(5);
            Assert.AreEqual(MatchPhase.Main, Match.Phase);
        }

        [Test]
        public void MatchEndsWhenNexusFalls()
        {
            var attacker = Place(One, 0, attack: 30);
            Ok(Match.AttackNexus(One, attacker.Id));
            Assert.AreEqual(One, Match.Winner);
            Assert.AreEqual(MatchPhase.GameOver, Match.Phase);
            Assert.AreEqual(CommandResult.MatchNotRunning, Match.EndTurn(One));
        }

        [Test]
        public void OpponentDrawsAreHiddenButOwnDrawsAreNot()
        {
            UnitDrawn seenByOne = null, seenByTwo = null;
            Match.Events.Subscribe(One, e => seenByOne = e as UnitDrawn ?? seenByOne);
            Match.Events.Subscribe(Two, e => seenByTwo = e as UnitDrawn ?? seenByTwo);

            Ok(Match.PlayUnit(One, Match.GetView(One).Hand[0].Id, 0));
            EndTurns(1); // One refills.

            Assert.IsNotNull(seenByOne.UnitId);
            Assert.IsNull(seenByTwo.UnitId);
            Assert.IsNull(seenByTwo.DefinitionId);
            Assert.AreEqual(4, Match.GetView(Two).Opponent.HandCount);
        }

        [Test]
        public void CommandsFromInsideAnEventCallbackAreRefused()
        {
            var nested = CommandResult.Ok;
            var attacker = Place(One, 0);
            Match.Events.Subscribe(One, e => { if (e is NexusDamaged) nested = Match.EndTurn(One); });
            Ok(Match.AttackNexus(One, attacker.Id));
            Assert.AreEqual(CommandResult.StillResolving, nested);
        }
    }
}
