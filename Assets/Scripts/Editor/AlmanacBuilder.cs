using System.Linq;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static PatatesJoe.EditorTools.UiFactory;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// Almanac in the menu and inspect drawer in the match. The menu item adds them to the two scenes as they are; the
    /// scene builders call the same methods, so a rebuilt scene has them too.
    /// </summary>
    static class AlmanacBuilder
    {
        const string Prefabs = "Assets/Prefabs/UI/";
        const string RulesPath = "Assets/Cards/_KilitKurallari.asset";
        static readonly Color Shelf = new Color(0.83f, 0.77f, 0.64f);

        [MenuItem("Mashed!/11. Almanak ve Kart İncelemeyi Ekle", priority = 11)]
        public static void Add()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            InScene(MenuSceneBuilder.ScenePath, scene =>
            {
                var builder = Find<DeckBuilderView>(scene);
                if (IsSet(builder, "almanac")) return false;
                AddAlmanac(builder);
                AssetWriter.Set(Find<MainMenu>(scene), ("unlockRules", Rules()));
                return true;
            });
            InScene(MatchSceneBuilder.ScenePath, scene =>
            {
                var hud = Find<MatchHud>(scene);
                if (IsSet(hud, "inspect")) return false;
                AddInspect(hud, Find<PauseMenu>(scene));
                return true;
            });
            AssetDatabase.SaveAssets();
            Debug.Log("Mashed!: Almanak ve kart inceleme hazır.");
        }

        /// <summary>Opens the scene next to the current ones unless it is open already, and saves it if it changed.</summary>
        static void InScene(string path, System.Func<Scene, bool> change)
        {
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            var before = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(scene); // New objects go here.
            if (change(scene)) EditorSceneManager.SaveScene(scene);
            SceneManager.SetActiveScene(before);
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }

        static T Find<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().Select(o => o.GetComponentInChildren<T>(true)).First(c => c != null);

        static bool IsSet(Object target, string field) => new SerializedObject(target).FindProperty(field).objectReferenceValue != null;

        // ---- Data ----

        /// <summary>At first only the cards that no player deck of the project uses are locked. Yours to change afterwards.</summary>
        internal static UnlockRules Rules()
        {
            var rules = AssetDatabase.LoadAssetAtPath<UnlockRules>(RulesPath);
            if (rules != null) return rules;
            rules = AssetWriter.GetOrCreate(RulesPath, ScriptableObject.CreateInstance<UnlockRules>);
            var locked = new[] { "astronot", "boksor", "korsan" }
                .Select(id => (Object)AssetDatabase.LoadAssetAtPath<CardData>($"Assets/Cards/Units/{id}.asset")).Where(c => c != null).ToArray();
            AssetWriter.Set(rules, ("lockedAtStart", locked));
            return rules;
        }

        // ---- Menu ----

        /// <summary>One button in the free part of the collection's title row; everything else lies on top of the builder.</summary>
        internal static void AddAlmanac(DeckBuilderView builder)
        {
            var title = builder.transform.Find("Content/Collection/Fill");
            var open = Button(title, "Almanac", Vector2.one, new Vector2(-640, -52), new Vector2(236, 62), "Almanak", 28);

            var root = Stretch(Rect(builder.transform, "Almanac", Center, Vector2.zero, Vector2.zero));
            root.SetSiblingIndex(builder.transform.Find("Content").GetSiblingIndex() + 1); // Below the question about unsaved changes.
            var content = Rect(root, "Content", Center, Vector2.zero, new Vector2(1840, 1020));

            var left = Panel(content, "Cards", new Vector2(0, 0.5f), new Vector2(600, 0), new Vector2(1200, 1010)).transform;
            Display(left, "Title", new Vector2(0, 1), new Vector2(170, -52), new Vector2(280, 64), "Almanak", 44, Amber, TextAnchor.MiddleLeft);
            var count = Label(left, "Count", new Vector2(0, 1), new Vector2(440, -52), new Vector2(240, 44), "", 25, Cream, TextAnchor.MiddleLeft);
            var units = Button(left, "Units Tab", Vector2.one, new Vector2(-370, -52), new Vector2(220, 62), "Birimler", 28, ButtonStyle.Tab);
            var spells = Button(left, "Spells Tab", Vector2.one, new Vector2(-138, -52), new Vector2(220, 62), "Büyüler", 28, ButtonStyle.Tab);
            var list = Scroll(left, "List", Bottom, new Vector2(0, 458), new Vector2(1180, 880));
            var unitGrid = MenuSceneBuilder.Grid(list, "Units");
            var spellGrid = MenuSceneBuilder.Grid(list, "Spells");

            var right = Panel(content, "Page", new Vector2(1, 0.5f), new Vector2(-312, 0), new Vector2(624, 1010)).transform;
            var (page, pageScroll) = PageIn(right, below: 118, above: 8);
            var back = Button(right, "Back", Bottom, new Vector2(0, 62), new Vector2(300, 80), "Desteye dön", 30);

            var almanac = root.gameObject.AddComponent<AlmanacController>();
            AssetWriter.Set(almanac, ("cardPrefab", MenuSceneBuilder.DeckCardPrefab()), ("unitGrid", unitGrid), ("spellGrid", spellGrid),
                ("listScroll", list), ("unitsTab", units), ("spellsTab", spells), ("count", count), ("page", page), ("pageScroll", pageScroll), ("back", back));
            root.gameObject.SetActive(false);
            AssetWriter.Set(builder, ("almanac", almanac), ("openAlmanac", open));
        }

        // ---- Match ----

        /// <summary>A drawer between the menu button and the hand's switch. The table, the synergies and "end turn" stay free.</summary>
        internal static void AddInspect(MatchHud hud, PauseMenu pause)
        {
            var root = Rect(hud.transform, "Card Inspect", new Vector2(1, 0.5f), Vector2.zero, Vector2.zero);
            root.SetSiblingIndex(hud.transform.Find("Result").GetSiblingIndex());
            root.anchorMin = new Vector2(1, 0);
            root.anchorMax = Vector2.one;
            root.pivot = new Vector2(1, 0.5f);
            root.offsetMin = new Vector2(-624, 190); // Left, bottom.
            root.offsetMax = new Vector2(-24, -156); // Right, top.

            var fill = Panel(root, "Panel", Center, Vector2.zero, Vector2.zero);
            var panel = (RectTransform)fill.transform.parent;
            Stretch(panel);
            Display(fill.transform, "Title", new Vector2(0, 1), new Vector2(170, -28), new Vector2(300, 40), "Kart bilgisi", 26, Amber, TextAnchor.MiddleLeft);
            var close = Button(fill.transform, "Close", Vector2.one, new Vector2(-74, -28), new Vector2(132, 44), "Kapat", 21);
            var navigation = close.navigation;
            navigation.mode = Navigation.Mode.None; // Escape does it; focus stays with the match.
            close.navigation = navigation;
            var (page, scroll) = PageIn(fill.transform, below: 8, above: 58);

            var inspect = root.gameObject.AddComponent<CardInspectPopup>();
            AssetWriter.Set(inspect, ("panel", panel.gameObject), ("page", page), ("scroll", scroll), ("close", close),
                ("collection", CardCollectionUpdater.Refresh()), ("unlockRules", Rules()));
            panel.gameObject.SetActive(false);
            AssetWriter.Set(hud, ("inspect", inspect));
            AssetWriter.Set(pause, ("inspect", inspect));
        }

        // ---- The page ----

        /// <summary>A sheet of paper with the page on it, with these gaps to the edges of the parent.</summary>
        static (CardPage, ScrollRect) PageIn(Transform parent, float below, float above)
        {
            var scroll = Scroll(parent, "Sheet", Center, Vector2.zero, Vector2.zero);
            scroll.GetComponent<Image>().color = Paper;
            var rect = Stretch((RectTransform)scroll.transform);
            rect.offsetMin = new Vector2(8, below);
            rect.offsetMax = new Vector2(-8, -above);
            var page = (CardPage)PrefabUtility.InstantiatePrefab(PagePrefab(), rect);
            scroll.content = (RectTransform)page.transform;
            return (page, scroll);
        }

        static CardPage PagePrefab() => AssetWriter.GetOrCreatePrefab(Prefabs + "CardPage.prefab", () =>
        {
            var root = Rect(null, "CardPage", Top, Vector2.zero, Vector2.zero);
            root.anchorMin = new Vector2(0, 1);
            root.anchorMax = Vector2.one;
            root.pivot = Top;
            Column(root, 7).padding = new RectOffset(20, 20, 14, 14);
            root.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Drawing on the left; name, rarity and the two numbers on the right.
            var head = Rect(root, "Head", Center, Vector2.zero, Vector2.zero);
            Height(head, 176);
            var line = Image(head, "Picture", new Vector2(0, 0.5f), new Vector2(108, 0), new Vector2(216, 176), PlaceholderArt.Rounded, Ink);
            line.pixelsPerUnitMultiplier = 2;
            var sheet = Image(line.transform, "Paper", Center, Vector2.zero, Vector2.zero, PlaceholderArt.Rounded, new Color(0.97f, 0.945f, 0.88f));
            Stretch(sheet.rectTransform, 3);
            sheet.pixelsPerUnitMultiplier = 2;
            var artwork = Image(sheet.transform, "Artwork", Center, Vector2.zero, Vector2.zero, null, Color.white);
            Stretch(artwork.rectTransform, 8);
            artwork.preserveAspect = true;

            var side = Stretch(Rect(head, "Side", Center, Vector2.zero, Vector2.zero));
            side.offsetMin = new Vector2(232, 0);
            var title = Display(side, "Title", Top, new Vector2(0, -36), new Vector2(0, 72), "", 32, Ink, TextAnchor.MiddleLeft);
            Wide(title);
            var ring = Image(side, "Rarity", new Vector2(0, 1), new Vector2(19, -96), new Vector2(38, 38), PlaceholderArt.Circle, Ink);
            var badge = Image(ring.transform, "Fill", Center, Vector2.zero, new Vector2(34, 34), PlaceholderArt.Circle, Color.gray);
            var letter = Label(badge.transform, "Label", Center, Vector2.zero, new Vector2(32, 28), "S", 19, Color.white);
            var rarity = Label(side, "Rarity Name", new Vector2(0, 1), new Vector2(148, -96), new Vector2(200, 34), "", 23, Ink, TextAnchor.MiddleLeft);
            var stats = Stretch(Rect(side, "Stats", Center, Vector2.zero, Vector2.zero));
            var leftIcon = Image(stats, "Left Icon", Vector2.zero, new Vector2(19, 26), new Vector2(38, 38), PlaceholderArt.Sword, Ink);
            var leftValue = Label(stats, "Left Value", Vector2.zero, new Vector2(80, 26), new Vector2(76, 50), "", 36, Ink, TextAnchor.MiddleLeft);
            var rightIcon = Image(stats, "Right Icon", Vector2.zero, new Vector2(138, 26), new Vector2(36, 36), PlaceholderArt.Heart, Blood);
            var rightValue = Label(stats, "Right Value", Vector2.zero, new Vector2(228, 26), new Vector2(136, 50), "", 36, Ink, TextAnchor.MiddleLeft);

            var state = Paragraph(root, "State", 21);
            state.fontStyle = FontStyle.Bold;
            var passiveTitle = Heading(root, "Passive Title");
            var passive = Paragraph(root, "Passive", 22);
            var description = Paragraph(root, "Description", 21);
            description.color = new Color(0.36f, 0.26f, 0.18f);

            var synergies = Rect(root, "Synergies", Center, Vector2.zero, Vector2.zero);
            Column(synergies, 8);
            Heading(synergies, "Title").text = "Sinerjiler";
            var tags = Rect(synergies, "Tags", Center, Vector2.zero, Vector2.zero);
            Height(tags, 50);
            var row = tags.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            row.spacing = 12;
            var tiers = Paragraph(synergies, "Tiers", 20);
            var membersTitle = Paragraph(synergies, "Members Title", 20);
            membersTitle.fontStyle = FontStyle.Bold;
            var members = Rect(synergies, "Members", Center, Vector2.zero, Vector2.zero);
            var grid = members.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(126, 112);
            grid.spacing = new Vector2(8, 8);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;

            AssetWriter.Set(root.gameObject.AddComponent<CardPage>(), ("cardPrefab", MatchSceneBuilder.CardPrefab()),
                ("artwork", artwork), ("title", title), ("rarityBadge", badge), ("rarityLetter", letter), ("rarityName", rarity),
                ("stats", stats.gameObject), ("leftIcon", leftIcon), ("leftValue", leftValue), ("rightIcon", rightIcon), ("rightValue", rightValue),
                ("state", state), ("passiveTitle", passiveTitle), ("passive", passive), ("description", description),
                ("synergies", synergies.gameObject), ("tagPrefab", TagPrefab()), ("tags", tags), ("tiers", tiers),
                ("membersTitle", membersTitle), ("thumbPrefab", ThumbPrefab()), ("members", members));
            return root.gameObject;
        }).GetComponent<CardPage>();

        /// <summary>Looks like a row of the match's synergy list: coloured plate with the group's icon, name beside it.</summary>
        static SynergyTag TagPrefab() => AssetWriter.GetOrCreatePrefab(Prefabs + "SynergyTag.prefab", () =>
        {
            var root = Rect(null, "SynergyTag", Center, Vector2.zero, new Vector2(200, 50));
            Height(root, 50);
            var frame = Image(root, "Frame", Center, Vector2.zero, Vector2.zero, UiArt.Plate, Ember);
            Stretch(frame.rectTransform, -4);
            frame.enabled = false;
            var strip = Image(root, "Strip", Center, Vector2.zero, Vector2.zero, UiArt.Plate, Coal, raycast: true);
            Stretch(strip.rectTransform);
            var plate = Image(root, "Plate", new Vector2(0, 0.5f), new Vector2(25, 0), new Vector2(44, 44), UiArt.Plate, Color.white);
            var icon = Image(plate.transform, "Symbol", Center, Vector2.zero, new Vector2(34, 34), null, Color.white);
            foreach (var part in new[] { frame, strip, plate }) part.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

            // The name makes the tag as wide as it needs to be.
            var layout = root.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(58, 18, 0, 0);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            var title = Display(root, "Name", Center, Vector2.zero, Vector2.zero, "", 21, Cream, TextAnchor.MiddleLeft);
            title.resizeTextForBestFit = false;
            title.horizontalOverflow = HorizontalWrapMode.Overflow;

            var button = root.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None; // The frame says which one is open, and focus opens it.
            AssetWriter.Set(root.gameObject.AddComponent<SynergyTag>(), ("button", button), ("plate", plate), ("icon", icon), ("title", title), ("frame", frame));
            return root.gameObject;
        }).GetComponent<SynergyTag>();

        static CardThumb ThumbPrefab() => AssetWriter.GetOrCreatePrefab(Prefabs + "CardThumb.prefab", () =>
        {
            var root = Image(null, "CardThumb", Center, Vector2.zero, new Vector2(126, 112), PlaceholderArt.Rounded, Color.white, raycast: true);
            root.pixelsPerUnitMultiplier = 2;
            var artwork = Image(root.transform, "Artwork", Top, new Vector2(0, -37), new Vector2(112, 66), null, Color.white);
            artwork.preserveAspect = true;
            var title = Label(root.transform, "Name", Bottom, new Vector2(0, 21), new Vector2(118, 38), "", 18, Ink);
            var button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = root;
            var colors = button.colors;
            colors.normalColor = colors.disabledColor = Shelf;
            colors.highlightedColor = Amber;
            colors.pressedColor = Ember;
            colors.selectedColor = Focus;
            button.colors = colors;
            AssetWriter.Set(root.gameObject.AddComponent<CardThumb>(), ("button", button), ("artwork", artwork), ("title", title));
            return root.gameObject;
        }).GetComponent<CardThumb>();

        // ---- Small parts ----

        static VerticalLayoutGroup Column(RectTransform rect, float spacing)
        {
            var column = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            column.childControlWidth = column.childControlHeight = column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;
            column.spacing = spacing;
            return column;
        }

        static void Height(Component part, float height)
        {
            var element = part.gameObject.AddComponent<LayoutElement>();
            element.minHeight = element.preferredHeight = height;
        }

        static void Wide(Graphic part)
        {
            var rect = part.rectTransform;
            rect.anchorMin = new Vector2(0, rect.anchorMin.y);
            rect.anchorMax = new Vector2(1, rect.anchorMax.y);
            rect.sizeDelta = new Vector2(0, rect.sizeDelta.y);
        }

        static Text Heading(Transform parent, string name)
        {
            var text = Display(parent, name, Center, Vector2.zero, Vector2.zero, "", 23, Rust, TextAnchor.MiddleLeft);
            text.resizeTextForBestFit = false;
            Height(text, 28);
            return text;
        }

        static Text Paragraph(Transform parent, string name, int size)
        {
            var text = Label(parent, name, Center, Vector2.zero, Vector2.zero, "", size, Ink, TextAnchor.UpperLeft);
            text.fontStyle = FontStyle.Normal;
            text.resizeTextForBestFit = false;
            return text;
        }
    }
}
