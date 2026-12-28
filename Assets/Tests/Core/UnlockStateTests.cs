using NUnit.Framework;
using PatatesJoe.Data;

namespace PatatesJoe.Core.Tests
{
    /// <summary>What a new player owns, against the real rule assets.</summary>
    public sealed class UnlockStateTests : ProgressTestBase
    {
        [Test]
        public void ANewPlayerOwnsNoUnitAndOnlyTheTwoStarterSpells()
        {
            var progress = Open();
            Assert.GreaterOrEqual(Rules.Collection.Units.Count, DeckRules.MinUnits);
            foreach (var unit in Rules.Collection.Units) Assert.IsFalse(progress.Unlocks.IsUnlocked(unit), unit.Id);
            foreach (var spell in Rules.Collection.Spells)
                Assert.AreEqual(spell.Id == "ketcap_roketi" || spell.Id == "sifali_kompost", progress.Unlocks.IsUnlocked(spell), spell.Id);
        }

        [Test]
        public void ADeckFromBeforeTheCollectionIsCopiedOnce()
        {
            string path = System.IO.Path.Combine(Folder, "deck.json"), copy = System.IO.Path.Combine(Folder, "deck.onceki.json");
            var storage = new DeckStorage(path);
            Assert.DoesNotThrow(storage.KeepCopy, "no deck, no copy");
            System.IO.File.WriteAllText(path, "old");
            storage.KeepCopy();
            System.IO.File.WriteAllText(path, "new");
            storage.KeepCopy();
            Assert.AreEqual("old", System.IO.File.ReadAllText(copy));
        }
    }
}
