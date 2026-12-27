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
        MainMenu _menu;
        DeckBuilderView _builder;
        UnlockRules _rules;
        CardCollection _collection;
        PotatoCardData _secret;
        string _deckPath, _unlockPath;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            GameFlow.Reset();
            _deckPath = Path.Combine(Path.GetTempPath(), "mashed_almanac_" + System.Guid.NewGuid() + ".json");
            _unlockPath = _deckPath + ".unlocks";
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MainMenu.unity", new LoadSceneParameters(LoadSceneMode.Single));
            _menu = Object.FindAnyObjectByType<MainMenu>();
            _menu.Storage = new DeckStorage(_deckPath);
            yield return null;

            // Locked: a card outside the default deck that shares a synergy with another card.
            _collection = AssetDatabase.LoadAssetAtPath<CardCollection>("Assets/Cards/_Koleksiyon.asset");
            var deck = _menu.CurrentDeck();
            _secret = _collection.Units.First(u => !deck.Units.Contains(u) && u.SynergyGroups.Any(g => _collection.Members(g).Any(m => deck.Units.Contains(m))));
            _rules = ScriptableObject.CreateInstance<UnlockRules>();
            Lock(_secret);
            _menu.OpenDeckBuilder();
            _builder = _menu.DeckBuilder;
        }

        void Lock(params CardData[] cards)
        {
            var serialized = new SerializedObject(_rules);
            var list = serialized.FindProperty("lockedAtStart");
            list.arraySize = cards.Length;
            for (int i = 0; i < cards.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = cards[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            _menu.Unlocks = new UnlockState(_rules, _unlockPath);
        }

        [TearDown]
        public void TearDown()
        {
            GameFlow.Reset();
            Object.DestroyImmediate(_rules);
            File.Delete(_deckPath);
            File.Delete(_unlockPath);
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
            StringAssert.DoesNotContain(_secret.Description, text);
            StringAssert.DoesNotContain(_secret.Attack.ToString(), text);
            StringAssert.DoesNotContain(_secret.MaxHp.ToString(), text);
            Assert.IsEmpty(almanac.Page.Tags);

            string tile = string.Join("\n", almanac.Cards.Single(c => c.Card == _secret).GetComponentsInChildren<UnityEngine.UI.Text>().Select(t => t.text));
            StringAssert.DoesNotContain(_secret.MaxHp.ToString(), tile);
            StringAssert.DoesNotContain(_secret.Description, tile);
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
            Assert.IsFalse(File.Exists(_unlockPath), "nothing new, nothing written");
        }

        [UnityTest]
        public IEnumerator ALockedCardStaysOutOfTheDeckUnlessItIsInThereAlready()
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

            // A deck from before the almanac: the card is owned, and stays so after it leaves the deck.
            var deck = _menu.CurrentDeck();
            Assert.IsTrue(_menu.Storage.Save(DeckData.Create(deck.Units.Take(9).Append(_secret), deck.Spells)));
            _menu.OpenDeckBuilder();
            Assert.IsFalse(tile.IsLocked);
            _builder.Toggle(_secret);
            _builder.SaveButton.onClick.Invoke();
            Assert.IsTrue(new UnlockState(_rules, _unlockPath).IsUnlocked(_secret));
        }
    }
}
