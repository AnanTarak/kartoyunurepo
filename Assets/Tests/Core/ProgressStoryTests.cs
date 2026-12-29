using System.Linq;
using NUnit.Framework;
using PatatesJoe.Data;
using UnityEditor;

namespace PatatesJoe.Core.Tests
{
    /// <summary>Patates Joe is part of the story: he comes once, from nowhere else, and stays as he is.</summary>
    public sealed class ProgressStoryTests : ProgressTestBase
    {
        [Test]
        public void HeIsTheOnlyOneAndTheFirstPotsAreSeven()
        {
            Assert.AreEqual("patates_joe", Joe.Id);
            Assert.AreEqual(7, Rules.Pots.StarterPots);
        }

        [Test]
        public void HeJoinsOnceAndWithSevenPotsItIsADeck()
        {
            int told = 0;
            var progress = Open();
            progress.Changed += () => told++;
            Assert.AreEqual(8, progress.PotsWaiting, "without him there is a pot more");
            Assert.IsTrue(progress.JoinStory());
            Assert.IsFalse(progress.JoinStory());
            Assert.IsFalse(Open().JoinStory(), "also after closing the game");
            Assert.AreEqual((1, 7), (told, Open().PotsWaiting));
            Assert.AreEqual(1, Saved.unlocked.Count(id => id == Joe.Id));
            Assert.AreEqual(0, Saved.copies.Count);
            progress = Open();
            while (progress.OpenPot() is PotatoCardData card) Assert.AreNotEqual(Joe, card);
            Assert.AreEqual(8, Rules.Collection.Units.Count(progress.Unlocks.IsUnlocked));
        }

        [Test]
        public void NeitherShopNorPotsHaveHim([Values] bool owned)
        {
            var save = new SaveData { starterPotsOpened = 7, starterDone = true, medals = 1000000, unlocked = Rules.Collection.Units.Where(u => u != Joe).Take(8).Select(u => u.Id).ToList() };
            if (owned) save.unlocked.Add(Joe.Id);
            Saved = save;
            var progress = Open();
            Assert.AreEqual((BuyResult.StoryOnly, BuyResult.StoryOnly), (progress.Check(Joe), progress.Buy(Joe)));
            Assert.AreEqual(1000000, progress.Medals);
            while (progress.BuyPot() == BuyResult.Ok) Assert.AreNotEqual(Joe, progress.OpenPot());
            Assert.AreEqual(BuyResult.CopiesFull, progress.CheckPot(), "until every other copy is out");
            Assert.AreEqual((owned, 0), (progress.Unlocks.IsUnlocked(Joe), progress.ExtraCopies(Joe)));
        }

        [Test]
        public void NothingMakesHimStrongerWhateverAnOldFileSays()
        {
            Saved = new SaveData
            {
                starterPotsOpened = 8, starterDone = true, unlocked = Rules.Collection.Units.Select(u => u.Id).ToList(),
                copies = { new CardCopies { id = Joe.Id, elite = 3, extra = 9 } }
            };
            var progress = Open();
            Assert.AreEqual((0, 0), (progress.EliteOf(Joe), progress.ExtraCopies(Joe)));
            Assert.AreEqual((UpgradeResult.Story, UpgradeResult.Story), (progress.CheckUpgrade(Joe), progress.Upgrade(Joe, out var gain)));
            Assert.AreEqual((0, 0), (gain.Xp, progress.Xp));
            var deck = DeckData.Create(new[] { Joe }, new SpellCardData[0]);
            var definition = deck.ToPlayerDeck(Rules.Economy, progress.EliteOf).Units.Single();
            UnityEngine.Object.DestroyImmediate(deck);
            Assert.AreEqual((Joe.Attack, Joe.MaxHp, 0), (definition.Attack, definition.MaxHp, definition.Elite));
        }

        [Test]
        public void NoRivalHasHimNotEvenAFixedDeckOrOneOfAChapter()
        {
            var mine = DeckData.Create(Rules.Collection.Units.Take(12), Rules.Collection.Spells.Take(3));
            foreach (var rival in AssetDatabase.FindAssets("t:RivalDeckRules").Select(g => AssetDatabase.LoadAssetAtPath<RivalDeckRules>(AssetDatabase.GUIDToAssetPath(g)))
                         .Concat(Rules.Campaign.Chapters.Select(c => c.rival)).Distinct())
                for (int seed = 0; seed < 200; seed++)
                {
                    var theirs = rival.Build(new SeededRandom((ulong)seed), mine);
                    Assert.IsFalse(theirs.Units.Any(u => u.IsStoryCard), rival.name);
                    UnityEngine.Object.DestroyImmediate(theirs);
                }

            var fixedDeck = DeckData.Create(Rules.Collection.Units.Take(12).Append(Joe).Distinct(), Rules.Collection.Spells.Take(3));
            var cleaned = RivalDeckRules.WithoutStory(fixedDeck);
            CollectionAssert.AreEqual(fixedDeck.Units.Where(u => u != Joe), cleaned.Units);
            CollectionAssert.AreEqual(fixedDeck.Spells, cleaned.Spells);
            Assert.IsTrue(fixedDeck.Units.Contains(Joe), "the asset itself is not changed");
        }
    }
}
