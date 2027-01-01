using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core.Tests
{
    /// <summary>The sandbox changes the upgrade of a card in the middle of a match.</summary>
    public sealed class RedefineTests : MatchTestBase
    {
        static readonly SynergyGroup Pack = new SynergyGroup("pack", new SynergyTier(2,
            new SynergyEffect(SynergyEffectType.BonusAttackPercent, 50), new SynergyEffect(SynergyEffectType.BonusMaxHp, 30)));

        static UnitDefinition Card(int hp, int attack, int elite = 0, PassiveSpec passive = null, string id = "card", params SynergyGroup[] groups) =>
            new UnitDefinition(id, Rarity.Common, hp, attack, passive, groups, elite);

        [Test]
        public void HandDrawQueueAndGraveyardGetThePrintedNumbers()
        {
            var hand = GiveToHand(One, Card(100, 10));
            var queue = new UnitCard(5000, Card(100, 10), Two);
            Match.State[Two].DrawQueue.Add(queue);
            var grave = new UnitCard(5001, Card(100, 10, 0, new PassiveSpec(PassiveType.ReviveLightningChance, reviveMultiplier: 1.5)), Two);
            grave.Reset(Two, 1);
            grave.WaitTurns = 2;
            Match.State[Two].Graveyard.Add(grave);

            foreach (var unit in new[] { hand, queue, grave })
                Assert.IsTrue(Match.ReplaceDefinition(unit.Id, Card(200, 30, 2, unit.Passive)));
            Assert.AreEqual((200, 200, 30), (hand.Hp, hand.MaxHp, hand.Attack));
            Assert.AreEqual((200, 200, 30), (queue.Hp, queue.MaxHp, queue.Attack));
            Assert.AreEqual((300, 300, 45, 2), (grave.Hp, grave.MaxHp, grave.Attack, grave.WaitTurns), "its revival still counts");

            var shown = Match.GetView(One).Hand.Single(u => u.Id == hand.Id);
            Assert.AreEqual((2, 200, 30, 200, 30), (shown.Elite, shown.Hp, shown.Attack, shown.BaseMaxHp, shown.BaseAttack));
            Assert.AreEqual((One, Match.ActiveSide), (One, One), "it costs no turn");
            CollectionAssert.AreEqual(new[] { (One, false), (Two, false), (Two, true) }, EventsOf<UnitRedefined>().Select(e => (e.Owner, e.FaceUp)));
            Assert.IsNull(((UnitRedefined)EventsOf<UnitRedefined>()[0].VisibleTo(Two)).UnitId, "a hand is a secret");
            Assert.AreEqual(grave.Id, ((UnitRedefined)EventsOf<UnitRedefined>()[2].VisibleTo(One)).UnitId);
        }

        [Test]
        public void OnTheBoardEverythingElseStays()
        {
            var unit = Place(One, 0, Card(100, 20, groups: Pack));
            Place(One, 1, Card(100, 20, id: "friend", groups: Pack));
            EndTurns(2);
            unit.Hp -= 40;
            unit.BonusAttack = 7;
            unit.Shield = 15;
            unit.ApplyBurn(3, 2);
            unit.ApplyPoison(4, 1);
            unit.CanAttack = false;
            Assert.AreEqual((90, 130, 37), (unit.Hp, unit.MaxHp, unit.Attack));

            Assert.IsTrue(Match.ReplaceDefinition(unit.Id, Card(300, 60, 3, groups: Pack)));
            Assert.AreEqual((290, 330, 60 + 30 + 7), (unit.Hp, unit.MaxHp, unit.Attack), "40 damage, the percentage of the new attack");
            Assert.AreEqual((15, 3, 2, 4, 1, false), (unit.Shield, unit.BurnDamage, unit.BurnTurns, unit.PoisonDamage, unit.PoisonTurns, unit.CanAttack));
            var shown = Match.GetView(Two).Opponent.Board[0];
            Assert.AreEqual((3, 290, 330, 97), (shown.Elite, shown.Hp, shown.MaxHp, shown.Attack));

            Assert.IsTrue(Match.ReplaceDefinition(unit.Id, Card(100, 20, groups: Pack)));
            Assert.AreEqual((90, 130, 37), (unit.Hp, unit.MaxHp, unit.Attack), "there and back");
            Assert.IsInstanceOf<UnitRedefined>(Match.Events.History.Last(), "the view of the last event has everything");
        }

        [Test]
        public void ItNeverKills()
        {
            var unit = Place(Two, 0, Card(300, 20));
            unit.Hp = 50;
            Assert.IsTrue(Match.ReplaceDefinition(unit.Id, Card(100, 20)));
            Assert.AreEqual((1, 100), (unit.Hp, unit.MaxHp));
        }

        [Test]
        public void HpAboveTheMaximumStayAbove()
        {
            var unit = Place(One, 0, Card(100, 20));
            unit.Hp = 170;
            Match.ReplaceDefinition(unit.Id, Card(200, 20));
            Assert.AreEqual((270, 200), (unit.Hp, unit.MaxHp));
            Match.ReplaceDefinition(unit.Id, Card(100, 20));
            Assert.AreEqual((170, 100), (unit.Hp, unit.MaxHp));
        }

        [Test]
        public void TheMoonGoesOnMultiplying()
        {
            var moon = new PassiveSpec(PassiveType.FullMoon, moonTurns: 1, moonGroup: "beasts");
            var beasts = new SynergyGroup("beasts");
            var wolf = Place(One, 0, Card(100, 20, 0, moon, "wolf", beasts));
            var ally = Place(One, 1, Card(100, 20, 0, null, "ally", beasts));
            EndTurns(2);
            wolf.Hp -= 50;
            Match.ReplaceDefinition(wolf.Id, Card(200, 30, 1, moon, "wolf", beasts));
            Match.ReplaceDefinition(ally.Id, Card(200, 30, 1, null, "ally", beasts));
            Assert.AreEqual((350, 400, 60), (wolf.Hp, wolf.MaxHp, wolf.Attack));
            Assert.AreEqual((300, 300, 45), (ally.Hp, ally.MaxHp, ally.Attack));
            Assert.AreEqual(WorldStateKind.FullMoon, Match.GetView(One).World);
            Assert.AreEqual(1, EventsOf<WorldStateChanged>().Count);
            wolf.ApplyBurn(100000, 1);
            EndTurns(2);
            Assert.AreEqual((200, 200, 30), (ally.Hp, ally.MaxHp, ally.Attack));
        }

        [Test]
        public void AStolenUnitIsFoundWhereItStands()
        {
            var victim = Place(Two, 0, Card(100, 20));
            Ok(Match.AttackUnit(One, Place(One, 0, 100, 500, new PassiveSpec(PassiveType.MindControlOnKill)).Id, victim.Id));
            Assert.IsTrue(Match.ReplaceDefinition(victim.Id, Card(200, 20)));
            Assert.AreEqual((One, 200), (victim.Controller, Match.GetView(One).Self.Board[1].Hp));
        }

        [Test]
        public void WhatIsRefused()
        {
            var unit = Place(One, 0, Card(100, 20));
            Assert.IsFalse(Match.ReplaceDefinition(99999, Card(200, 20)), "unknown");
            Assert.IsFalse(Match.ReplaceDefinition(unit.Id, Card(200, 20, id: "other")), "another card");
            Assert.IsFalse(Match.ReplaceDefinition(unit.Id, null));
            Match.State[Two].PlayerHp = 1;
            var answers = new List<bool>();
            Match.Events.Subscribe(One, e => { if (e is AttackDeclared) answers.Add(Match.ReplaceDefinition(unit.Id, Card(200, 20))); });
            Ok(Match.AttackPlayer(One, unit.Id));
            answers.Add(Match.ReplaceDefinition(unit.Id, Card(200, 20))); // Game over.
            CollectionAssert.AreEqual(new[] { false, false }, answers);
            Assert.AreEqual(100, unit.MaxHp);
            Assert.IsEmpty(EventsOf<UnitRedefined>());

            var deck = new PlayerDeck(new[] { Card(100, 20) }, new SpellDefinition[0]);
            Assert.IsFalse(new MatchStateMachine(new MatchConfig(), deck, deck, 1).ReplaceDefinition(1, Card(200, 20)), "not started");
        }
    }
}
