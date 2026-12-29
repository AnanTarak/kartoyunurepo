using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PatatesJoe.Core.Tests
{
    /// <summary>
    /// The rival's deck is drawn anew for each match. The cards are the real ones, the settings those of a fresh asset, so
    /// that tuning _Rakip.asset cannot break these tests.
    /// </summary>
    public sealed class RivalDeckTests
    {
        readonly List<Object> _made = new List<Object>();
        RivalDeckRules _rules;
        CardCollection _collection;

        [SetUp]
        public void SetUp()
        {
            _collection = AssetDatabase.LoadAssetAtPath<CardCollection>("Assets/Cards/_Koleksiyon.asset");
            _rules = Made(Set(ScriptableObject.CreateInstance<RivalDeckRules>(), ("collection", _collection)));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var made in _made) Object.DestroyImmediate(made);
            _made.Clear();
        }

        // ---- Helpers ----

        DeckData Player(int units, int spells) => Made(DeckData.Create(_collection.Units.Take(units), _collection.Spells.Take(spells)));

        DeckData Build(RivalDeckRules rules, int seed, DeckData player) => Made(rules.Build(new SeededRandom((ulong)seed), player));

        T Made<T>(T made) where T : Object
        {
            _made.Add(made);
            return made;
        }

        /// <summary>The settings with some of them changed.</summary>
        RivalDeckRules With(params (string field, object value)[] changes) => Made(Set(Object.Instantiate(_rules), changes));

        static T Set<T>(T target, params (string field, object value)[] changes) where T : Object
        {
            var serialized = new SerializedObject(target);
            foreach (var (field, value) in changes)
            {
                var property = serialized.FindProperty(field);
                Assert.IsNotNull(property, field);
                if (value is int i) property.intValue = i;
                else if (value is float f) property.floatValue = f;
                else if (value is Vector2Int v) property.vector2IntValue = v;
                else property.objectReferenceValue = (Object)value;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return target;
        }

        /// <summary>Only these weights: the rarities of the player's deck do not count.</summary>
        static (string, object)[] Weights(float common, float rare, float veryRare, float legendary) => new (string, object)[]
            { ("common", common), ("rare", rare), ("veryRare", veryRare), ("legendary", legendary), ("playerInfluence", 0f) };

        static string Text(DeckData deck) => string.Join(" ", deck.Units.Cast<CardData>().Concat(deck.Spells).Select(c => c.Id).OrderBy(id => id, StringComparer.Ordinal));

        static void AssertValid(DeckData deck)
        {
            Assert.IsTrue(deck.Check().IsValid, $"{deck.Units.Count} units, {deck.Spells.Count} spells");
            CollectionAssert.AllItemsAreUnique(deck.Units);
            CollectionAssert.AllItemsAreUnique(deck.Spells);
            CollectionAssert.AllItemsAreNotNull(deck.Units);
            CollectionAssert.AllItemsAreNotNull(deck.Spells);
        }

        [Test]
        public void TheGamesOwnSettingsAreUsable()
        {
            var rules = AssetDatabase.LoadAssetAtPath<RivalDeckRules>("Assets/Cards/_Rakip.asset");
            Assert.IsNotNull(rules, "run the menu 'Mashed! > 12'");
            for (int seed = 0; seed < 100; seed++) AssertValid(Build(rules, seed, Player(8, 2)));
        }

        [Test]
        public void ThreeThousandDecksAreValidAndDifferentAndLeaveNoCardOut()
        {
            var cards = new HashSet<string>();
            // Against the strongest player nearly every rare card is in the deck, so there is the least to choose from.
            foreach (var (player, different) in new[] { (Player(8, 2), 750), (Player(15, 5), 950), (Strongest(20, 6), 400) })
            {
                var decks = new List<string>();
                for (int seed = 0; seed < 1000; seed++)
                {
                    var deck = Build(_rules, seed, player);
                    AssertValid(deck);
                    decks.Add(Text(deck));
                    cards.UnionWith(decks[seed].Split(' '));
                }
                Debug.Log($"Against {player.Units.Count} units: 1000 decks, {decks.Distinct().Count()} of them different, {Enumerable.Range(1, 999).Count(i => decks[i] == decks[i - 1])} the same twice in a row.");
                Assert.Greater(decks.Distinct().Count(), different, "different decks");
                Assert.LessOrEqual(Enumerable.Range(1, 999).Count(i => decks[i] == decks[i - 1]), 10, "the same deck twice in a row");
            }
            CollectionAssert.AreEquivalent(_collection.InOrder().Where(c => !(c is PotatoCardData unit && unit.IsStoryCard)).Select(c => c.Id), cards, "every card but Joe");
        }

        [Test]
        public void TheSameSeedDrawsTheSameDeck()
        {
            var player = Player(12, 4);
            for (int seed = 0; seed < 50; seed++)
            {
                DeckData first = Build(_rules, seed, player), second = Build(_rules, seed, player);
                CollectionAssert.AreEqual(first.Units, second.Units);
                CollectionAssert.AreEqual(first.Spells, second.Spells);
            }
        }

        // ---- Size ----

        [TestCase(-1, 0)]
        [TestCase(0, 0)]
        [TestCase(-2, 3)]
        public void TheSizeStaysNearThePlayersDeck(int fewer, int more)
        {
            var rules = With(("sizeDifference", new Vector2Int(fewer, more)));
            foreach (var (units, spells) in new[] { (8, 0), (14, 3), (20, 6) })
            {
                var player = Player(units, spells);
                var decks = Enumerable.Range(0, 300).Select(seed => Build(rules, seed, player)).ToArray();
                AssertRange(decks.Select(d => d.Units.Count), Math.Max(8, units + fewer), Math.Min(20, units + more));
                AssertRange(decks.Select(d => d.Spells.Count), Math.Max(0, spells + fewer), Math.Min(6, spells + more));
            }
        }

        [Test]
        public void WithoutThatOptionEverySizeInTheRangeComesUp()
        {
            var rules = With(("sizeDifference", new Vector2Int(-20, 20)), ("units", new Vector2Int(9, 13)), ("spells", new Vector2Int(2, 4)));
            foreach (var player in new[] { Player(8, 6), Player(20, 0) })
            {
                var decks = Enumerable.Range(0, 300).Select(seed => Build(rules, seed, player)).ToArray();
                AssertRange(decks.Select(d => d.Units.Count), 9, 13);
                AssertRange(decks.Select(d => d.Spells.Count), 2, 4);
            }
        }

        [Test]
        public void TheRangeCountsMoreThanThePlayersSize()
        {
            var rules = With(("units", new Vector2Int(12, 14)));
            AssertRange(Enumerable.Range(0, 100).Select(seed => Build(rules, seed, Player(8, 0)).Units.Count), 12, 12);
            AssertRange(Enumerable.Range(0, 100).Select(seed => Build(rules, seed, Player(20, 0)).Units.Count), 14, 14);
        }

        static void AssertRange(IEnumerable<int> values, int from, int to) =>
            CollectionAssert.AreEquivalent(Enumerable.Range(from, to - from + 1), values.Distinct());

        // ---- Keeping up with the player ----

        /// <summary>The rarest cards there are, as a player with the whole collection would take them.</summary>
        DeckData Strongest(int units, int spells) => Made(DeckData.Create(
            _collection.Units.OrderByDescending(u => u.Rarity).Take(units), _collection.Spells.OrderByDescending(s => s.Rarity).Take(spells)));

        DeckData Only(Rarity rarity, int spells = 0) => Made(DeckData.Create(_collection.Units.Where(u => u.Rarity == rarity), _collection.Spells.Take(spells)));

        static int Rarer(IEnumerable<CardData> cards) => cards.Count(c => c.Rarity >= Rarity.VeryRare);

        [Test]
        public void TheRivalGrowsWithThePlayersRareCards()
        {
            // Not twenty: of the 23 units a rival can have, a deck of that size holds nearly every rare one anyway.
            foreach (var player in new[] { Strongest(16, 6), Strongest(10, 3) })
            {
                double Average(float influence, Func<DeckData, IEnumerable<CardData>> cards)
                {
                    var rules = With(("playerInfluence", influence), ("sizeDifference", Vector2Int.zero));
                    return Enumerable.Range(0, 500).Average(seed => Rarer(cards(Build(rules, seed, player))));
                }
                double Units(float influence) => Average(influence, d => d.Units);
                double Spells(float influence) => Average(influence, d => d.Spells);
                Debug.Log($"Very rare and legendary units against {Rarer(player.Units)} of the player's: {Units(0):0.0} at 0, {Units(0.5f):0.0} at 0.5, {Units(1):0.0} at 1.");
                Assert.Greater(Units(0.5f), Units(0) * 1.1, "a big deck has some of the ten even without influence");
                Assert.Greater(Units(1), Units(0.5f) * 1.2);
                Assert.Greater(Units(1), Rarer(player.Units) * 0.85, "nearly as many as the player");
                Assert.Greater(Spells(1), Spells(0) * 1.2);
                Assert.Greater(Spells(1), Rarer(player.Spells) * 0.85);
            }
        }

        [Test]
        public void WithoutInfluenceOnlyTheSizeOfThePlayersDeckMatters()
        {
            var rules = With(("playerInfluence", 0f));
            DeckData weak = Made(DeckData.Create(_collection.Units.OrderBy(u => u.Rarity).Take(10), _collection.Spells.OrderBy(s => s.Rarity).Take(3)));
            for (int seed = 0; seed < 100; seed++) Assert.AreEqual(Text(Build(rules, seed, weak)), Text(Build(rules, seed, Strongest(10, 3))));
        }

        [Test]
        public void AWeakDeckStillMeetsRareCardsNowAndThen()
        {
            var player = Only(Rarity.Common, spells: 2);
            var decks = Enumerable.Range(0, 1000).Select(seed => Build(_rules, seed, player)).ToArray();
            foreach (Rarity rarity in Enum.GetValues(typeof(Rarity))) Assert.IsTrue(decks.Any(d => d.Units.Any(u => u.Rarity == rarity)), rarity.ToString());
        }

        [Test]
        public void ADeckOfOneRarityOrWithoutSpellsIsNoProblem()
        {
            foreach (float influence in new[] { 0.5f, 1 })
                foreach (Rarity rarity in Enum.GetValues(typeof(Rarity)))
                {
                    var player = Only(rarity);
                    var rules = With(("playerInfluence", influence), ("sizeDifference", new Vector2Int(0, 3)));
                    var decks = Enumerable.Range(0, 200).Select(seed => Build(rules, seed, player)).ToArray();
                    foreach (var deck in decks) AssertValid(deck);
                    AssertRange(decks.Select(d => d.Units.Count), Math.Max(8, player.Units.Count), Math.Max(8, player.Units.Count + 3));
                    AssertRange(decks.Select(d => d.Spells.Count), 0, 3);
                    if (influence == 1 && rarity != Rarity.Common)
                        Assert.Greater(decks.Average(d => Count(d, rarity)), player.Units.Count * 0.85, "card for card");
                }
        }

        [Test]
        public void ARarityThatRanOutLeavesItsPlaceToTheOthers()
        {
            // The player has nine rare units, the rival may use only one of them.
            var rares = _collection.Units.Where(u => u.Rarity == Rarity.Rare).ToArray();
            var changes = new List<(string, object)> { ("cards.Array.size", rares.Length - 1), ("sizeDifference", Vector2Int.zero) };
            for (int i = 0; i < rares.Length - 1; i++)
            {
                changes.Add(($"cards.Array.data[{i}].card", rares[i + 1]));
                changes.Add(($"cards.Array.data[{i}].multiplier", 0f));
            }
            var rules = With(changes.ToArray());
            for (int seed = 0; seed < 200; seed++)
            {
                var deck = Build(rules, seed, Only(Rarity.Rare));
                AssertValid(deck);
                Assert.AreEqual(rares.Length, deck.Units.Count, "as large as it should be");
                CollectionAssert.IsNotSubsetOf(rares.Skip(1).Take(1), deck.Units);
                Assert.LessOrEqual(deck.Units.Count(u => u.Rarity == Rarity.Rare), 1);
            }
        }

        // ---- Weights ----

        double Average(RivalDeckRules rules, Func<DeckData, double> value, int units = 8) =>
            Enumerable.Range(0, 1000).Average(seed => value(Build(rules, seed, Player(units, 3))));

        static int Count(DeckData deck, Rarity rarity) => deck.Units.Count(u => u.Rarity == rarity) + deck.Spells.Count(s => s.Rarity == rarity);

        [Test]
        public void MoreWeightOnARarityMeansMoreOfItsCards()
        {
            foreach (Rarity rarity in Enum.GetValues(typeof(Rarity)))
            {
                float Weight(Rarity r) => r == rarity ? 60 : 13;
                var heavy = With(Weights(Weight(Rarity.Common), Weight(Rarity.Rare), Weight(Rarity.VeryRare), Weight(Rarity.Legendary)));
                Assert.Greater(Average(heavy, d => Count(d, rarity)), Average(With(Weights(25, 25, 25, 25)), d => Count(d, rarity)) * 1.2, rarity.ToString());
            }
        }

        [Test]
        public void TheFirstDrawFollowsTheRarityWeightsLikeAPot()
        {
            var rules = With(Weights(70, 20, 8, 2));
            var first = Enumerable.Range(0, 5000).Select(seed => Build(rules, seed, Player(8, 0)).Units[0]).ToArray();
            double Share(Rarity rarity) => first.Count(u => u.Rarity == rarity) / 5000.0;
            Assert.AreEqual(0.70, Share(Rarity.Common), 0.03);
            Assert.AreEqual(0.20, Share(Rarity.Rare), 0.03);
            Assert.AreEqual(0.08, Share(Rarity.VeryRare), 0.02);
            Assert.AreEqual(0.02, Share(Rarity.Legendary), 0.01);
        }

        [Test]
        public void ARarityWithoutWeightStaysOutUnlessTheMinimumNeedsIt()
        {
            var noCommons = With(Weights(0, 10, 10, 10));
            for (int seed = 0; seed < 200; seed++)
            {
                var deck = Build(noCommons, seed, Player(20, 6));
                AssertValid(deck);
                Assert.AreEqual(0, Count(deck, Rarity.Common));
                Assert.AreEqual(_collection.Units.Count(u => u.Rarity != Rarity.Common), deck.Units.Count, "all there are, and no more");
            }

            int legends = _collection.Units.Count(u => u.Rarity == Rarity.Legendary);
            Assert.Less(legends, DeckRules.MinUnits);
            var onlyLegends = With(Weights(0, 0, 0, 1));
            for (int seed = 0; seed < 200; seed++)
            {
                var deck = Build(onlyLegends, seed, Player(20, 6));
                Assert.AreEqual(DeckRules.MinUnits, deck.Units.Count, "filled up to the minimum, not further");
                Assert.AreEqual(legends, deck.Units.Take(legends).Count(u => u.Rarity == Rarity.Legendary), "the weighted cards first");
                Assert.IsTrue(deck.Spells.All(s => s.Rarity == Rarity.Legendary), "spells have no minimum");
            }
        }

        [Test]
        public void TheMultiplierOfACardWorksWithinItsRarity()
        {
            var unit = _collection.Units.First(u => u.Rarity == Rarity.Rare);
            double Share(float multiplier) => Average(With(("cards.Array.size", 1), ("cards.Array.data[0].card", unit),
                ("cards.Array.data[0].multiplier", multiplier), ("synergy", 1f), ("playerInfluence", 0f)), d => d.Units.Contains(unit) ? 1 : 0);
            double usual = Share(1);
            Assert.AreEqual(0, Share(0));
            Assert.Less(Share(0.3f), usual * 0.7);
            Assert.Greater(Share(4), usual * 1.7);
        }

        [Test]
        public void TheSynergyMultiplierBringsMoreSharedGroups()
        {
            double Pairs(DeckData deck) => deck.Units.SelectMany(u => u.SynergyGroups).GroupBy(g => g.Id).Sum(g => g.Count() * (g.Count() - 1) / 2.0);
            double none = Average(With(("synergy", 1f)), Pairs), some = Average(With(("synergy", 1.5f)), Pairs), much = Average(With(("synergy", 4f)), Pairs);
            Debug.Log($"Pairs of units that share a group, in a deck of about 8: {none:0.0} without, {some:0.0} at 1.5, {much:0.0} at 4.");
            Assert.Greater(some, none * 1.05);
            Assert.Greater(much, none * 1.4);
        }

        // ---- What nobody should enter ----

        [Test]
        public void ExtremeSettingsStillGiveValidDecks()
        {
            var settings = new[]
            {
                With(("units", new Vector2Int(-5, 100)), ("spells", new Vector2Int(-3, 99)), ("sizeDifference", new Vector2Int(-1000, 1000))),
                With(("units", new Vector2Int(50, 3)), ("spells", new Vector2Int(9, -9)), ("sizeDifference", new Vector2Int(10, -10)), ("playerInfluence", -3f)),
                With(("units", Vector2Int.zero), ("spells", Vector2Int.zero), ("sizeDifference", new Vector2Int(int.MinValue, int.MaxValue)), ("playerInfluence", 50f)),
                With(Weights(0, 0, 0, 0)),
                With(Weights(-1, -1, -1, -1)),
                With(Weights(float.MaxValue, float.MaxValue, float.MaxValue, float.MaxValue)),
                With(("synergy", 0f)), With(("synergy", -3f)), With(("synergy", float.MaxValue)),
                With(("cards.Array.size", 1), ("cards.Array.data[0].card", _collection.Units[0]), ("cards.Array.data[0].multiplier", float.MaxValue)),
                With(("cards.Array.size", 2)) // Lines that were added and never filled in.
            };
            foreach (var player in new[] { Player(8, 0), Strongest(20, 6), Player(0, 0) })
                for (int i = 0; i < settings.Length; i++)
                    for (int seed = 0; seed < 40; seed++) AssertValid(Build(settings[i], seed, player));
        }

        [Test]
        public void ACollectionThatIsTooSmallIsReported()
        {
            RivalDeckRules From(int units)
            {
                var small = Made(ScriptableObject.CreateInstance<CardCollection>());
                Set(small, ("units.Array.size", units));
                for (int i = 0; i < units; i++) Set(small, ($"units.Array.data[{i}]", _collection.Units[i]));
                return With(("collection", small));
            }

            AssertValid(Build(From(8), 1, Player(20, 6)));
            var error = Assert.Throws<ArgumentException>(() => Build(From(5), 1, Player(20, 6)));
            StringAssert.Contains("at least 8 different cards", error.Message);
            StringAssert.Contains("only 5", error.Message);
        }
    }
}
