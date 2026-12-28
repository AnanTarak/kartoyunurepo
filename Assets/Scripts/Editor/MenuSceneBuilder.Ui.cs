using System.Linq;
using PatatesJoe.Audio;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using static PatatesJoe.EditorTools.MatchSceneBuilder;
using static PatatesJoe.EditorTools.UiFactory;

namespace PatatesJoe.EditorTools
{
    // The UI of the menu scene: title, buttons, settings and deck builder. The 3D part is in MenuSceneBuilder.cs.
    public static partial class MenuSceneBuilder
    {
        // ---- UI ----

        static void BuildUi()
        {
            EventSystem();
            var canvas = ScreenCanvas("Menu UI");

            var start = Stretch(Rect(canvas, "Start Screen", Center, Vector2.zero, Vector2.zero));
            // One column at the left edge, held together at every aspect ratio. The valley has the rest of the screen.
            var left = new Vector2(0, 0.5f);
            var logo = Image(start, "Logo", left, new Vector2(486, 262), new Vector2(880, 304), UiArt.Logo, Color.white);
            logo.preserveAspect = true;
            logo.gameObject.AddComponent<LogoSlam>();
            var play = Button(start, "Play", left, new Vector2(290, 32), new Vector2(400, 108), "Oyna", 60, ButtonStyle.Primary);
            var statusBack = Image(start, "Deck Status", left, new Vector2(290, -52), new Vector2(364, 46), UiArt.Plate, Coal);
            var status = Label(statusBack.transform, "Label", Center, Vector2.zero, new Vector2(344, 42), "", 22, Cream);
            var build = Button(start, "Build Deck", left, new Vector2(275, -128), new Vector2(370, 76), "Deste Oluştur", 33);
            var settings = Button(start, "Settings", left, new Vector2(275, -214), new Vector2(370, 76), "Ses Ayarları", 33);
            var quit = Button(start, "Quit", left, new Vector2(275, -300), new Vector2(370, 76), "Çıkış", 33);

            var settingsScreen = Dim(canvas, "Settings Screen", 0.55f);
            var window = Panel(settingsScreen, "Window", Center, Vector2.zero, new Vector2(780, 600)).transform;
            Display(window, "Title", Top, new Vector2(0, -62), new Vector2(600, 70), "Ses Ayarları", 50, Amber);
            BuildVolume(window, new Vector2(0, 20));
            var close = Button(window, "Close", Bottom, new Vector2(0, 75), new Vector2(300, 80), "Geri", 32);

            var builder = BuildDeckBuilder(canvas);
            settingsScreen.gameObject.SetActive(false);
            builder.gameObject.SetActive(false);

            var menu = canvas.gameObject.AddComponent<MainMenu>();
            AssetWriter.Set(menu,
                ("progression", ProgressionAssets.Rules()), ("startScreen", start.gameObject), ("deckBuilder", builder), ("settingsScreen", settingsScreen.gameObject),
                ("play", play), ("buildDeck", build), ("settings", settings), ("quit", quit), ("deckStatus", status), ("closeSettings", close));
            ShopBuilder.AddTo(menu);
            StartOverBuilder.AddTo(menu);
            CampaignBuilder.AddTo(menu);
            EconomyBuilder.AddTo(menu);
        }

        internal static Transform Dim(Transform canvas, string name, float alpha)
        {
            var dim = Image(canvas, name, Center, Vector2.zero, Vector2.zero, null, new Color(0, 0, 0, alpha), raycast: true);
            Stretch(dim.rectTransform);
            return dim.transform;
        }

        /// <summary>Three sliders and the mute switch, about 640 x 300. Also used by the pause menu.</summary>
        internal static void BuildVolume(Transform parent, Vector2 position)
        {
            var root = Rect(parent, "Volume", Center, position, new Vector2(640, 310));
            string[] names = { "Genel", "Müzik", "Efektler" };
            var sliders = new Slider[names.Length];
            var values = new Text[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                float y = -40 - i * 72;
                Label(root, names[i], new Vector2(0, 1), new Vector2(75, y), new Vector2(150, 46), names[i], 29, Cream, TextAnchor.MiddleLeft);
                sliders[i] = Slider(root, names[i] + " Slider", new Vector2(0, 1), new Vector2(345, y), new Vector2(370, 42));
                values[i] = Label(root, names[i] + " Value", new Vector2(1, 1), new Vector2(-45, y), new Vector2(90, 46), "100%", 27, Cream, TextAnchor.MiddleRight);
            }
            var mute = Toggle(root, "Mute", new Vector2(0, 1), new Vector2(150, -266), new Vector2(300, 52), "Sesi kapat", 29, Cream);
            AssetWriter.Set(root.gameObject.AddComponent<VolumePanel>(), ("sliders", sliders), ("percentages", values), ("mute", mute));
        }

        // ---- Deck builder ----

        static DeckBuilderView BuildDeckBuilder(Transform canvas)
        {
            var screen = Dim(canvas, "Deck Builder", 0.62f);
            var content = Rect(screen, "Content", Center, Vector2.zero, new Vector2(1840, 1020));

            var left = Panel(content, "Collection", new Vector2(0, 0.5f), new Vector2(620, 0), new Vector2(1240, 1010)).transform;
            Display(left, "Title", new Vector2(0, 1), new Vector2(230, -52), new Vector2(400, 64), "Koleksiyon", 44, Amber, TextAnchor.MiddleLeft);
            var units = Button(left, "Units Tab", Vector2.one, new Vector2(-370, -52), new Vector2(220, 62), "Birimler", 28, ButtonStyle.Tab);
            var spells = Button(left, "Spells Tab", Vector2.one, new Vector2(-138, -52), new Vector2(220, 62), "Büyüler", 28, ButtonStyle.Tab);
            var scroll = Scroll(left, "Cards", Bottom, new Vector2(0, 458), new Vector2(1200, 880));
            var unitGrid = Grid(scroll, "Units");
            var spellGrid = Grid(scroll, "Spells");

            var right = Panel(content, "Deck", new Vector2(1, 0.5f), new Vector2(-290, 0), new Vector2(580, 1010)).transform;
            Display(right, "Title", new Vector2(0, 1), new Vector2(200, -52), new Vector2(340, 64), "Desten", 44, Amber, TextAnchor.MiddleLeft);
            var unitCount = Label(right, "Unit Count", Top, new Vector2(0, -112), new Vector2(520, 44), "", 31, Cream, TextAnchor.MiddleLeft);
            var spellCount = Label(right, "Spell Count", Top, new Vector2(0, -156), new Vector2(520, 44), "", 31, Cream, TextAnchor.MiddleLeft);
            var message = Label(right, "Message", Top, new Vector2(0, -202), new Vector2(520, 44), "", 26, Cream, TextAnchor.MiddleLeft);
            var list = Scroll(right, "Rows", Top, new Vector2(0, -510), new Vector2(540, 560));
            var rows = ScrollContent(list, "Content");
            var column = rows.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(8, 8, 8, 8);
            column.spacing = 5;
            column.childControlHeight = column.childForceExpandHeight = false;
            var save = Button(right, "Save", Bottom, new Vector2(-135, 135), new Vector2(256, 80), "Kaydet", 34, ButtonStyle.Primary);
            var back = Button(right, "Back", Bottom, new Vector2(135, 135), new Vector2(256, 80), "Geri", 34);
            var clear = Button(right, "Clear", Bottom, new Vector2(-135, 50), new Vector2(256, 62), "Temizle", 26);
            var useDefault = Button(right, "Default", Bottom, new Vector2(135, 50), new Vector2(256, 62), "Hazır deste", 26);

            var confirm = Dim(screen, "Confirm", 0.6f);
            var question = Panel(confirm, "Window", Center, Vector2.zero, new Vector2(720, 320)).transform;
            Label(question, "Text", Top, new Vector2(0, -100), new Vector2(640, 110), "Değişiklikler kaydedilmedi.\nYine de çıkılsın mı?", 32, Cream);
            var stay = Button(question, "Stay", Bottom, new Vector2(-160, 80), new Vector2(290, 80), "Düzenle", 30, ButtonStyle.Primary);
            var leave = Button(question, "Leave", Bottom, new Vector2(160, 80), new Vector2(290, 80), "Kaydetmeden çık", 27);
            confirm.gameObject.SetActive(false);

            var view = screen.gameObject.AddComponent<DeckBuilderView>();
            AssetWriter.Set(view,
                ("cardPrefab", DeckCardPrefab()), ("unitGrid", unitGrid), ("spellGrid", spellGrid), ("collectionScroll", scroll),
                ("unitsTab", units), ("spellsTab", spells), ("rowPrefab", RowPrefab()), ("rows", rows),
                ("unitCount", unitCount), ("spellCount", spellCount), ("message", message),
                ("save", save), ("clear", clear), ("useDefault", useDefault), ("back", back),
                ("content", content.gameObject.AddComponent<CanvasGroup>()),
                ("confirmPanel", confirm.gameObject), ("confirmLeave", leave), ("confirmStay", stay));
            AlmanacBuilder.AddAlmanac(view);
            return view;
        }

        internal static RectTransform Grid(ScrollRect scroll, string name)
        {
            var content = ScrollContent(scroll, name);
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(174, 243);
            grid.spacing = new Vector2(18, 20);
            grid.padding = new RectOffset(20, 20, 20, 20);
            grid.childAlignment = TextAnchor.UpperCenter;
            return content;
        }

        internal static DeckCard DeckCardPrefab() => AssetWriter.GetOrCreatePrefab(Prefabs + "DeckCard.prefab", () =>
        {
            // The frame takes the pointer and shows the focus.
            var root = Image(null, "DeckCard", Center, Vector2.zero, new Vector2(174, 243), PlaceholderArt.Rounded, Focus, raycast: true);
            var button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = root;
            var colors = button.colors;
            colors.normalColor = colors.disabledColor = new Color(1, 1, 1, 0);
            colors.highlightedColor = new Color(1, 1, 1, 0.45f);
            colors.pressedColor = new Color(1, 1, 1, 0.8f);
            colors.selectedColor = Color.white;
            button.colors = colors;

            var view = (CardView)PrefabUtility.InstantiatePrefab(CardPrefab(), root.transform);
            view.Rect.anchorMin = view.Rect.anchorMax = Center;
            view.Rect.anchoredPosition = Vector2.zero;
            view.transform.localScale = Vector3.one * 1.03f;

            // On the corner of the drawing, where it covers no text.
            var mark = Image(root.transform, "In Deck", Vector2.one, new Vector2(-30, -124), new Vector2(38, 38), PlaceholderArt.Circle, new Color(0.2f, 0.5f, 0.16f));
            Label(mark.transform, "Label", Center, Vector2.zero, new Vector2(32, 32), "✓", 25, Color.white);
            mark.gameObject.SetActive(false);
            AssetWriter.Set(root.gameObject.AddComponent<DeckCard>(), ("view", view), ("button", button), ("inDeckMark", mark.gameObject));
            return root.gameObject;
        }).GetComponent<DeckCard>();

        static Button RowPrefab()
        {
            const string path = Prefabs + "DeckRow.prefab";
            var row = AssetWriter.GetOrCreatePrefab(path, Build).GetComponent<Button>();
            // A row from before the buttons changed. If its colour was never touched, it changes with them.
            if (row is InkButton || row.targetGraphic.color != new Color(0.79f, 0.6f, 0.36f)) return row;
            var template = Build();
            row = PrefabUtility.SaveAsPrefabAsset(template, path).GetComponent<Button>();
            Object.DestroyImmediate(template);
            return row;

            static GameObject Build()
            {
                var button = Button(null, "DeckRow", Center, Vector2.zero, new Vector2(510, 42), "Kart", 22);
                var name = button.GetComponentInChildren<Text>();
                name.alignment = TextAnchor.MiddleLeft;
                name.rectTransform.offsetMin = new Vector2(16, 4);
                Label(name.transform.parent, "Remove", new Vector2(1, 0.5f), new Vector2(-22, 0), new Vector2(30, 34), "×", 28, new Color(1, 0.5f, 0.4f));
                return button.gameObject;
            }
        }
    }
}
