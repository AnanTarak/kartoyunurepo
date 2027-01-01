using System;
using System.Linq;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static PatatesJoe.EditorTools.SceneEdit;
using static PatatesJoe.EditorTools.UiFactory;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// A: save slots, hub, sandbox. Adds what is missing; running it again changes nothing. Deck builder and shop are moved
    /// out of the menu scene as they are, so whatever was arranged in them by hand comes along.
    /// </summary>
    static partial class SlotHubBuilder
    {
        internal const string HubPath = "Assets/Scenes/Hub.unity", SandboxPath = "Assets/Scenes/Sandbox.unity";

        // Places on the start screen now that deck and shop have left it, and where the buttons stood before.
        internal static readonly Vector2 SettingsPlace = new Vector2(275, -128), QuitPlace = new Vector2(275, -214);
        static readonly Vector2 OldSettings = new Vector2(275, -214), OldQuit = new Vector2(275, -300),
            OldPots = new Vector2(607, -214), PotsPlace = new Vector2(607, -128);

        internal static void Install()
        {
            StoryRules();
            BuildIfMissing(HubPath, BuildHub);
            MoveDeckAndShop();
            AddNameEdit();
            InScene(MenuSceneBuilder.ScenePath, scene => AddTo(Find<MainMenu>(scene)));
            BuildIfMissing(SandboxPath, BuildSandbox);
            AssetDatabase.SaveAssets();
            Debug.Log("Mashed!: Kayıtlar, ev ve deneme modu hazır.");
        }

        /// <summary>
        /// Joe belongs to the story, and with him seven pots make a deck. Both only the first time, so that a number of pots
        /// that is chosen later stays.
        /// </summary>
        static void StoryRules()
        {
            var joe = AssetDatabase.LoadAssetAtPath<PotatoCardData>("Assets/Cards/Units/patates_joe.asset");
            if (joe == null || joe.IsStoryCard) return;
            AssetWriter.Set(joe, ("storyCard", true));
            var pots = ProgressionAssets.Rules().Pots;
            if (pots.StarterPots == 8) AssetWriter.Set(pots, ("starterPots", 7));
        }

        /// <summary>Works beside whatever is open in the editor, and leaves it open.</summary>
        static void BuildIfMissing(string path, Action build)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null) return;
            var before = EditorSceneManager.GetSceneManagerSetup();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            build();
            AssetWriter.EnsureFolder(path);
            EditorSceneManager.SaveScene(scene, path);
            if (before.Any(s => s.isLoaded && !string.IsNullOrEmpty(s.path))) EditorSceneManager.RestoreSceneManagerSetup(before);
        }

        // ---- Deck and shop, from the menu into the hub ----

        static void MoveDeckAndShop()
        {
            InScene(HubPath, hubScene =>
            {
                var hub = Find<HubController>(hubScene);
                if (IsSet(hub, "deckBuilder") && IsSet(hub, "shop")) return false;
                InScene(MenuSceneBuilder.ScenePath, menuScene =>
                {
                    Take<DeckBuilderView>("deckBuilder", menuScene, () => MenuSceneBuilder.BuildDeckBuilder(hub.transform));
                    Take<ShopView>("shop", menuScene, () => ShopBuilder.BuildShop(hub.transform));
                    // First here, then there: whatever happens in between, nothing is lost.
                    EditorSceneManager.SaveScene(hubScene);
                    return true;
                });
                return false; // Saved already.

                void Take<T>(string field, Scene from, Func<T> build) where T : Component
                {
                    if (IsSet(hub, field)) return;
                    var part = from.GetRootGameObjects().Select(o => o.GetComponentInChildren<T>(true)).FirstOrDefault(c => c != null);
                    if (part == null) part = build();
                    else
                    {
                        part.transform.SetParent(null, false); // Only a root can change scenes.
                        SceneManager.MoveGameObjectToScene(part.gameObject, hub.gameObject.scene);
                        part.transform.SetParent(hub.transform, false);
                    }
                    part.gameObject.SetActive(false);
                    AssetWriter.Set(hub, (field, part));
                }
            });
        }

        // ---- Menu scene ----

        /// <summary>Adds what is missing and leaves everything else where it is. False when nothing was.</summary>
        internal static bool AddTo(MainMenu menu)
        {
            bool changed = false;
            var fields = new SerializedObject(menu);
            var start = ((GameObject)fields.FindProperty("startScreen").objectReferenceValue).transform;
            // What the hub has now. Left over here only when the last run was interrupted.
            foreach (var part in menu.GetComponentsInChildren<DeckBuilderView>(true).Cast<Component>().Concat(menu.GetComponentsInChildren<ShopView>(true)).ToArray()) Remove(part.transform);
            Remove(start.Find("Build Deck"));
            Remove(start.Find("Shop"));

            if (!IsSet(menu, "runStatus"))
            {
                var status = start.Find("Deck Status/Label");
                AssetWriter.Set(menu, ("runStatus", status.GetComponent<Text>()));
                changed = true;
            }
            if (!IsSet(menu, "slots"))
            {
                // Together with the slots, so that a button that is moved back by hand stays there.
                Move(fields.FindProperty("settings"), OldSettings, SettingsPlace);
                Move(fields.FindProperty("quit"), OldQuit, QuitPlace);
                Move(fields.FindProperty("pots"), OldPots, PotsPlace);
                AssetWriter.Set(menu, ("slots", BuildSlots(menu.transform)));
                changed = true;
            }
            if (!IsSet(menu, "onlinePanel"))
            {
                var modes = ((GameObject)fields.FindProperty("modeScreen").objectReferenceValue).transform;
                var online = (Button)fields.FindProperty("online").objectReferenceValue;
                AssetWriter.Set(menu, ("onlinePoster", Poster(online)), ("onlinePanel", BuildOnline(menu.transform)), ("posters", Group(modes)));
                changed = true;
            }
            if (!IsSet(menu, "sandbox"))
            {
                fields.Update();
                var slots = ((Component)fields.FindProperty("slots").objectReferenceValue).transform;
                AssetWriter.Set(menu, ("sandbox", Labelled(Button(slots, "Sandbox", Center, new Vector2(690, -424), new Vector2(420, 62), "", 24), "sandbox.open")));
                changed = true;
            }
            changed |= SandboxToSlots(fields);
            return changed;

            void Remove(Transform part)
            {
                if (part == null) return;
                UnityEngine.Object.DestroyImmediate(part.gameObject);
                changed = true;
            }
        }

        /// <summary>A button that was moved by hand stays where it is.</summary>
        static void Move(SerializedProperty button, Vector2 from, Vector2 to)
        {
            var rect = (RectTransform)((Component)button.objectReferenceValue).transform;
            if (rect.anchoredPosition == from) rect.anchoredPosition = to;
        }

        // ---- Save slots ----

        static SlotScreen BuildSlots(Transform canvas)
        {
            var screen = MenuSceneBuilder.Dim(canvas, "Slot Screen", 0.62f);
            var content = Stretch(Rect(screen, "Content", Center, Vector2.zero, Vector2.zero));
            ZeldaUi.Localize(ZeldaUi.NamePlate(content, "Title", Center, new Vector2(0, 440), new Vector2(640, 92), "", 48), "slot.screen");
            var slots = Enumerable.Range(0, SaveSlots.Count).Select(i => SlotFrame(content, i, (i - 1) * 590)).ToArray();
            var message = Label(content, "Message", Center, new Vector2(0, -372), new Vector2(1500, 40), "", 26, new Color(1, 0.72f, 0.55f));
            var back = Labelled(Button(content, "Back", Center, new Vector2(0, -446), new Vector2(300, 80), "", 34), "slot.back");

            var (question, window) = Question(canvas);
            var view = screen.gameObject.AddComponent<SlotScreen>();
            var yes = window.Find("Yes").GetComponent<Button>();
            AssetWriter.Set(view, ("slots", slots), ("back", back), ("message", message), ("content", Group(content)),
                ("question", question.gameObject), ("questionTitle", window.Find("Title").GetComponent<Text>()), ("questionText", window.Find("Text").GetComponent<Text>()),
                ("yes", yes), ("yesLabel", yes.GetComponentInChildren<Text>(true)), ("no", window.Find("No").GetComponent<Button>()));
            question.SetAsLastSibling(); // Above the slots.
            screen.gameObject.SetActive(false);
            return view;
        }

        /// <summary>The window that used to ask before starting over. StartOverBuilder puts one into every menu.</summary>
        static (Transform question, Transform window) Question(Transform canvas)
        {
            var question = canvas.Find("Start Over Screen");
            return (question, question.Find("Window/Fill"));
        }

        static SlotCard SlotFrame(Transform parent, int index, float x)
        {
            var window = ZeldaUi.Frame(parent, "Slot " + (index + 1), Center, new Vector2(x, 24), new Vector2(560, 720)).transform;
            var title = ZeldaUi.NamePlate(window, "Title", Top, new Vector2(0, -2), new Vector2(300, 66), "", 34);

            var details = Stretch(Rect(window, "Details", Center, Vector2.zero, Vector2.zero));
            var name = Display(details, "Player Name", Top, new Vector2(0, -98), new Vector2(480, 68), "", 48, Cream);
            var track = Image(details, "Track", Top, new Vector2(0, -164), new Vector2(460, 42), UiArt.Plate, Plum);
            var area = Stretch(Rect(track.transform, "Area", Center, Vector2.zero, Vector2.zero), 4);
            var fill = Image(area, "Fill", Center, Vector2.zero, Vector2.zero, null, Rust);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(0.5f, 1);
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            var percent = Label(track.transform, "Percent", Center, Vector2.zero, new Vector2(440, 34), "", 23, Cream);
            var level = Label(details, "Level", Top, new Vector2(0, -226), new Vector2(480, 40), "", 27, Cream);
            var cards = Label(details, "Cards", Top, new Vector2(0, -278), new Vector2(480, 40), "", 27, Cream);
            var medalPlate = Image(details, "Medals", Top, new Vector2(0, -340), new Vector2(230, 58), UiArt.Plate, Coal);
            Image(medalPlate.transform, "Icon", new Vector2(0, 0.5f), new Vector2(36, 0), new Vector2(52, 52), UiArt.Medal, Color.white);
            var medals = Display(medalPlate.transform, "Label", Center, new Vector2(30, 0), new Vector2(150, 48), "", 32, Amber, TextAnchor.MiddleLeft);
            var played = Label(details, "Last Played", Top, new Vector2(0, -402), new Vector2(490, 36), "", 22, new Color(1, 0.95f, 0.84f, 0.8f));

            var note = Label(window, "Note", Top, new Vector2(0, -250), new Vector2(440, 260), "", 31, Cream);
            var play = Button(window, "Play", Bottom, new Vector2(0, 168), new Vector2(420, 100), "", 42, ButtonStyle.Primary);
            var clear = Labelled(Button(window, "Clear", Bottom, new Vector2(0, 66), new Vector2(300, 58), "", 24), "slot.clear");

            var card = window.parent.gameObject.AddComponent<SlotCard>();
            AssetWriter.Set(card, ("title", title), ("details", details.gameObject), ("playerName", name), ("percent", percent), ("fill", fill.rectTransform),
                ("cards", cards), ("level", level), ("medals", medals), ("played", played), ("note", note), ("play", play),
                ("playLabel", play.GetComponentInChildren<Text>()), ("clear", clear));
            return card;
        }

        // ---- Online ----

        /// <summary>The poster built with the modes: its sign gets a use, and the line below stops promising other players.</summary>
        /// <summary>The way into the sandbox was beside the modes, which the title screen no longer opens.</summary>
        static bool SandboxToSlots(SerializedObject menu)
        {
            menu.Update();
            var sandbox = ((Button)menu.FindProperty("sandbox").objectReferenceValue).transform;
            var slots = ((Component)menu.FindProperty("slots").objectReferenceValue).transform;
            var modes = ((GameObject)menu.FindProperty("modeScreen").objectReferenceValue).transform;
            if (sandbox.parent != modes) return false;
            sandbox.SetParent(slots, false);
            return true;
        }

        static OnlinePoster Poster(Button online)
        {
            var picture = online.transform.Find("Place/Face/Picture/Fill");
            var sign = picture.Find("Soon");
            var line = online.transform.Find("Place/Face/Line");
            if (line != null) ZeldaUi.Localize(line.GetComponent<Text>(), "online.line");
            var poster = online.gameObject.AddComponent<OnlinePoster>();
            AssetWriter.Set(poster, ("sign", sign.gameObject), ("signText", sign.Find("Label").GetComponent<Text>()),
                ("potatoes", new Graphic[] { picture.Find("ninja").GetComponent<Image>(), picture.Find("kovboy").GetComponent<Image>() }));
            return poster;
        }

        static OnlinePanel BuildOnline(Transform canvas)
        {
            var screen = MenuSceneBuilder.Dim(canvas, "Online Window", 0.6f);
            var window = ZeldaUi.Frame(screen, "Window", Center, Vector2.zero, new Vector2(960, 560)).transform;
            ZeldaUi.Localize(ZeldaUi.NamePlate(window, "Title", Top, new Vector2(0, -2), new Vector2(340, 76), "", 40), "online.title");
            var text = Label(window, "Text", Top, new Vector2(0, -186), new Vector2(820, 190), "", 31, Cream);
            var deck = Label(window, "Deck", Top, new Vector2(0, -330), new Vector2(820, 80), "", 28, Amber);
            var start = Button(window, "Start", Bottom, new Vector2(-195, 84), new Vector2(360, 88), "", 34, ButtonStyle.Primary);
            var back = Labelled(Button(window, "Back", Bottom, new Vector2(195, 84), new Vector2(360, 88), "", 34), "slot.back");
            var panel = screen.gameObject.AddComponent<OnlinePanel>();
            AssetWriter.Set(panel, ("text", text), ("deck", deck), ("start", start), ("startLabel", start.GetComponentInChildren<Text>()), ("back", back));
            screen.gameObject.SetActive(false);
            return panel;
        }

        // ---- Short-hands ----

        static Button Labelled(Button button, string key)
        {
            ZeldaUi.Localize(button.GetComponentInChildren<Text>(true), key);
            return button;
        }

        static CanvasGroup Group(Transform part) => part.TryGetComponent(out CanvasGroup group) ? group : part.gameObject.AddComponent<CanvasGroup>();
    }
}
