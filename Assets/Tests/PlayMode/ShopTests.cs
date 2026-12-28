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
    /// <summary>What the shop sells, what it keeps back, and that it takes exactly what it says.</summary>
    public sealed class ShopTests
    {
        ProgressionRules _rules;
        MainMenu _menu;

        ShopView Shop => _menu.Shop;
        PlayerProgress Progress => _menu.Progress;
        static GameObject Focused => EventSystem.current.currentSelectedGameObject;

        [SetUp]
        public void SetUp() => _rules = AssetDatabase.LoadAssetAtPath<ProgressionRules>("Assets/Cards/_Ilerleme.asset");

        [TearDown]
        public void TearDown() => TestProfile.Use(new SaveData { unlockEverything = true });

        /// <summary>A player who has broken the first pots and found only potatoes that are sold as well.</summary>
        SaveData Beginner(int medals, int boughtPots = 0) => new SaveData
        {
            starterPotsOpened = _rules.Pots.StarterPots,
            boughtPots = boughtPots,
            medals = medals,
            unlocked = _rules.Collection.Units.Where(u => !IsExclusive(u)).Take(_rules.Pots.StarterPots).Select(u => u.Id).ToList()
        };

        bool IsExclusive(CardData card) => _rules.Shop.SourceOf(card) == UnlockSource.PotOnly;

        IEnumerator Open(SaveData save)
        {
            TestProfile.Use(save);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MainMenu.unity", new LoadSceneParameters(LoadSceneMode.Single));
            _menu = Object.FindAnyObjectByType<MainMenu>();
            yield return null;
            _menu.ShopButton.onClick.Invoke();
            yield return null;
        }

        ShopCard Item(CardData card) => Shop.Cards.Single(c => c.Card == card);

        /// <summary>The first unit on sale that the player does not own yet.</summary>
        PotatoCardData OnSale(SaveData save) => _rules.Collection.Units.First(u => !IsExclusive(u) && !save.unlocked.Contains(u.Id));

        [UnityTest]
        public IEnumerator EveryCardIsThereWithItsPriceAndTheBalanceIsShown()
        {
            var save = Beginner(1250);
            yield return Open(save);
            Assert.AreEqual("1.250", Shop.MedalText);
            CollectionAssert.AreEquivalent(_rules.Collection.Units.Cast<CardData>().Concat(_rules.Collection.Spells), Shop.Cards.Select(c => c.Card));
            foreach (var item in Shop.Cards)
            {
                Assert.AreEqual(Progress.Check(item.Card), item.State, item.Card.name);
                if (item.State == BuyResult.AlreadyOwned) StringAssert.Contains("Sende", item.TagText);
                else if (item.State != BuyResult.PotOnly) StringAssert.Contains(TurkishText.Number(_rules.Shop.PriceOf(item.Card)), item.TagText);
            }
        }

        [UnityTest]
        public IEnumerator ExclusivesHaveABadgeAndCannotBeBoughtForAnyMoney()
        {
            yield return Open(Beginner(1000000));
            var exclusives = Shop.Cards.Where(c => IsExclusive(c.Card)).ToArray();
            Assert.IsNotEmpty(exclusives);
            foreach (var item in exclusives)
            {
                Assert.IsTrue(item.IsSilhouette);
                StringAssert.Contains(TurkishText.PotOnly, item.TagText);
                Shop.Choose(item.Card);
                Assert.IsTrue(Shop.Page.IsLocked);
                StringAssert.Contains(TurkishText.PotOnly, Shop.Page.Text);
                StringAssert.DoesNotContain(item.Card.Description, Shop.Page.Text);
                Assert.IsFalse(Shop.BuyButton.interactable);
                Shop.YesButton.onClick.Invoke(); // Not reachable for the player. Even so nothing may be sold.
                Assert.IsFalse(Progress.Unlocks.IsUnlocked(item.Card));
            }
            Assert.AreEqual(1000000, Progress.Medals);
            CollectionAssert.AreEquivalent(exclusives.Select(c => c.Card), Shop.Pot.Exclusives.Select(t => t.Card), "the pot says what only it holds");
        }

        [UnityTest]
        public IEnumerator BuyingTakesThePriceAndOpensTheCardEverywhereAtOnce()
        {
            var save = Beginner(0);
            var card = OnSale(save);
            save.medals = _rules.Shop.PriceOf(card) + 7;
            yield return Open(save);
            Assert.IsFalse(Item(card).IsSilhouette, "what is on sale is shown openly");
            Shop.Choose(card);
            StringAssert.Contains(card.MaxHp.ToString(), Shop.Page.Text);
            Shop.BuyButton.onClick.Invoke();
            Assert.IsTrue(Shop.Asks);
            Assert.AreEqual(_rules.Shop.PriceOf(card) + 7, Progress.Medals, "asking costs nothing");
            Shop.YesButton.onClick.Invoke();
            Assert.AreEqual(7, Progress.Medals);
            Assert.AreEqual(BuyResult.AlreadyOwned, Item(card).State);
            Assert.IsFalse(Shop.BuyButton.interactable);
            Assert.IsTrue(Focused.transform.IsChildOf(Shop.transform));
            yield return new WaitForSeconds(1);
            Assert.AreEqual("7", Shop.MedalText);

            Shop.BackButton.onClick.Invoke();
            Assert.AreEqual("7", _menu.MedalText);
            _menu.OpenDeckBuilder();
            Assert.IsFalse(_menu.DeckBuilder.Cards.Single(c => c.Card == card).IsLocked);
            _menu.DeckBuilder.OpenAlmanac(card);
            Assert.IsFalse(_menu.DeckBuilder.Almanac.Page.IsLocked);
            Assert.IsFalse(_menu.DeckBuilder.Almanac.Cards.Single(c => c.Card == card).IsLocked);

            GameFlow.Reset(); // As after closing the game.
            Assert.AreEqual(7, Progress.Medals);
            Assert.IsTrue(Progress.Unlocks.IsUnlocked(card));
        }

        [UnityTest]
        public IEnumerator WhatIsTooExpensiveIsRefusedAndTheShopSaysWhatIsMissing()
        {
            var save = Beginner(0);
            var card = OnSale(save);
            save.medals = _rules.Shop.PriceOf(card) - 3;
            yield return Open(save);
            StringAssert.Contains("3 eksik", Item(card).TagText);
            Shop.Choose(card);
            Shop.BuyButton.onClick.Invoke();
            Assert.IsFalse(Shop.Asks);
            StringAssert.Contains("3 eksik", Shop.Status);
            Assert.AreEqual(save.medals, Progress.Medals);
            Assert.IsFalse(Progress.Unlocks.IsUnlocked(card));
        }

        [UnityTest]
        public IEnumerator ADoublePressBuysNothing()
        {
            var save = Beginner(100000);
            yield return Open(save);
            Shop.Choose(OnSale(save));
            EventSystem.current.SetSelectedGameObject(Shop.BuyButton.gameObject);
            HatchController.Submit();
            Assert.IsTrue(Shop.Asks);
            HatchController.Submit();
            Assert.IsFalse(Shop.Asks, "the second press lands on the answer no");
            Assert.AreEqual(100000, Progress.Medals);
        }

        [UnityTest]
        public IEnumerator TheFocusIsInTheShopAndEscapeGoesBackStepByStep()
        {
            var save = Beginner(100000);
            yield return Open(save);
            Assert.IsTrue(Focused.transform.IsChildOf(Shop.transform));
            Shop.Choose(OnSale(save));
            Shop.BuyButton.onClick.Invoke();
            Assert.AreEqual(Shop.NoButton.gameObject, Focused);
            Shop.Escape();
            Assert.IsFalse(Shop.Asks);
            Assert.IsTrue(Shop.gameObject.activeSelf);
            Assert.AreEqual(Shop.BuyButton.gameObject, Focused);
            Shop.Escape();
            Assert.IsFalse(Shop.gameObject.activeSelf);
            Assert.AreEqual(_menu.PlayButton.gameObject, Focused);
        }

        [UnityTest]
        public IEnumerator ThePotPageShowsTheOddsOfThisMoment()
        {
            // Every common potato is owned, so the others share its part.
            var save = Beginner(0, 1);
            save.unlocked = save.unlocked.Union(_rules.Collection.Units.Where(u => u.Rarity == Rarity.Common).Select(u => u.Id)).ToList();
            yield return Open(save);
            Assert.AreEqual("%0", Shop.Pot.ChanceText(Rarity.Common));
            var left = Progress.UnitsInPots.ToArray();
            float sum = new[] { Rarity.Common, Rarity.Rare, Rarity.VeryRare, Rarity.Legendary }.Sum(r => _rules.Pots.ChanceOf(r, left));
            Assert.AreEqual(1, sum, 0.0001f);
            Assert.IsTrue(Shop.Pot.OffersToBreak, "one is paid for and still whole");
            StringAssert.Contains("eksik", Shop.Status);
        }

        [UnityTest]
        public IEnumerator WithEveryPotatoOwnedThereIsNoPotToBuy()
        {
            var save = Beginner(100000);
            save.unlocked = _rules.Collection.Units.Select(u => u.Id).ToList();
            yield return Open(save);
            Shop.PotButton.onClick.Invoke();
            Assert.IsFalse(Shop.BuyButton.interactable);
            Assert.IsFalse(Shop.Pot.OffersToBreak);
            StringAssert.Contains("Bütün patatesler sende", Shop.Status);
        }
    }
}
