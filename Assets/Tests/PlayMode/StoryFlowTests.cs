using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using static PatatesJoe.PlayMode.Tests.NarrativeKeys;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>
    /// The whole way of a new run through the real scenes: slot screen, field, name, seven pots, the tutorial, map and hub.
    /// Everybody else tests only a part of it.
    /// </summary>
    public sealed class StoryFlowTests
    {
        NarrativeKeys _keys;

        static ProgressionRules Rules => AssetDatabase.LoadAssetAtPath<ProgressionRules>("Assets/Cards/_Ilerleme.asset");
        static PotatoCardData Joe => Rules.Collection.Units.Single(u => u.IsStoryCard);
        static PlayerProgress Progress => GameFlow.Progress(Rules);

        [SetUp]
        public void SetUp()
        {
            DialogueSettings.Prefix = "test.dialogue.";
            DialogueSettings.Speed = TextSpeed.Instant;
            TestProfile.UseNothing();
            _keys = new NarrativeKeys();
        }

        [TearDown]
        public void TearDown()
        {
            _keys.Dispose();
            DialogueSettings.Forget();
            DialogueSettings.Prefix = "dialogue.";
            MatchNarrative.ReleaseAll();
            Time.timeScale = 1;
            TestProfile.Use(new SaveData { unlockEverything = true });
        }

        static IEnumerator Find<T>(System.Action<T> found) where T : Object
        {
            yield return null; // The scene that is left is gone only then.
            T one = null;
            yield return Until(() => (one = Object.FindAnyObjectByType<T>()) != null, typeof(T).Name + " never appeared", 30);
            yield return null;
            found(one);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator FromAnEmptySlotToTheFirstMatch()
        {
            // A run in another slot, which must stay as it is.
            TestProfile.Put(0, new SaveData { starterPotsOpened = 7, starterDone = true, medals = 55 }, new RunInfo { playerName = "Ada", introDone = true, joeKnown = true });
            string[] other = Directory.GetFiles(SaveFile.FolderOf(0));
            var before = other.Select(File.ReadAllText).ToArray();

            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MainMenu.unity", new LoadSceneParameters(LoadSceneMode.Single));
            MainMenu menu = null;
            yield return Find<MainMenu>(m => menu = m);
            menu.PlayButton.onClick.Invoke();
            menu.Slots.Slots[1].PlayButton.onClick.Invoke();

            // The field. Everything is skipped but the name.
            FarmController farm = null;
            yield return Find<FarmController>(f => farm = f);
            Assert.AreEqual(1, SaveSlots.Active);
            yield return Until(() => farm.IsFree, "the field never opened");
            farm.Walker.Place(farm.Joe.transform.position + new Vector3(0, 0.05f, -3.8f));
            yield return Until(() => DialogueBox.Get().IsOpen, "he was not noticed");
            DialogueBox.Get().SkipButton.onClick.Invoke();
            yield return Until(() => farm.IsFree, "never went on");
            var joe = farm.Joe.transform.position;
            farm.Walker.Place(new Vector3(joe.x, 0.05f, joe.z - 1.6f));
            yield return null;
            yield return null;
            yield return _keys.Press(UnityEngine.InputSystem.Key.E);
            yield return Until(() => DialogueBox.Get().IsOpen, "no talk");
            DialogueBox.Get().SkipButton.onClick.Invoke();
            yield return Until(() => farm.NameEntry.IsOpen, "nobody asked for the name");
            Assert.IsFalse(Progress.Unlocks.IsUnlocked(Joe), "not before the end of the talk");
            farm.NameEntry.Input.text = "Çağrı";
            farm.NameEntry.Confirm();
            yield return Until(() => DialogueBox.Get().IsOpen, "no answer");
            DialogueBox.Get().SkipButton.onClick.Invoke();

            // Seven pots.
            HatchController hatch = null;
            yield return Find<HatchController>(h => hatch = h);
            Assert.IsTrue(Progress.Unlocks.IsUnlocked(Joe));
            Assert.AreEqual(7, Progress.PotsWaiting);
            for (int pot = 0; pot < 7; pot++)
            {
                yield return Until(() =>
                {
                    if (!hatch.PageOpen && hatch.Stage.CanTap) HatchController.Submit();
                    return hatch.PageOpen;
                }, "pot " + pot + " never broke", 60);
                yield return Until(() => hatch.NextButton.interactable, "the button never woke up", 60);
                hatch.NextButton.onClick.Invoke();
                yield return Until(() => hatch == null || !hatch.PageOpen, "the page never closed", 60);
            }

            // Straight to the table: the tutorial, with a deck that Joe has borrowed.
            MatchController match = null;
            yield return Find<MatchController>(m => match = m);
            yield return Until(() => match.Guide != null && match.Guide.IsTalking, "Joe says nothing", 40);
            StringAssert.Contains("Çağrı", DialogueBox.Get().LineText);
            Assert.IsFalse(match.CanAct, "the match waits for him");
            DialogueBox.Get().SkipButton.onClick.Invoke();
            yield return Until(() => match.CanAct, "the match never went on", 60);
            Assert.IsFalse(MatchNarrative.IsTalking);
            CollectionAssert.DoesNotContain(match.RivalDeck.Units, Joe);
            Assert.AreEqual(1000, match.Match.GetView(PatatesJoe.Core.PlayerSide.One).Self.PlayerMaxHp);

            // Given up: the map, and from there home, with a deck of eight.
            GameFlow.LeaveMatch();
            yield return Find<CampaignController>(_ => { });
            GameFlow.GoHome();
            HubController hub = null;
            yield return Find<HubController>(h => hub = h);
            Assert.AreEqual("Çağrı", hub.NameText);
            Assert.IsTrue(Progress.StarterDone);
            var deck = hub.CurrentDeck();
            Assert.AreEqual(8, deck.Units.Count);
            CollectionAssert.Contains(deck.Units, Joe);
            Assert.IsTrue(hub.MapButton.interactable && hub.ShopButton.interactable && hub.DeckButton.interactable && hub.ModesButton.interactable);

            CollectionAssert.AreEqual(before, other.Select(File.ReadAllText), "the other run");
            Assert.AreEqual("Çağrı", SaveSlots.Describe(1, Rules).PlayerName);
        }
    }
}
