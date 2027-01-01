using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>The almanac over the deck builder: what it shows, what it hides, and that the deck does not notice it.</summary>
    public sealed class AlmanacTests
    {
        HubController _hub;
        DeckBuilderView _builder;
        CardCollection _collection;
        PotatoCardData _secret;
        string _deckPath;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // Everything but one unit that shares a synergy with others.
            _collection = AssetDatabase.LoadAssetAtPath<CardCollection>("Assets/Cards/_Koleksiyon.asset");
            _secret = _collection.Unit("astronot");
            TestProfile.Use(new SaveData
            {
                starterPotsOpened = 7,
                unlocked = _collection.Units.Cast<CardData>().Concat(_collection.Spells).Where(c => c != _secret).Select(c => c.Id).ToList()
            });
            _deckPath = Path.Combine(Path.GetTempPath(), "mashed_almanac_" + System.Guid.NewGuid() + ".json");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Hub.unity", new LoadSceneParameters(LoadSceneMode.Single));
            _hub = Object.FindAnyObjectByType<HubController>();
            _hub.Storage = new DeckStorage(_deckPath);
            yield return null;

            _hub.OpenDeckBuilder();
            _builder = _hub.DeckBuilder;
        }

        [TearDown]
        public void TearDown()
        {
            TestProfile.Use(new SaveData { unlockEverything = true });
            File.Delete(_deckPath);
        }

        AlmanacController OpenAlmanac()
        {
            _builder.AlmanacButton.onClick.Invoke();
            return _builder.Almanac;
        }

        [UnityTest]
        public IEnumerator EveryCardIsListedAndOpenOnesHaveAFullPage()
        {
            var almanac = OpenAlmanac();
            yield return null;
            CollectionAssert.AreEquivalent(_collection.Units.Cast<CardData>().Concat(_collection.Spells), almanac.Cards.Select(c => c.Card));
            int all = almanac.Cards.Count;
            StringAssert.StartsWith($"{all - 1} / {all}", almanac.CountText);
            Assert.IsNotNull(EventSystem.current.currentSelectedGameObject.GetComponentInParent<AlmanacController>(), "keyboard focus is in the almanac");

            foreach (var item in almanac.Cards.Where(c => !c.IsLocked))
            {
                almanac.Choose(item.Card);
                string text = almanac.Page.Text;
                StringAssert.Contains(item.Card.DisplayName, text);
                StringAssert.Contains(item.Card.Description, text);
                if (!(item.Card is PotatoCardData unit)) continue;
                StringAssert.Contains(TurkishText.Describe(unit.ToDefinition().Passive, unit.MoonGroup), text, "the passive has a text of its own beside the joke");
                StringAssert.Contains(unit.Attack.ToString(), text);
                StringAssert.Contains(unit.MaxHp.ToString(), text);
                CollectionAssert.AreEqual(unit.SynergyGroups, almanac.Page.Tags.Select(t => t.Group), item.Card.name);
            }
        }

        [UnityTest]
        public IEnumerator ALockedPageGivesAwayTheNameAndNothingElse()
        {
            var almanac = OpenAlmanac();
            almanac.Choose(_secret);
            yield return null;
            Assert.IsTrue(almanac.Page.IsLocked);
            string text = almanac.Page.Text;
            StringAssert.Contains(_secret.DisplayName, text);
            text = WithoutPrice(text);
            StringAssert.DoesNotContain(_secret.Description, text);
            StringAssert.DoesNotContain(_secret.Attack.ToString(), text);
            StringAssert.DoesNotContain(_secret.MaxHp.ToString(), text);
            Assert.IsEmpty(almanac.Page.Tags);

            string tile = string.Join("\n", almanac.Cards.Single(c => c.Card == _secret).GetComponentsInChildren<UnityEngine.UI.Text>().Select(t => t.text));
            tile = WithoutPrice(tile);
            StringAssert.DoesNotContain(_secret.MaxHp.ToString(), tile);
            StringAssert.DoesNotContain(_secret.Description, tile);
        }

        /// <summary>The way to the card is no secret, and its price may be the same number as its health.</summary>
        string WithoutPrice(string text)
        {
            string hint = TurkishText.HowToGet(_secret, _hub.Progress.Rules.Shop);
            StringAssert.Contains(hint, text);
            return text.Replace(hint, "");
        }

        [UnityTest]
        public IEnumerator ALockedExclusiveSaysThatOnlyPotsHaveIt()
        {
            var shop = _hub.Progress.Rules.Shop;
            var exclusives = _collection.Units.Where(u => shop.SourceOf(u) == UnlockSource.PotOnly).ToArray();
            Assert.IsNotEmpty(exclusives);
            TestProfile.Use(new SaveData { starterPotsOpened = 7, unlocked = _collection.Units.Except(exclusives).Select(u => u.Id).ToList() });
            _hub.OpenDeckBuilder();
            var almanac = OpenAlmanac();
            foreach (var card in exclusives)
            {
                almanac.Choose(card);
                yield return null;
                Assert.IsTrue(almanac.Page.IsLocked);
                StringAssert.Contains(TurkishText.PotOnly, almanac.Page.Text);
                _builder.Cards.Single(c => c.Card == card).Button.onClick.Invoke();
                StringAssert.Contains(TurkishText.PotOnly, _builder.Message);
            }
        }

        [UnityTest]
        public IEnumerator HoveringOrClickingASynergyShowsWhoSharesIt()
        {
            var almanac = OpenAlmanac();
            var card = _collection.Units.First(u => u.SynergyGroups.Count > 1 && u != _secret);
            almanac.Choose(card);
            yield return null;
            foreach (bool hover in new[] { true, false })
                foreach (var tag in almanac.Page.Tags.Reverse().ToArray())
                {
                    if (hover) ExecuteEvents.Execute(tag.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
                    else tag.Button.onClick.Invoke();
                    Assert.IsTrue(tag.IsOpen);
                    Assert.AreEqual(1, almanac.Page.Tags.Count(t => t.IsOpen));
                    CollectionAssert.AreEquivalent(_collection.Members(tag.Group).Where(m => m != card), almanac.Page.Thumbs.Select(t => t.Card));
                }

            // A locked member appears too, as a silhouette, and leads to its locked page.
            var friend = _collection.Members(_secret.SynergyGroups[0]).First(m => m != _secret);
            almanac.Choose(friend);
            almanac.Page.Tags.Single(t => t.Group == _secret.SynergyGroups[0]).Button.onClick.Invoke();
            var thumb = almanac.Page.Thumbs.Single(t => t.Card == _secret);
            Assert.IsTrue(thumb.IsLocked);
            thumb.Button.onClick.Invoke();
            Assert.AreEqual(_secret, almanac.Page.Card);
            Assert.IsTrue(almanac.Page.IsLocked);
        }

        [UnityTest]
        public IEnumerator TheUnsavedDeckSurvivesAVisitToTheAlmanac()
        {
            _builder.Toggle(_builder.Deck[0]);
            var before = _builder.Deck.ToArray();
            string count = _builder.UnitCountText;
            var almanac = OpenAlmanac();
            yield return null;
            Assert.IsTrue(almanac.IsOpen);
            Assert.IsFalse(_builder.SaveButton.IsInteractable(), "the builder behind it is out of reach");

            almanac.BackButton.onClick.Invoke();
            yield return null;
            Assert.IsFalse(almanac.IsOpen);
            CollectionAssert.AreEqual(before, _builder.Deck);
            Assert.AreEqual(count, _builder.UnitCountText);
            Assert.IsTrue(_builder.SaveButton.IsInteractable());
            Assert.AreEqual(_builder.AlmanacButton.gameObject, EventSystem.current.currentSelectedGameObject);
        }

        [UnityTest]
        public IEnumerator ALockedCardStaysOutOfTheDeck()
        {
            var tile = _builder.Cards.Single(c => c.Card == _secret);
            Assert.IsTrue(tile.IsLocked);
            tile.Button.onClick.Invoke();
            CollectionAssert.DoesNotContain(_builder.Deck, _secret);
            StringAssert.Contains("kilitli", _builder.Message);

            ExecuteEvents.Execute(tile.gameObject, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Right }, ExecuteEvents.pointerClickHandler);
            Assert.AreEqual(_secret, _builder.Almanac.Page.Card, "the right button opens its page");
            _builder.Almanac.Close();
            yield return null;
        }
    }
}
