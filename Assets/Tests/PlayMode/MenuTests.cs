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
    /// <summary>The title screen, and the way from the hub through the deck builder into a match and back.</summary>
    public sealed class MenuTests
    {
        MainMenu _menu;
        HubController _hub;

        static ProgressionRules Rules => UnityEditor.AssetDatabase.LoadAssetAtPath<ProgressionRules>("Assets/Cards/_Ilerleme.asset");

        /// <summary>A run that owns everything is loaded.</summary>
        [SetUp]
        public void SetUp() => TestProfile.UseSlot(new SaveData { unlockEverything = true });

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1;
            TestProfile.Use(new SaveData { unlockEverything = true });
        }

        IEnumerator OpenMenu()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MainMenu.unity", new LoadSceneParameters(LoadSceneMode.Single));
            _menu = Object.FindAnyObjectByType<MainMenu>();
            yield return null;
        }

        IEnumerator OpenHub()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Hub.unity", new LoadSceneParameters(LoadSceneMode.Single));
            _hub = Object.FindAnyObjectByType<HubController>();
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
            _hub.OpenDeckBuilder();
            return _hub.DeckBuilder;
        }

        void Keep(DeckBuilderView builder, int units)
        {
            foreach (var card in builder.Deck.OfType<PotatoCardData>().Skip(units).ToArray()) builder.Toggle(card);
        }

        [UnityTest]
        public IEnumerator EveryScreenOpensWithSomethingFocused()
        {
            yield return OpenMenu();
            Assert.AreEqual(_menu.PlayButton.gameObject, EventSystem.current.currentSelectedGameObject);
            yield return OpenHub();
            Assert.AreEqual(_hub.MapButton.gameObject, EventSystem.current.currentSelectedGameObject);
            var builder = OpenBuilder();
            Assert.IsTrue(EventSystem.current.currentSelectedGameObject.transform.IsChildOf(builder.transform));
        }

        [UnityTest]
        public IEnumerator WithTheFirstPotsWaitingOnlyTheyAndTheFieldAreOpen()
        {
            TestProfile.UseSlot(new SaveData { unlocked = { "patates_joe" } });
            yield return OpenHub();
            Assert.AreEqual(_hub.Pots.Button.gameObject, EventSystem.current.currentSelectedGameObject);
            StringAssert.Contains("7 Saksı", _hub.Pots.Text);
            foreach (var button in new[] { _hub.DeckButton, _hub.ShopButton, _hub.MapButton, _hub.ModesButton }) Assert.IsFalse(button.interactable, button.name);
            Assert.IsTrue(_hub.FieldButton.interactable && _hub.MenuButton.interactable);
            StringAssert.Contains("7 saksı", _hub.DeckStatus, "it says why");
            Assert.AreEqual("0", _hub.MedalText);
            _hub.Pots.Button.onClick.Invoke();
            yield return WaitFor<HatchController>();
        }

        [UnityTest]
        public IEnumerator StartingOverLeadsToTheSlots()
        {
            yield return OpenMenu();
            _menu.SettingsButton.onClick.Invoke();
            Assert.IsTrue(_menu.StartOverButton.isActiveAndEnabled);
            string before = File.ReadAllText(SaveFile.PathOf("collection.json"));
            _menu.StartOverButton.onClick.Invoke();
            Assert.IsTrue(_menu.Slots.gameObject.activeSelf);
            Assert.AreEqual(before, File.ReadAllText(SaveFile.PathOf("collection.json")), "nothing happens on the way there");
        }

        [UnityTest]
        public IEnumerator AReadyDeckCanBeSavedAsItIsAndLeftWithoutAQuestion()
        {
            var units = Rules.Collection.Units.Take(8).Select(u => u.Id).ToList();
            TestProfile.UseSlot(new SaveData { starterPotsOpened = 7, unlocked = units });
            yield return OpenHub();
            var builder = OpenBuilder();
            CollectionAssert.AreEquivalent(units, builder.Deck.OfType<PotatoCardData>().Select(c => c.Id));
            Assert.IsTrue(builder.SaveButton.interactable);
            Assert.AreEqual(builder.SaveButton.gameObject, EventSystem.current.currentSelectedGameObject);
            builder.BackButton.onClick.Invoke();
            Assert.IsFalse(builder.gameObject.activeSelf);
            Assert.IsFalse(_hub.Storage.Exists);

            builder = OpenBuilder();
            builder.SaveButton.onClick.Invoke();
            Assert.IsTrue(_hub.Storage.Exists);
            Assert.IsFalse(builder.SaveButton.interactable, "nothing left to save");
        }

        [UnityTest]
        public IEnumerator TheHubOpensOnThePageItWasAskedFor()
        {
            foreach (var page in new[] { HubPage.Shop, HubPage.DeckBuilder, HubPage.Modes, HubPage.Home })
            {
                GameFlow.OpenHub(page);
                yield return null;
                yield return WaitFor<HubController>();
                _hub = Object.FindAnyObjectByType<HubController>();
                Assert.AreEqual((page == HubPage.Shop, page == HubPage.DeckBuilder, page == HubPage.Modes, page == HubPage.Home),
                    (_hub.Shop.gameObject.activeSelf, _hub.DeckBuilder.gameObject.activeSelf, _hub.ModeScreen.activeSelf, _hub.HomeScreen.activeSelf), page.ToString());
                Assert.IsNotNull(EventSystem.current.currentSelectedGameObject, page.ToString());
            }
        }

        [UnityTest]
        public IEnumerator KeyboardFocusIsFramedAndPointerFocusIsNot()
        {
            yield return OpenMenu();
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
            foreach (var open in new[] { OpenMenu(), OpenHub() })
            {
                yield return open;
                foreach (var button in Object.FindObjectsByType<InkButton>(FindObjectsInactive.Include))
                {
                    var serialized = new UnityEditor.SerializedObject(button);
                    foreach (string look in new[] { "normal", "hover", "pressed" })
                        Assert.GreaterOrEqual(Contrast(serialized.FindProperty(look + ".label").colorValue, serialized.FindProperty(look + ".face").colorValue), 4.5f, button.name + " " + look);
                }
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
            yield return OpenHub();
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
            yield return OpenHub();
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
            yield return OpenHub();
            var builder = OpenBuilder();
            Keep(builder, 9);
            var ids = builder.Deck.OfType<PotatoCardData>().Select(c => c.Id).ToArray();
            builder.SaveButton.onClick.Invoke();
            _hub.ShowHome();
            StringAssert.Contains("9 birim", _hub.DeckStatus);

            _hub.MapButton.onClick.Invoke();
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
        public IEnumerator AnOnlineMatchWithAnInvalidDeckOpensTheBuilderInstead()
        {
            // Seven cards left, as after deleting one from the project.
            var units = Rules.Collection.Units.Take(8).ToArray();
            new DeckStorage().Save(DeckData.Create(units, new SpellCardData[0]));
            string path = SaveFile.PathOf("deck.json");
            File.WriteAllText(path, File.ReadAllText(path).Replace(units[0].Id, "silinmis_kart"));

            yield return OpenHub();
            StringAssert.Contains("1 birim eksik", _hub.DeckStatus);
            _hub.OpenModes();
            _hub.OnlineButton.onClick.Invoke();
            StringAssert.Contains("1 birim eksik", _hub.Online.Text);
            _hub.Online.StartButton.onClick.Invoke();
            yield return null;
            yield return WaitFor<HubController>();
            _hub = Object.FindAnyObjectByType<HubController>();
            Assert.IsTrue(_hub.DeckBuilder.gameObject.activeSelf);
            StringAssert.Contains("1 birim eksik", _hub.DeckBuilder.Message);
        }

        [UnityTest]
        public IEnumerator PauseStopsTheMatchAndLeadsBackToTheHub()
        {
            GameFlow.StartMatch(DeckData.Create(Rules.Collection.Units.Take(8), new SpellCardData[0]));
            yield return WaitFor<PauseMenu>();
            var pause = Object.FindAnyObjectByType<PauseMenu>();
            pause.Open();
            Assert.AreEqual(0, Time.timeScale);
            pause.Close();
            Assert.AreEqual(1, Time.timeScale);
            pause.Open();
            GameFlow.LeaveMatch();
            yield return null;
            yield return WaitFor<HubController>();
            Assert.AreEqual(1, Time.timeScale, "the hub must not stay frozen");
            Assert.IsTrue(Object.FindAnyObjectByType<HubController>().ModeScreen.activeSelf, "where online matches start");
        }
    }
}
