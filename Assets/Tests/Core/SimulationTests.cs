using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using PatatesJoe.Core.Events;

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
                    U("shield", 12, 1, new PassiveSpec(PassiveType.GuardPlayer)),
                    U("bomb", 3, 2, new PassiveSpec(PassiveType.ExplodeAlliesOnDeath, explosionDamage: 4))
                },
                new[]
                {
                    SpellDefinition.Projectile("alev_topu", Rarity.Rare, 2, 5, splashDamage: 2, burnDamage: 1, burnTurns: 2),
                    SpellDefinition.Spell("heal", Rarity.Common, 3, SpellEffect.HealUnit, 4),
                    SpellDefinition.Spell("buff", Rarity.Common, 3, SpellEffect.BuffAttack, 1)
                });
        }

        /// <summary>The same cards in overlapping synergy groups with every kind of effect, plus a shield and a poison spell.</summary>
        static PlayerDeck SynergyDeck()
        {
            SynergyTier T(int units, params (SynergyEffectType type, int amount, SynergyScope scope)[] effects) =>
                new SynergyTier(units, effects.Select(e => new SynergyEffect(e.type, e.amount, e.scope)).ToArray());
            const SynergyScope members = SynergyScope.Members, all = SynergyScope.AllAllies;

            var hp = new SynergyGroup("hp", T(2, (SynergyEffectType.BonusMaxHp, 2, members)), T(3, (SynergyEffectType.BonusMaxHp, 5, all)));
            var attack = new SynergyGroup("attack", T(2, (SynergyEffectType.BonusAttack, 1, members)),
                T(3, (SynergyEffectType.BonusAttackPercent, 50, all), (SynergyEffectType.BonusMaxHp, 1, members)));
            var care = new SynergyGroup("care", true, T(2, (SynergyEffectType.ShieldOnTurnStart, 1, members), (SynergyEffectType.HealOnTurnStart, 1, all)));
            var groups = new Dictionary<string, SynergyGroup[]>
            {
                ["joe"] = new[] { hp }, ["wizard"] = new[] { hp, attack, care }, ["fryer"] = new[] { care },
                ["sniper"] = new[] { attack }, ["farmer"] = new[] { hp, attack }, ["charmer"] = new[] { attack, hp },
                ["bomb"] = new[] { care, hp }
            };

            // The later passives in place of plain ones, and the fryer's price as a share.
            var passives = new Dictionary<string, PassiveSpec>
            {
                ["joe"] = new PassiveSpec(PassiveType.ShieldAlliesOnTurnStart, allyShield: 1),
                ["farmer"] = new PassiveSpec(PassiveType.Lifesteal, lifestealShare: 0.35),
                ["fryer"] = new PassiveSpec(PassiveType.BoardWipeSelfDamage, selfDamage: 6, selfDamageShare: 0.35)
            };
            var plain = Deck();
            return new PlayerDeck(
                plain.Units.Select(u => new UnitDefinition(u.Id, u.Rarity, u.MaxHp, u.Attack, passives.TryGetValue(u.Id, out var its) ? its : u.Passive,
                    groups.TryGetValue(u.Id, out var of) ? of : null)).ToArray(),
                plain.Spells.Append(SpellDefinition.Spell("shield_spell", Rarity.Rare, 3, SpellEffect.ShieldUnit, 4))
                    .Append(SpellDefinition.Spell("poison", Rarity.Rare, 3, SpellEffect.PoisonArea, 1, 2, 2)).ToArray());
        }

        static string Play(int seed, bool retaliate, bool synergies, out bool finished)
        {
            var deck = synergies ? SynergyDeck() : Deck();
            var match = new MatchStateMachine(new MatchConfig(playerHp: 30, defenderRetaliates: retaliate), deck, deck, (ulong)seed);
            var bot = new Random(seed);
            match.Start();
            AssertEveryCardIsInOneZone(match, deck.Spells.Count * 2);

            for (int step = 0; step < 5000 && match.Winner == null; step++)
            {
                RandomCommand(match, bot);
                AssertEveryCardIsInOneZone(match, deck.Spells.Count * 2);
                AssertStatusIsSound(match);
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
                    Assert.That(match.AttackPlayer(side, Pick(ready, bot).Id),
                        Is.EqualTo(CommandResult.Ok).Or.EqualTo(CommandResult.PlayerGuarded));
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

        static void AssertEveryCardIsInOneZone(MatchStateMachine match, int spellCount)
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
            Assert.AreEqual(spellCount, spells.Distinct().Count());
            Assert.AreEqual(spellCount, spells.Count);
        }

        static void AssertStatusIsSound(MatchStateMachine match)
        {
            foreach (var side in new[] { PlayerSide.One, PlayerSide.Two })
            {
                var p = match.State[side];
                foreach (var unit in p.Board.Where(u => u != null))
                {
                    Assert.GreaterOrEqual(unit.MaxHp, unit.Definition.MaxHp);
                    if (!unit.Has(PassiveType.Lifesteal)) Assert.LessOrEqual(unit.Hp, unit.MaxHp);
                    Assert.GreaterOrEqual(unit.Attack, unit.Definition.Attack);
                    Assert.GreaterOrEqual(unit.Shield, 0);
                    Assert.AreEqual(unit.PoisonTurns > 0, unit.PoisonDamage > 0);
                    Assert.LessOrEqual(unit.PoisonTurns, 2);
                }
                foreach (var unit in p.DrawQueue.Concat(p.Hand).Concat(p.Graveyard))
                    Assert.AreEqual((unit.Definition.MaxHp, unit.Definition.MaxHp, unit.Definition.Attack, 0, 0, 0),
                        (unit.Hp, unit.MaxHp, unit.Attack, unit.Shield, unit.PoisonTurns, unit.BurnTurns), "off the board only printed stats");

                // Whoever only follows the events knows the same tiers as the view.
                var tiers = new Dictionary<string, int>();
                foreach (var e in match.Events.History.OfType<SynergyChanged>().Where(e => e.Side == side))
                {
                    Assert.AreEqual(tiers.TryGetValue(e.GroupId, out int known) ? known : -1, e.PreviousTier);
                    Assert.AreNotEqual(e.PreviousTier, e.Tier);
                    tiers[e.GroupId] = e.Tier;
                }
                CollectionAssert.AreEquivalent(tiers.Where(t => t.Value >= 0).Select(t => (t.Key, t.Value)),
                    match.GetView(side).Self.Synergies.Where(s => s.IsActive).Select(s => (s.GroupId, s.Tier)));
            }
        }

        [Test]
        public void RandomMatchesKeepEveryCardInExactlyOneZone([Values] bool retaliate, [Values] bool synergies)
        {
            int finished = 0;
            for (int seed = 0; seed < 300; seed++)
            {
                Play(seed, retaliate, synergies, out bool done);
                if (done) finished++;
            }
            Assert.AreEqual(300, finished, "every match should reach a winner");
        }

        [Test]
        public void SameSeedAndCommandsReplayIdentically([Values] bool synergies) =>
            Assert.AreEqual(Play(42, false, synergies, out _), Play(42, false, synergies, out _));

        [Test]
        public void TheRealBotFinishesMatchesWithTheNewSpells()
        {
            var cast = new HashSet<string>();
            for (int seed = 0; seed < 100; seed++)
            {
                var match = new MatchStateMachine(new MatchConfig(playerHp: 60), SynergyDeck(), SynergyDeck(), (ulong)seed);
                var bots = new[]
                {
                    new SimpleBot(PlayerSide.One, new SeededRandom((ulong)seed + 1)),
                    new SimpleBot(PlayerSide.Two, new SeededRandom((ulong)seed + 2))
                };
                match.Start();
                for (int step = 0; step < 5000 && match.Winner == null; step++)
                {
                    Assert.AreEqual(CommandResult.Ok, bots[(int)match.ActiveSide].Act(match));
                    AssertStatusIsSound(match);
                }
                Assert.IsNotNull(match.Winner, "seed " + seed);
                cast.UnionWith(match.Events.History.OfType<SpellCast>().Select(e => e.DefinitionId));
            }
            CollectionAssert.IsSubsetOf(new[] { "shield_spell", "poison" }, cast);
        }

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
