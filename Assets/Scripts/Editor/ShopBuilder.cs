using PatatesJoe.Arena;
using PatatesJoe.Audio;
using PatatesJoe.Core;
using PatatesJoe.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static PatatesJoe.EditorTools.SceneEdit;
using static PatatesJoe.EditorTools.UiFactory;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// Shop, medals and the padlocks of the first run in the menu scene. MenuSceneBuilder calls it too, so a rebuilt scene has
    /// them as well.
    /// </summary>
    static class ShopBuilder
    {
        const string Prefabs = "Assets/Prefabs/UI/";
        static readonly Color Leaf = new Color(0.16f, 0.27f, 0.13f);

        internal static HatchSounds Sounds => AssetWriter.GetOrCreate("Assets/Audio/SaksiSesleri.asset", ScriptableObject.CreateInstance<HatchSounds>);

        /// <summary>Adds what is missing and leaves everything else where it is. False when nothing was.</summary>
        internal static bool AddTo(MainMenu menu)
        {
            AlmanacBuilder.PagePrefab(); // Gets its line for locked cards, wherever the prefab is in use.
            bool changed = false;
            Add("progression", ProgressionAssets.Rules);
            Add("openShop", () => ShopButton(menu));
            Add("medals", () => Counter(StartScreen(menu), "Medals", new Vector2(0, 0.5f), new Vector2(580, -52), new Vector2(200, 46), 26));
            Add("shop", () => BuildShop(menu.transform));
            if (new SerializedObject(menu).FindProperty("locks").arraySize == 0)
            {
                AssetWriter.Set(menu, ("locks", new[] { Padlock(menu, "buildDeck"), Padlock(menu, "openShop") }));
                changed = true;
            }
            return changed;

            void Add(string field, System.Func<Object> create)
            {
                if (IsSet(menu, field)) return;
                AssetWriter.Set(menu, (field, create()));
                changed = true;
            }
        }

        static T Get<T>(MainMenu menu, string field) where T : Object => (T)new SerializedObject(menu).FindProperty(field).objectReferenceValue;

        static Transform StartScreen(MainMenu menu) => Get<GameObject>(menu, "startScreen").transform;

        // ---- Start screen ----

        /// <summary>Beside the deck builder's button. The column is full, and nothing in it has to move this way.</summary>
        static Button ShopButton(MainMenu menu)
        {
            var button = Button(StartScreen(menu), "Shop", new Vector2(0, 0.5f), new Vector2(607, -128), new Vector2(270, 76), "Mağaza", 33);
            // After the deck builder, also in the order of the hierarchy.
            button.transform.SetSiblingIndex(Get<Button>(menu, "buildDeck").transform.GetSiblingIndex() + 1);
            return button;
        }

        static GameObject Padlock(MainMenu menu, string button) =>
            Image(Get<Button>(menu, button).transform, "Padlock", new Vector2(0, 0.5f), new Vector2(44, 3), new Vector2(34, 34), UiArt.Lock, new Color(0.62f, 0.55f, 0.53f)).gameObject;

        /// <summary>A plate with the medal and a number. Fits any screen that shows medals.</summary>
        internal static MedalCounter Counter(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, int fontSize)
        {
            var plate = Image(parent, name, anchor, position, size, UiArt.Plate, Coal);
            var icon = Image(plate.transform, "Icon", new Vector2(0, 0.5f), new Vector2(size.y * 0.62f, 0), Vector2.one * size.y * 0.92f, UiArt.Medal, Color.white);
            var label = Display(plate.transform, "Label", Center, Vector2.zero, Vector2.zero, "0", fontSize, Amber, TextAnchor.MiddleLeft);
            Stretch(label.rectTransform, 3).offsetMin = new Vector2(size.y * 1.25f, 3);
            var counter = plate.gameObject.AddComponent<MedalCounter>();
            AssetWriter.Set(counter, ("label", label), ("icon", icon.rectTransform));
            return counter;
        }

        // ---- Shop ----

        static ShopView BuildShop(Transform canvas)
        {
            var screen = MenuSceneBuilder.Dim(canvas, "Shop Screen", 0.62f);
            var content = Rect(screen, "Content", Center, Vector2.zero, new Vector2(1840, 1020));

            var left = Panel(content, "Goods", new Vector2(0, 0.5f), new Vector2(600, 0), new Vector2(1200, 1010)).transform;
            Display(left, "Title", new Vector2(0, 1), new Vector2(170, -52), new Vector2(280, 64), "Mağaza", 44, Amber, TextAnchor.MiddleLeft);
            var medals = Counter(left, "Medals", new Vector2(0, 1), new Vector2(490, -52), new Vector2(320, 68), 42);
            var units = Button(left, "Units Tab", Vector2.one, new Vector2(-370, -52), new Vector2(220, 62), "Birimler", 28, ButtonStyle.Tab);
            var spells = Button(left, "Spells Tab", Vector2.one, new Vector2(-138, -52), new Vector2(220, 62), "Büyüler", 28, ButtonStyle.Tab);
            var (potButton, potFrame, potPrice) = PotButton(left);
            var list = Scroll(left, "List", Bottom, new Vector2(0, 404), new Vector2(1180, 772));
            AssetWriter.Set(list.GetComponent<ScrollToSelected>(), ("below", 50f));
            var unitGrid = Grid(list, "Units");
            var spellGrid = Grid(list, "Spells");

            var right = Panel(content, "Chosen", new Vector2(1, 0.5f), new Vector2(-312, 0), new Vector2(624, 1010)).transform;
            var (page, pageScroll) = AlmanacBuilder.PageIn(right, below: 178, above: 8);
            var pot = BuildPotOffer(pageScroll.transform);
            var statusIcon = Image(right, "Status Icon", new Vector2(0, 0), new Vector2(50, 142), new Vector2(52, 52), UiArt.Medal, Color.white);
            var status = Label(right, "Status", new Vector2(0.5f, 0), new Vector2(34, 142), new Vector2(500, 56), "", 27, Cream, TextAnchor.MiddleLeft);
            var buy = Button(right, "Buy", Bottom, new Vector2(-140, 62), new Vector2(270, 80), "Satın al", 34, ButtonStyle.Primary);
            var back = Button(right, "Back", Bottom, new Vector2(140, 62), new Vector2(270, 80), "Geri", 34);

            var question = MenuSceneBuilder.Dim(screen, "Question", 0.6f);
            var window = Panel(question, "Window", Center, Vector2.zero, new Vector2(760, 330)).transform;
            var text = Label(window, "Text", Top, new Vector2(0, -104), new Vector2(680, 130), "", 34, Cream);
            var yes = Button(window, "Yes", Bottom, new Vector2(-165, 80), new Vector2(300, 80), "Satın al", 32, ButtonStyle.Primary);
            var no = Button(window, "No", Bottom, new Vector2(165, 80), new Vector2(300, 80), "Vazgeç", 32);
            question.gameObject.SetActive(false);

            var shop = screen.gameObject.AddComponent<ShopView>();
            AssetWriter.Set(shop,
                ("medals", medals), ("cardPrefab", CardPrefab()), ("unitGrid", unitGrid), ("spellGrid", spellGrid), ("listScroll", list),
                ("unitsTab", units), ("spellsTab", spells), ("potButton", potButton), ("potLabel", potButton.GetComponentInChildren<Text>()), ("potPrice", potPrice), ("potFrame", potFrame),
                ("pageScroll", pageScroll), ("page", page), ("pot", pot), ("statusIcon", statusIcon), ("status", status),
                ("medalIcon", UiArt.Medal), ("potIcon", UiArt.Pot), ("buy", buy), ("back", back),
                ("content", content.gameObject.AddComponent<CanvasGroup>()), ("question", question.gameObject), ("questionText", text), ("yes", yes), ("no", no),
                ("audioManager", screen.gameObject.AddComponent<AudioManager>()), ("sounds", Sounds));
            screen.gameObject.SetActive(false);
            return shop;
        }

        /// <summary>Always in sight above the cards.</summary>
        static (Button, Graphic, Text) PotButton(Transform left)
        {
            var frame = Image(left, "Pot Frame", Top, new Vector2(0, -138), new Vector2(1184, 94), UiArt.Plate, Ember);
            var button = Button(left, "Pot", Top, new Vector2(0, -138), new Vector2(1172, 82), "Saksı", 38);
            var label = button.GetComponentInChildren<Text>();
            label.alignment = TextAnchor.MiddleLeft;
            label.rectTransform.offsetMin = new Vector2(112, 4);
            label.rectTransform.offsetMax = new Vector2(-190, -4);
            var face = label.transform.parent;
            Image(face, "Icon", new Vector2(0, 0.5f), new Vector2(60, 1), new Vector2(66, 66), UiArt.Pot, Color.white);
            var tag = Image(face, "Price", new Vector2(1, 0.5f), new Vector2(-94, 0), new Vector2(160, 50), UiArt.Plate, Coal);
            Image(tag.transform, "Icon", new Vector2(0, 0.5f), new Vector2(32, 0), new Vector2(46, 46), UiArt.Medal, Color.white);
            var price = Display(tag.transform, "Label", Center, Vector2.zero, Vector2.zero, "", 30, Amber, TextAnchor.MiddleLeft);
            Stretch(price.rectTransform, 3).offsetMin = new Vector2(62, 3);
            return (button, frame, price);
        }

        static RectTransform Grid(ScrollRect scroll, string name)
        {
            var content = MenuSceneBuilder.Grid(scroll, name);
            var grid = content.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(174, 296);
            grid.spacing = new Vector2(18, 16);
            return content;
        }

        internal static ShopCard CardPrefab()
        {
            AssetWriter.GetOrCreatePrefab(Prefabs + "ShopCard.prefab", BuildCard);
            EconomyBuilder.AddCopies();
            return AssetDatabase.LoadAssetAtPath<ShopCard>(Prefabs + "ShopCard.prefab");
        }

        static GameObject BuildCard()
        {
            var root = Rect(null, "ShopCard", Center, Vector2.zero, new Vector2(174, 296));
            var card = (DeckCard)PrefabUtility.InstantiatePrefab(MenuSceneBuilder.DeckCardPrefab(), root);
            var rect = (RectTransform)card.transform;
            rect.anchorMin = rect.anchorMax = Top;
            rect.anchoredPosition = new Vector2(0, -121.5f);

            var plate = Image(root, "Tag", Bottom, new Vector2(0, 22), new Vector2(170, 46), UiArt.Plate, Coal);
            var icon = Image(plate.transform, "Icon", new Vector2(0, 0.5f), new Vector2(26, 0), new Vector2(38, 38), UiArt.Medal, Color.white);
            var label = Label(plate.transform, "Label", Center, Vector2.zero, Vector2.zero, "", 24, Cream);
            Stretch(label.rectTransform, 3);

            var shopCard = root.gameObject.AddComponent<ShopCard>();
            AssetWriter.Set(shopCard, ("card", card), ("plate", plate), ("icon", icon), ("label", label), ("medal", UiArt.Medal), ("pot", UiArt.Pot));
            var colors = new SerializedObject(shopCard);
            colors.FindProperty("affordable").colorValue = Amber;
            colors.FindProperty("affordableText").colorValue = Coal;
            colors.FindProperty("other").colorValue = Plum;
            colors.FindProperty("otherText").colorValue = Cream;
            colors.ApplyModifiedPropertiesWithoutUndo();
            return root.gameObject;
        }

        /// <summary>The pot's page on the same sheet of paper as the card pages.</summary>
        static PotOffer BuildPotOffer(Transform sheet)
        {
            var root = Rect(sheet, "Pot Offer", Top, Vector2.zero, Vector2.zero);
            root.anchorMin = new Vector2(0, 1);
            root.anchorMax = Vector2.one;
            root.pivot = Top;
            AlmanacBuilder.Column(root, 10).padding = new RectOffset(24, 24, 16, 16);
            root.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var head = Rect(root, "Head", Center, Vector2.zero, Vector2.zero);
            AlmanacBuilder.Height(head, 190);
            Image(head, "Picture", new Vector2(0, 0.5f), new Vector2(98, 0), new Vector2(190, 190), UiArt.Pot, Color.white);
            Display(head, "Title", new Vector2(0, 1), new Vector2(378, -46), new Vector2(340, 60), "Saksı", 44, Ink, TextAnchor.MiddleLeft);
            var text = AlmanacBuilder.Paragraph(head, "Text", 23);
            text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0, 1);
            text.rectTransform.anchoredPosition = new Vector2(378, -130);
            text.rectTransform.sizeDelta = new Vector2(340, 100);

            var odds = Section(root, "Odds", "Çıkma ihtimali");
            int count = System.Enum.GetValues(typeof(Rarity)).Length;
            var chances = new Text[count];
            var left = new Text[count];
            for (int i = 0; i < count; i++) (chances[i], left[i]) = OddsRow(odds, (Rarity)i);

            var exclusives = Section(root, "Exclusives", "Mağazada satılmayanlar");
            var thumbs = Rect(exclusives, "Cards", Center, Vector2.zero, Vector2.zero);
            var grid = thumbs.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(126, 112);
            grid.spacing = new Vector2(8, 8);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;

            var waiting = Rect(root, "Waiting", Center, Vector2.zero, Vector2.zero);
            AlmanacBuilder.Column(waiting, 6).padding = new RectOffset(0, 0, 4, 0);
            var waitingText = AlmanacBuilder.Paragraph(waiting, "Text", 24);
            waitingText.fontStyle = FontStyle.Bold;
            waitingText.alignment = TextAnchor.MiddleCenter;
            var place = Rect(waiting, "Place", Center, Vector2.zero, Vector2.zero);
            AlmanacBuilder.Height(place, 80);
            var breakThem = Button(place, "Break", Center, Vector2.zero, new Vector2(380, 74), "Hemen kır", 32, ButtonStyle.Primary);

            var offer = root.gameObject.AddComponent<PotOffer>();
            AssetWriter.Set(offer, ("text", text), ("odds", odds.gameObject), ("chances", chances), ("left", left),
                ("exclusives", exclusives.gameObject), ("thumbPrefab", AlmanacBuilder.ThumbPrefab()), ("thumbs", thumbs), ("waiting", waiting.gameObject), ("waitingText", waitingText), ("breakWaiting", breakThem));
            return offer;
        }

        static RectTransform Section(Transform parent, string name, string title)
        {
            var section = Rect(parent, name, Center, Vector2.zero, Vector2.zero);
            AlmanacBuilder.Column(section, 7);
            AlmanacBuilder.Heading(section, "Title").text = title;
            return section;
        }

        static (Text, Text) OddsRow(Transform parent, Rarity rarity)
        {
            var row = Rect(parent, rarity.ToString(), Center, Vector2.zero, Vector2.zero);
            AlmanacBuilder.Height(row, 50);
            Stretch(Image(row, "Shelf", Center, Vector2.zero, Vector2.zero, UiArt.Plate, new Color(0.83f, 0.77f, 0.64f)).rectTransform);
            var badge = Image(row, "Badge", new Vector2(0, 0.5f), new Vector2(34, 0), new Vector2(40, 40), PlaceholderArt.Circle, CardView.RarityColor(rarity));
            Label(badge.transform, "Letter", Center, Vector2.zero, new Vector2(36, 32), CardView.RarityLetter(rarity), 20, Color.white);
            Label(row, "Name", new Vector2(0, 0.5f), new Vector2(150, 0), new Vector2(170, 40), TurkishText.Describe(rarity), 25, Ink, TextAnchor.MiddleLeft);
            var chance = Display(row, "Chance", new Vector2(0, 0.5f), new Vector2(312, 0), new Vector2(130, 44), "", 32, Ink, TextAnchor.MiddleLeft);
            var left = Label(row, "Left", new Vector2(1, 0.5f), new Vector2(-92, 0), new Vector2(156, 40), "", 21, new Color(0.36f, 0.26f, 0.18f), TextAnchor.MiddleRight);
            return (chance, left);
        }
    }
}
