using System.Linq;
using NUnit.Framework;
using PatatesJoe.Arena;
using PatatesJoe.Core.Events;
using PatatesJoe.UI;

namespace PatatesJoe.Core.Tests
{
    /// <summary>The fryer takes a share of what its owner has left.</summary>
    public sealed class BoardWipeCostTests : MatchTestBase
    {
        static readonly UnitDefinition Fryer = Unit("fryer", 50, 100, new PassiveSpec(PassiveType.BoardWipeSelfDamage, selfDamage: 1500, selfDamageShare: 0.35));

        void Start(int hp, int most = 5000)
        {
            StartMatch(new MatchConfig(playerHp: most, boardSlots: 5));
            Match.State[One].PlayerHp = hp;
            Match.State[One].Hand.Clear();
        }

        [TestCase(1, 0)]
        [TestCase(2, 0)]
        [TestCase(3, 1)]
        [TestCase(100, 35)]
        [TestCase(999, 349)]
        [TestCase(5000, 1750)]
        public void ItCostsAShareOfTheCurrentHpAndNeverKills(int hp, int cost)
        {
            Start(hp);
            var fryer = GiveToHand(One, Fryer);
            var victim = Place(Two, 0, 500);
            Assert.AreEqual(cost, Match.GetView(One).Hand.Single().SelfDamage);
            Ok(Match.PlayUnit(One, fryer.Id, 0));
            Assert.AreEqual(hp - cost, Match.State[One].PlayerHp);
            Assert.IsNull(Match.Winner);
            Assert.Contains(victim, Match.State[Two].Graveyard);
            CollectionAssert.AreEqual(cost == 0 ? new int[0] : new[] { cost }, EventsOf<PlayerDamaged>().Select(e => e.Amount));
        }

        [Test]
        public void EvenTheWholeShareLeavesOneHp() =>
            Assert.AreEqual((99, 0), (Whole.WipeCost(100), Whole.WipeCost(1)));

        static readonly PassiveSpec Whole = new PassiveSpec(PassiveType.BoardWipeSelfDamage, selfDamageShare: 1);

        [Test]
        public void TheCardInTheHandFollowsThePlayerOfItsOwner()
        {
            Start(5000);
            GiveToHand(One, Fryer);
            Match.State[Two].PlayerHp = 10;
            Assert.AreEqual(1750, Match.GetView(One).Hand.Single().SelfDamage);
            Match.State[One].PlayerHp = 1000;
            Assert.AreEqual(350, Match.GetView(One).Hand.Single().SelfDamage);
        }

        [Test]
        public void AFixedCostStillWorks()
        {
            Start(5000);
            var fryer = GiveToHand(One, Unit("fryer", 50, 100, new PassiveSpec(PassiveType.BoardWipeSelfDamage, selfDamage: 1500)));
            Ok(Match.PlayUnit(One, fryer.Id, 0));
            Assert.AreEqual(3500, Match.State[One].PlayerHp);
        }

        /// <summary>More than two fifths of 5000 have to be left, by the real price: 3078 pays 1077.</summary>
        [TestCase(5000, true)]
        [TestCase(3078, true)]
        [TestCase(3076, false)]
        [TestCase(100, false)]
        public void TheBotReckonsWithTheRealPrice(int hp, bool plays)
        {
            Start(hp);
            var fryer = GiveToHand(One, Fryer);
            Place(Two, 0);
            Place(Two, 1);
            Ok(new SimpleBot(One, Random).Act(Match));
            Assert.AreEqual(plays, Match.State.IsOnBoard(fryer));
        }

        [Test]
        public void ThePreviewTellsThePrice()
        {
            Start(1000);
            GiveToHand(One, Fryer);
            var picked = Match.GetView(One).Hand.Single();
            Place(Two, 1);
            Match.State[One].PlayerHp = 400;
            TargetingPreview Over(int slot) => TargetingPreview.Compute(Match.GetView(One), new Selection { UnitCard = picked },
                new HoverTarget { Side = One, Slot = slot, Board = true });
            var preview = Over(2);
            Assert.AreEqual((140, Highlight.Splash, Highlight.Splash), (preview.MyPlayerCost, preview.MyPlayer, preview.Theirs[1]));
            Assert.AreEqual((0, Highlight.None), (Over(-1).MyPlayerCost, Over(-1).MyPlayer), "nothing yet while it is over no slot");
            Match.State[One].PlayerHp = 1;
            Assert.AreEqual((0, Highlight.None), (Over(2).MyPlayerCost, Over(2).MyPlayer));
        }
    }
}
