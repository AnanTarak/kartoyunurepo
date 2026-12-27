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
            _menu.Unlocks = new UnlockState(null, _path + ".unlocks"); // Every card is open.
        }

        [TearDown]
        public void TearDown()
        {
            GameFlow.Reset();
            Time.timeScale = 1;
            File.Delete(_path);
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
            var builder = OpenBuilder();
            Keep(builder, 9);
            var ids = builder.Deck.OfType<PotatoCardData>().Select(c => c.Id).ToArray();
            builder.SaveButton.onClick.Invoke();
            _menu.ShowStart();
            StringAssert.Contains("9 birim", _menu.DeckStatus);

            _menu.PlayButton.onClick.Invoke();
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
            _menu.Play();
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
