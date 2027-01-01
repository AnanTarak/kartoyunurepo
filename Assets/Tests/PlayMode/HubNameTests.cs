using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>Changing the player's name at home: the pencil, its window, and what ends up in run.json.</summary>
    public sealed class HubNameTests
    {
        NarrativeKeys _keys;
        HubController _hub;

        static ProgressionRules Rules => AssetDatabase.LoadAssetAtPath<ProgressionRules>("Assets/Cards/_Ilerleme.asset");
        static GameObject Selected => EventSystem.current.currentSelectedGameObject;
        static string RunPath => Path.Combine(SaveFile.FolderOf(0), "run.json");
        static string SavedName => JsonUtility.FromJson<RunInfo>(File.ReadAllText(RunPath)).playerName;
        NameEntry Window => _hub.NameEntry;

        [SetUp]
        public void SetUp() => _keys = new NarrativeKeys();

        [TearDown]
        public void TearDown()
        {
            _keys.Dispose();
            TestProfile.Use(new SaveData { unlockEverything = true });
        }

        static SaveData Save() => new SaveData { unlockEverything = true, starterPotsOpened = 7, starterDone = true, medals = 5 };

        IEnumerator OpenHub(string name = "Şule")
        {
            if (name != null) TestProfile.UseSlot(Save(), new RunInfo { playerName = name, introDone = true, joeKnown = true });
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Hub.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            _hub = Object.FindAnyObjectByType<HubController>();
        }

        /// <summary>Opens the window and lets it see that every key is up.</summary>
        IEnumerator OpenWindow()
        {
            yield return null; // In the frame in which it has closed it does not open again.
            _hub.EditNameButton.onClick.Invoke();
            Assert.IsTrue(Window.IsOpen);
            yield return null;
            yield return null;
        }

        void AssertHome(string name)
        {
            Assert.IsFalse(Window.IsOpen || Window.gameObject.activeSelf);
            Assert.IsTrue(_hub.HomeScreen.activeSelf);
            Assert.AreEqual((name, name), (_hub.NameText, SavedName));
            Assert.AreEqual(name, SaveSlots.Run.playerName);
            Assert.AreEqual(_hub.EditNameButton.gameObject, Selected, "the focus is back on the pencil");
            Assert.IsTrue(_hub.MapButton.IsInteractable());
        }

        [UnityTest]
        public IEnumerator TheWindowOpensWithTheNameAndShutsTheHubOff()
        {
            yield return OpenHub();
            yield return OpenWindow();
            Assert.AreEqual("Şule", Window.Input.text);
            Assert.AreEqual(Loc.T("name.count", 4, PlayerName.MaxLength), Window.CounterText);
            Assert.AreEqual(Loc.T("hub.name.line"), Window.LineText);
            Assert.AreEqual(Window.Input.gameObject, Selected);
            Assert.IsTrue(Window.Input.isFocused);
            foreach (var behind in _hub.HomeScreen.GetComponentsInChildren<Selectable>()) Assert.IsFalse(behind.IsInteractable(), behind.name);

            // A click on the map button lands on the window's shade.
            var hits = new List<RaycastResult>();
            var click = new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(null, _hub.MapButton.transform.position) };
            EventSystem.current.RaycastAll(click, hits);
            Assert.IsNotEmpty(hits);
            Assert.IsTrue(hits[0].gameObject.transform.IsChildOf(Window.transform), hits[0].gameObject.name);

            // No way leads out of the window with the arrows of a gamepad.
            foreach (var part in Window.GetComponentsInChildren<Selectable>())
                foreach (var next in new[] { part.FindSelectableOnUp(), part.FindSelectableOnDown(), part.FindSelectableOnLeft(), part.FindSelectableOnRight() })
                    Assert.IsTrue(next == null || next.transform.IsChildOf(Window.transform), part.name);
        }

        [UnityTest]
        public IEnumerator SavingWritesTheSlotThePlateTheSlotScreenAndTheDialogues()
        {
            yield return OpenHub();
            yield return OpenWindow();
            Window.Input.text = "  Işıl   Öğüç ";
            Window.ConfirmButton.onClick.Invoke();
            AssertHome("Işıl Öğüç");
            Assert.AreEqual("Işıl Öğüç", SaveSlots.Describe(0, Rules).PlayerName);
            Assert.AreEqual("Işıl Öğüç", DialogueCast.OfRun.Player);
            var run = JsonUtility.FromJson<RunInfo>(File.ReadAllText(RunPath));
            Assert.IsTrue(run.introDone && run.joeKnown, "the rest of the run stays");

            TestProfile.Restart();
            yield return OpenHub(null);
            Assert.AreEqual("Işıl Öğüç", _hub.NameText);
        }

        [UnityTest]
        public IEnumerator EnterSavesAndDoesNotPressThePencilBehindIt()
        {
            yield return OpenHub();
            EventSystem.current.SetSelectedGameObject(_hub.EditNameButton.gameObject);
            yield return null;
            yield return _keys.Press(Key.Enter);
            Assert.IsTrue(Window.IsOpen, "the pencil works with Enter, which does not confirm at once");
            Window.Input.text = "Ece";
            yield return _keys.Press(Key.Enter);
            for (int i = 0; i < 5; i++) yield return null;
            AssertHome("Ece");
        }

        [UnityTest]
        public IEnumerator EscapeClosesOnlyTheWindow()
        {
            yield return OpenHub();
            string before = File.ReadAllText(RunPath);
            yield return OpenWindow();
            Window.Input.text = "Başka";
            yield return _keys.Press(Key.Escape);
            for (int i = 0; i < 5; i++) yield return null;
            AssertHome("Şule");
            Assert.AreEqual(before, File.ReadAllText(RunPath), "nothing was written");
            Assert.AreEqual("Hub", SceneManager.GetActiveScene().name);

            // What was typed is forgotten, and the button does the same as the key.
            yield return OpenWindow();
            Assert.AreEqual("Şule", Window.Input.text);
            Window.Input.text = "Başka";
            Window.CancelButton.onClick.Invoke();
            AssertHome("Şule");

            // Only now does Escape lead on.
            yield return _keys.Press(Key.Escape);
            yield return NarrativeKeys.Until(() => SceneManager.GetActiveScene().name == GameFlow.MenuScene, "no menu");
        }

        [UnityTest]
        public IEnumerator EnterOnCancelCancels()
        {
            yield return OpenHub();
            yield return OpenWindow();
            Window.Input.text = "Başka";
            EventSystem.current.SetSelectedGameObject(Window.CancelButton.gameObject);
            yield return null;
            yield return _keys.Press(Key.Enter);
            AssertHome("Şule");
        }

        [UnityTest]
        public IEnumerator AGamepadOpensSavesAndCancels()
        {
            yield return OpenHub();
            EventSystem.current.SetSelectedGameObject(_hub.EditNameButton.gameObject);
            yield return null;
            yield return _keys.Press(() => _keys.Hold(GamepadButton.South));
            Assert.IsTrue(Window.IsOpen);
            Window.Input.text = "";
            yield return _keys.Press(() => _keys.Hold(GamepadButton.South));
            Assert.IsTrue(Window.IsOpen, "no suggestion takes the place of a name there is");
            Assert.AreEqual("", Window.Input.text);
            yield return _keys.Press(() => _keys.Hold(GamepadButton.East));
            AssertHome("Şule");
            yield return OpenWindow();
            Window.Input.text = "Can";
            yield return _keys.Press(() => _keys.Hold(GamepadButton.South));
            AssertHome("Can");
        }

        [UnityTest]
        public IEnumerator AnEmptyNameIsNotTaken()
        {
            yield return OpenHub();
            yield return OpenWindow();
            foreach (string nothing in new[] { "", "    ", "<b></b>" })
            {
                Window.Input.text = nothing;
                if (!PlayerName.IsValid(Window.Input.text)) Assert.IsFalse(Window.ConfirmButton.interactable, nothing);
                else continue; // The field has dropped the brackets, what is left is a name.
                yield return _keys.Press(Key.Enter);
                Assert.IsTrue(Window.IsOpen);
                Assert.AreEqual(("Şule", "Şule"), (_hub.NameText, SavedName));
            }
            yield return _keys.Press(Key.Escape);
            AssertHome("Şule");
        }

        [UnityTest]
        public IEnumerator LongNamesAndTagsAreCut()
        {
            yield return OpenHub();
            yield return OpenWindow();
            Window.Input.text = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
            Assert.AreEqual(Loc.T("name.count", 16, 16), Window.CounterText);
            Window.Confirm();
            AssertHome("ABCDEFGHIJKLMNOP");
            yield return OpenWindow();
            Window.Input.text = "<i>Ali</i>";
            Window.Confirm();
            Assert.IsFalse(SavedName.Contains("<") || SavedName.Contains(">"), SavedName);
            AssertHome(SaveSlots.Run.playerName);
        }

        [UnityTest]
        public IEnumerator WithoutASlotThereIsNoPencil()
        {
            TestProfile.Use(Save());
            yield return OpenHub(null);
            Assert.IsFalse(GameFlow.HasRun);
            Assert.IsFalse(_hub.EditNameButton.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator ANameThatCannotBeSavedIsNotShown()
        {
            yield return OpenHub();
            yield return OpenWindow();
            // A folder in the place of the file cannot be written over.
            File.Delete(RunPath);
            Directory.CreateDirectory(RunPath);
            File.WriteAllText(Path.Combine(RunPath, "x"), "");
            LogAssert.Expect(LogType.Error, new Regex("could not be saved"));
            Window.Input.text = "Ece";
            Window.Confirm();
            Assert.IsTrue(Window.IsOpen, "it asks again");
            Assert.AreEqual(Loc.T("hub.name.failed"), Window.LineText);
            Assert.AreEqual("Ece", Window.Input.text);
            Assert.AreEqual(("Şule", "Şule"), (_hub.NameText, SaveSlots.Run.playerName));
            Directory.Delete(RunPath, true);
            Window.Confirm();
            AssertHome("Ece");
        }

        [UnityTest]
        public IEnumerator ThePencilIsReachedWithTheArrowsAndStaysClearOfTheName()
        {
            yield return OpenHub("WWWWWWWWWWWWWWWW");
            var pencil = _hub.EditNameButton;
            Assert.AreEqual(pencil, _hub.MapButton.FindSelectableOnLeft());
            Assert.IsNotNull(pencil.FindSelectableOnRight());

            Canvas.ForceUpdateCanvases();
            var label = _hub.HomeScreen.GetComponentsInChildren<Text>().Single(t => t.text == "WWWWWWWWWWWWWWWW");
            var letters = label.cachedTextGenerator;
            Assert.AreEqual(1, letters.lineCount, "one line");
            Assert.AreEqual(16, letters.characterCountVisible, "every letter");
            var plate = (RectTransform)label.transform.parent.parent;
            float width = letters.GetPreferredWidth(label.text, Settings(label)) / label.pixelsPerUnit;
            Assert.LessOrEqual(width, label.rectTransform.rect.width + 1);
            var corners = new Vector3[4];
            plate.GetWorldCorners(corners);
            float end = corners[2].x;
            ((RectTransform)pencil.transform).GetWorldCorners(corners);
            Assert.Less(end, corners[0].x, "the pencil is beside the plate");
        }

        static TextGenerationSettings Settings(Text label)
        {
            var settings = label.GetGenerationSettings(Vector2.zero);
            settings.resizeTextForBestFit = false;
            settings.fontSize = label.cachedTextGenerator.fontSizeUsedForBestFit;
            settings.scaleFactor = 1; // The size above is in pixels already.
            return settings;
        }
    }
}
