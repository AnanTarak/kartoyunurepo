using PatatesJoe.Audio;
using PatatesJoe.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static PatatesJoe.EditorTools.UiFactory;

namespace PatatesJoe.EditorTools
{
    // The developer's sandbox: the scene of its set-up, and the panel that is put over its matches.
    static partial class SlotHubBuilder
    {
        const string Prefabs = "Assets/Prefabs/UI/Sandbox/";
        static readonly Vector2 Left = new Vector2(0, 0.5f), Right = new Vector2(1, 0.5f);

        static void BuildSandbox()
        {
            var camera = new GameObject("Sandbox Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.1f, 0.13f, 0.12f);

            EventSystem();
            var canvas = ScreenCanvas("Sandbox UI");
            var cards = ZeldaUi.Frame(canvas, "Cards", Left, new Vector2(660, 0), new Vector2(1240, 1010)).transform;
            ZeldaUi.Localize(Display(cards, "Title", new Vector2(0, 1), new Vector2(230, -52), new Vector2(400, 64), "", 44, Amber, TextAnchor.MiddleLeft), "sandbox.title");
            var units = Labelled(Button(cards, "Units Tab", Vector2.one, new Vector2(-370, -52), new Vector2(220, 62), "", 28, ButtonStyle.Tab), "sandbox.units");
            var spells = Labelled(Button(cards, "Spells Tab", Vector2.one, new Vector2(-138, -52), new Vector2(220, 62), "", 28, ButtonStyle.Tab), "sandbox.spells");
            var scroll = Scroll(cards, "List", Bottom, new Vector2(0, 458), new Vector2(1200, 880));
            AssetWriter.Set(scroll.GetComponent<ScrollToSelected>(), ("below", 50f));
            var unitGrid = CardGrid(scroll, "Units");
            var spellGrid = CardGrid(scroll, "Spells");

            var side = ZeldaUi.Frame(canvas, "Sides", Right, new Vector2(-320, 0), new Vector2(560, 1010)).transform;
            var one = Labelled(Button(side, "Side One", Top, new Vector2(0, -78), new Vector2(480, 84), "", 36, ButtonStyle.Tab), "sandbox.sideOne");
            var countOne = Label(side, "Count One", Top, new Vector2(0, -142), new Vector2(480, 38), "", 26, Cream);
            var two = Labelled(Button(side, "Side Two", Top, new Vector2(0, -212), new Vector2(480, 84), "", 36, ButtonStyle.Tab), "sandbox.sideTwo");
            var countTwo = Label(side, "Count Two", Top, new Vector2(0, -276), new Vector2(480, 38), "", 26, Cream);
            var fill = Labelled(Button(side, "Fill", Top, new Vector2(-123, -368), new Vector2(234, 66), "", 24), "sandbox.fill");
            var clear = Labelled(Button(side, "Clear", Top, new Vector2(123, -368), new Vector2(234, 66), "", 24), "sandbox.clear");
            ZeldaUi.Localize(Label(side, "All", Top, new Vector2(0, -442), new Vector2(480, 38), "", 25, Cream), "sandbox.all");
            var less = Button(side, "All Less", Top, new Vector2(-65, -500), new Vector2(118, 62), "−", 36);
            var more = Button(side, "All More", Top, new Vector2(65, -500), new Vector2(118, 62), "+", 36);
            var message = Label(side, "Message", Top, new Vector2(0, -612), new Vector2(470, 110), "", 26, Cream);
            var start = Labelled(Button(side, "Start", Bottom, new Vector2(0, 184), new Vector2(480, 108), "", 44, ButtonStyle.Primary), "sandbox.start");
            var back = Labelled(Button(side, "Back", Bottom, new Vector2(0, 74), new Vector2(300, 70), "", 28), "sandbox.menu");

            AssetWriter.Set(canvas.gameObject.AddComponent<SandboxController>(), ("progression", ProgressionAssets.Rules()),
                ("panelPrefab", PanelPrefab()), ("cardPrefab", CardPrefab()), ("sideOne", one), ("sideTwo", two), ("countOne", countOne), ("countTwo", countTwo),
                ("unitGrid", unitGrid), ("spellGrid", spellGrid), ("scroll", scroll), ("unitsTab", units), ("spellsTab", spells),
                ("fill", fill), ("clear", clear), ("allLess", less), ("allMore", more), ("message", message), ("start", start), ("back", back));
            ProjectSetup.AddMusic(MusicTrack.Menu);
        }

        static RectTransform CardGrid(ScrollRect scroll, string name)
        {
            var content = MenuSceneBuilder.Grid(scroll, name);
            content.GetComponent<GridLayoutGroup>().cellSize = new Vector2(174, 292);
            return content;
        }

        static SandboxCard CardPrefab() => AssetWriter.GetOrCreatePrefab(Prefabs + "SandboxCard.prefab", () =>
        {
            var root = Rect(null, "SandboxCard", Center, Vector2.zero, new Vector2(174, 292));
            var card = (DeckCard)PrefabUtility.InstantiatePrefab(MenuSceneBuilder.DeckCardPrefab(), root);
            var place = (RectTransform)card.transform;
            place.anchorMin = place.anchorMax = Top;
            place.anchoredPosition = new Vector2(0, -121.5f);
            var levels = Rect(root, "Levels", Bottom, new Vector2(0, 22), new Vector2(174, 42));
            var less = Button(levels, "Less", Left, new Vector2(20, 0), new Vector2(38, 38), "−", 26);
            var level = Label(levels, "Level", Center, Vector2.zero, new Vector2(94, 34), "", 19, Cream);
            var more = Button(levels, "More", Right, new Vector2(-20, 0), new Vector2(38, 38), "+", 26);
            AssetWriter.Set(root.gameObject.AddComponent<SandboxCard>(), ("card", card), ("levels", levels.gameObject), ("level", level), ("less", less), ("more", more));
            return root.gameObject;
        }).GetComponent<SandboxCard>();

        static SandboxUnitRow RowPrefab() => AssetWriter.GetOrCreatePrefab(Prefabs + "SandboxUnitRow.prefab", () =>
        {
            var root = Image(null, "SandboxUnitRow", Center, Vector2.zero, new Vector2(440, 68), UiArt.Plate, Coal);
            var band = Image(root.transform, "Side", Left, new Vector2(9, 0), new Vector2(10, 56), null, Color.white);
            var picture = Image(root.transform, "Picture", Left, new Vector2(48, 0), new Vector2(60, 60), null, Color.white);
            picture.preserveAspect = true;
            var title = Label(root.transform, "Name", Left, new Vector2(170, 15), new Vector2(176, 30), "", 21, Cream, TextAnchor.MiddleLeft);
            var place = Label(root.transform, "Place", Left, new Vector2(170, -15), new Vector2(176, 26), "", 17, new Color(1, 0.95f, 0.84f, 0.75f), TextAnchor.MiddleLeft);
            var less = Button(root.transform, "Less", Right, new Vector2(-156, 0), new Vector2(46, 46), "−", 28);
            var level = Label(root.transform, "Level", Right, new Vector2(-90, 0), new Vector2(80, 34), "", 18, Amber);
            var more = Button(root.transform, "More", Right, new Vector2(-26, 0), new Vector2(46, 46), "+", 28);
            AssetWriter.Set(root.gameObject.AddComponent<SandboxUnitRow>(), ("band", band), ("picture", picture), ("title", title), ("place", place),
                ("level", level), ("less", less), ("more", more));
            return root.gameObject;
        }).GetComponent<SandboxUnitRow>();

        static SandboxPanel PanelPrefab() => AssetWriter.GetOrCreatePrefab(Prefabs + "SandboxPanel.prefab", () =>
        {
            var canvas = ScreenCanvas("SandboxPanel", 5);
            // Below the menu button, the only corner the match leaves free.
            var toggle = Labelled(Button(canvas, "Levels", Vector2.one, new Vector2(-152, -192), new Vector2(230, 56), "", 24), "sandbox.levels");
            var drawer = ZeldaUi.Frame(canvas, "Drawer", Left, new Vector2(270, 30), new Vector2(500, 760)).transform;
            var scroll = Scroll(drawer, "List", Center, Vector2.zero, new Vector2(464, 720));
            var list = ScrollContent(scroll, "Content");
            var column = list.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(12, 12, 10, 10);
            column.spacing = 6;
            column.childControlHeight = column.childControlWidth = column.childForceExpandHeight = column.childForceExpandWidth = false;

            var result = MenuSceneBuilder.Dim(canvas, "Result", 0.55f);
            var window = ZeldaUi.Frame(result, "Window", Center, Vector2.zero, new Vector2(860, 360)).transform;
            var text = Display(window, "Text", Top, new Vector2(0, -110), new Vector2(760, 100), "", 58, Amber);
            var again = Labelled(Button(window, "Again", Bottom, new Vector2(-195, 88), new Vector2(360, 88), "", 32, ButtonStyle.Primary), "sandbox.again");
            var toSetup = Labelled(Button(window, "Set-up", Bottom, new Vector2(195, 88), new Vector2(360, 88), "", 32), "sandbox.back");
            AssetWriter.Set(canvas.gameObject.AddComponent<SandboxPanel>(), ("toggle", toggle), ("drawer", ((Component)drawer.parent).gameObject), ("rowPrefab", RowPrefab()), ("list", list),
                ("result", result.gameObject), ("resultText", text), ("again", again), ("toSetup", toSetup));
            return canvas.gameObject;
        }).GetComponent<SandboxPanel>();
    }
}
