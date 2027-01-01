using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PatatesJoe.Core;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using static PatatesJoe.PlayMode.Tests.NarrativeKeys;
using Object = UnityEngine.Object;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>The field: walking, collecting, the first meeting with Joe and the visits afterwards.</summary>
    public sealed class FarmTests
    {
        NarrativeKeys _keys;
        FarmController _farm;

        [SetUp]
        public void SetUp()
        {
            TestProfile.Use(new SaveData { unlockEverything = true });
            SaveSlots.Reset();
            DialogueSettings.Prefix = "test.dialogue.";
            DialogueSettings.Speed = TextSpeed.Instant;
            _keys = new NarrativeKeys();
        }

        [TearDown]
        public void TearDown()
        {
            _keys.Dispose();
            DialogueSettings.Forget();
            DialogueSettings.Prefix = "dialogue.";
            SaveSlots.Reset();
            GameFlow.Reset();
        }

        IEnumerator Enter()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Farm.unity", new LoadSceneParameters(LoadSceneMode.Single));
            _farm = Object.FindAnyObjectByType<FarmController>();
            yield return Until(() => _farm.IsFree, "the field never opened");
        }

        DialogueBox Box => DialogueBox.Get();

        void StandBefore(Vector3 place, float distance = 1.3f)
        {
            _farm.Walker.Place(new Vector3(place.x, 0.05f, place.z - distance));
            Turn(place);
        }

        void Turn(Vector3 place)
        {
            var angles = Quaternion.LookRotation(place + Vector3.up * 0.2f - _farm.Walker.Eye.position).eulerAngles;
            var now = _farm.Walker.Eye.rotation.eulerAngles;
            _farm.Walker.Look(new Vector2(Mathf.DeltaAngle(now.y, angles.y), -Mathf.DeltaAngle(now.x, angles.x)));
        }

        /// <summary>Reads the script that runs, line by line.</summary>
        IEnumerator Read(List<(string who, string text)> into, System.Func<bool> until)
        {
            string last = null;
            yield return Until(() => Box.IsOpen, "nobody speaks");
            while (!until())
            {
                if (Box.Visible && Box.BodyText == Box.LineText && Box.CurrentKey != last)
                {
                    last = Box.CurrentKey;
                    into.Add((Box.SpeakerText, Box.BodyText));
                }
                yield return _keys.Press(Key.Space);
            }
        }

        IEnumerator SeeJoe()
        {
            StandBefore(_farm.Joe.transform.position, 3.8f);
            yield return Until(() => Box.IsOpen, "he was not noticed");
            Assert.IsTrue(_farm.Walker.Held, "the player stops");
            Assert.IsFalse(_farm.Prompt.IsShown);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator TheFirstMeetingFromTheFirstSightToThePots()
        {
            yield return Enter();
            Assert.IsTrue(_farm.IsIntro);
            Assert.IsNull(_farm.Quest.Current);
            Assert.IsFalse(Object.FindAnyObjectByType<DialogueBox>() != null && Box.IsOpen);
            yield return SeeJoe();
            var lines = new List<(string, string)>();
            Assert.Less(Vector3.Angle(_farm.Walker.Eye.forward, _farm.Joe.Face - _farm.Walker.Eye.position), 3, "the view goes to him");
            yield return Read(lines, () => _farm.IsFree);
            CollectionAssert.AreEqual(new[] { ("Oyuncu", "Bu… Doğal ortamda bunlardan ilk defa görüyorum.") }, lines);
            Assert.AreEqual("Patates'le konuş", _farm.Quest.Shown);
            Assert.IsFalse(_farm.Walker.Held, "the player walks again");

            StandBefore(_farm.Joe.transform.position, 1.6f);
            yield return null;
            yield return null;
            Assert.AreEqual(("E", "Konuş"), (_farm.Prompt.KeyCap, _farm.Prompt.CaptionText));
            lines.Clear();
            yield return _keys.Press(Key.E);
            Assert.IsNull(_farm.Quest.Current);
            yield return Read(lines, () => _farm.NameEntry.IsOpen);
            CollectionAssert.AreEqual(new[]
            {
                ("Oyuncu", "Hadi bakalım ufaklık seni eve, saksılarımın yanına götürelim."),
                ("??", "Hop! Dur bakalım. Seni tanımıyorum bile."),
                ("Oyuncu", "NE!!?? Sen… sen konuşabiliyorsun!"),
                ("??", "Evet?"),
                ("Oyuncu", "Ama patatesler konuşamaz. Canlı olanlar bile."),
                ("??", "Hmm… Bu sanırım beni özel kılıyor heh heh."),
                ("Oyuncu", "Sanırım… Şey, senin adın neydi?"),
                ("Patates Joe", "Bana Patates Joe de. Sen kimdin?") // The plate turns with the last letter.
            }, lines);
            Assert.IsTrue(SaveSlots.Run.joeKnown);
            Assert.IsFalse(SaveSlots.Run.introDone);

            // No way past it without a name.
            Assert.IsFalse(_farm.NameEntry.ConfirmButton.interactable);
            yield return _keys.Press(Key.Enter);
            yield return _keys.Press(Key.Escape);
            Assert.IsTrue(_farm.NameEntry.IsOpen);
            _farm.NameEntry.Input.text = "  Işıl Öğüç ";
            yield return _keys.Press(Key.Enter);
            Assert.IsFalse(_farm.NameEntry.IsOpen);
            Assert.AreEqual("Işıl Öğüç", SaveSlots.Run.playerName);

            lines.Clear();
            yield return Read(lines, () => !Box.IsOpen);
            CollectionAssert.AreEqual(new[]
            {
                ("Patates Joe", "Memnun oldum Işıl Öğüç!"),
                ("Işıl Öğüç", "Kart turnuvasına katılabilmek için harçlıklarımla 7 tane saksı almıştım ama toplam 8 kartım olması gerekiyor. Benim desteme katılmak ister miydin?"),
                ("Patates Joe", "Neden olmasın, kulağa eğlenceli geliyor!")
            }, lines);
            Assert.IsFalse(SaveSlots.Run.introDone);
            yield return Until(() => _farm == null || _farm.Fade.Darkness >= 1, "no black");
            yield return Until(() => SaveSlots.Run.introDone, "the intro never ended");
            yield return Until(() => SceneManager.GetActiveScene().name != GameFlow.FarmScene, "the field was never left");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheMouseAloneReadsAndNeverAnswersForThePlayer()
        {
            yield return Enter();
            yield return SeeJoe();
            var middle = new Vector2(Screen.width * 0.5f, Screen.height * 0.75f);
            yield return ClickUntil(middle, () => _farm.IsFree);
            StandBefore(_farm.Joe.transform.position, 1.6f);
            yield return null;
            yield return _keys.Press(Key.E);
            yield return ClickUntil(middle, () => _farm.NameEntry.IsOpen);
            // Beside the window, into the field and on the button that is still asleep.
            foreach (var at in new[] { new Vector2(8, 8), NarrativeKeys.Middle(_farm.NameEntry.Input), NarrativeKeys.Middle(_farm.NameEntry.ConfirmButton) })
                yield return _keys.Click(at);
            Assert.IsTrue(_farm.NameEntry.IsOpen && !Box.IsOpen);
            _farm.NameEntry.Input.text = "Ada";
            yield return _keys.Click(_farm.NameEntry.ConfirmButton);
            Assert.AreEqual("Ada", SaveSlots.Run.playerName);
            yield return Until(() => Box.IsOpen, "no answer");
            Assert.AreEqual("dialogue.farm.after_1", Box.CurrentKey, "the click on the button turned no page");
            yield return ClickUntil(middle, () => !Box.IsOpen);
            yield return Until(() => SaveSlots.Run.introDone, "the intro never ended");
        }

        IEnumerator ClickUntil(Vector2 at, System.Func<bool> done)
        {
            float deadline = Time.realtimeSinceStartup + 20;
            while (!done())
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "clicking leads nowhere");
                yield return _keys.Click(at);
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator SkippingStopsAtTheName()
        {
            yield return Enter();
            yield return SeeJoe();
            Box.SkipButton.onClick.Invoke();
            yield return Until(() => _farm.IsFree, "never went on");
            Assert.AreEqual("quest.talk_to_potato", _farm.Quest.Current);
            StandBefore(_farm.Joe.transform.position, 1.6f);
            yield return null;
            yield return _keys.Press(Key.E);
            yield return Until(() => Box.IsOpen, "no talk");
            _keys.Hold(Key.X); // Held on, far into the next screen.
            yield return Until(() => _farm.NameEntry.IsOpen, "the name was skipped");
            for (int i = 0; i < 40; i++) yield return null;
            Assert.IsTrue(_farm.NameEntry.IsOpen);
            Assert.IsTrue(SaveSlots.Run.joeKnown, "what was skipped has happened");
            Assert.IsFalse(_farm.Joe.IsLifted);
            _keys.Release();
            yield return null;
            yield return null;
            // A gamepad has no letters: it takes the suggestion.
            yield return _keys.Press(() => _keys.Hold(GamepadButton.South));
            Assert.AreEqual(Loc.T("name.suggestion"), SaveSlots.Run.playerName);
            yield return Until(() => Box.IsOpen, "no answer");
            Box.SkipButton.onClick.Invoke();
            yield return Until(() => SaveSlots.Run.introDone, "the intro never ended");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ABrokenOffMeetingStartsAgainWithTheNameAsADefault()
        {
            SaveSlots.Run.playerName = "Ayşe";
            SaveSlots.Run.joeKnown = true;
            yield return Enter();
            Assert.IsTrue(_farm.IsIntro);
            yield return SeeJoe();
            Assert.AreEqual("Oyuncu", Box.SpeakerText);
            Box.SkipButton.onClick.Invoke();
            yield return Until(() => _farm.IsFree, "never went on");
            StandBefore(_farm.Joe.transform.position, 1.6f);
            yield return null;
            yield return _keys.Press(Key.E);
            var lines = new List<(string who, string)>();
            yield return Read(lines, () => _farm.NameEntry.IsOpen);
            Assert.AreEqual("??", lines[1].who, "he has not said it this time");
            Assert.AreEqual("Ayşe", _farm.NameEntry.Input.text);
            Assert.IsTrue(_farm.NameEntry.IsOpen, "the key of the last line does not confirm it");

            // Escape in the middle of the field asks, and the menu keeps the run.
            yield return Enter();
            yield return _keys.Press(Key.Escape);
            Assert.IsTrue(_farm.LeavePanel.activeSelf && _farm.Walker.Held);
            _farm.StayButton.onClick.Invoke();
            Assert.IsTrue(!_farm.LeavePanel.activeSelf && !_farm.Walker.Held && _farm.IsFree);
            yield return _keys.Press(Key.Escape);
            _farm.LeaveButton.onClick.Invoke();
            yield return Until(() => SceneManager.GetActiveScene().name == GameFlow.MenuScene, "no menu");
            Assert.IsFalse(SaveSlots.Run.introDone);
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator PotatoesComeToTheEyeAndCount()
        {
            yield return Enter();
            Assert.AreEqual(0, _farm.Collected);
            foreach (var potato in _farm.Potatoes)
                Assert.Greater(Vector2.Distance(Flat(potato.transform.position), Flat(_farm.Joe.transform.position)), 1, "not under his feet");
            var one = _farm.Potatoes.Last();
            StandBefore(one.transform.position);
            yield return null;
            yield return null;
            Assert.AreEqual("Topla", _farm.Prompt.CaptionText);
            float closest = float.MaxValue;
            yield return _keys.Press(Key.E);
            Assert.IsTrue(one.Taken);
            Assert.IsFalse(_farm.Walker.Held, "one walks on meanwhile");
            yield return Until(() =>
            {
                var at = _farm.Walker.Eye.InverseTransformPoint(one.transform.position);
                closest = Mathf.Min(closest, new Vector2(at.x, at.y).magnitude);
                return !one.gameObject.activeSelf;
            }, "it never arrived", 5);
            Assert.Less(closest, 0.1f, "through the middle of the view");
            Assert.AreEqual(1, _farm.Collected);
            Assert.AreEqual("+1 patates", _farm.GainText);
            yield return _keys.Press(Key.E);
            Assert.AreEqual(1, _farm.Collected);
            yield return Enter();
            Assert.AreEqual(0, _farm.Collected, "it is only a pastime");
        }

        static Vector2 Flat(Vector3 at) => new Vector2(at.x, at.z);

        [UnityTest, Timeout(120000)]
        public IEnumerator NobodyLeavesTheFieldAndNobodyJumps()
        {
            yield return Enter();
            var walker = _farm.Walker;
            Assert.IsNull(walker.GetComponentInChildren<Renderer>(true), "no hands, no body");
            walker.enabled = false;
            foreach (var from in new[] { new Vector3(1, 0.05f, -8), new Vector3(-3, 0.05f, 7), new Vector3(7.4f, 0.05f, 8.6f), new Vector3(-7, 0.05f, 0) })
                for (int turn = 0; turn < 16; turn++)
                {
                    walker.Place(from);
                    float a = turn * Mathf.PI / 8;
                    var way = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                    for (int i = 0; i < 260; i++) walker.Walk(way, 0.05f);
                    var at = walker.transform.position;
                    Assert.That(at.x, Is.InRange(-9.5f, 8.5f), $"{from} {turn}");
                    Assert.That(at.z, Is.InRange(-10f, 10f), $"{from} {turn}");
                    Assert.That(at.y, Is.InRange(-0.1f, 0.35f), $"{from} {turn}");
                }
            walker.enabled = true;
            walker.Place(new Vector3(1, 0.05f, -8));
            for (int i = 0; i < 10; i++) yield return null;
            float ground = walker.transform.position.y, highest = ground;
            for (int press = 0; press < 3; press++)
            {
                _keys.Hold(Key.Space);
                for (int i = 0; i < 8; i++)
                {
                    yield return null;
                    highest = Mathf.Max(highest, walker.transform.position.y);
                }
                _keys.Release();
                yield return null;
            }
            Assert.AreEqual(ground, highest, 0.01f);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator KeysAndMouseWalkAndLook()
        {
            yield return Enter();
            var from = _farm.Walker.transform.position;
            var ahead = _farm.Walker.transform.forward;
            _keys.Hold(Key.W);
            for (float t = 0; t < 1; t += Time.deltaTime) yield return null;
            _keys.Release();
            yield return null;
            var way = _farm.Walker.transform.position - from;
            Assert.That(way.magnitude, Is.InRange(1.8f, 3.2f), "a walk, not a run");
            Assert.Less(Vector3.Angle(way, ahead), 5);
            for (int i = 0; i < 10; i++) yield return null;
            var stopped = _farm.Walker.transform.position;
            for (int i = 0; i < 10; i++) yield return null;
            Assert.Less(Vector3.Distance(stopped, _farm.Walker.transform.position), 0.02f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AfterTheIntroItIsAPlaceToVisit()
        {
            SaveSlots.Run.introDone = SaveSlots.Run.joeKnown = true;
            SaveSlots.Run.playerName = "Deniz";
            yield return Enter();
            Assert.IsFalse(_farm.IsIntro);
            StandBefore(_farm.Joe.transform.position, 1.6f);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsTrue(_farm.IsFree, "no first sight any more");
            var before = FarmController.Talks;
            FarmController.Talks = new ShuffleBag(new SeededRandom(7));
            var lines = new List<(string who, string text)>();
            var heard = new List<int>();
            for (int visit = 0; visit < 4; visit++)
            {
                yield return _keys.Press(Key.E);
                yield return Read(lines, () => _farm.IsFree);
                heard.Add(FarmController.Talks.Last);
                yield return null;
            }
            CollectionAssert.AllItemsAreUnique(heard);
            FarmController.Talks = before;
            Assert.IsTrue(lines.All(l => l.who == "Patates Joe" || l.who == "Deniz"));
            Assert.IsTrue(lines.All(l => !l.text.Contains("{0}") && !l.text.StartsWith("[")));
            Assert.IsNull(_farm.Quest.Current);

            // The door leads to the hub. Until that scene is there, GameFlow says so.
            LogAssert.ignoreFailingMessages = !Application.CanStreamedLevelBeLoaded(GameFlow.HubScene);
            var door = _farm.Door.position;
            _farm.Walker.Place(door + new Vector3(0.9f, 0.05f, -0.8f));
            Turn(door + Vector3.up);
            yield return null;
            yield return null;
            Assert.AreEqual("Eve gir", _farm.Prompt.CaptionText);
            yield return _keys.Press(Key.E);
            yield return Until(() => _farm == null || _farm.Fade.Darkness >= 1, "the door stays shut");
            Assert.AreEqual(HubPage.Home, GameFlow.NextHubPage);
            yield return null;
            LogAssert.ignoreFailingMessages = false;
        }
    }
}
