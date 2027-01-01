using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using PatatesJoe.Core.Events;
using PatatesJoe.Data;
using UnityEditor;

namespace PatatesJoe.Core.Tests
{
    /// <summary>The bot plays whole matches with random decks of the real cards, upgraded ones among them.</summary>
    public sealed class RealCardSimulationTests
    {
        static readonly PlayerSide[] Sides = { PlayerSide.One, PlayerSide.Two };

        CardCollection _collection;
        EconomyConfig _economy;

        [OneTimeSetUp]
        public void Load()
        {
            _collection = AssetDatabase.LoadAssetAtPath<CardCollection>("Assets/Cards/_Koleksiyon.asset");
            _economy = AssetDatabase.LoadAssetAtPath<EconomyConfig>("Assets/Cards/_Ekonomi.asset");
        }

        static readonly string[] Always = { "buyucu", "canli_bomba", "ninja", "kurt_adam" };
        /// <summary>With the fryer that costs a share, the shields for all and the HP above the maximum as well.</summary>
        static readonly string[] AllRules = Always.Concat(new[] { "fritoz", "astronot", "cyborg", "vampir" }).ToArray();

        /// <summary>Always with the units of the special rules, so that every match has them.</summary>
        PlayerDeck Deck(SeededRandom random, bool elites, string[] always)
        {
            var units = _collection.Units.ToList();
            random.Shuffle(units);
            var fixedOnes = always.Select(_collection.Unit);
            var spells = _collection.Spells.ToList();
            random.Shuffle(spells);
            return new PlayerDeck(
                fixedOnes.Concat(units).Distinct().Take(12).Select(u =>
                {
                    int elite = elites ? random.NextInt(_economy.MaxElite + 1) : 0;
                    return u.ToDefinition(elite, _economy.StatMultiplier(elite));
                }).ToArray(),
                spells.Take(3).Select(s => s.ToDefinition()).ToArray());
        }

        MatchStateMachine Match(int seed, bool elites, bool retaliate, int playerHp, PlayerSide first, string[] always = null)
        {
            always = always ?? Always;
            var random = new SeededRandom((ulong)seed + 1000);
            var match = new MatchStateMachine(new MatchConfig(playerHp, defenderRetaliates: retaliate, deployProtection: _economy.DeployProtection), Deck(random, elites, always), Deck(random, elites, always), (ulong)seed);
            match.Start(first);
            return match;
        }

        /// <summary>Every view that is handed out has to be sound, also in the middle of a command.</summary>
        static void Play(MatchStateMachine match, int seed, Action afterCommand)
        {
            var bots = Sides.Select(side => new SimpleBot(side, new SeededRandom((ulong)(seed + 1 + (int)side)))).ToArray();
            for (int step = 0; step < 20000 && match.Winner == null; step++)
            {
                Assert.AreEqual(CommandResult.Ok, bots[(int)match.ActiveSide].Act(match));
                afterCommand();
            }
            Assert.IsNotNull(match.Winner, "seed " + seed);
        }

        [Test]
        public void ThousandsOfTurnsKeepTheRules([Values] bool retaliate)
        {
            int turns = 0;
            var events = new Dictionary<Type, int>();
            int highestRow = 0, mostShield = 0;
            double mostHp = 0;
            for (int seed = 0; seed < 150; seed++)
            {
                var match = Match(seed, elites: true, retaliate, 4000, seed % 2 == 0 ? PlayerSide.One : PlayerSide.Two, AllRules);
                var moons = new Dictionary<int, PlayerSide>();
                match.Events.Subscribe(PlayerSide.One, e =>
                {
                    events[e.GetType()] = events.TryGetValue(e.GetType(), out int n) ? n + 1 : 1;
                    if (e is UnitRevived revived) highestRow = Math.Max(highestRow, revived.Stacks);
                    if (e is WorldStateChanged change)
                    {
                        // Whoever only follows the events knows the same sky as the view.
                        if (change.Began) moons.Add(change.SourceId, change.Side);
                        else Assert.IsTrue(moons.Remove(change.SourceId));
                        Assert.AreEqual(moons.Count > 0 ? WorldStateKind.FullMoon : WorldStateKind.None, change.Remaining);
                        Assert.AreEqual(change.Remaining, match.GetView(PlayerSide.One).World);
                    }
                });
                Play(match, seed, () =>
                {
                    AssertSound(match, moons);
                    foreach (var unit in Sides.SelectMany(s => match.State[s].Board).Where(u => u != null))
                    {
                        mostShield = Math.Max(mostShield, unit.Shield);
                        mostHp = Math.Max(mostHp, (double)unit.Hp / unit.MaxHp);
                    }
                });
                turns += match.State.TurnNumber;
            }
            TestContext.WriteLine($"{turns} turns, longest row of revivals {highestRow}, biggest shield {mostShield}, fullest vampire {mostHp:0.0} times its maximum. " + string.Join(", ", events.OrderBy(e => e.Key.Name).Select(e => $"{e.Key.Name} {e.Value}")));
            Assert.Greater(turns, 3000);
            Assert.Greater(mostHp, 1, "some vampire went beyond its maximum");
            foreach (var type in new[] { typeof(UnitDodged), typeof(UnitRevived), typeof(WorldStateChanged), typeof(UnitExploded), typeof(UnitMindControlled) })
                CollectionAssert.Contains(events.Keys, type);
        }

        static void AssertSound(MatchStateMachine match, Dictionary<int, PlayerSide> moons)
        {
            var state = match.State;
            var lit = Sides.SelectMany(s => state[s].Board).Where(u => u != null && u.MoonLit).ToList();
            CollectionAssert.AreEquivalent(moons, lit.ToDictionary(u => u.Id, u => u.Controller));
            Assert.AreEqual(lit.Count > 0 ? WorldStateKind.FullMoon : WorldStateKind.None, state.World);

            var units = new HashSet<int>();
            foreach (var side in Sides)
            {
                var player = state[side];
                foreach (var unit in player.Board.Where(u => u != null))
                {
                    Assert.IsTrue(units.Add(unit.Id));
                    if (match.Winner == null) Assert.IsTrue(unit.Hp > 0 && !unit.PendingDeath);
                    if (!unit.Has(PassiveType.Lifesteal)) Assert.LessOrEqual(unit.Hp, unit.MaxHp);
                    double aura = lit.Contains(unit) ? 2 : lit.Any(w => w.Controller == side) && unit.Definition.Synergies.Any(g => g.Id == "yaratiklar") ? 1.5 : 1;
                    double factor = aura * Math.Pow(1.5, unit.ReviveStacks);
                    Assert.AreEqual((int)Math.Floor(unit.Definition.Attack * factor), unit.BaseAttack);
                    Assert.AreEqual((int)Math.Floor(unit.Definition.MaxHp * factor), unit.BaseMaxHp);
                    Assert.GreaterOrEqual(unit.Attack, unit.BaseAttack);
                    Assert.GreaterOrEqual(unit.MaxHp, unit.BaseMaxHp);
                    if (unit.ReviveStacks > 0) Assert.AreEqual("buyucu", unit.Definition.Id);
                }
                foreach (var unit in player.DrawQueue.Concat(player.Hand).Concat(player.Graveyard))
                {
                    Assert.IsTrue(units.Add(unit.Id));
                    Assert.AreEqual((side, side), (unit.Owner, unit.Controller));
                    Assert.AreEqual((1.0, 0, unit.BaseMaxHp, unit.BaseAttack), (unit.Aura, unit.MoonTurnsLived, unit.Hp, unit.Attack));
                    if (!player.Graveyard.Contains(unit)) Assert.AreEqual(0, unit.ReviveStacks);
                }
            }
            Assert.AreEqual(24, units.Count);
        }

        [Test]
        public void TheSameSeedGivesTheSameEvents([Values(1, 2, 3)] int seed)
        {
            string Log()
            {
                var match = Match(seed, elites: true, false, 5000, PlayerSide.Two);
                Play(match, seed, () => { });
                var log = new StringBuilder();
                foreach (var e in match.Events.History)
                {
                    log.Append(e.GetType().Name);
                    foreach (var field in e.GetType().GetFields()) log.Append(' ').Append(field.GetValue(e));
                    log.Append('\n');
                }
                return log.ToString();
            }
            Assert.AreEqual(Log(), Log());
        }

        /// <summary>Only for reading: how much beginning is worth at the first account level.</summary>
        [Test]
        public void HowOftenTheFirstPlayerWins([Values(1000, 2500, 5000)] int playerHp)
        {
            const int matches = 400;
            int first = 0, turns = 0, suicides = 0;
            for (int seed = 0; seed < matches; seed++)
            {
                var begins = seed % 2 == 0 ? PlayerSide.One : PlayerSide.Two;
                var match = Match(seed, elites: false, false, playerHp, begins);
                Play(match, seed, () => { });
                if (match.Winner == begins) first++;
                turns += match.State.TurnNumber;
                if (((PlayerDamaged)match.Events.History.Last(e => e is PlayerDamaged)).Kind == DamageKind.BoardWipe) suicides++;
            }
            TestContext.WriteLine($"{playerHp} HP: the first player wins {100.0 * first / matches:0.0} percent of {matches} matches, {(double)turns / matches:0.0} turns each.");
            Assert.AreEqual(0, suicides, "the bot never loses by its own oil");
        }
    }
}
