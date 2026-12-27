using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;

namespace PatatesJoe.Core.Tests
{
    /// <summary>A random bot plays whole matches with every passive in the deck.</summary>
    public sealed class SimulationTests
    {
        static PlayerDeck Deck()
        {
            UnitDefinition U(string id, int hp, int attack, PassiveSpec p = null) =>
                new UnitDefinition(id, Rarity.Common, hp, attack, p);

            return new PlayerDeck(
                new[]
                {
                    U("joe", 8, 3),
                    U("wizard", 5, 3, new PassiveSpec(PassiveType.ReviveLightningChance, reviveChance: 0.35)),
                    U("fryer", 6, 2, new PassiveSpec(PassiveType.BoardWipeSelfDamage, selfDamage: 6)),
                    U("sniper", 4, 4, new PassiveSpec(PassiveType.InterceptProjectile)),
                    U("farmer", 5, 5),
                    U("charmer", 5, 4, new PassiveSpec(PassiveType.MindControlOnKill)),
                    U("shield", 12, 1, new PassiveSpec(PassiveType.GuardNexus)),
                    U("bomb", 3, 2, new PassiveSpec(PassiveType.ExplodeAlliesOnDeath, explosionDamage: 4))
                },
                new[]
                {
                    SpellDefinition.Projectile("alev_topu", Rarity.Rare, 2, 5, splashDamage: 2, burnDamage: 1, burnTurns: 2),
                    SpellDefinition.Spell("heal", Rarity.Common, 3, SpellEffect.HealUnit, 4),
                    SpellDefinition.Spell("buff", Rarity.Common, 3, SpellEffect.BuffAttack, 1)
                });
        }

        static string Play(int seed, bool retaliate, out bool finished)
        {
            var match = new MatchStateMachine(new MatchConfig(nexusHp: 30, defenderRetaliates: retaliate), Deck(), Deck(), (ulong)seed);
            var bot = new Random(seed);
            match.Start();
            AssertEveryCardIsInOneZone(match);

            for (int step = 0; step < 5000 && match.Winner == null; step++)
            {
                RandomCommand(match, bot);
                AssertEveryCardIsInOneZone(match);
            }

            finished = match.Winner != null;
            var log = new StringBuilder();
            foreach (var e in match.Events.History)
            {
                log.Append(e.GetType().Name);
                foreach (var field in e.GetType().GetFields()) log.Append(' ').Append(field.GetValue(e));
                log.Append('\n');
            }
            return log.ToString();
        }

        static void RandomCommand(MatchStateMachine match, Random bot)
        {
            var side = match.ActiveSide;
            var view = match.GetView(side);
            var mine = view.Self.Board.Where(u => u != null).ToList();
            var enemies = view.Opponent.Board.Where(u => u != null).ToList();
            var ready = mine.Where(u => u.CanAttack).ToList();

            switch (bot.Next(4))
            {
                case 0 when ready.Count > 0 && enemies.Count > 0:
                    Assert.AreEqual(CommandResult.Ok, match.AttackUnit(side, Pick(ready, bot).Id, Pick(enemies, bot).Id));
                    return;
                case 1 when ready.Count > 0:
                    Assert.That(match.AttackNexus(side, Pick(ready, bot).Id),
                        Is.EqualTo(CommandResult.Ok).Or.EqualTo(CommandResult.NexusGuarded));
                    return;
                case 2 when view.SpellHand.Count > 0:
                    var spell = Pick(view.SpellHand, bot);
                    var targets = spell.Target == SpellTarget.EnemyUnit ? enemies : mine;
                    if (targets.Count > 0)
                        Assert.AreEqual(CommandResult.Ok, match.CastSpell(side, spell.Id, Pick(targets, bot).Id));
                    return;
                case 3:
                    int slot = view.Self.Board.ToList().IndexOf(null);
                    Assert.AreEqual(CommandResult.Ok, slot >= 0 && view.Hand.Count > 0
                        ? match.PlayUnit(side, Pick(view.Hand, bot).Id, slot)
                        : match.EndTurn(side));
                    return;
            }
        }

        static T Pick<T>(IReadOnlyList<T> items, Random bot) => items[bot.Next(items.Count)];

        static void AssertEveryCardIsInOneZone(MatchStateMachine match)
        {
            var units = new List<UnitCard>();
            var spells = new List<int>();
            foreach (var side in new[] { PlayerSide.One, PlayerSide.Two })
            {
                var p = match.State[side];
                var board = p.Board.Where(u => u != null).ToList();
                var offBoard = p.DrawQueue.Concat(p.Hand).Concat(p.Graveyard).ToList();
                Assert.IsTrue(board.All(u => u.Controller == side));
                Assert.IsTrue(offBoard.All(u => u.Owner == side && u.Controller == side));
                if (match.Winner == null) Assert.IsTrue(board.All(u => u.Hp > 0 && !u.PendingDeath));
                units.AddRange(board);
                units.AddRange(offBoard);
                spells.AddRange(p.SpellHand.Concat(p.SpellCooldown).Select(s => s.Id));
            }
            Assert.AreEqual(16, units.Count);
            Assert.AreEqual(16, units.Distinct().Count());
            Assert.AreEqual(6, spells.Distinct().Count());
            Assert.AreEqual(6, spells.Count);
        }

        [Test]
        public void RandomMatchesKeepEveryCardInExactlyOneZone([Values] bool retaliate)
        {
            int finished = 0;
            for (int seed = 0; seed < 300; seed++)
            {
                Play(seed, retaliate, out bool done);
                if (done) finished++;
            }
            Assert.AreEqual(300, finished, "every match should reach a winner");
        }

        [Test]
        public void SameSeedAndCommandsReplayIdentically() =>
            Assert.AreEqual(Play(42, false, out _), Play(42, false, out _));

        [Test]
        public void ShuffleIsUniform()
        {
            var random = new SeededRandom(7);
            var counts = new Dictionary<string, int>();
            for (int i = 0; i < 24000; i++)
            {
                var deck = new[] { 'a', 'b', 'c', 'd' };
                random.Shuffle(deck);
                var key = new string(deck);
                counts[key] = counts.TryGetValue(key, out int n) ? n + 1 : 1;
            }
            Assert.AreEqual(24, counts.Count);
            Assert.Less(counts.Values.Sum(n => (n - 1000.0) * (n - 1000.0) / 1000.0), 41.6);
        }
    }
}
