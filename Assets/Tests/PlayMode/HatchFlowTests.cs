using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Arena;
using PatatesJoe.Audio;
using PatatesJoe.Core;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>
    /// The way of a new player after the field: Joe, seven pots, a deck, a match. And back to the pots after leaving in the
    /// middle.
    /// </summary>
    public sealed class HatchFlowTests
    {
        const int Pots = 7;

        ProgressionRules _rules;
        HatchController _hatch;

        PlayerProgress Progress => GameFlow.Progress(_rules);
        PotatoCardData Joe => _rules.Collection.Units.Single(u => u.IsStoryCard);
        /// <summary>Out of a pot, so without Joe.</summary>
        PotatoCardData[] Owned => _rules.Collection.Units.Where(u => !u.IsStoryCard && Progress.Unlocks.IsUnlocked(u)).ToArray();

        /// <summary>As the field leaves the player: with Joe, and no pot broken.</summary>
        void UseNewRun() => TestProfile.UseSlot(new SaveData { unlocked = { Joe.Id } });

        [SetUp]
        public void SetUp()
        {
            _rules = AssetDatabase.LoadAssetAtPath<ProgressionRules>("Assets/Cards/_Ilerleme.asset");
            Assert.AreEqual(Pots, _rules.Pots.StarterPots);
        }

        [TearDown]
        public void TearDown() => TestProfile.Use(new SaveData { unlockEverything = true });

        static IEnumerator Load(string scene)
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode($"Assets/Scenes/{scene}.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
        }

        static IEnumerator Until(Func<bool> done, string what)
        {
            float deadline = Time.realtimeSinceStartup + 60;
            while (!done())
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, what);
                yield return null;
            }
        }

        IEnumerator EnterHatch()
        {
            yield return Until(() => (_hatch = Object.FindAnyObjectByType<HatchController>()) != null, "the pot scene never opened");
            yield return null;
        }

        static IEnumerator EnterHub()
        {
            yield return Until(() => Object.FindAnyObjectByType<HubController>() != null, "the hub never opened");
            yield return null;
        }

        static HubController Hub => Object.FindAnyObjectByType<HubController>();

        /// <summary>One press whenever the pot takes one, until the page is up and its button works.</summary>
        IEnumerator Break()
        {
            yield return Until(() =>
            {
                if (!_hatch.PageOpen && _hatch.Stage.CanTap) HatchController.Submit();
                return _hatch.PageOpen;
            }, "the pot never broke");
            yield return Until(() => _hatch.NextButton.interactable, "the button never woke up");
        }

        IEnumerator Next()
        {
            _hatch.NextButton.onClick.Invoke();
            yield return Until(() => _hatch == null || !_hatch.PageOpen, "the page never closed");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ANewPlayerGetsSevenPotatoesADeckAndAMatch()
        {
            UseNewRun();
            yield return Load(GameFlow.HubScene);
            Assert.IsFalse(Hub.DeckButton.interactable || Hub.ShopButton.interactable || Hub.MapButton.interactable || Hub.ModesButton.interactable);
            Assert.AreEqual(Hub.Pots.Button.gameObject, EventSystem.current.currentSelectedGameObject);
            Assert.IsEmpty(Owned);
            var spells = _rules.Collection.Spells.Where(Progress.Unlocks.IsUnlocked).ToArray();
            CollectionAssert.AreEquivalent(new[] { "Ketçap Roketi", "Şifalı Kompost" }, spells.Select(s => s.DisplayName));
            Hub.Pots.Button.onClick.Invoke();
            yield return EnterHatch();

            var found = new List<CardData>();
            for (int i = 1; i <= Pots; i++)
            {
                Assert.AreEqual($"Saksı {i} / {Pots}", _hatch.CounterText);
                Assert.AreEqual(i - 1, _hatch.FoundCount);
                yield return Break();
                var card = (PotatoCardData)_hatch.Page.Card;
                found.Add(card);
                Assert.AreEqual(i, _hatch.FoundCount);
                Assert.AreEqual(i, Owned.Length, "saved with the last blow");
                foreach (string line in new[] { card.DisplayName, card.Attack.ToString(), card.MaxHp.ToString(), TurkishText.Describe(card.Rarity) })
                    StringAssert.Contains(line, _hatch.Page.Text);
                CollectionAssert.AreEqual(card.SynergyGroups, _hatch.Page.Tags.Select(t => t.Group));
                Assert.AreEqual(i < Pots ? "Sıradaki saksı" : "Eve dön", _hatch.NextText);
                yield return Next();
            }
            Assert.AreEqual(Pots, found.Distinct().Count());
            CollectionAssert.AreEquivalent(found, Owned);

            yield return EnterHub();
            CollectionAssert.AreEquivalent(spells, _rules.Collection.Spells.Where(Progress.Unlocks.IsUnlocked), "the first spells stay open");
            Assert.IsTrue(Hub.HomeScreen.activeSelf, "home first");
            CollectionAssert.AreEquivalent(found.Append(Joe), Hub.CurrentDeck().Units, "ready to play without building anything");
            Hub.DeckButton.onClick.Invoke();
            var builder = Hub.DeckBuilder;
            Assert.IsTrue(builder.gameObject.activeSelf);
            CollectionAssert.AreEquivalent(found.Append(Joe), builder.Deck.OfType<PotatoCardData>(), "with Joe it is a deck");
            Assert.IsFalse(Hub.Storage.Exists, "nothing is saved behind the player's back");
            Assert.IsTrue(builder.SaveButton.interactable);
            builder.SaveButton.onClick.Invoke();
            Assert.IsTrue(Hub.Storage.Exists);

            builder.BackButton.onClick.Invoke();
            Assert.IsTrue(Hub.DeckButton.interactable && Hub.ShopButton.interactable);
            Hub.MapButton.onClick.Invoke();
            yield return Until(() => Object.FindAnyObjectByType<CampaignController>() != null, "the map never opened");
            yield return null;
            var map = Object.FindAnyObjectByType<CampaignController>();
            map.Stops[0].onClick.Invoke();
            map.Panel.FightButton.onClick.Invoke();
            yield return Until(() => Object.FindAnyObjectByType<MatchController>() != null, "the match never started");
            CollectionAssert.AreEquivalent(found.Append(Joe), GameFlow.PlayerDeck.Units);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator LeavingInTheMiddleLosesNothing()
        {
            UseNewRun();
            yield return Load(GameFlow.HatchScene);
            yield return EnterHatch();
            for (int i = 0; i < 3; i++)
            {
                yield return Break();
                if (i < 2) yield return Next();
            }
            var before = Owned;
            _hatch.LeaveButton.onClick.Invoke(); // The page of the third potato is still open.
            yield return EnterHub();
            StringAssert.Contains("4 saksı", Hub.DeckStatus);

            TestProfile.Restart(); // As after closing the game.
            CollectionAssert.AreEqual(before, Owned);
            Hub.Pots.Button.onClick.Invoke();
            yield return EnterHatch();
            Assert.AreEqual($"Saksı 4 / {Pots}", _hatch.CounterText);
            Assert.AreEqual(3, _hatch.FoundCount);

            // A cracked pot that is left alone is a whole one next time.
            yield return Until(() => _hatch.Stage.CanTap, "no pot");
            HatchController.Submit();
            _hatch.Leave();
            yield return EnterHub();
            Assert.AreEqual(4, Progress.PotsWaiting);
            Assert.AreEqual(3, Owned.Length);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator HammeringNeitherSkipsAPotatoNorOpensTwoPots()
        {
            UseNewRun();
            yield return Load(GameFlow.HatchScene);
            yield return EnterHatch();
            float pageSince = float.MaxValue;
            yield return Until(() =>
            {
                HatchController.Submit(); // Every frame, on and on.
                if (_hatch.PageOpen && pageSince == float.MaxValue) pageSince = Time.realtimeSinceStartup;
                return Time.realtimeSinceStartup > pageSince + 1.5f;
            }, "the pot never broke");
            Assert.IsTrue(_hatch.PageOpen, "the first potato is still there to be looked at");
            Assert.AreEqual(1, Owned.Length);

            yield return Until(() => _hatch.NextButton.interactable, "the button never woke up");
            Assert.AreEqual(_hatch.NextButton.gameObject, EventSystem.current.currentSelectedGameObject);
            _hatch.NextButton.onClick.Invoke();
            _hatch.NextButton.onClick.Invoke();
            yield return Until(() => !_hatch.PageOpen && _hatch.Stage.CanTap, "no second pot");
            Assert.AreEqual($"Saksı 2 / {Pots}", _hatch.CounterText);
            Assert.AreEqual(1, Owned.Length);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ABoughtPotGoesFromTheShopToThePotAndBack()
        {
            TestProfile.UseSlot(new SaveData
            {
                starterPotsOpened = Pots,
                medals = _rules.Shop.PotPrice + 5,
                unlocked = _rules.Collection.Units.Where(u => !u.IsStoryCard).Take(Pots).Append(Joe).Select(u => u.Id).ToList()
            });
            yield return Load(GameFlow.HubScene);
            Hub.ShopButton.onClick.Invoke();
            var shop = Hub.Shop;
            shop.PotButton.onClick.Invoke();
            shop.BuyButton.onClick.Invoke();
            shop.YesButton.onClick.Invoke();
            Assert.AreEqual(5, Progress.Medals);
            Assert.AreEqual(1, Progress.PotsWaiting, "paid for and kept, whatever happens on the way");
            shop.Escape();
            Assert.IsTrue(shop.gameObject.activeSelf, "the way to the pot is not interrupted");

            yield return EnterHatch();
            Assert.AreEqual("Kalan saksı: 1", _hatch.CounterText);
            yield return Break();
            var card = _hatch.Page.Card;
            Assert.AreEqual("Mağazaya dön", _hatch.NextText);
            yield return Next();
            yield return EnterHub();
            Assert.IsTrue(Hub.Shop.gameObject.activeSelf);
            Assert.IsTrue(Hub.Shop.Cards.Single(c => c.Card == card).ShowsCopies);
            Assert.AreEqual(Pots + 1, Owned.Sum(u => 1 + Progress.ExtraCopies(u)));
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ACopyIsAnnouncedAsOne()
        {
            // Everything but one unit has all its copies, so both pots hold that one.
            var unit = _rules.Collection.Units.First(u => u.Rarity == Rarity.Rare);
            TestProfile.Use(new SaveData
            {
                starterPotsOpened = Pots, boughtPots = 2, unlocked = _rules.Collection.Units.Where(u => u != unit).Select(u => u.Id).ToList(),
                copies = _rules.Collection.Units.Where(u => u != unit).Select(u => new CardCopies { id = u.Id, extra = _rules.Economy.CopiesToTop(0) }).ToList()
            });
            yield return Load(GameFlow.HatchScene);
            yield return EnterHatch();
            yield return Break();
            Assert.AreEqual(unit, _hatch.Page.Card);
            Assert.IsFalse(_hatch.Page.Upgrade.isActiveAndEnabled, "a new card is no copy");
            StringAssert.DoesNotContain("kopya", _hatch.RarityText);
            Assert.AreEqual((1, "Kalan saksı: 2"), (_hatch.FoundCount, _hatch.CounterText));
            yield return Next();

            yield return Break();
            Assert.AreEqual(unit, _hatch.Page.Card);
            StringAssert.Contains("kopya", _hatch.RarityText);
            Assert.AreEqual("Kopya! 1 / 1", _hatch.Page.Upgrade.CopiesText);
            StringAssert.Contains("Yükseltilebilir!", _hatch.Page.Upgrade.NoteText);
            Assert.IsFalse(_hatch.Page.Upgrade.UpgradeButton.isActiveAndEnabled, "upgrading is for the almanac");
            Assert.AreEqual((2, "Kalan saksı: 1"), (_hatch.FoundCount, _hatch.CounterText));
            Assert.AreEqual(1, Progress.ExtraCopies(unit));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator WithoutAPotTheSceneGoesBackByItself()
        {
            TestProfile.UseSlot(new SaveData { unlockEverything = true });
            yield return Load(GameFlow.HatchScene);
            yield return EnterHub();
            Assert.IsTrue(Hub.HomeScreen.activeSelf);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator WithoutASlotTheFirstPotsStillMakeADeck()
        {
            // The scene was opened directly in the editor: the old single save, and nobody has met Joe.
            TestProfile.Use(new SaveData { starterPotsOpened = 7, unlocked = _rules.Collection.Units.Where(u => !u.IsStoryCard).Take(7).Select(u => u.Id).ToList() });
            yield return Load(GameFlow.HatchScene);
            yield return EnterHatch();
            Assert.AreEqual("Saksı 8 / 8", _hatch.CounterText);
            yield return Break();
            Assert.AreEqual((8, 0), (Owned.Length, Progress.PotsWaiting));
            Assert.IsFalse(System.IO.Directory.Exists(SaveFile.FolderOf(0)), "no slot is written");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator EveryMomentOfAPotPlaysItsSlot()
        {
            UseNewRun();
            yield return Load(GameFlow.HatchScene);
            yield return EnterHatch();
            var sounds = ScriptableObject.CreateInstance<HatchSounds>();
            var slots = new SerializedObject(sounds);
            Fill(slots, "taps.Array.data[1]", "tap");
            Fill(slots, "cracks.Array.data[0]", "crack 1");
            Fill(slots, "cracks.Array.data[1]", "crack 2");
            foreach (string moment in new[] { "shatter", "reveal" })
                foreach (var (field, rarity) in new[] { ("common", Rarity.Common), ("rare", Rarity.Rare), ("veryRare", Rarity.VeryRare), ("legendary", Rarity.Legendary) })
                    Fill(slots, $"{moment}.{field}", moment + " " + rarity);
            slots.ApplyModifiedPropertiesWithoutUndo();
            var player = new SerializedObject(Object.FindAnyObjectByType<PotSounds>());
            player.FindProperty("sounds").objectReferenceValue = sounds;
            player.ApplyModifiedPropertiesWithoutUndo();
            var played = new List<string>();
            Object.FindAnyObjectByType<AudioManager>().Played += clip => played.Add(clip.name);

            yield return Break();
            var found = ((PotatoCardData)_hatch.Page.Card).Rarity;
            CollectionAssert.AreEqual(new[] { "tap", "crack 1", "tap", "crack 2" }, played.Take(4));
            CollectionAssert.AreEqual(new[] { "shatter " + found, "reveal " + found }, played.Where(name => name.StartsWith("shatter") || name.StartsWith("reveal")));
            Assert.Greater(sounds.TapPitch(0.75f), sounds.TapPitch(0.25f), "a cracked pot sounds higher");
        }

        static void Fill(SerializedObject slots, string field, string clip) =>
            slots.FindProperty(field).objectReferenceValue = AudioClip.Create(clip, 441, 1, 44100, false);
    }
}
