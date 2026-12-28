using System.Collections;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core;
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
    /// <summary>Upgrading a card on its almanac page, and what the page shows of it in the match.</summary>
    public sealed class UpgradeTests
    {
        ProgressionRules _rules;
        PotatoCardData _unit, _locked;
        MainMenu _menu;

        AlmanacController Almanac => _menu.DeckBuilder.Almanac;
        CardPage Page => Almanac.Page;

        [SetUp]
        public void SetUp()
        {
            _rules = AssetDatabase.LoadAssetAtPath<ProgressionRules>("Assets/Cards/_Ilerleme.asset");
            _unit = _rules.Collection.Unit("zombi");
            _locked = _rules.Collection.Unit("astronot");
        }

        [TearDown]
        public void TearDown() => TestProfile.Use(new SaveData { unlockEverything = true });

        IEnumerator Open(int extra, int elite = 0, int xp = 0)
        {
            TestProfile.Use(new SaveData
            {
                starterPotsOpened = 8, xp = xp, unlocked = _rules.Collection.Units.Where(u => u != _locked).Select(u => u.Id).ToList(),
                copies = { new CardCopies { id = _unit.Id, extra = extra, elite = elite } }
            });
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MainMenu.unity", new LoadSceneParameters(LoadSceneMode.Single));
            _menu = Object.FindAnyObjectByType<MainMenu>();
            yield return null;
            _menu.OpenDeckBuilder();
            _menu.DeckBuilder.OpenAlmanac(_unit);
        }

        static string[] Numbers(PotatoCardData unit, float factor) =>
            new[] { unit.Attack, unit.MaxHp }.Select(n => Mathf.RoundToInt(n * factor).ToString()).ToArray();

        void AssertPage(float factor, int stars)
        {
            foreach (string number in Numbers(_unit, factor)) StringAssert.Contains(number, Page.Text);
            Assert.AreEqual(stars, Page.Stars.Reached);
        }

        [UnityTest]
        public IEnumerator ThePlayerUpgradesUntilTheTop()
        {
            yield return Open(9, xp: 400);
            var factors = new[] { 1, 1.5f, 2, 2.5f };
            var copies = new[] { "Kopya 9 / 1", "Kopya 8 / 3", "Kopya 5 / 5" };
            for (int i = 0; i < 3; i++)
            {
                AssertPage(factors[i], i);
                Assert.AreEqual(copies[i], Page.Upgrade.CopiesText);
                foreach (string number in Numbers(_unit, factors[i]).Concat(Numbers(_unit, factors[i + 1]))) StringAssert.Contains(number, Page.Upgrade.NumbersText);
                Assert.IsTrue(Page.Upgrade.UpgradeButton.IsInteractable());
                Page.Upgrade.UpgradeButton.onClick.Invoke();
                StringAssert.Contains(new[] { "+150 XP", "+300 XP", "+600 XP" }[i], Page.Upgrade.NoteText);
                Assert.AreEqual(i == 0, Page.Upgrade.NoteText.Contains("Seviye 2"), Page.Upgrade.NoteText);
                yield return null;
                var focused = EventSystem.current.currentSelectedGameObject;
                Assert.IsTrue(focused != null && focused.transform.IsChildOf(Almanac.transform), "the keyboard is not lost");
            }
            AssertPage(2.5f, 3);
            Assert.AreEqual("En yüksek kademe", Page.Upgrade.CopiesText);
            Assert.IsFalse(Page.Upgrade.UpgradeButton.isActiveAndEnabled);

            GameFlow.Reset(); // As after closing the game.
            Assert.AreEqual((3, 0), (_menu.Progress.EliteOf(_unit), _menu.Progress.ExtraCopies(_unit)));
        }

        [UnityTest]
        public IEnumerator WithoutCopiesTheButtonSleepsAndThePageSaysWhy()
        {
            yield return Open(1, 1);
            AssertPage(1.5f, 1);
            Assert.AreEqual("Kopya 1 / 3", Page.Upgrade.CopiesText);
            StringAssert.Contains("2 kopya daha gerekli", Page.Upgrade.NoteText);
            Assert.IsFalse(Page.Upgrade.UpgradeButton.IsInteractable());

            foreach (var card in new CardData[] { _locked, _rules.Collection.Spells[0] })
            {
                Almanac.Choose(card);
                Assert.IsFalse(Page.Upgrade.isActiveAndEnabled, card.Id);
                Assert.IsFalse(Page.Stars.isActiveAndEnabled, card.Id);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator InAMatchThePageComparesWithTheUpgradedCard()
        {
            yield return Open(0, 2);
            GameFlow.Progress(_rules);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Match.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var page = Object.FindAnyObjectByType<MatchHud>().Inspect.Page;
            var definition = _unit.ToDefinition(2, _rules.Economy.StatMultiplier(2));
            var match = new MatchStateMachine(new MatchConfig(), new PlayerDeck(Enumerable.Repeat(definition, 8).ToArray(), new SpellDefinition[0]),
                new PlayerDeck(Enumerable.Repeat(definition, 8).ToArray(), new SpellDefinition[0]), 1);
            match.Start();
            page.Show(_unit, match.GetView(PlayerSide.One).Hand[0], "Elinde");
            foreach (string number in Numbers(_unit, 2)) StringAssert.Contains(number, page.Text);
            Assert.AreEqual("Elinde", page.StateText, "nothing raised it above the card");
            Assert.AreEqual(2, page.Stars.Reached);
            Assert.IsFalse(page.Upgrade.isActiveAndEnabled);
        }
    }
}
