using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core.Events;

namespace PatatesJoe.Core.Tests
{
    public sealed class InterceptChanceTests : MatchTestBase
    {
        static readonly SpellDefinition Fireball =
            SpellDefinition.Projectile("alev_topu", Rarity.Rare, 2, 6, splashDamage: 2, burnDamage: 1, burnTurns: 2);

        static PassiveSpec Sniper(double chance) => new PassiveSpec(PassiveType.InterceptProjectile, interceptChance: chance);

        [TestCase(0.4, 0.39, true)]
        [TestCase(0.4, 0.41, false)]
        [TestCase(1.0, 0.99, true)]
        [TestCase(0.0, 0.0, false)]
        public void SniperHitsOnlyWhenTheRollIsBelowItsChance(double chance, double roll, bool hits)
        {
            StartMatch(new MatchConfig(playerHp: 30, boardSlots: 5), new[] { Fireball });
            var target = Place(Two, 1, hp: 10);
            var sniper = Place(Two, 4, passive: Sniper(chance));
            Random.Roll = roll;
            Ok(Match.CastSpell(One, Match.State[One].SpellHand.Single().Id, target.Id));

            Assert.AreEqual(hits ? 10 : 4, target.Hp);
            Assert.AreEqual(hits ? 1 : 0, EventsOf<ProjectileIntercepted>().Count);
            CollectionAssert.AreEqual(hits ? new int[0] : new[] { sniper.Id }, EventsOf<InterceptMissed>().Select(e => e.SniperId));
        }

        [Test]
        public void EverySniperGetsItsOwnShot()
        {
            StartMatch(new MatchConfig(playerHp: 30, boardSlots: 5), new[] { Fireball });
            var target = Place(Two, 1, hp: 10);
            var bad = Place(Two, 3, passive: Sniper(0));
            var good = Place(Two, 4, passive: Sniper(1));
            Random.Roll = 0.5;
            Ok(Match.CastSpell(One, Match.State[One].SpellHand.Single().Id, target.Id));

            Assert.AreEqual(bad.Id, EventsOf<InterceptMissed>().Single().SniperId);
            Assert.AreEqual(good.Id, EventsOf<ProjectileIntercepted>().Single().InterceptorId);
            Assert.AreEqual(10, target.Hp);
        }

        [Test]
        public void PlayerStartsWith5000ByDefault()
        {
            StartMatch(new MatchConfig());
            Assert.AreEqual(5000, Match.State[One].PlayerHp);
            Assert.AreEqual(5000, Match.GetView(One).Opponent.PlayerMaxHp);
        }
    }
}
