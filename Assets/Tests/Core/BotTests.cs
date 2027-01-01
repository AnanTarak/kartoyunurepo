using System.Linq;
using NUnit.Framework;

namespace PatatesJoe.Core.Tests
{
    public sealed class BotTests : MatchTestBase
    {
        static UnitDefinition Fryer(int cost) => Unit("fryer", 50, 100, new PassiveSpec(PassiveType.BoardWipeSelfDamage, selfDamage: cost));

        CommandResult Act() => new SimpleBot(One, Random).Act(Match);

        [TestCase(2000, 2000, false, TestName = "Level 1: 500 left of 2000")]
        [TestCase(1500, 5000, false, TestName = "It would kill itself")]
        [TestCase(3500, 5000, false, TestName = "2000 left of 5000")]
        [TestCase(3501, 5000, true, TestName = "More than two fifths left")]
        [TestCase(5000, 5000, true, TestName = "Healthy at the highest level")]
        public void TheBoardWipeMustLeaveEnoughOfTheOwnPlayer(int hp, int most, bool plays)
        {
            StartMatch(new MatchConfig(playerHp: most, boardSlots: 5));
            Match.State[One].PlayerHp = hp;
            Match.State[One].Hand.Clear();
            var fryer = GiveToHand(One, Fryer(1500));
            Assert.AreEqual(1500, Match.GetView(One).Hand.Single().SelfDamage);
            Place(Two, 0);
            Place(Two, 1);
            Ok(Act());
            Assert.AreEqual(plays, Match.State.IsOnBoard(fryer));
            Assert.AreEqual(plays ? hp - 1500 : hp, Match.State[One].PlayerHp);
            Assert.AreEqual(Two, Match.ActiveSide, "otherwise it passes");
        }

        [Test]
        public void ItAttacksWithAUnitThatJustCameBack()
        {
            var wizard = Place(One, 0, 10, 4, new PassiveSpec(PassiveType.ReviveLightningChance, reviveChance: 1, reviveMultiplier: 1.5, revivesReady: true));
            EndTurns(1);
            Random.Roll = 0;
            Ok(Match.AttackUnit(Two, Place(Two, 0, 1, 500).Id, wizard.Id));
            Match.State[Two].Board[0] = null;
            EndTurns(1);
            Ok(Act());
            Assert.AreEqual(24, Match.State[Two].PlayerHp);
        }

        [Test]
        public void ItsBombAimsWhereMostUnitsStand()
        {
            Place(One, 0, 5, 10, new PassiveSpec(PassiveType.ExplodeAlliesOnDeath, attackSplash: 0.4));
            Place(Two, 0, hp: 1);
            var units = new[] { 2, 3, 4 }.Select(i => Place(Two, i, hp: 100)).ToArray();
            Ok(Act()); // The roll of 0.99 says: not the player.
            CollectionAssert.AreEqual(new[] { 96, 90, 96 }, units.Select(u => u.Hp));
        }
    }
}
