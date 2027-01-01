using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;

namespace PatatesJoe.Core.Tests
{
    /// <summary>
    /// The chapters as they are in _Macera.asset. <see cref="TheCurveIsFair"/> prints how often a player wins each of them:
    /// look there after tuning. Its bounds are loose, so that a changed card does not fail them.
    /// </summary>
    public sealed class CampaignTests
    {
        const int Chapters = 20;
        /// <summary>Share of the moves the usual player thinks through: between the bot (0) and somebody who never misses a kill (1).</summary>
        const double Care = 0.5;

        readonly List<DeckData> _decks = new List<DeckData>();
        ProgressionRules _rules;

        [SetUp]
        public void SetUp()
        {
            _rules = AssetDatabase.LoadAssetAtPath<ProgressionRules>("Assets/Cards/_Ilerleme.asset");
            Assert.IsNotNull(_rules?.Campaign, "run the menu 'Mashed! > 15'");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var deck in _decks) Object.DestroyImmediate(deck);
            _decks.Clear();
        }

        DeckData Made(DeckData deck)
        {
            _decks.Add(deck);
            return deck;
        }

        // ---- The table ----

        [Test]
        public void EveryChapterIsFilledIn()
        {
            var chapters = _rules.Campaign.Chapters;
            Assert.AreEqual(Chapters, chapters.Count);
            CollectionAssert.AllItemsAreUnique(chapters.Select(c => c.title));
            foreach (var chapter in chapters)
            {
                Assert.IsNotEmpty(chapter.title);
                Assert.IsNotEmpty(chapter.hint, chapter.title);
                Assert.IsNotNull(chapter.rival, chapter.title);
            }
            foreach (Biome biome in System.Enum.GetValues(typeof(Biome))) Assert.IsTrue(chapters.Any(c => c.biome == biome), biome.ToString());
        }

        [Test]
        public void EveryDeckIsValidWhateverThePlayerBrings()
        {
            var units = _rules.Collection.Units;
            foreach (var player in new[] { DeckData.Create(units.Take(8), new SpellCardData[0]), DeckData.Create(units.Take(20), _rules.Collection.Spells.Take(6)) })
            {
                Made(player);
                foreach (var chapter in _rules.Campaign.Chapters)
                {
                    var different = new HashSet<string>();
                    for (int seed = 0; seed < 100; seed++)
                    {
                        var deck = Made(chapter.rival.Build(new SeededRandom((ulong)seed), player));
                        Assert.IsTrue(deck.Check().IsValid, chapter.title);
                        CollectionAssert.AllItemsAreUnique(deck.Units);
                        different.Add(string.Join(" ", deck.Units.Select(u => u.Id).OrderBy(id => id)));
                    }
                    Assert.Greater(different.Count, 50, chapter.title + " has no fixed deck");
                }
            }
        }

        /// <summary>Bosses against bosses, and the others against each other: after a boss there is a small breather.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void NoChapterIsWeakerThanTheOneBefore(bool bosses)
        {
            var player = Made(DeckData.Create(_rules.Collection.Units.Take(10), _rules.Collection.Spells.Take(2)));
            var chapters = _rules.Campaign.Chapters.Where(c => c.boss == bosses).ToArray();
            var strength = chapters.Select(c => Strength(c, player)).ToArray();
            for (int i = 1; i < chapters.Length; i++)
            {
                Assert.GreaterOrEqual(chapters[i].rivalHp, chapters[i - 1].rivalHp, chapters[i].title);
                Assert.GreaterOrEqual(chapters[i].highestElite, chapters[i - 1].highestElite, chapters[i].title);
                Assert.GreaterOrEqual(chapters[i].eliteChance, chapters[i - 1].eliteChance, chapters[i].title);
                Assert.Greater(strength[i], strength[i - 1] * 0.97, chapters[i].title + ": attack and HP of an average unit");
            }
            Assert.Greater(strength.Last(), strength[0] * 1.2);
        }

        [Test]
        public void EveryFifthChapterHasABossWhoStandsOut()
        {
            var chapters = _rules.Campaign.Chapters;
            CollectionAssert.AreEqual(new[] { 5, 10, 15, 20 }, Enumerable.Range(1, Chapters).Where(n => chapters[n - 1].boss));
            var player = Made(DeckData.Create(_rules.Collection.Units.Take(10), _rules.Collection.Spells.Take(2)));
            for (int i = 0; i < Chapters; i++)
            {
                if (i > 0) Assert.GreaterOrEqual(chapters[i].rivalLevel, chapters[i - 1].rivalLevel, "the level the player sees never falls");
                if (!chapters[i].boss) continue;
                foreach (int next in new[] { i - 1, i + 1 }.Where(n => n < Chapters))
                {
                    Assert.Greater(chapters[i].rivalHp, chapters[next].rivalHp, chapters[i].title);
                    Assert.Greater(chapters[i].eliteChance, chapters[next].eliteChance, chapters[i].title);
                    Assert.Greater(Strength(chapters[i], player), Strength(chapters[next], player), chapters[i].title);
                }
            }
        }

        /// <summary>Attack and HP of an average unit of the rival, upgrades included.</summary>
        double Strength(CampaignRules.Chapter chapter, DeckData player)
        {
            double upgrades = 0, chance = 1;
            for (int elite = 0; elite <= chapter.highestElite; elite++)
            {
                double stops = elite < chapter.highestElite ? chance * (1 - chapter.eliteChance) : chance;
                upgrades += stops * _rules.Economy.StatMultiplier(elite);
                chance *= chapter.eliteChance;
            }
            return upgrades * Enumerable.Range(0, 300).Average(seed =>
                Made(chapter.rival.Build(new SeededRandom((ulong)seed), player)).Units.Average(u => u.Attack + u.MaxHp));
        }

        // ---- The curve ----

        /// <summary>
        /// Stands in for a person: with <see cref="Care"/> a move is thought through, otherwise it is any move of the usual bot.
        /// A thought through attack finishes the player when that is possible, else it kills the most valuable unit it can.
        /// </summary>
        sealed class Player
        {
            const PlayerSide Me = PlayerSide.One;

            readonly SimpleBot _usual;
            readonly IRandom _random;

            public Player(IRandom random)
            {
                _usual = new SimpleBot(Me, random);
                _random = random;
            }

            public void Act(MatchStateMachine match)
            {
                if (_random.NextDouble() >= Care || !Think(match, match.GetView(Me))) _usual.Act(match);
            }

            /// <summary>False: nothing to think about, or a spell comes first, and those are up to the usual bot.</summary>
            static bool Think(MatchStateMachine match, MatchView view)
            {
                if (view.SpellHand.Any(s => CanCast(s, view))) return false;
                var ready = view.Self.Board.Where(u => u != null && u.CanAttack).OrderBy(u => u.Attack).ToArray();
                if (ready.Length == 0) return PlayStrongest(match, view);
                var enemies = view.Opponent.Board.Where(u => u != null).ToArray();
                if (view.Opponent.PlayerGuarded) return false;
                if (enemies.Length == 0 || ready.Sum(u => u.Attack) >= view.Opponent.PlayerHp)
                    return match.AttackPlayer(Me, ready[0].Id) == CommandResult.Ok;
                var kill = ready.SelectMany(a => enemies.Where(e => e.DamageToKill <= a.Attack).Select(e => (attacker: a, target: e)))
                    .OrderByDescending(k => k.target.Attack + k.target.MaxHp).FirstOrDefault();
                var attacker = kill.attacker ?? ready.Last();
                var target = kill.target ?? enemies.OrderByDescending(e => (double)e.Attack / e.DamageToKill).First();
                return match.AttackUnit(Me, attacker.Id, target.Id) == CommandResult.Ok;
            }

            static bool PlayStrongest(MatchStateMachine match, MatchView view)
            {
                int slot = view.Self.Board.ToList().IndexOf(null);
                var card = view.Hand.Where(u => u.Passive != PassiveType.BoardWipeSelfDamage).OrderByDescending(u => u.Attack + u.MaxHp).FirstOrDefault();
                return slot >= 0 && card != null && match.PlayUnit(Me, card.Id, slot) == CommandResult.Ok;
            }

            static bool CanCast(SpellView spell, MatchView view) => spell.Target == SpellTarget.EnemyUnit ? view.Opponent.Board.Any(u => u != null)
                : spell.Target == SpellTarget.FriendlyUnit ? view.Self.Board.Any(u => u != null)
                : view.Self.PlayerHp * 3 <= view.Self.PlayerMaxHp * 2;
        }

        /// <summary>
        /// A player who goes through the campaign: breaks the first pots, spends what the matches pay on pots, copies and
        /// spells in turn, and tries a chapter again until it is won.
        /// </summary>
        sealed class Career
        {
            const int LongestMatch = 3000;

            readonly ProgressionRules _rules;
            readonly SeededRandom _random;
            readonly bool _upgrades;
            readonly Dictionary<PotatoCardData, (int extra, int elite)> _units = new Dictionary<PotatoCardData, (int, int)>();
            readonly List<SpellCardData> _spells;
            int _medals, _xp, _wish;

            /// <summary>Of all its matches, both sides counted.</summary>
            public int Turns { get; private set; }

            public int Level { get; private set; } = 1;
            public int Upgrades => _units.Values.Sum(u => u.elite);
            public int Owned => _units.Count;
            public int PlayerHp => _rules.Economy.PlayerHp(Level);

            public Career(ProgressionRules rules, int seed, bool upgrades)
            {
                _rules = rules;
                _random = new SeededRandom((ulong)seed);
                _upgrades = upgrades;
                _spells = rules.Collection.Spells.Where(rules.Unlocks.IsOpenAtStart).ToList();
                foreach (var joe in rules.Collection.Units.Where(u => u.IsStoryCard)) _units[joe] = (0, 0);
                for (int i = 0; i < rules.Pots.StarterPots; i++) _units[rules.Pots.Roll(_random, InPots.Where(u => !_units.ContainsKey(u)))] = (0, 0);
            }

            IEnumerable<PotatoCardData> InPots => _rules.Collection.Units.Where(u => !u.IsStoryCard);

            float Value(PotatoCardData unit) => (unit.Attack + unit.MaxHp) * _rules.Economy.StatMultiplier(_units[unit].elite);

            /// <summary>The strongest ten units and every spell.</summary>
            public DeckData Deck() => DeckData.Create(_units.Keys.OrderByDescending(Value).ThenBy(u => u.Id).Take(10), _spells.Take(DeckRules.MaxSpells));

            public PlayerDeck Cards(DeckData deck) => deck.ToPlayerDeck(_rules.Economy, u => _units[u].elite);

            public void Reward(bool won)
            {
                _medals += _rules.Shop.MedalsFor(won);
                AddXp(_rules.Economy.XpFor(won));
                while (Spend()) { }
            }

            void AddXp(int xp)
            {
                _xp += xp;
                while (Level < _rules.Economy.MaxLevel && _xp >= _rules.Economy.XpToNext(Level))
                {
                    _xp -= _rules.Economy.XpToNext(Level);
                    _medals += _rules.Economy.MedalsForLevel(Level);
                    Level++;
                    for (int i = 0; i < _rules.Economy.PotsPerLevel; i++) OpenPot();
                }
            }

            /// <summary>Saves for one thing at a time: a pot, a copy of a unit in the deck, a spell, and so on.</summary>
            bool Spend()
            {
                var spell = _rules.Collection.Spells.Where(s => !_spells.Contains(s)).OrderBy(_rules.Shop.PriceOf).FirstOrDefault();
                var deck = Deck();
                var copy = _upgrades ? deck.Units.Where(u => _rules.Economy.StepAfter(_units[u].elite) != null && _rules.Shop.SourceOf(u) == UnlockSource.ShopOrPot)
                    .OrderBy(u => _rules.Shop.PriceOf(u) * (_rules.Economy.StepAfter(_units[u].elite).copies - _units[u].extra)).FirstOrDefault() : null;
                Object.DestroyImmediate(deck);
                bool wantsCopy = _wish % 3 == 1 && copy != null, wantsSpell = _wish % 3 == 2 && spell != null;
                int price = wantsCopy ? _rules.Shop.PriceOf(copy) : wantsSpell ? _rules.Shop.PriceOf(spell) : _rules.Shop.PotPrice;
                if (_medals < price) return false;
                _medals -= price;
                _wish++;
                if (wantsCopy) Add(copy);
                else if (wantsSpell) _spells.Add(spell);
                else OpenPot();
                return true;
            }

            void OpenPot() => Add(_rules.Pots.Roll(_random, InPots));

            void Add(PotatoCardData unit)
            {
                if (!_units.TryGetValue(unit, out var copies))
                {
                    _units[unit] = (0, 0);
                    return;
                }
                copies.extra++;
                var step = _rules.Economy.StepAfter(copies.elite);
                bool up = _upgrades && step != null && copies.extra >= step.copies;
                _units[unit] = up ? (copies.extra - step.copies, copies.elite + 1) : copies;
                if (up) AddXp(step.xp);
            }

            public bool Play(CampaignRules.Chapter chapter)
            {
                ulong seed = (ulong)_random.NextInt(int.MaxValue);
                var mine = Deck();
                var theirs = chapter.rival.Build(new SeededRandom(seed + 2), mine);
                var luck = new SeededRandom(seed + 3);
                var match = new MatchStateMachine(new MatchConfig(PlayerHp, playerHpTwo: chapter.rivalHp, deployProtection: _rules.Economy.DeployProtection), Cards(mine),
                    theirs.ToPlayerDeck(_rules.Economy, _ => EliteOf(chapter, luck)), seed);
                Object.DestroyImmediate(mine);
                Object.DestroyImmediate(theirs);
                var player = new Player(new SeededRandom(seed + 4));
                var rival = new SimpleBot(PlayerSide.Two, new SeededRandom(seed + 1));
                match.Start((PlayerSide)luck.NextInt(2));
                for (int step = 0; step < LongestMatch && match.Winner == null; step++)
                {
                    if (match.ActiveSide == PlayerSide.One) player.Act(match);
                    else rival.Act(match);
                }
                Turns += match.GetView(PlayerSide.One).TurnNumber;
                return match.Winner == PlayerSide.One;
            }

            static int EliteOf(CampaignRules.Chapter chapter, IRandom random)
            {
                int elite = 0;
                while (elite < chapter.highestElite && random.NextDouble() < chapter.eliteChance) elite++;
                return elite;
            }
        }

        /// <summary>Share of the players who win a chapter at the first try, for each chapter.</summary>
        double[] Curve(int players, bool upgrades)
        {
            const int patience = 12;
            var chapters = _rules.Campaign.Chapters;
            var careers = Enumerable.Range(0, players).Select(i => new Career(_rules, 1 + i, upgrades)).ToArray();
            var first = new double[chapters.Count];
            var text = new StringBuilder(upgrades ? "A player who upgrades" : "A player who never upgrades").AppendLine();
            text.AppendLine(" #  chapter                      1st try  tries  turns  level  units  upgrades");
            for (int i = 0; i < chapters.Count; i++)
            {
                double level = careers.Average(c => c.Level), owned = careers.Average(c => c.Owned), elites = careers.Average(c => c.Upgrades);
                int tries = 0, wins = 0, turns = careers.Sum(c => c.Turns);
                foreach (var career in careers)
                {
                    bool won = false;
                    for (int attempt = 1; attempt <= patience && !won; attempt++)
                    {
                        tries++;
                        won = career.Play(chapters[i]);
                        career.Reward(won);
                        if (won && attempt == 1) wins++;
                    }
                }
                first[i] = (double)wins / players;
                turns = careers.Sum(c => c.Turns) - turns;
                text.AppendLine($"{i + 1,2}  {chapters[i].title,-28} {first[i],6:P0}  {(double)tries / players,5:0.0}  {(double)turns / tries,5:0.0}  {level,5:0.0}  {owned,5:0.0}  {elites,5:0.0}");
            }
            Debug.Log(text);
            return first;
        }

        [Test]
        public void TheCurveIsFair()
        {
            var first = Curve(200, upgrades: true);
            Assert.Greater(first[0], 0.6, "the first chapter is easy");
            Assert.Greater(first.Take(5).Average(), first.Skip(15).Average() + 0.1, "the last ones are harder");
            Assert.Greater(first.Min(), 0.2, "no wall");
            Assert.Less(first.Skip(15).Average(), 0.8);

            // Without the bosses, one block after the other. One chapter alone may be off by some percent, by chance.
            double Block(int from, int to) =>
                Enumerable.Range(from, to - from + 1).Where(n => !_rules.Campaign.Chapters[n - 1].boss).Average(n => first[n - 1]);
            var blocks = new[] { Block(1, 4), Block(6, 9), Block(11, 14), Block(16, 19) };
            for (int i = 1; i < blocks.Length; i++) Assert.Less(blocks[i], blocks[i - 1] + 0.03, $"block {i + 1} is easier than the one before");
            Assert.Less(blocks[2], blocks[0] - 0.05, "harder before the last third too");
            for (int n = 5; n <= Chapters; n += 5) Assert.Less(first[n - 1], first[n - 2] + 0.03, $"the boss of chapter {n} stands out");
        }

        [Test]
        public void UpgradingPays()
        {
            double with = Curve(50, upgrades: true).Skip(12).Average(), without = Curve(50, upgrades: false).Skip(12).Average();
            Assert.Greater(with, without);
        }
    }
}
