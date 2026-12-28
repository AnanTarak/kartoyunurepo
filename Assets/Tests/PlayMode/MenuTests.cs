using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>The way from the title screen through the deck builder into a match and back.</summary>
    public sealed class MenuTests
    {
        MainMenu _menu;
        string _path;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            GameFlow.Reset();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MainMenu.unity", new LoadSceneParameters(LoadSceneMode.Single));
            Bind();
        }

        void Bind()
        {
            _path = _path ?? Path.Combine(Path.GetTempPath(), "mashed_menu_" + System.Guid.NewGuid() + ".json");
            _menu = Object.FindAnyObjectByType<MainMenu>();
            _menu.Storage = new DeckStorage(_path); // Never the player's own file.
        }

        [TearDown]
        public void TearDown()
        {
            GameFlow.Reset();
            Time.timeScale = 1;
            File.Delete(_path);
            File.Delete(Path.ChangeExtension(_path, ".onceki.json"));
            TestProfile.Use(new SaveData { unlockEverything = true });
        }

        IEnumerator Reload(SaveData save)
        {
            TestProfile.Use(save);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MainMenu.unity", new LoadSceneParameters(LoadSceneMode.Single));
            Bind();
            yield return null;
        }

        static IEnumerator WaitFor<T>() where T : Object
        {
            float deadline = Time.realtimeSinceStartup + 20;
            while (Object.FindAnyObjectByType<T>() == null)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, typeof(T).Name + " never appeared");
                yield return null;
            }
            yield return null;
        }

        DeckBuilderView OpenBuilder()
        {
            _menu.OpenDeckBuilder();
            return _menu.DeckBuilder;
        }

        void Keep(DeckBuilderView builder, int units)
        {
            foreach (var card in builder.Deck.OfType<PotatoCardData>().Skip(units).ToArray()) builder.Toggle(card);
        }

        [UnityTest]
        public IEnumerator EveryScreenOpensWithSomethingFocused()
        {
            yield return null;
            Assert.AreEqual(_menu.PlayButton.gameObject, EventSystem.current.currentSelectedGameObject);
            var builder = OpenBuilder();
            Assert.IsTrue(EventSystem.current.currentSelectedGameObject.transform.IsChildOf(builder.transform));
        }

        [UnityTest]
        public IEnumerator ANewPlayerCanOnlyBreakPotsAndTheOldDeckIsKept()
        {
            _menu.Storage.Save(_menu.CurrentDeck()); // From before the collection.
            string old = File.ReadAllText(_path);
            yield return Reload(new SaveData());
            Assert.AreEqual(_menu.PlayButton.gameObject, EventSystem.current.currentSelectedGameObject);
            StringAssert.Contains("Saksıları Kır", _menu.PlayButton.GetComponentInChildren<UnityEngine.UI.Text>().text);
            Assert.IsFalse(_menu.DeckButton.interactable);
            Assert.IsFalse(_menu.ShopButton.interactable);
            StringAssert.Contains("8 saksı", _menu.DeckStatus, "it says why");
            Assert.AreEqual("0", _menu.MedalText);

            _menu.PlayButton.onClick.Invoke();
            Assert.AreEqual(old, File.ReadAllText(Path.ChangeExtension(_path, ".onceki.json")));
            yield return WaitFor<HatchController>();
        }

        [UnityTest]
        public IEnumerator StartingOverAsksFirstAndKeepsTheOldFiles()
        {
            yield return Reload(new SaveData { starterPotsOpened = 8, medals = 90, unlocked = _menu.CurrentDeck().Units.Take(12).Select(u => u.Id).ToList() });
            _menu.Storage = new DeckStorage(); // The place where the menu looks after it is loaded again. The test profile's.
            Assert.IsTrue(_menu.Storage.Save(_menu.CurrentDeck()));
            string cards = SaveFile.PathOf("collection.json"), deck = SaveFile.PathOf("deck.json");
            string oldCards = File.ReadAllText(cards), oldDeck = File.ReadAllText(deck);

            _menu.SettingsButton.onClick.Invoke();
            Assert.IsTrue(_menu.StartOverButton.isActiveAndEnabled);
            _menu.StartOverButton.onClick.Invoke();
            Assert.AreEqual(_menu.CancelStartOverButton.gameObject, EventSystem.current.currentSelectedGameObject);
            _menu.CancelStartOverButton.onClick.Invoke();
            Assert.AreEqual(_menu.StartOverButton.gameObject, EventSystem.current.currentSelectedGameObject);
            Assert.AreEqual(oldCards, File.ReadAllText(cards), "nothing happens on the way out");

            for (int round = 1; round <= 2; round++)
            {
                _menu.StartOverButton.onClick.Invoke();
                _menu.ConfirmStartOverButton.onClick.Invoke();
                yield return null;
                yield return WaitFor<MainMenu>();
                _menu = Object.FindAnyObjectByType<MainMenu>();
                Assert.IsFalse(_menu.Progress.StarterDone);
                Assert.AreEqual(8, _menu.Progress.PotsWaiting);
                Assert.AreEqual("0", _menu.MedalText);
                Assert.IsFalse(_menu.DeckButton.interactable || _menu.ShopButton.interactable);
                Assert.IsFalse(_menu.Storage.Exists);
                Assert.AreEqual(oldCards, File.ReadAllText(SaveFile.PathOf("collection.onceki.json")));
                Assert.AreEqual(oldDeck, File.ReadAllText(SaveFile.PathOf("deck.onceki.json")));
                Assert.IsNotNull(_menu.Progress.OpenPot()); // So that the second round has something to put away.
            }
            Assert.IsTrue(File.Exists(SaveFile.PathOf("collection.onceki2.json")), "an older copy is never replaced");
        }

        [UnityTest]
        public IEnumerator AReadyDeckCanBeSavedAsItIsAndLeftWithoutAQuestion()
        {
            var units = _menu.CurrentDeck().Units.Take(8).Select(u => u.Id).ToList();
            yield return Reload(new SaveData { starterPotsOpened = 8, unlocked = units });
            var builder = OpenBuilder();
            CollectionAssert.AreEquivalent(units, builder.Deck.OfType<PotatoCardData>().Select(c => c.Id));
            Assert.IsTrue(builder.SaveButton.interactable);
            Assert.AreEqual(builder.SaveButton.gameObject, EventSystem.current.currentSelectedGameObject);
            builder.BackButton.onClick.Invoke();
            Assert.IsFalse(builder.gameObject.activeSelf);
            Assert.IsFalse(_menu.Storage.Exists);

            builder = OpenBuilder();
            builder.SaveButton.onClick.Invoke();
            Assert.IsTrue(_menu.Storage.Exists);
            Assert.IsFalse(builder.SaveButton.interactable, "nothing left to save");
        }

        [UnityTest]
        public IEnumerator TheMenuOpensOnThePageItWasAskedFor()
        {
            GameFlow.OpenMenu(MenuPage.Shop);
            yield return null;
            yield return WaitFor<MainMenu>();
            Bind();
            Assert.IsTrue(_menu.Shop.gameObject.activeSelf);
            GameFlow.OpenMenu(MenuPage.DeckBuilder);
            yield return null;
            yield return WaitFor<MainMenu>();
            Bind();
            Assert.IsTrue(_menu.DeckBuilder.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator KeyboardFocusIsFramedAndPointerFocusIsNot()
        {
            yield return null;
            var play = (InkButton)_menu.PlayButton;
            Assert.IsTrue(play.ShowsFocus);
            EventSystem.current.SetSelectedGameObject(null);
            Assert.IsFalse(play.ShowsFocus);
            EventSystem.current.SetSelectedGameObject(play.gameObject, new PointerEventData(EventSystem.current));
            Assert.IsFalse(play.ShowsFocus, "the pointer shows where it is by itself");
        }

        /// <summary>WCAG contrast of every button's label with its face, in every state a player has to read it in.</summary>
        [UnityTest]
        public IEnumerator EveryButtonLabelStandsOutFromItsFace()
        {
            yield return null;
            foreach (var button in Object.FindObjectsByType<InkButton>(FindObjectsInactive.Include))
            {
                var serialized = new UnityEditor.SerializedObject(button);
                foreach (string look in new[] { "normal", "hover", "pressed" })
                    Assert.GreaterOrEqual(Contrast(serialized.FindProperty(look + ".label").colorValue, serialized.FindProperty(look + ".face").colorValue), 4.5f, button.name + " " + look);
            }
        }

        static float Contrast(Color a, Color b)
        {
            float x = Luminance(a), y = Luminance(b);
            return (Mathf.Max(x, y) + 0.05f) / (Mathf.Min(x, y) + 0.05f);
        }

        static float Luminance(Color color)
        {
            var linear = color.linear;
            return 0.2126f * linear.r + 0.7152f * linear.g + 0.0722f * linear.b;
        }

        [UnityTest]
        public IEnumerator ADeckThatIsTooSmallOrTooLargeCannotBeSaved()
        {
            yield return null;
            var builder = OpenBuilder();
            Keep(builder, 6);
            Assert.IsFalse(builder.SaveButton.interactable);
            StringAssert.Contains("2 birim eksik", builder.Message);

            foreach (var card in builder.Cards.Where(c => c.Card is PotatoCardData && !c.InDeck).ToArray()) card.Button.onClick.Invoke();
            int all = builder.Cards.Count(c => c.Card is PotatoCardData);
            Assert.Greater(all, DeckRules.MaxUnits);
            Assert.AreEqual(all, builder.Deck.OfType<PotatoCardData>().Count());
            Assert.IsFalse(builder.SaveButton.interactable);
            StringAssert.Contains(all - DeckRules.MaxUnits + " birim fazla", builder.Message);

            Keep(builder, DeckRules.MaxUnits);
            Assert.IsTrue(builder.SaveButton.interactable);
        }

        [UnityTest]
        public IEnumerator LeavingWithUnsavedChangesAsksFirst()
        {
            yield return null;
            var builder = OpenBuilder();
            builder.BackButton.onClick.Invoke();
            Assert.IsFalse(builder.gameObject.activeSelf, "nothing changed, nothing to ask");

            builder = OpenBuilder();
            builder.Toggle(builder.Deck[0]);
            builder.BackButton.onClick.Invoke();
            Assert.IsTrue(builder.gameObject.activeSelf && builder.AsksBeforeLeaving);
        }

        [UnityTest]
        public IEnumerator TheSavedDeckIsTheOneThatIsPlayed()
        {
            yield return null;
            _menu.Storage = new DeckStorage(); // Where the campaign map looks. The test profile's.
            var builder = OpenBuilder();
            Keep(builder, 9);
            var ids = builder.Deck.OfType<PotatoCardData>().Select(c => c.Id).ToArray();
            builder.SaveButton.onClick.Invoke();
            _menu.ShowStart();
            StringAssert.Contains("9 birim", _menu.DeckStatus);

            _menu.PlayButton.onClick.Invoke();
            _menu.CampaignButton.onClick.Invoke();
            yield return WaitFor<CampaignController>();
            var campaign = Object.FindAnyObjectByType<CampaignController>();
            campaign.Stops[0].onClick.Invoke();
            campaign.Panel.FightButton.onClick.Invoke();
            yield return WaitFor<MatchController>();
            CollectionAssert.AreEquivalent(ids, GameFlow.PlayerDeck.Units.Select(u => u.Id));
            var self = Object.FindAnyObjectByType<MatchController>().Match.GetView(PlayerSide.One);
            Assert.AreEqual(9, self.Hand.Count + self.Self.DrawQueueCount);
        }

        [UnityTest]
        public IEnumerator PlayWithAnInvalidDeckOpensTheBuilderInstead()
        {
            yield return null;
            // Seven cards left, as after deleting one from the project.
            var units = _menu.CurrentDeck().Units.Take(8).ToArray();
            _menu.Storage.Save(DeckData.Create(units, new SpellCardData[0]));
            File.WriteAllText(_path, File.ReadAllText(_path).Replace(units[0].Id, "silinmis_kart"));

            _menu.PlayButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual(GameFlow.MenuScene, SceneManager.GetActiveScene().name);
            Assert.IsTrue(_menu.DeckBuilder.gameObject.activeSelf);
            StringAssert.Contains("1 birim eksik", _menu.DeckBuilder.Message);
        }

        [UnityTest]
        public IEnumerator PauseStopsTheMatchAndLeadsBackToTheMenu()
        {
            GameFlow.StartMatch(_menu.CurrentDeck());
            yield return WaitFor<PauseMenu>();
            var pause = Object.FindAnyObjectByType<PauseMenu>();
            pause.Open();
            Assert.AreEqual(0, Time.timeScale);
            pause.Close();
            Assert.AreEqual(1, Time.timeScale);
            pause.Open();
            GameFlow.OpenMenu();
            yield return WaitFor<MainMenu>();
            Bind();
            Assert.AreEqual(1, Time.timeScale, "the menu must not stay frozen");
        }
    }
}
