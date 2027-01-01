using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core.Tests
{
    public sealed class TurnTests : MatchTestBase
    {
        static SpellDefinition Heal => SpellDefinition.Spell("heal", Rarity.Common, 2, SpellEffect.HealPlayer, 5);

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
            Ok(Match.AttackPlayer(One, attacker.Id));
            Assert.AreEqual(27, Match.GetView(One).Opponent.PlayerHp);
            Assert.AreEqual(CommandResult.AttackerExhausted, Match.AttackPlayer(One, attacker.Id));
            EndTurns(2);
            Ok(Match.AttackPlayer(One, attacker.Id));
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
        public void MatchEndsWhenPlayerFalls()
        {
            var attacker = Place(One, 0, attack: 30);
            Ok(Match.AttackPlayer(One, attacker.Id));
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
        public void TheSecondPlayerCanBeginAndEverythingIsMirrored()
        {
            var units = Enumerable.Range(0, 8).Select(i => Unit("u" + i)).ToArray();
            var deck = new PlayerDeck(units, new[] { Heal });
            Match = new MatchStateMachine(new MatchConfig(playerHp: 30, boardSlots: 5), deck, deck, Random);
            var seen = new System.Collections.Generic.List<GameEvent>();
            var active = new System.Collections.Generic.List<PlayerSide>();
            Match.Events.Subscribe(One, e => { seen.Add(e); active.Add(Match.GetView(One).ActiveSide); });
            Match.Start(Two);

            Assert.AreEqual((Two, 1, MatchPhase.Main), (Match.ActiveSide, Match.State.TurnNumber, Match.Phase));
            Assert.IsTrue(active.All(side => side == Two), "every view, also those of the deal");
            var draws = seen.OfType<UnitDrawn>().ToList();
            Assert.AreEqual((4, 4), (draws.Count(d => d.Side == One), draws.Count(d => d.Side == Two)), "nobody draws more for beginning or waiting");
            Assert.IsTrue(draws.All(d => d.UnitId.HasValue == (d.Side == One)));
            var start = seen.OfType<TurnStarted>().Single();
            Assert.AreEqual((Two, 1), (start.Side, start.TurnNumber));
            Assert.Greater(seen.IndexOf(start), seen.IndexOf(draws.Last()));

            Assert.AreEqual(CommandResult.NotYourTurn, Match.EndTurn(One));
            Assert.AreEqual(CommandResult.NotYourTurn, Match.PlayUnit(One, Match.GetView(One).Hand[0].Id, 0));
            var card = Match.GetView(Two).Hand[0];
            Ok(Match.CastSpell(Two, Match.GetView(Two).SpellHand[0].Id));
            Ok(Match.PlayUnit(Two, card.Id, 0));
            Assert.AreEqual((One, 2), (Match.ActiveSide, Match.State.TurnNumber));
            Assert.AreEqual(4, Match.GetView(One).Hand.Count);
            Assert.AreEqual(0, Match.State[Two].Board[0].CanAttack ? 1 : 0);
            EndTurns(1);
            Assert.AreEqual((Two, 3), (Match.ActiveSide, Match.State.TurnNumber));
            Ok(Match.AttackPlayer(Two, card.Id));
            Assert.AreEqual(4, Match.GetView(Two).Hand.Count);
            Assert.AreEqual(0, Match.GetView(Two).SpellHand.Count, "one own turn start of two");
            EndTurns(2);
            Assert.AreEqual(1, Match.GetView(Two).SpellHand.Count);
        }

        [Test]
        public void TheBotCanBegin([Values] PlayerSide first)
        {
            var units = Enumerable.Range(0, 8).Select(i => Unit("u" + i)).ToArray();
            var deck = new PlayerDeck(units, new SpellDefinition[0]);
            Match = new MatchStateMachine(new MatchConfig(playerHp: 30, boardSlots: 5), deck, deck, 3);
            Match.Start(first);
            Ok(new SimpleBot(first, new SeededRandom(1)).Act(Match));
            Assert.AreEqual(1, Match.State[first].Board.Count(u => u != null));
            Assert.AreEqual(first.Opponent(), Match.ActiveSide);
        }

        [Test]
        public void CommandsFromInsideAnEventCallbackAreRefused()
        {
            var nested = CommandResult.Ok;
            var attacker = Place(One, 0);
            Match.Events.Subscribe(One, e => { if (e is PlayerDamaged) nested = Match.EndTurn(One); });
            Ok(Match.AttackPlayer(One, attacker.Id));
            Assert.AreEqual(CommandResult.StillResolving, nested);
        }
    }
}
