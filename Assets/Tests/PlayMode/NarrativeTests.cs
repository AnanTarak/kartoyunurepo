using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using PatatesJoe.Core;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using static PatatesJoe.PlayMode.Tests.NarrativeKeys;
using Object = UnityEngine.Object;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>The dialogue box, what may be typed as a name, and the remarks during a match, each in an empty scene.</summary>
    public sealed class NarrativeTests
    {
        NarrativeKeys _keys;
        DialogueSpeaker _joe, _player;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SaveSlots.Reset();
            MatchNarrative.Reset();
            Time.timeScale = 1;
            DialogueSettings.Prefix = "test.dialogue.";
            DialogueSettings.Forget();
            var scene = SceneManager.CreateScene("Narrative " + Guid.NewGuid());
            var old = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(scene);
            yield return SceneManager.UnloadSceneAsync(old);
            new GameObject("Events", typeof(EventSystem));
            _joe = Speaker("Assets/Cards/Diyalog/Konusmacilar/patates_joe.asset");
            _player = Speaker("Assets/Cards/Diyalog/Konusmacilar/oyuncu.asset");
            _keys = new NarrativeKeys();
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            _keys.Dispose();
            Time.timeScale = 1;
            DialogueSettings.Forget();
            DialogueSettings.Prefix = "dialogue.";
            SaveSlots.Reset();
            MatchNarrative.Reset();
        }

        static DialogueSpeaker Speaker(string path) => UnityEditor.AssetDatabase.LoadAssetAtPath<DialogueSpeaker>(path);

        static DialogueLine Line(string key, DialogueSpeaker speaker, string signal = null) => new DialogueLine("dialogue.farm." + key, speaker, signal);

        DialogueScript Three => DialogueScript.Of(Line("talk_3", _player, "one"), Line("talk_8", _joe, "two"), Line("after_1", _joe, "three"));

        // ---- Text ----

        [Test]
        public void ALetterAtATimeNeverBreaksATag()
        {
            var text = new TypedText("Al <b>şu <color=#ff0000>kır</color>mızı</b> <3 patatesi <i>ye</i>");
            Assert.AreEqual("Al şu kırmızı <3 patatesi ye", text.Plain);
            Assert.AreEqual("Al <b>şu <color=#ff0000>kır</color>mızı</b> <3 patatesi <i>ye</i>", text.UpTo(text.Length));
            for (int n = 0; n < text.Length; n++)
            {
                string shown = text.UpTo(n);
                Assert.AreEqual(text.Plain, new TypedText(shown).Plain, "everything is there, for the line breaks");
                Assert.AreEqual(text.Plain.Substring(0, n), new TypedText(shown.Substring(0, shown.IndexOf("<color=#00000000>", StringComparison.Ordinal))).Plain);
                AssertNested(shown);
            }
            Assert.AreEqual("Al <b>ş</b><color=#00000000><b>u kırmızı</b> <3 patatesi <i>ye</i></color>", text.UpTo(4), "no colour inside the hidden part");
            AssertNested(new TypedText("<b>a <i>b").UpTo(2));
            Assert.AreEqual("", new TypedText(null).UpTo(0));
        }

        static void AssertNested(string rich)
        {
            var open = new Stack<string>();
            foreach (System.Text.RegularExpressions.Match tag in System.Text.RegularExpressions.Regex.Matches(rich, "<(/?)(b|i|color)(=[^>]*)?>"))
                if (tag.Groups[1].Value == "") open.Push(tag.Groups[2].Value);
                else Assert.AreEqual(open.Pop(), tag.Groups[2].Value, rich);
            Assert.IsEmpty(open, rich);
        }

        [TestCase("  Çağrı  ", "Çağrı")]
        [TestCase("Işık Öğüt", "Işık Öğüt")]
        [TestCase("İĞÜŞÖÇ ığüşöç", "İĞÜŞÖÇ ığüşöç")]
        [TestCase("Ali\nVeli\tHan", "Ali Veli Han")]
        [TestCase("<b>Ali</b>", "Ali")]
        [TestCase("<color=red>A<", "A")]
        [TestCase("a<b", "ab")]
        [TestCase("{0} {1}", "{0} {1}")]
        [TestCase("12345678901234567890", "1234567890123456")]
        [TestCase("123456789012345 789", "123456789012345")]
        [TestCase("123456789012345\U0001F954", "123456789012345")]
        [TestCase("   ", "")]
        [TestCase("<i></i>", "")]
        [TestCase("", "")]
        [TestCase(null, "")]
        public void ANameIsShortAndPlain(string typed, string kept)
        {
            Assert.AreEqual(kept, PlayerName.Clean(typed));
            Assert.AreEqual(kept.Length > 0, PlayerName.IsValid(typed));
            Assert.AreEqual(kept, PlayerName.Clean(kept), "once is enough");
            StringAssert.Contains(kept, Loc.T("dialogue.farm.after_1", kept), "also with braces in it");
        }

        [Test]
        public void EveryTextIsThereInBothLanguages()
        {
            var rows = LocTable.Rows(Resources.Load<TextAsset>("Localization/part_B")?.text ?? Resources.Load<TextAsset>("Localization/strings").text);
            foreach (var row in rows)
            {
                Assert.AreEqual(3, row.Count, row[0]);
                Assert.IsNotEmpty(row[1], row[0]);
                Assert.IsNotEmpty(row[2], row[0]);
            }
            Assert.IsTrue(Loc.Has("name.title"));
        }

        // ---- The box ----

        [UnityTest]
        public IEnumerator EveryKeyFinishesTheLineAndThenGoesOn()
        {
            foreach (var hold in new Action[] { () => _keys.Hold(Key.Space), () => _keys.Hold(Key.Enter), () => _keys.HoldRightMouse(), () => _keys.Hold(GamepadButton.South) })
            {
                var box = DialogueBox.Get();
                var run = box.Play(Three);
                yield return null;
                yield return null;
                Assert.AreEqual("dialogue.farm.talk_3", box.CurrentKey);
                Assert.IsTrue(box.IsTyping);
                StringAssert.Contains("<color=#00000000>", box.BodyText);
                yield return _keys.Press(hold);
                Assert.IsFalse(box.IsTyping, "the first press shows the whole line");
                Assert.AreEqual("dialogue.farm.talk_3", box.CurrentKey);
                Assert.AreEqual(Loc.T("dialogue.farm.talk_3"), box.BodyText);
                yield return _keys.Press(hold);
                Assert.AreEqual("dialogue.farm.talk_8", box.CurrentKey, "the second goes on");
                Assert.IsTrue(box.IsTyping, "one press never does both");
                for (int i = 0; i < 4; i++) yield return _keys.Press(hold);
                yield return Until(() => run.Done, "the last line never closed the box", 3);
                Assert.IsFalse(run.Skipped || run.Cancelled || box.IsOpen || box.Visible);
            }
        }

        [UnityTest]
        public IEnumerator AHeldKeyDoesNotRunThroughTheDialogue()
        {
            var box = DialogueBox.Get();
            box.Play(Three);
            yield return null;
            _keys.Hold(Key.Space);
            for (int i = 0; i < 30; i++) yield return null;
            Assert.AreEqual("dialogue.farm.talk_3", box.CurrentKey);
        }

        [UnityTest]
        public IEnumerator ItWritesByItselfAtTimeScaleZero()
        {
            Time.timeScale = 0;
            var box = DialogueBox.Get();
            box.Play(Three);
            yield return Until(() => !box.IsTyping && box.CurrentKey != null && box.BodyText == box.LineText, "it never got to the end of the line", 6);
        }

        [UnityTest]
        public IEnumerator NamesAreToldInTime()
        {
            var cast = new DialogueCast();
            var box = DialogueBox.Get();
            box.Signalled += signal => cast.JoeKnown |= signal == "two";
            box.Play(Three, cast);
            yield return null;
            yield return null;
            Assert.AreEqual("Oyuncu", box.SpeakerText);
            yield return _keys.Press(Key.Space);
            yield return _keys.Press(Key.Space);
            Assert.AreEqual("??", box.SpeakerText, "until he has said it");
            yield return _keys.Press(Key.Space);
            Assert.AreEqual("Patates Joe", box.SpeakerText);
            cast.PlayerName = "<b>Çağrı</b>";
            yield return _keys.Press(Key.Space);
            yield return _keys.Press(Key.Space);
            Assert.AreEqual("Memnun oldum Çağrı!", box.BodyText);
        }

        [UnityTest]
        public IEnumerator SkippingGivesEverySignalAndClosesTheBox([Values(false, true)] bool byKey)
        {
            var box = DialogueBox.Get();
            var heard = new List<string>();
            box.Signalled += heard.Add;
            var run = box.Play(Three);
            yield return null;
            yield return null;
            if (byKey)
            {
                _keys.Hold(Key.X);
                for (int i = 0; i < 3; i++) yield return null;
                Assert.IsFalse(run.Skipped, "a tap is not enough");
            }
            else box.SkipButton.onClick.Invoke();
            yield return Until(() => run.Skipped, "never skipped", 5);
            _keys.Release();
            yield return Until(() => run.Done, "never closed", 3);
            CollectionAssert.AreEqual(new[] { "one", "two", "three" }, heard);
            Assert.IsFalse(run.Cancelled);
        }

        [UnityTest]
        public IEnumerator FastForwardNeedsNoPress([Values(false, true)] bool byKey)
        {
            var box = DialogueBox.Get();
            var run = box.Play(Three);
            yield return null;
            if (byKey) _keys.Hold(Key.LeftShift);
            else box.FastButton.onClick.Invoke();
            yield return Until(() => run.Done, "it never came to the end", 8);
            Assert.IsFalse(run.Skipped);
        }

        [UnityTest]
        public IEnumerator TheLastPressDoesNotReachTheGame()
        {
            var events = EventSystem.current;
            int clicks = 0;
            var button = new GameObject("Behind", typeof(RectTransform), typeof(Button)).GetComponent<Button>();
            button.onClick.AddListener(() => clicks++);
            events.SetSelectedGameObject(button.gameObject);

            var box = DialogueBox.Get();
            var run = box.Play(DialogueScript.Of(Line("talk_4", _joe)));
            yield return null;
            yield return null;
            Assert.IsFalse(events.sendNavigationEvents, "no submit for what is behind the box");
            Assert.IsTrue(box.GetComponent<GraphicRaycaster>().enabled);
            yield return _keys.Press(Key.Space);
            _keys.Hold(Key.Space);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsFalse(box.Visible);
            Assert.IsFalse(run.Done, "it waits until the key is up");
            Assert.IsFalse(events.sendNavigationEvents);
            _keys.Release();
            yield return Until(() => run.Done, "it never let go", 2);
            Assert.IsFalse(Keyboard.current.spaceKey.wasReleasedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame);
            Assert.IsTrue(events.sendNavigationEvents);
            Assert.AreEqual(0, clicks);
        }

        [UnityTest]
        public IEnumerator SpeedAndVoiceAreKept()
        {
            var box = DialogueBox.Get();
            box.Play(Three);
            yield return null;
            box.SpeedButton.onClick.Invoke();
            Assert.AreEqual(TextSpeed.Fast, DialogueSettings.Speed);
            box.SpeedButton.onClick.Invoke();
            Assert.AreEqual(TextSpeed.Instant, DialogueSettings.Speed);
            yield return null;
            yield return null;
            yield return null;
            Assert.IsFalse(box.IsTyping);
            StringAssert.Contains("Anında", box.SpeedButton.GetComponentInChildren<Text>().text);
            box.VoiceButton.onClick.Invoke();
            Assert.IsFalse(DialogueSettings.Voice);
            StringAssert.Contains("Kapalı", box.VoiceButton.GetComponentInChildren<Text>().text);
        }

        [UnityTest]
        public IEnumerator ABoxThatGoesAwayLetsNobodyWait()
        {
            var box = DialogueBox.Get();
            var run = box.Play(Three);
            yield return null;
            Object.Destroy(box.gameObject);
            yield return null;
            Assert.IsTrue(run.Done && run.Cancelled);
            Assert.IsTrue(EventSystem.current.sendNavigationEvents);
        }

        // ---- During a match ----

        MatchDialogue Arena(params MatchRemark[] remarks)
        {
            var arena = new GameObject("Match Dialogue").AddComponent<MatchDialogue>();
            arena.Set = MatchDialogueSet.Of(0.5f, remarks);
            return arena;
        }

        static void Raise(MatchCue cue, PlayerSide side = PlayerSide.One, string card = null, int? chapter = null) => MatchNarrative.Raise(new MatchCueInfo(cue, side, card, chapter));

        [UnityTest]
        public IEnumerator ARemarkHoldsTheMatchAndLetsItGo()
        {
            var rival = Speaker("Assets/Cards/Diyalog/Konusmacilar/rakip.asset");
            var arena = Arena(new MatchRemark("dialogue.farm.talk_4", rival, MatchCue.UnitSummoned, MatchRemark.Whose.Rival, "viking", 3));
            Raise(MatchCue.UnitSummoned, PlayerSide.One, "viking", 2);
            Raise(MatchCue.UnitSummoned, PlayerSide.Two, "ninja", 2);
            Raise(MatchCue.UnitSummoned, PlayerSide.Two, "viking", 1);
            Raise(MatchCue.UnitSummoned, PlayerSide.Two, "viking");
            Raise(MatchCue.UnitDied, PlayerSide.Two, "viking", 2);
            Assert.IsFalse(MatchNarrative.IsTalking);
            Raise(MatchCue.UnitSummoned, PlayerSide.Two, "viking", 2);
            Assert.IsTrue(MatchNarrative.IsTalking, "at once, before the match goes on");
            Raise(MatchCue.UnitSummoned, PlayerSide.Two, "viking", 2);
            yield return null;
            Assert.AreEqual("Rakip", arena.Box.SpeakerText);
            yield return Until(() => !MatchNarrative.IsTalking, "a line goes by itself", 5);
            Assert.IsFalse(arena.Box.IsOpen);
            Raise(MatchCue.UnitSummoned, PlayerSide.Two, "viking", 2);
            Assert.IsFalse(MatchNarrative.IsTalking, "once per match");
            Raise(MatchCue.Started);
            Raise(MatchCue.UnitSummoned, PlayerSide.Two, "viking", 2);
            Assert.IsTrue(MatchNarrative.IsTalking, "and again in the next");
        }

        [UnityTest]
        public IEnumerator NothingStaysHeldWhenTheSceneGoes()
        {
            var arena = Arena(new MatchRemark("dialogue.farm.talk_4", _player, MatchCue.Started));
            Raise(MatchCue.Started);
            yield return null;
            Assert.IsTrue(MatchNarrative.IsTalking);
            Object.Destroy(arena.gameObject);
            yield return null;
            Assert.IsFalse(MatchNarrative.IsTalking);
            Assert.IsFalse(Object.FindAnyObjectByType<DialogueBox>().IsOpen);
            Raise(MatchCue.Started);
            Assert.IsFalse(MatchNarrative.IsTalking, "it does not listen any more");

            Arena(new MatchRemark("dialogue.farm.talk_4", _player, MatchCue.Started));
            Raise(MatchCue.Started);
            Object.Destroy(Object.FindAnyObjectByType<DialogueBox>().gameObject); // The box first.
            yield return null;
            yield return null;
            Assert.IsFalse(MatchNarrative.IsTalking);
        }

        [UnityTest]
        public IEnumerator ThePauseMenuGetsTheKeys()
        {
            var arena = Arena(new MatchRemark("dialogue.farm.talk_4", _player, MatchCue.Started));
            Raise(MatchCue.Started);
            yield return null;
            Time.timeScale = 0;
            yield return null;
            yield return null;
            Assert.IsFalse(arena.Box.Visible);
            Assert.IsTrue(EventSystem.current.sendNavigationEvents);
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime) yield return null;
            Assert.IsTrue(MatchNarrative.IsTalking, "it waits as well");
            Time.timeScale = 1;
            yield return null;
            yield return null;
            Assert.IsTrue(arena.Box.Visible);
            Assert.IsFalse(EventSystem.current.sendNavigationEvents);
            yield return Until(() => !MatchNarrative.IsTalking, "never went on", 5);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheMatchSceneGetsItByItselfAndLosesIt()
        {
            TestProfile.Use(new SaveData { unlockEverything = true });
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Match.unity", new LoadSceneParameters(LoadSceneMode.Single));
            Assert.AreEqual(1, Object.FindObjectsByType<MatchDialogue>(FindObjectsInactive.Include).Length);
            yield return null; // The match begins: whatever held the one before is let go.
            SaveSlots.Run.joeKnown = true;
            Raise(MatchCue.Started, chapter: 0);
            yield return null;
            Assert.IsTrue(MatchNarrative.IsTalking);
            // In the middle of the line.
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MainMenu.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            Assert.IsFalse(MatchNarrative.IsTalking);
            Assert.IsNull(Object.FindAnyObjectByType<MatchDialogue>());
            Assert.IsNull(Object.FindAnyObjectByType<DialogueBox>());
            Assert.IsTrue(EventSystem.current.sendNavigationEvents);
            GameFlow.Reset();
        }

        [UnityTest]
        public IEnumerator WithoutARemarkTheMatchNeverWaits()
        {
            var nothing = new GameObject("Match Dialogue").AddComponent<MatchDialogue>();
            var empty = Arena();
            var other = Arena(new MatchRemark("dialogue.farm.talk_4", _player, MatchCue.UnitDied));
            foreach (var arena in new[] { nothing, empty, other }) Assert.IsFalse(arena.Speaks);
            foreach (MatchCue cue in Enum.GetValues(typeof(MatchCue)))
            {
                if (cue == MatchCue.UnitDied) continue;
                Raise(cue, chapter: 0);
                Assert.IsFalse(MatchNarrative.IsTalking, cue.ToString());
            }
            yield return null;
            Assert.IsNull(Object.FindAnyObjectByType<DialogueBox>(), "not even a box is made");
        }

        [Test]
        public void JoeSpeaksOnlyOnceHeIsKnownAndOnlyInTheFirstChapter()
        {
            var arena = new GameObject("Match Dialogue").AddComponent<MatchDialogue>();
            arena.Set = Resources.Load<MatchDialogueSet>("MatchDialogue");
            Assert.AreEqual(1, arena.Set.Remarks.Count);
            Raise(MatchCue.Started, chapter: 0);
            Assert.IsFalse(MatchNarrative.IsTalking);
            SaveSlots.Run.joeKnown = true;
            Raise(MatchCue.Started);
            Raise(MatchCue.Started, chapter: 1);
            Assert.IsFalse(MatchNarrative.IsTalking);
            Raise(MatchCue.Started, chapter: 0);
            Assert.IsTrue(MatchNarrative.IsTalking);
        }
    }
}
