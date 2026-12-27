using System.IO;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;

namespace PatatesJoe.Core.Tests
{
    /// <summary>Deck limits, the saved deck, and the assets the menu and the effects depend on.</summary>
    public sealed class DeckTests
    {
        string _path;
        CardCollection _collection;

        [SetUp]
        public void SetUp()
        {
            _path = Path.Combine(Path.GetTempPath(), "mashed_test_" + System.Guid.NewGuid() + ".json");
            _collection = AssetDatabase.LoadAssetAtPath<CardCollection>("Assets/Cards/_Koleksiyon.asset");
            Assert.IsNotNull(_collection, "run the menu 'Mashed! > 6'");
        }

        [TearDown]
        public void TearDown() => File.Delete(_path);

        DeckData Deck(int units, int spells) => DeckData.Create(_collection.Units.Take(units), _collection.Spells.Take(spells));

        [TestCase(7, 0, false)]
        [TestCase(8, 0, true)]
        [TestCase(20, 6, true)]
        [TestCase(21, 6, false)]
        [TestCase(8, 7, false)]
        [TestCase(0, 0, false)]
        public void DeckLimits(int units, int spells, bool valid) => Assert.AreEqual(valid, DeckRules.Check(units, spells).IsValid);

        [Test]
        public void CheckCountsWhatIsMissingAndWhatIsTooMuch()
        {
            var small = DeckRules.Check(5, 7);
            Assert.AreEqual((3, 0, 1), (small.MissingUnits, small.ExtraUnits, small.ExtraSpells));
            Assert.AreEqual(2, DeckRules.Check(22, 0).ExtraUnits);
        }

        [Test]
        public void SavedDeckComesBackTheSame()
        {
            var storage = new DeckStorage(_path);
            Assert.IsNull(storage.Load(_collection), "nothing saved yet");
            var deck = Deck(9, 3);
            Assert.IsTrue(storage.Save(deck));
            var loaded = storage.Load(_collection);
            CollectionAssert.AreEqual(deck.Units, loaded.Units);
            CollectionAssert.AreEqual(deck.Spells, loaded.Spells);
        }

        [Test]
        public void AnInvalidDeckIsNotSavedAndTheOldOneStays()
        {
            var storage = new DeckStorage(_path);
            storage.Save(Deck(8, 2));
            Assert.IsFalse(storage.Save(Deck(7, 2)));
            Assert.AreEqual(8, storage.Load(_collection).Units.Count);
        }

        [Test]
        public void ADamagedFileIsNoDeckAndUnknownCardsAreLeftOut()
        {
            var storage = new DeckStorage(_path);
            storage.Save(Deck(8, 1));
            File.WriteAllText(_path, File.ReadAllText(_path).Replace(_collection.Units[0].Id, "silinmis_kart"));
            Assert.AreEqual(7, storage.Load(_collection).Units.Count);

            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true; // It may say so in the console.
            File.WriteAllText(_path, "{ not a deck");
            Assert.IsNull(storage.Load(_collection));
        }

        [Test]
        public void CollectionHoldsEveryCard()
        {
            CollectionAssert.AreEquivalent(All<PotatoCardData>(), _collection.Units);
            CollectionAssert.AreEquivalent(All<SpellCardData>(), _collection.Spells);
        }

        [TestCase("PlayerDeck")]
        [TestCase("OpponentDeck")]
        public void DecksInTheProjectAreValid(string deck) =>
            Assert.IsTrue(AssetDatabase.LoadAssetAtPath<DeckData>($"Assets/Cards/Decks/{deck}.asset").Check().IsValid);

        [Test]
        public void EveryUnitHasItsOwnEffectsAndPassivesFallBackToTheirs()
        {
            var units = All<PotatoCardData>();
            var library = All<UnitVfxLibrary>().Single();
            foreach (var unit in units)
            {
                var vfx = library.For(unit);
                Assert.IsNotNull(vfx, unit.Id);
                Assert.IsNotNull(vfx.HitEffect, unit.Id + " needs a hit effect");
                Assert.IsNotNull(vfx.DeathEffect, unit.Id + " needs a death effect");
                if (vfx.AttackStyle == AttackStyle.Throw) Assert.IsNotNull(vfx.Projectile, unit.Id + " throws nothing");
                if (unit.PassiveType != PassiveType.None) Assert.IsNotNull(vfx.PassiveEffect, unit.Id + " needs a passive effect");
            }
            Assert.AreEqual(units.Length, units.Select(library.For).Distinct().Count(), "no two units share their effects");

            // A new card without a VFX of its own.
            var sniper = units.First(u => u.PassiveType == PassiveType.InterceptProjectile);
            var copy = Object.Instantiate(sniper);
            var serialized = new SerializedObject(copy);
            serialized.FindProperty("vfx").objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.AreSame(sniper.Vfx, library.For(copy));
            Object.DestroyImmediate(copy);
        }

        static T[] All<T>() where T : Object => AssetDatabase.FindAssets("t:" + typeof(T).Name)
            .Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
    }
}
