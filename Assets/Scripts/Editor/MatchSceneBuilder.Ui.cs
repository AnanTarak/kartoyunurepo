using System.Linq;
using PatatesJoe.Arena;
using PatatesJoe.Audio;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using static PatatesJoe.EditorTools.UiFactory;

namespace PatatesJoe.EditorTools
{
    // The screen UI of the match scene. The 3D part is in MatchSceneBuilder.cs.
    public static partial class MatchSceneBuilder
    {
        // ---- UI, laid out on a 1920x1080 reference. Everything sits in a corner; the middle belongs to the table. ----

        const float Margin = 36;
        static readonly Color Glass = new Color(0.11f, 0.06f, 0.085f, 0.8f);

        static MatchController BuildUi(ArenaView arena, Camera camera)
        {
            EventSystem();
            UiArt.ImportSynergyIcons();
            var canvas = ScreenCanvas("Match UI");

            var controller = new GameObject("Match Controller").AddComponent<MatchController>();
            var cardPrefab = CardPrefab();
            var tableCard = TableCardPrefab(cardPrefab);

            var table = new GameObject("Table Cards").transform;
            var opponentRow = BuildRow(table, "Opponent Row", tableCard, OpponentRowZ, OpponentCardScale);
            var playerRow = BuildRow(table, "Player Row", tableCard, PlayerRowZ, PlayerCardScale);
            var drawQueue = BuildDrawQueue(table);
            var opponentHand = BuildOpponentHand(table);
            var graveyard = BuildGraveyard(table, tableCard);

            // Back to front.
            var input = Image(canvas, "Board Input", Center, Vector2.zero, Vector2.zero, null, Color.clear, raycast: true);
            Stretch(input.rectTransform);

            var overlayRect = Stretch(Rect(canvas, "Arena Overlay", Center, Vector2.zero, Vector2.zero));
            var arrow = BuildArrow(overlayRect);
            var overlay = overlayRect.gameObject.AddComponent<ArenaOverlay>();
            AssetWriter.Set(overlay, ("arena", arena), ("arenaCamera", camera),
                ("badgePrefab", BadgePrefab()), ("popupPrefab", PopupPrefab()), ("arrow", arrow));

            AssetWriter.Set(drawQueue, ("label", TableLabel(overlay, drawQueue.transform, new Vector3(0, 0, -1.75f))));
            AssetWriter.Set(opponentHand, ("label", TableLabel(overlay, opponentHand.transform, new Vector3(-5.3f, 0.1f, 0))));
            TableLabel(overlay, graveyard.transform, new Vector3(0, 0, -1.95f)).text = "Mezarlık";

            var opponentPlaque = BuildPlaque(canvas, "Opponent Plaque", new Vector2(0, 1), "Rakip");
            var playerPlaque = BuildPlaque(canvas, "Player Plaque", new Vector2(0, 0), "Sen");

            var tooltip = BuildSynergyTooltip(canvas);
            var playerSynergies = BuildSynergies(canvas, "Player Synergies", SynergyRowPrefab(), tooltip, opponent: false);
            var opponentSynergies = BuildSynergies(canvas, "Opponent Synergies", SynergyChipPrefab(), tooltip, opponent: true);

            var bannerPanel = Corner(Image(canvas, "Banner", Vector2.one, Vector2.zero, new Vector2(230, 52), UiArt.Plate, Glass), Vector2.one);
            var banner = Display(bannerPanel.transform, "Label", Center, Vector2.zero, new Vector2(204, 40), "Sıra sende", 25, Cream);

            var endTurn = BuildEndTurn(canvas);
            var hand = BuildHand(canvas, cardPrefab, controller, drawQueue.transform, overlay);
            var notice = Label(canvas, "Notice", Center, new Vector2(0, 40), new Vector2(900, 60), "", 38, new Color(1, 0.93f, 0.75f));
            notice.gameObject.AddComponent<Outline>().effectColor = Color.black;

            var result = Image(canvas, "Result", Center, Vector2.zero, Vector2.zero, null, new Color(0, 0, 0, 0.6f), raycast: true);
            Stretch(result.rectTransform);
            var resultLabel = Display(result.transform, "Label", Center, new Vector2(0, 80), new Vector2(1200, 180), "", 150, Amber);
            var resultEdge = resultLabel.gameObject.AddComponent<Shadow>();
            resultEdge.effectColor = new Color(0.55f, 0.07f, 0.1f);
            resultEdge.effectDistance = new Vector2(5, -9);
            var playAgain = Button(result.transform, "Play Again", Center, new Vector2(-170, -80), new Vector2(300, 80), "Tekrar oyna", 32, ButtonStyle.Primary);
            var toMenu = Button(result.transform, "To Menu", Center, new Vector2(170, -80), new Vector2(300, 80), "Ana menü", 32);
            result.gameObject.SetActive(false);

            var hud = canvas.gameObject.AddComponent<MatchHud>();
            AssetWriter.Set(hud,
                ("hand", hand), ("opponentHand", opponentHand), ("drawQueue", drawQueue), ("graveyard", graveyard),
                ("playerRow", playerRow), ("opponentRow", opponentRow),
                ("playerPlaque", playerPlaque), ("opponentPlaque", opponentPlaque),
                ("playerSynergies", playerSynergies), ("opponentSynergies", opponentSynergies),
                ("overlay", overlay), ("banner", banner), ("endTurn", endTurn), ("notice", notice),
                ("resultPanel", result.gameObject), ("resultLabel", resultLabel), ("playAgain", playAgain), ("toMenu", toMenu));
            AlmanacBuilder.AddInspect(hud, BuildPauseMenu(canvas));

            var boardInput = input.gameObject.AddComponent<BoardInput>();
            AssetWriter.Set(boardInput, ("controller", controller), ("arena", arena), ("overlay", overlay),
                ("playerRow", playerRow), ("opponentRow", opponentRow), ("opponentPlaque", opponentPlaque));

            var highlighter = controller.gameObject.AddComponent<BoardHighlighter>();
            AssetWriter.Set(highlighter, ("arena", arena), ("hud", hud), ("overlay", overlay));

            AssetWriter.Set(controller,
                ("playerDeck", SampleCardGenerator.LoadDeck("PlayerDeck")),
                ("arena", arena), ("hud", hud), ("boardInput", boardInput), ("highlighter", highlighter));
            RivalBuilder.AddTo(controller, hud);
            BattleBuilder.AddTo(controller);
            ResultBuilder.AddTo(hud);
            return controller;
        }

        /// <summary>Menu button in the top right corner, and the menu on a canvas of its own above everything.</summary>
        static PauseMenu BuildPauseMenu(Transform hud)
        {
            var open = Button(hud, "Menu", Vector2.one, Vector2.zero, new Vector2(140, 50), "Menü", 23);
            Corner(open, Vector2.one, 62);
            var navigation = open.navigation;
            navigation.mode = Navigation.Mode.None; // Escape opens it; focus stays with the match.
            open.navigation = navigation;

            var canvas = ScreenCanvas("Pause Menu", order: 10);
            var dim = Image(canvas, "Panel", Center, Vector2.zero, Vector2.zero, null, new Color(0, 0, 0, 0.6f), raycast: true);
            Stretch(dim.rectTransform);
            var paper = Panel(dim.transform, "Window", Center, Vector2.zero, new Vector2(780, 640)).transform;
            Display(paper, "Title", Top, new Vector2(0, -62), new Vector2(600, 70), "Mola", 54, Amber);
            MenuSceneBuilder.BuildVolume(paper, new Vector2(0, 30));
            var resume = Button(paper, "Resume", Bottom, new Vector2(-170, 80), new Vector2(300, 80), "Devam et", 32, ButtonStyle.Primary);
            var leave = Button(paper, "Leave", Bottom, new Vector2(170, 80), new Vector2(300, 80), "Ana menü", 32);
            var menu = canvas.gameObject.AddComponent<PauseMenu>();
            AssetWriter.Set(menu, ("open", open), ("panel", dim.gameObject),
                ("resume", resume), ("leave", leave), ("behind", hud.gameObject.AddComponent<CanvasGroup>()));
            dim.gameObject.SetActive(false);
            return menu;
        }

        /// <summary>Moves an element into a corner of its parent, with the shared margin.</summary>
        static T Corner<T>(T element, Vector2 corner, float extraY = 0) where T : Component
        {
            var rect = (RectTransform)element.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = corner;
            rect.anchoredPosition = new Vector2(corner.x > 0.5f ? -Margin : Margin, (corner.y > 0.5f ? -1 : 1) * (Margin + extraY));
            return element;
        }

        static Text TableLabel(ArenaOverlay overlay, Transform parent, Vector3 position)
        {
            var anchor = Point(parent, "Label Point", position);
            var label = Label(overlay.transform, parent.name + " Label", Center, Vector2.zero, new Vector2(160, 36), "", 22, Cream);
            label.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.8f);
            AssetWriter.Set(label.gameObject.AddComponent<WorldLabel>(), ("target", anchor), ("overlay", overlay));
            return label;
        }

        /// <summary>Gives a prefab the parts that came later, unless it has them. What is already there stays as it is.</summary>
        static T Extend<T>(string name, string newField, System.Action<T> addParts) where T : Component
        {
            string path = Prefabs + name + ".prefab";
            var contents = PrefabUtility.LoadPrefabContents(path);
            var view = contents.GetComponent<T>();
            if (new SerializedObject(view).FindProperty(newField).objectReferenceValue == null)
            {
                addParts(view);
                PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            PrefabUtility.UnloadPrefabContents(contents);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<T>();
        }

        internal static CardView CardPrefab()
        {
            BuildCardPrefab();
            Extend<CardView>("Card", "shield", view => AssetWriter.Set(view, ("shield", UiArt.Shield), ("poison", UiArt.Poison)));
            return Extend<CardView>("Card", "frame", AddFrame);
        }

        /// <summary>The setting of the gem and the frame, around the paper and below what may lie on a card.</summary>
        static void AddFrame(CardView view)
        {
            var root = view.transform;
            int above = root.Find("Face").GetSiblingIndex() + 1;
            var gem = Image(root, "Gem", Center, Vector2.zero, Vector2.zero, null, Color.white);
            gem.transform.SetSiblingIndex(above);
            var frame = Image(root, "Frame", Center, Vector2.zero, Vector2.zero, null, Color.white);
            Stretch(frame.rectTransform);
            frame.transform.SetSiblingIndex(above + 1);
            gem.enabled = frame.enabled = false;
            AssetWriter.Set(view, ("frameStyle", BattleBuilder.Frames()), ("frame", frame), ("gem", gem), ("economy", EconomyBuilder.Config()));
        }

        static void BuildCardPrefab() => AssetWriter.GetOrCreatePrefab(Prefabs + "Card.prefab", () =>
        {
            var root = Rect(null, "Card", Center, Vector2.zero, CardSize);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            var glow = Image(root, "Glow", Center, Vector2.zero, Vector2.zero, PlaceholderArt.Rounded, Color.clear);
            Stretch(glow.rectTransform);
            glow.enabled = false;

            // Pen line, then paper. The line takes the pointer for the whole card.
            var line = Image(root, "Face", Center, Vector2.zero, Vector2.zero, PlaceholderArt.Rounded, Ink, raycast: true);
            Stretch(line.rectTransform);
            line.pixelsPerUnitMultiplier = 2;
            var paper = Image(line.transform, "Paper", Center, Vector2.zero, Vector2.zero, PlaceholderArt.Rounded, Paper);
            Stretch(paper.rectTransform, 2);
            paper.pixelsPerUnitMultiplier = 2;
            var face = paper.transform;

            // Top row: name, and the rarity letter in a circle on the right.
            var title = Label(face, "Title", new Vector2(0, 1), new Vector2(60, -18), new Vector2(104, 26), "Patates Joe", 16, Ink);
            var ring = Image(face, "Rarity", Vector2.one, new Vector2(-18, -18), new Vector2(27, 27), PlaceholderArt.Circle, Ink);
            var badge = Image(ring.transform, "Fill", Center, Vector2.zero, new Vector2(24, 24), PlaceholderArt.Circle, Color.gray);
            var rarity = Label(badge.transform, "Label", Center, Vector2.zero, new Vector2(22, 20), "S", 14, Color.white);

            var artwork = Image(face, "Artwork", Top, new Vector2(0, -78), new Vector2(136, 92), null, Color.white);
            artwork.preserveAspect = true;

            // The line across the card, the stat band and the quote below it.
            Image(face, "Divider", Top, new Vector2(0, -127), new Vector2(146, 2), null, Ink);
            var leftIcon = Image(face, "Left Icon", new Vector2(0, 1), new Vector2(19, -146), new Vector2(26, 26), PlaceholderArt.Sword, Ink);
            var leftValue = Label(face, "Left Value", new Vector2(0, 1), new Vector2(52, -146), new Vector2(40, 28), "100", 21, Ink, TextAnchor.MiddleLeft);
            var rightIcon = Image(face, "Right Icon", new Vector2(0, 1), new Vector2(91, -146), new Vector2(24, 24), PlaceholderArt.Heart, Blood);
            var rightValue = Label(face, "Right Value", new Vector2(0, 1), new Vector2(125, -146), new Vector2(40, 28), "150", 21, Ink, TextAnchor.MiddleLeft);
            var description = Label(face, "Description", Bottom, new Vector2(0, 24), new Vector2(134, 40), "", 13, Ink);
            description.fontStyle = FontStyle.Normal;

            var shade = Image(root, "Shade", Center, Vector2.zero, Vector2.zero, PlaceholderArt.Rounded, new Color(0.1f, 0.06f, 0.03f, 0.55f));
            Stretch(shade.rectTransform);
            shade.pixelsPerUnitMultiplier = 2;
            shade.gameObject.SetActive(false);

            var counter = Image(root, "Counter", Top, new Vector2(0, -80), new Vector2(74, 74), PlaceholderArt.Circle, Ink);
            Image(counter.transform, "Fill", Center, Vector2.zero, new Vector2(67, 67), PlaceholderArt.Circle, Cream);
            var counterLabel = Label(counter.transform, "Label", Center, Vector2.zero, new Vector2(56, 58), "2", 30, Ink);
            counterLabel.resizeTextForBestFit = false;
            counterLabel.verticalOverflow = VerticalWrapMode.Overflow;
            counterLabel.lineSpacing = 0.8f;
            counter.gameObject.SetActive(false);

            AssetWriter.Set(root.gameObject.AddComponent<CardView>(),
                ("title", title), ("rarityBadge", badge), ("rarityLabel", rarity), ("artwork", artwork),
                ("leftIcon", leftIcon), ("leftValue", leftValue), ("rightIcon", rightIcon), ("rightValue", rightValue),
                ("sword", PlaceholderArt.Sword), ("heart", PlaceholderArt.Heart), ("hourglass", PlaceholderArt.Hourglass),
                ("description", description), ("counter", counter.gameObject), ("counterLabel", counterLabel),
                ("shade", shade.gameObject), ("glow", glow), ("group", group));
            return root.gameObject;
        });

        internal static UnitBadge BadgePrefab()
        {
            BuildBadgePrefab();
            Extend<UnitBadge>("UnitBadge", "status", AddStatus);
            return Extend<UnitBadge>("UnitBadge", "protection", AddProtection);
        }

        /// <summary>Shield bar and the chips for shield, poison and burn. The badge itself decides which side they go on.</summary>
        static void AddStatus(UnitBadge badge)
        {
            var root = Rect(badge.transform, "Status", Top, Vector2.zero, new Vector2(132, 37));
            root.pivot = Bottom;
            var column = root.gameObject.AddComponent<VerticalLayoutGroup>();
            column.childControlWidth = column.childControlHeight = column.childForceExpandWidth = column.childForceExpandHeight = false;
            column.childAlignment = TextAnchor.LowerCenter;
            column.spacing = 1;

            var chips = Rect(root, "Chips", Center, Vector2.zero, new Vector2(142, 25));
            var row = chips.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childControlWidth = row.childControlHeight = row.childForceExpandWidth = row.childForceExpandHeight = false;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.spacing = 2;
            var shield = Chip("Shield", 66, UiArt.Shield, new Color(0.5f, 0.82f, 1), new Color(0.05f, 0.2f, 0.42f, 0.95f));
            var poison = Chip("Poison", 35, UiArt.Poison, new Color(1, 0.42f, 0.62f), new Color(0.36f, 0.03f, 0.17f, 0.95f));
            var burn = Chip("Burn", 35, UiArt.Burn, new Color(1, 0.66f, 0.2f), new Color(0.4f, 0.12f, 0.03f, 0.95f));

            var bar = Image(root, "Shield Bar", Center, Vector2.zero, new Vector2(128, 11), null, Coal);
            var track = Stretch(Rect(bar.transform, "Track", Center, Vector2.zero, Vector2.zero), 2);
            var hp = Image(track, "Hp", Center, Vector2.zero, Vector2.zero, null, new Color(0.9f, 0.27f, 0.22f));
            Stretch(hp.rectTransform);
            var blue = Image(track, "Shield", Center, Vector2.zero, Vector2.zero, null, new Color(0.3f, 0.7f, 1));
            Stretch(blue.rectTransform);

            AssetWriter.Set(badge, ("status", column), ("bar", bar.gameObject), ("hpPart", hp.rectTransform), ("shieldPart", blue.rectTransform),
                ("shield", shield), ("poison", poison), ("burn", burn));

            Text Chip(string name, float width, Sprite icon, Color tint, Color back)
            {
                var chip = Image(chips, name, Center, Vector2.zero, new Vector2(width, 25), null, back);
                Image(chip.transform, "Icon", new Vector2(0, 0.5f), new Vector2(11, 0), new Vector2(19, 19), icon, tint);
                return Label(chip.transform, "Value", new Vector2(0, 0.5f), new Vector2(width / 2 + 10, 0), new Vector2(width - 21, 24), "0", 20, Color.white);
            }
        }

        /// <summary>A golden plate of its own in the same column: it says something about the unit, not how much of something it has.</summary>
        static void AddProtection(UnitBadge badge)
        {
            var plate = Image(badge.transform.Find("Status"), "Protection", Center, Vector2.zero, new Vector2(116, 24), null, Amber);
            plate.transform.SetAsFirstSibling();
            var label = Label(plate.transform, "Value", Center, Vector2.zero, new Vector2(112, 24), "", 19, Coal);
            plate.gameObject.SetActive(false);
            AssetWriter.Set(badge, ("protection", label));
        }

        static void BuildBadgePrefab() => AssetWriter.GetOrCreatePrefab(Prefabs + "UnitBadge.prefab", () =>
        {
            var root = Rect(null, "UnitBadge", Center, Vector2.zero, new Vector2(132, 32));
            var pill = Image(root, "Pill", Center, Vector2.zero, Vector2.zero, PlaceholderArt.Rounded, Glass);
            Stretch(pill.rectTransform);
            Image(root, "Sword", new Vector2(0, 0.5f), new Vector2(17, 0), new Vector2(20, 20), PlaceholderArt.Sword, Cream);
            var attack = Label(root, "Attack", new Vector2(0, 0.5f), new Vector2(46, 0), new Vector2(38, 28), "0", 21, Cream, TextAnchor.MiddleLeft);
            Image(root, "Heart", new Vector2(0, 0.5f), new Vector2(79, 0), new Vector2(20, 20), PlaceholderArt.Heart, new Color(1, 0.35f, 0.32f));
            var hp = Label(root, "Hp", new Vector2(0, 0.5f), new Vector2(110, 0), new Vector2(40, 28), "0", 21, Cream, TextAnchor.MiddleLeft);
            var ready = Image(root, "Ready", new Vector2(0.5f, 0), new Vector2(0, -1), new Vector2(96, 4), null, new Color(0.45f, 1, 0.35f));
            var forecast = Label(root, "Forecast", Top, new Vector2(0, 92), new Vector2(190, 50), "", 38, Color.white);
            var edge = forecast.gameObject.AddComponent<Outline>();
            edge.effectColor = Color.black;
            edge.effectDistance = new Vector2(2.5f, -2.5f);
            AssetWriter.Set(root.gameObject.AddComponent<UnitBadge>(), ("attack", attack), ("hp", hp), ("readyMark", ready.gameObject), ("forecast", forecast));
            return root.gameObject;
        });

        // ---- Synergies ----

        /// <summary>The player's list stands above the player's plaque, the opponent's chips hang below theirs.</summary>
        static SynergyPanel BuildSynergies(Transform canvas, string name, SynergyRow rowPrefab, SynergyTooltip tooltip, bool opponent)
        {
            var corner = new Vector2(0, opponent ? 1 : 0);
            var root = Corner(Rect(canvas, name, corner, Vector2.zero, new Vector2(opponent ? 430 : 262, opponent ? 56 : 470)), corner, 84 + 16);
            HorizontalOrVerticalLayoutGroup layout = opponent ? root.gameObject.AddComponent<HorizontalLayoutGroup>() : (HorizontalOrVerticalLayoutGroup)root.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlWidth = layout.childControlHeight = layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            layout.childAlignment = opponent ? TextAnchor.UpperLeft : TextAnchor.LowerLeft;
            layout.spacing = 6;
            var panel = root.gameObject.AddComponent<SynergyPanel>();
            AssetWriter.Set(panel, ("rowPrefab", rowPrefab), ("tooltip", tooltip), ("tooltipBelow", opponent));
            return panel;
        }

        static SynergyRow SynergyRowPrefab() => AssetWriter.GetOrCreatePrefab(Prefabs + "SynergyRow.prefab", () =>
        {
            var root = SynergyRoot("SynergyRow", new Vector2(262, 54), out var frame);
            var strip = Image(root, "Strip", Center, Vector2.zero, Vector2.zero, UiArt.Plate, Coal, raycast: true); // Opaque: the frame lies behind it.
            Stretch(strip.rectTransform);
            strip.rectTransform.offsetMin = new Vector2(20, 4);
            strip.rectTransform.offsetMax = new Vector2(0, -4);
            var (plate, icon) = SynergyIcon(root, new Vector2(27, 0), 54, 38);
            var title = Display(root, "Name", new Vector2(0, 0.5f), new Vector2(127, 8), new Vector2(130, 24), "", 18, Cream, TextAnchor.MiddleLeft);
            var pips = Rect(root, "Pips", new Vector2(0, 0.5f), new Vector2(127, -13), new Vector2(130, 9));
            var line = pips.gameObject.AddComponent<HorizontalLayoutGroup>();
            line.childControlWidth = line.childControlHeight = line.childForceExpandWidth = line.childForceExpandHeight = false;
            line.childAlignment = TextAnchor.MiddleLeft;
            line.spacing = 4;
            Image(pips, "Pip", Center, Vector2.zero, new Vector2(22, 8), null, Color.white);
            var count = Display(root, "Count", new Vector2(1, 0.5f), new Vector2(-34, 0), new Vector2(58, 32), "", 24, Cream, TextAnchor.MiddleRight);
            AssetWriter.Set(root.gameObject.AddComponent<SynergyRow>(), ("plate", plate), ("icon", icon), ("count", count), ("title", title), ("pips", pips), ("frame", frame));
            return root.gameObject;
        }).GetComponent<SynergyRow>();

        static SynergyRow SynergyChipPrefab() => AssetWriter.GetOrCreatePrefab(Prefabs + "SynergyChip.prefab", () =>
        {
            var root = SynergyRoot("SynergyChip", new Vector2(46, 54), out var frame);
            var (plate, icon) = SynergyIcon(root, new Vector2(23, 4), 46, 32);
            var tag = Image(root, "Tag", new Vector2(1, 0), new Vector2(-9, 9), new Vector2(23, 23), UiArt.Plate, Coal);
            var count = Display(tag.transform, "Count", Center, new Vector2(0, 0), new Vector2(21, 20), "", 16, Cream);
            AssetWriter.Set(root.gameObject.AddComponent<SynergyRow>(), ("plate", plate), ("icon", icon), ("count", count), ("frame", frame));
            return root.gameObject;
        }).GetComponent<SynergyRow>();

        /// <summary>Reachable by keyboard and gamepad. Clicking it only focuses it.</summary>
        static RectTransform SynergyRoot(string name, Vector2 size, out Graphic frame)
        {
            var root = Rect(null, name, new Vector2(0, 1), Vector2.zero, size);
            root.pivot = new Vector2(0, 0.5f); // Grows away from the screen edge.
            var edge = Image(root, "Frame", Center, Vector2.zero, Vector2.zero, UiArt.Plate, Color.white);
            Stretch(edge.rectTransform, -3);
            edge.enabled = false;
            frame = edge;
            root.gameObject.AddComponent<Selectable>().transition = Selectable.Transition.None;
            return root;
        }

        static (Image plate, Image icon) SynergyIcon(Transform root, Vector2 position, float size, float iconSize)
        {
            var edge = Image(root, "Icon", new Vector2(0, 0.5f), position, Vector2.one * size, UiArt.Plate, Coal, raycast: true);
            var plate = Image(edge.transform, "Plate", Center, Vector2.zero, Vector2.zero, UiArt.Plate, Color.white);
            Stretch(plate.rectTransform, 4);
            return (plate, Image(edge.transform, "Symbol", Center, Vector2.zero, Vector2.one * iconSize, null, Color.white));
        }

        /// <summary>As tall as its text. Never takes the pointer, so it cannot flicker under it.</summary>
        static SynergyTooltip BuildSynergyTooltip(Transform canvas)
        {
            var root = Image(canvas, "Synergy Tooltip", Center, Vector2.zero, new Vector2(430, 100), UiArt.Plate, Coal).rectTransform;
            root.pivot = new Vector2(0, 1);
            var column = root.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(24, 22, 18, 20);
            column.spacing = 10;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandHeight = false;
            root.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var line = Image(root, "Line", Center, Vector2.zero, Vector2.zero, UiArt.Plate, Rust);
            Stretch(line.rectTransform, 4);
            line.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var fill = Image(root, "Fill", Center, Vector2.zero, Vector2.zero, UiArt.Plate, new Color(Night.r, Night.g, Night.b, 1));
            Stretch(fill.rectTransform, 7);
            fill.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

            var head = Rect(root, "Head", Center, Vector2.zero, new Vector2(0, 40));
            head.gameObject.AddComponent<LayoutElement>().preferredHeight = 40;
            var icon = Image(head, "Icon", new Vector2(0, 0.5f), new Vector2(19, 0), Vector2.one * 38, null, Color.white);
            var title = Display(head, "Title", new Vector2(0, 0.5f), new Vector2(216, 0), new Vector2(330, 38), "", 27, Cream, TextAnchor.MiddleLeft);
            var description = Paragraph(root, "Description", Cream);
            var tiers = Rect(root, "Tiers", Center, Vector2.zero, Vector2.zero);
            Fill(tiers.gameObject.AddComponent<VerticalLayoutGroup>(), 6);
            var tier = Rect(tiers, "Tier", Center, Vector2.zero, Vector2.zero);
            Fill(tier.gameObject.AddComponent<HorizontalLayoutGroup>(), 10);
            var number = Paragraph(tier, "Number", Color.white);
            number.fontStyle = FontStyle.Bold;
            number.alignment = TextAnchor.UpperRight;
            number.gameObject.AddComponent<LayoutElement>().minWidth = 42;
            Paragraph(tier, "Effect", Color.white).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var members = Paragraph(root, "Members", new Color(0.76f, 0.7f, 0.66f));

            var tooltip = root.gameObject.AddComponent<SynergyTooltip>();
            AssetWriter.Set(tooltip, ("icon", icon), ("title", title), ("description", description), ("tiers", tiers), ("members", members));
            root.gameObject.SetActive(false);
            return tooltip;

            static void Fill(HorizontalOrVerticalLayoutGroup group, float spacing)
            {
                group.childControlWidth = group.childControlHeight = true;
                group.childForceExpandWidth = group.childForceExpandHeight = false;
                group.spacing = spacing;
            }

            static Text Paragraph(Transform parent, string name, Color color)
            {
                var text = Label(parent, name, Center, Vector2.zero, Vector2.zero, "", 21, color, TextAnchor.UpperLeft);
                text.fontStyle = FontStyle.Normal;
                text.resizeTextForBestFit = false;
                return text;
            }
        }

        static Text PopupPrefab() => AssetWriter.GetOrCreatePrefab(Prefabs + "Popup.prefab", () =>
        {
            var label = Label(null, "Popup", Center, Vector2.zero, new Vector2(300, 80), "-1", 52, Color.white);
            label.gameObject.AddComponent<Outline>().effectColor = Color.black;
            return label.gameObject;
        }).GetComponent<Text>();

        static RectTransform BuildArrow(Transform parent)
        {
            var arrow = Image(parent, "Target Arrow", Center, Vector2.zero, new Vector2(100, 10), null, new Color(0.2f, 0.95f, 1, 0.8f));
            arrow.rectTransform.pivot = new Vector2(0, 0.5f);
            Image(arrow.transform, "Tip", new Vector2(1, 0.5f), Vector2.zero, new Vector2(32, 32), PlaceholderArt.Circle, new Color(0.2f, 0.95f, 1));
            return arrow.rectTransform;
        }

        static PlayerPlaque BuildPlaque(Transform canvas, string name, Vector2 corner, string owner)
        {
            var root = Corner(Rect(canvas, name, corner, Vector2.zero, new Vector2(290, 84)), corner);
            var highlight = Image(root, "Highlight", Center, Vector2.zero, Vector2.zero, UiArt.Plate, Color.white);
            Stretch(highlight.rectTransform, -7);
            highlight.enabled = false;
            var content = Stretch(Rect(root, "Content", Center, Vector2.zero, Vector2.zero));
            var glass = Image(content, "Glass", Center, Vector2.zero, Vector2.zero, UiArt.Plate, Glass);
            Stretch(glass.rectTransform);
            Display(content, "Name", new Vector2(0, 1), new Vector2(77, -29), new Vector2(114, 34), owner, 24, Amber, TextAnchor.MiddleLeft);
            Image(content, "Heart", Vector2.one, new Vector2(-126, -29), new Vector2(26, 26), PlaceholderArt.Heart, new Color(1, 0.35f, 0.32f));
            var hp = Display(content, "Hp", Vector2.one, new Vector2(-64, -29), new Vector2(92, 40), "5000", 31, Cream, TextAnchor.MiddleRight);

            var track = Image(content, "Track", Bottom, new Vector2(0, 21), new Vector2(254, 12), null, new Color(0, 0, 0, 0.45f));
            var bar = Image(track.transform, "Bar", Center, Vector2.zero, Vector2.zero, null, new Color(0.86f, 0.24f, 0.2f));
            Stretch(bar.rectTransform);

            var plaque = root.gameObject.AddComponent<PlayerPlaque>();
            AssetWriter.Set(plaque, ("hpLabel", hp), ("bar", bar.rectTransform), ("highlight", highlight), ("content", content));
            return plaque;
        }

        static Button BuildEndTurn(Transform canvas)
        {
            var corner = new Vector2(1, 0);
            return Corner(Button(canvas, "End Turn", corner, Vector2.zero, new Vector2(230, 78), "Turu bitir", 29, ButtonStyle.Primary), corner);
        }

        static HandView BuildHand(Transform canvas, CardView cardPrefab, MatchController controller, Transform drawOrigin, ArenaOverlay overlay)
        {
            var root = Rect(canvas, "Hand", Bottom, Vector2.zero, Vector2.zero);
            var fan = Rect(root, "Fan", Center, new Vector2(0, 106), Vector2.zero);
            fan.localScale = Vector3.one * 1.2f;

            // One switch above the end-turn button: units on the left, spells on the right.
            var corner = new Vector2(1, 0);
            var switchBack = Corner(Image(canvas, "Unit Spell Toggle", corner, Vector2.zero, new Vector2(230, 54), UiArt.Plate, Glass, raycast: true), corner, 94);
            var toggle = switchBack.gameObject.AddComponent<Button>();
            toggle.targetGraphic = switchBack;
            var knob = Image(switchBack.transform, "Knob", Center, new Vector2(-56, 0), new Vector2(108, 44), UiArt.Key, Ember);
            var units = Display(switchBack.transform, "Units", Center, new Vector2(-56, 1), new Vector2(100, 34), "Birim", 23, Coal);
            var spells = Display(switchBack.transform, "Spells", Center, new Vector2(56, 1), new Vector2(100, 34), "Büyü", 23, Cream);

            var hand = root.gameObject.AddComponent<HandView>();
            AssetWriter.Set(hand, ("cardPrefab", cardPrefab), ("controller", controller), ("fan", fan), ("drawOrigin", drawOrigin), ("overlay", overlay),
                ("toggle", toggle), ("toggleKnob", knob.rectTransform), ("unitsLabel", units), ("spellsLabel", spells), ("knobTravel", 56f));
            return hand;
        }
    }
}
