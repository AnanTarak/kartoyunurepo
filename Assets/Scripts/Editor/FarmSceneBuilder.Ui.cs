using PatatesJoe.UI;
using UnityEngine;
using UnityEngine.UI;
using static PatatesJoe.EditorTools.UiFactory;

namespace PatatesJoe.EditorTools
{
    // Screens of field and dialogue. Frames, name plates and key caps come from ZeldaUi.
    static partial class FarmSceneBuilder
    {
        /// <summary>Sorting orders: above the HUD of any scene, and the curtain above all.</summary>
        const int BoxOrder = 50, WindowOrder = 55, FadeOrder = 60;

        static readonly Vector2 TopLeft = new Vector2(0, 1), LeftSide = new Vector2(0, 0.5f), BottomRight = new Vector2(1, 0);

        // ---- Dialogue box ----

        /// <summary>In Resources, so that any scene can have it. Delete the prefab to have it built with new frames.</summary>
        static DialogueBox BoxPrefab => AssetWriter.GetOrCreatePrefab(Talks + "Resources/DialogueBox.prefab", () =>
        {
            var canvas = ScreenCanvas("DialogueBox", BoxOrder);
            var group = canvas.gameObject.AddComponent<CanvasGroup>();
            // Takes every click, so that none reaches the game.
            Stretch(Image(canvas, "Blocker", Center, Vector2.zero, Vector2.zero, null, Color.clear, raycast: true).rectTransform);

            const float width = 1460, height = 268;
            var window = Rect(canvas, "Window", Bottom, new Vector2(0, 40 + height / 2), new Vector2(width, height));
            var inside = ZeldaUi.Frame(window, "Frame", Center, Vector2.zero, new Vector2(width, height)).transform;

            var face = Image(inside, "Portrait", LeftSide, new Vector2(116, -8), new Vector2(184, 184), UiArt.Plate, Coal);
            Stretch(Image(face.transform, "Line", Center, Vector2.zero, Vector2.zero, UiArt.Plate, Amber).rectTransform, 3);
            var back = Image(face.transform, "Back", Center, Vector2.zero, Vector2.zero, UiArt.Plate, new Color(0.45f, 0.6f, 0.34f));
            Stretch(back.rectTransform, 7);
            back.gameObject.AddComponent<Mask>();
            var portrait = Image(back.transform, "Picture", Center, new Vector2(0, -6), new Vector2(184, 184), null, Color.white);
            portrait.preserveAspect = true;

            var body = Label(inside, "Text", Center, Vector2.zero, Vector2.zero, "", 36, Cream, TextAnchor.UpperLeft);
            Stretch(body.rectTransform);
            body.rectTransform.offsetMin = new Vector2(236, 26);
            body.rectTransform.offsetMax = new Vector2(-60, -34);
            body.fontStyle = FontStyle.Normal;
            body.lineSpacing = 1.12f;
            body.supportRichText = true;
            body.resizeTextMinSize = 22;
            Shade(body);

            var name = ZeldaUi.NamePlate(window, "Name", TopLeft, new Vector2(196, -4), new Vector2(316, 62), "", 32);
            var mark = Rect(inside, "Next", BottomRight, new Vector2(-52, 36), new Vector2(34, 26));
            Arrow(mark, 0, 34, 24, Coal);
            Arrow(mark, 2, 24, 16, Amber);

            var skip = Tool("Skip", 0, 158, out _);
            var fast = Tool("Fast", 1, 158, out _);
            var speed = Tool("Speed", 2, 206, out var speedLabel);
            var voice = Tool("Voice", 3, 170, out var voiceLabel);
            ZeldaUi.Localize(skip.GetComponentInChildren<Text>(), "dialogue.skip");
            ZeldaUi.Localize(fast.GetComponentInChildren<Text>(), "dialogue.fast");
            // Fills while the key is held.
            var fill = Image(skip.transform, "Held", Bottom, new Vector2(-75, -7), new Vector2(150, 6), null, Amber);
            fill.rectTransform.pivot = new Vector2(0, 0.5f);

            var audio = canvas.gameObject.AddComponent<AudioSource>();
            (audio.playOnAwake, audio.spatialBlend) = (false, 0);
            var box = canvas.gameObject.AddComponent<DialogueBox>();
            AssetWriter.Set(box, ("group", group), ("raycaster", canvas.GetComponent<GraphicRaycaster>()), ("window", window), ("speakerName", name), ("namePlate", window.Find("Name").gameObject),
                ("portraitFrame", face.gameObject), ("portrait", portrait), ("body", body), ("wideLeft", 52f), ("nextMark", mark), ("skip", skip), ("skipFill", fill.rectTransform), ("fast", fast),
                ("speedButton", speed), ("speedLabel", speedLabel), ("voiceButton", voice), ("voiceLabel", voiceLabel), ("voice", audio));
            return canvas.gameObject;

            // From the right edge, above the frame.
            Button Tool(string title, int place, float wide, out Text label)
            {
                float right = new[] { 0f, 168, 336, 552 }[place];
                var button = Button(window, title, Vector2.one, new Vector2(-24 - right - wide / 2, 27), new Vector2(wide, 44), "", 20);
                label = button.GetComponentInChildren<Text>();
                return button;
            }
        }).GetComponent<DialogueBox>();

        /// <summary>Triangle that points down, from thin bars.</summary>
        static void Arrow(Transform parent, float lift, float width, float height, Color color)
        {
            const int bars = 8;
            for (int i = 0; i < bars; i++)
                Image(parent, "Bar", Center, new Vector2(0, lift + height * (0.5f - (i + 0.5f) / bars)), new Vector2(width * (1 - (float)i / bars), height / bars + 0.5f), null, color);
        }

        static void Shade(Text label)
        {
            var shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.6f);
            shadow.effectDistance = new Vector2(2, -2);
        }

        // ---- The field ----

        static void BuildUi(FarmWalker walker, FarmJoe joe, FarmPotato[] potatoes, Transform door)
        {
            EventSystem();
            var hud = ScreenCanvas("Farm UI");

            var prompt = Stretch(Rect(hud, "Prompt", Center, Vector2.zero, Vector2.zero));
            var promptGroup = prompt.gameObject.AddComponent<CanvasGroup>();
            var box = ZeldaUi.KeyPrompt(prompt, "Box", Center, Vector2.zero, "E", "");
            var promptBox = prompt.gameObject.AddComponent<PromptBox>();
            AssetWriter.Set(promptBox, ("group", promptGroup), ("box", box), ("keyLabel", Named(box, "Key")), ("caption", Named(box, "Caption")));

            var quest = Rect(hud, "Quest", TopLeft, new Vector2(256, -84), new Vector2(440, 100));
            var questGroup = quest.gameObject.AddComponent<CanvasGroup>();
            var questInside = ZeldaUi.Frame(quest, "Frame", Center, Vector2.zero, new Vector2(440, 100)).transform;
            ZeldaUi.Localize(Display(questInside, "Title", Top, new Vector2(0, -22), new Vector2(380, 28), "", 21, Amber), "quest.title");
            var questLabel = Label(questInside, "Label", Center, new Vector2(0, -12), new Vector2(380, 42), "", 29, Cream);
            var banner = quest.gameObject.AddComponent<QuestBanner>();
            AssetWriter.Set(banner, ("group", questGroup), ("plate", quest), ("label", questLabel));

            var gain = Display(hud, "Gain", Center, new Vector2(0, -118), new Vector2(500, 60), "", 40, Amber);
            Shade(gain);
            var gainGroup = gain.gameObject.AddComponent<CanvasGroup>();
            var hint = Label(hud, "Hint", Bottom, new Vector2(0, 54), new Vector2(1100, 40), "", 25, Cream);
            Shade(ZeldaUi.Localize(hint, "farm.hint"));
            var hintGroup = hint.gameObject.AddComponent<CanvasGroup>();

            var windows = ScreenCanvas("Farm Windows", WindowOrder);
            var name = BuildNameEntry(windows);
            var (leavePanel, leave, stay) = BuildLeave(windows);

            var curtain = ScreenCanvas("Fade", FadeOrder);
            var cover = Image(curtain, "Black", Center, Vector2.zero, Vector2.zero, null, Color.clear);
            Stretch(cover.rectTransform);
            var fade = curtain.gameObject.AddComponent<ScreenFade>();
            AssetWriter.Set(fade, ("cover", cover));

            var controller = new GameObject("Farm Controller").AddComponent<FarmController>();
            AssetWriter.Set(controller, ("progression", ProgressionAssets.Rules()), ("walker", walker), ("joe", joe), ("potatoes", potatoes), ("door", door),
                ("firstSight", FirstSight), ("talk", Talk), ("afterName", AfterName), ("visits", VisitTalks),
                ("prompt", promptBox), ("quest", banner), ("nameEntry", name), ("fade", fade), ("gain", gainGroup), ("gainLabel", gain), ("hint", hintGroup),
                ("leavePanel", leavePanel), ("leaveButton", leave), ("stayButton", stay));
        }

        static Text Named(Transform root, string name)
        {
            foreach (var label in root.GetComponentsInChildren<Text>(true))
                if (label.name == name) return label;
            throw new System.ArgumentException($"{root.name} has no text '{name}'.");
        }

        internal static NameEntry BuildNameEntry(Transform canvas)
        {
            var screen = MenuSceneBuilder.Dim(canvas, "Name Entry", 0.45f);
            var size = new Vector2(860, 430);
            var window = Rect(screen, "Window", Center, new Vector2(0, 30), size);
            var inside = ZeldaUi.Frame(window, "Frame", Center, Vector2.zero, size).transform;
            ZeldaUi.Localize(ZeldaUi.NamePlate(window, "Title", Top, new Vector2(0, -4), new Vector2(420, 74), "", 38), "name.title");
            ZeldaUi.Localize(Label(inside, "Line", Top, new Vector2(0, -92), new Vector2(740, 44), "", 29, Cream), "name.line");

            var field = Image(inside, "Field", Top, new Vector2(0, -178), new Vector2(620, 84), UiArt.Plate, Amber, raycast: true);
            var paper = Image(field.transform, "Paper", Center, Vector2.zero, Vector2.zero, UiArt.Plate, Paper);
            Stretch(paper.rectTransform, 4);
            var typed = Typed("Text", Ink);
            var placeholder = Typed("Placeholder", new Color(Ink.r, Ink.g, Ink.b, 0.4f));
            var input = field.gameObject.AddComponent<InputField>();
            (input.targetGraphic, input.textComponent, input.placeholder) = (field, typed, placeholder);
            (input.customCaretColor, input.caretColor, input.caretWidth, input.selectionColor) = (true, Rust, 3, new Color(1, 0.6f, 0.2f, 0.5f));
            var count = Label(inside, "Count", Top, new Vector2(258, -238), new Vector2(100, 26), "", 20, new Color(1, 0.95f, 0.84f, 0.7f), TextAnchor.MiddleRight);
            ZeldaUi.Localize(Label(inside, "Hint", Top, new Vector2(-120, -238), new Vector2(380, 26), "", 20, new Color(1, 0.95f, 0.84f, 0.7f), TextAnchor.MiddleLeft), "name.hint");

            var confirm = Button(inside, "Confirm", Bottom, new Vector2(0, 74), new Vector2(300, 84), "", 38, ButtonStyle.Primary);
            ZeldaUi.Localize(confirm.GetComponentInChildren<Text>(), "name.confirm");
            var entry = screen.gameObject.AddComponent<NameEntry>();
            AssetWriter.Set(entry, ("input", input), ("placeholder", placeholder), ("counter", count), ("confirm", confirm));
            screen.gameObject.SetActive(false);
            return entry;

            Text Typed(string title, Color color)
            {
                var label = Label(field.transform, title, Center, Vector2.zero, Vector2.zero, "", 42, color);
                Stretch(label.rectTransform, 12);
                label.resizeTextForBestFit = false; // The caret needs one size.
                label.supportRichText = false;
                return label;
            }
        }

        static (GameObject, Button, Button) BuildLeave(Transform canvas)
        {
            var screen = MenuSceneBuilder.Dim(canvas, "Leave", 0.5f);
            var size = new Vector2(820, 360);
            var window = Rect(screen, "Window", Center, Vector2.zero, size);
            var inside = ZeldaUi.Frame(window, "Frame", Center, Vector2.zero, size).transform;
            ZeldaUi.Localize(ZeldaUi.NamePlate(window, "Title", Top, new Vector2(0, -4), new Vector2(520, 70), "", 34), "farm.leave.title");
            ZeldaUi.Localize(Label(inside, "Text", Center, new Vector2(0, 36), new Vector2(700, 110), "", 29, Cream), "farm.leave.text");
            var leave = Button(inside, "Leave", Bottom, new Vector2(-180, 72), new Vector2(320, 78), "", 32);
            var stay = Button(inside, "Stay", Bottom, new Vector2(180, 72), new Vector2(320, 78), "", 32, ButtonStyle.Primary);
            ZeldaUi.Localize(leave.GetComponentInChildren<Text>(), "farm.leave.yes");
            ZeldaUi.Localize(stay.GetComponentInChildren<Text>(), "farm.leave.no");
            screen.gameObject.SetActive(false);
            return (screen.gameObject, leave, stay);
        }
    }
}
