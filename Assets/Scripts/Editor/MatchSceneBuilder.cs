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
    /// <summary>Builds a playable match scene: tavern table, grassy arena, 3D cards and the UI around them.</summary>
    public static class MatchSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Match.unity";
        const string Prefabs = "Assets/Prefabs/UI/";
        const int Slots = 4;
        const float SlotSpacing = 3.3f;

        static readonly Vector2 CardSize = new Vector2(150, 210);
        /// <summary>One card pixel in world units: a card on the table is 1.5 x 2.1.</summary>
        const float CardUnit = 0.01f;

        // Must match build_world.py.
        const float TableTop = -0.35f;
        const float RestTilt = 30, RestHeight = 0.75f;
        const float PlayerSlotZ = -5, OpponentSlotZ = 4.6f;

        /// <summary>Potatoes, their pedestals and effects. The arena is long, so everything on it is larger.</summary>
        const float UnitScale = 1.45f;
        // Cards on the table. The far row is larger, so that both rows can be read.
        const float PlayerRowZ = -10.3f, OpponentRowZ = 10.5f, PlayerCardScale = 1.45f, OpponentCardScale = 1.75f;

        /// <summary>Blender scenery is laid out like the scene but exported facing the other way.</summary>
        internal static readonly Quaternion Turned = Quaternion.Euler(0, 180, 0);

        [MenuItem("Mashed!/2. Maç Sahnesini Kur", priority = 2)]
        public static void Build()
        {
            if (!Application.isBatchMode)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
                    !EditorUtility.DisplayDialog("Maç sahnesi zaten var",
                        ScenePath + " baştan kurulacak. Sahnede elle yaptığın değişiklikler silinir.", "Baştan kur", "Vazgeç"))
                    return;
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            }

            SampleCardGenerator.Generate();
            WorldArt.Connect();
            PubArt.Connect();
            var kept = MatchSettings.ReadFrom(ScenePath);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var arenaCamera = BuildCameraAndLight();
            var arena = BuildArena(arenaCamera);
            var controller = BuildUi(arena, arenaCamera.GetComponent<Camera>());
            kept.ApplyTo(controller);
            PubArt.Place(withService: true);
            ProjectSetup.AddMusic(MusicTrack.Match);

            AssetWriter.EnsureFolder(ScenePath);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"Mashed!: {ScenePath} hazır. Play'e basabilirsin.");
        }

        // ---- 3D ----

        static ArenaCamera BuildCameraAndLight()
        {
            var cameraObject = new GameObject("Arena Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            cameraObject.transform.position = new Vector3(0, 19.5f, -35.9f);
            cameraObject.transform.rotation = Quaternion.Euler(29, 0, 0);
            var camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.09f, 0.06f, 0.05f);
            camera.farClipPlane = 200;

            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1, 0.94f, 0.83f);
            light.intensity = 1.5f;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(55, -35, 0);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.52f, 0.5f, 0.47f);
            var arenaCamera = cameraObject.AddComponent<ArenaCamera>();
            AssetWriter.Set(arenaCamera, ("designFov", 38f));
            return arenaCamera;
        }

        static ArenaView BuildArena(ArenaCamera arenaCamera)
        {
            var root = new GameObject("Arena").transform;
            BuildScenery(root);

            var player = BuildSlots(root, "Player Slots", PlayerSlotZ);
            var opponent = BuildSlots(root, "Opponent Slots", OpponentSlotZ);
            var playerNexus = Point(root, "Player Nexus", new Vector3(0, 0.9f, -9));
            var opponentNexus = Point(root, "Opponent Nexus", new Vector3(0, 0.9f, 9));

            var effects = Point(root, "Effects", Vector3.zero).gameObject.AddComponent<ArenaEffects>();
            AssetWriter.Set(effects,
                ("burstPrefab", BurstPrefab()), ("flamesPrefab", FlamesPrefab()),
                ("defaultProjectile", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Projectiles/alev_topu.prefab")),
                ("lineMaterial", PlaceholderArt.VertexColor), ("defaultVfx", WorldArt.DefaultVfx), ("trailMaterial", WorldArt.Trail), ("unitVfx", UnitVfxArt.Library),
                ("highlightMask", WorldArt.Plain("highlight_mask", "PatatesJoe/HighlightMask")),
                ("highlightOutline", WorldArt.Plain("highlight_outline", "PatatesJoe/HighlightOutline")));
            var audio = Point(root, "Audio Manager", Vector3.zero).gameObject.AddComponent<AudioManager>();
            var hitStop = effects.gameObject.AddComponent<HitStop>();

            var arena = root.gameObject.AddComponent<ArenaView>();
            AssetWriter.Set(arena,
                ("playerSlots", player), ("opponentSlots", opponent),
                ("playerNexus", playerNexus), ("opponentNexus", opponentNexus),
                ("arenaCamera", arenaCamera), ("effects", effects), ("defaultRig", PotatoPrefabs.BaseRig),
                ("audioManager", audio), ("hitStop", hitStop), ("unitScale", UnitScale));
            return arena;
        }

        internal static Transform Point(Transform parent, string name, Vector3 position)
        {
            var point = new GameObject(name).transform;
            point.SetParent(parent, false);
            point.localPosition = position;
            return point;
        }

        static void BuildScenery(Transform root)
        {
            var decor = Point(root, "Scenery", Vector3.zero);
            Scenery("tavern_table", Vector3.zero);
            Scenery("table_props", new Vector3(0, TableTop, 0));
            Scenery("grass_arena", Vector3.zero);
            // Not static: batching would move the vertices the wind shader bends.
            var grass = Scenery("grass_blades", Vector3.zero, isStatic: false);
            grass.GetComponentInChildren<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            GameObject Scenery(string model, Vector3 position, bool isStatic = true)
            {
                var part = WorldModel(model, decor, position);
                foreach (var renderer in part.GetComponentsInChildren<Renderer>()) renderer.gameObject.isStatic = isStatic;
                return part;
            }
        }

        internal static GameObject WorldModel(string model, Transform parent, Vector3 position)
        {
            var part = (GameObject)PrefabUtility.InstantiatePrefab(BlenderImport.Load<GameObject>($"{WorldArt.Art}Models/{model}.fbx"), parent);
            part.transform.localPosition = position;
            part.transform.localRotation = Turned * part.transform.localRotation;
            return part;
        }

        /// <summary>Left to right on screen, so index +-1 is the neighbour the rules mean.</summary>
        static ArenaSlot[] BuildSlots(Transform root, string name, float z)
        {
            var row = Point(root, name, Vector3.zero);
            var markerMaterial = WorldArt.Plain("ground_marker", "PatatesJoe/GroundMarker");
            return Enumerable.Range(0, Slots).Select(i =>
            {
                var slot = Point(row, "Slot " + i, new Vector3(SlotX(i), 0.14f, z));
                slot.localScale = Vector3.one * UnitScale;
                WorldModel("slot_stone", slot, Vector3.zero);
                var marker = PlaceholderArt.Shape(slot, PrimitiveType.Quad, new Vector3(0, -0.06f, 0), Vector3.one * 2.16f, markerMaterial, new Vector3(90, 0, 0));
                marker.name = "Marker";
                var renderer = marker.GetComponent<Renderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.enabled = false;

                var component = slot.gameObject.AddComponent<ArenaSlot>();
                AssetWriter.Set(component, ("marker", renderer));
                return component;
            }).ToArray();
        }

        static float SlotX(int i) => (i - (Slots - 1) / 2f) * SlotSpacing;

        static ParticleSystem BurstPrefab() => Particles("Burst", particles =>
        {
            var main = particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.17f);
            main.gravityModifier = 0.6f;
            var emission = particles.emission;
            emission.enabled = false; // Emitted from code.
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.2f;
        });

        static GameObject FlamesPrefab() => Particles("Flames", particles =>
        {
            particles.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            var main = particles.main;
            main.startLifetime = 0.6f;
            main.startSpeed = 1.6f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.24f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1, 0.75f, 0.15f), new Color(1, 0.3f, 0.05f));
            var emission = particles.emission;
            emission.rateOverTime = 26;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.45f;
        }).gameObject;

        static ParticleSystem Particles(string name, System.Action<ParticleSystem> configure) =>
            AssetWriter.GetOrCreatePrefab($"Assets/Prefabs/Effects/{name}.prefab", () =>
            {
                var particles = new GameObject(name).AddComponent<ParticleSystem>();
                configure(particles);
                var size = particles.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0));
                var renderer = particles.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
                renderer.sharedMaterial = PlaceholderArt.VertexColor;
                return particles.gameObject;
            }).GetComponent<ParticleSystem>();

        // ---- 3D cards on the table ----

        static TableCard TableCardPrefab(CardView cardPrefab) => AssetWriter.GetOrCreatePrefab("Assets/Prefabs/Cards/TableCard.prefab", () =>
        {
            var root = new GameObject("TableCard").transform;
            var body = Point(root, "Body", Vector3.zero);
            WorldModel("card", body, Vector3.zero).name = "Mesh";
            var rim = WorldModel("card_rim", body, new Vector3(0, -0.014f, 0));
            rim.name = "Rim";
            var rimRenderer = rim.GetComponentInChildren<Renderer>();
            rimRenderer.shadowCastingMode = ShadowCastingMode.Off;
            rimRenderer.enabled = false;

            // The printed side: the same card the hand shows, on a canvas just above the paper.
            var print = Rect(body, "Print", Center, Vector2.zero, CardSize);
            var canvas = print.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            print.gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3;
            print.localScale = Vector3.one * CardUnit;
            print.localPosition = new Vector3(0, 0.021f, 0);
            print.localRotation = Quaternion.Euler(90, 0, 0);
            var view = (CardView)PrefabUtility.InstantiatePrefab(cardPrefab, print);
            Stretch(view.Rect);

            AssetWriter.Set(root.gameObject.AddComponent<TableCard>(), ("view", view), ("body", body), ("rim", rimRenderer));
            return root.gameObject;
        }).GetComponent<TableCard>();

        static BoardRowView BuildRow(Transform table, string name, TableCard cardPrefab, float z, float scale)
        {
            var row = Point(table, name, Vector3.zero);
            var slots = new Transform[Slots];
            var cards = new TableCard[Slots];
            var marks = new Renderer[Slots];
            for (int i = 0; i < Slots; i++)
            {
                var rest = Point(row, "Slot " + i, new Vector3(SlotX(i), TableTop, z));
                rest.localScale = Vector3.one * scale;
                WorldModel("card_rest", rest, Vector3.zero);
                slots[i] = Point(rest, "Card Place", new Vector3(0, RestHeight, 0));
                slots[i].localRotation = Quaternion.Euler(-RestTilt, 0, 0);

                var mark = WorldModel("card_rim", slots[i], new Vector3(0, -0.02f, 0));
                mark.name = "Empty Mark";
                marks[i] = mark.GetComponentInChildren<Renderer>();
                marks[i].shadowCastingMode = ShadowCastingMode.Off;
                marks[i].enabled = false;

                cards[i] = (TableCard)PrefabUtility.InstantiatePrefab(cardPrefab, slots[i]);
                cards[i].gameObject.SetActive(false);
            }
            var view = row.gameObject.AddComponent<BoardRowView>();
            AssetWriter.Set(view, ("slots", slots), ("cards", cards), ("emptyMarks", marks));
            return view;
        }

        /// <summary>A card with its back up. It has no printed side at all, so there is nothing to peek at.</summary>
        static GameObject CardBack(Transform parent, Vector3 position, Quaternion rotation)
        {
            var holder = Point(parent, "Card Back", position);
            holder.localRotation = rotation;
            WorldModel("card", holder, Vector3.zero).transform.localRotation = Quaternion.Euler(0, 0, 180) * Turned;
            return holder.gameObject;
        }

        static CardPileView BuildDrawQueue(Transform table)
        {
            var root = Point(table, "Draw Queue", new Vector3(-10.9f, TableTop, -2.4f));
            root.localScale = Vector3.one * PlayerCardScale;
            WorldModel("deck_tray", root, Vector3.zero);
            var random = new System.Random(3);
            float Jitter(float range) => (float)(random.NextDouble() * 2 - 1) * range;
            var backs = Enumerable.Range(0, 13).Select(i => CardBack(root,
                new Vector3(Jitter(0.025f), 0.1f + i * 0.045f, Jitter(0.03f)), Quaternion.Euler(0, Jitter(2.5f), 0))).ToArray();
            var pile = root.gameObject.AddComponent<CardPileView>();
            AssetWriter.Set(pile, ("backs", backs));
            return pile;
        }

        /// <summary>The opponent holds its cards up: only the backs face the player.</summary>
        static CardPileView BuildOpponentHand(Transform table)
        {
            const int count = 4;
            var root = Point(table, "Opponent Hand", new Vector3(0, 1.1f, 13.6f));
            root.localScale = Vector3.one * 1.6f;
            var backs = Enumerable.Range(0, count).Select(i =>
            {
                float offset = i - (count - 1) / 2f;
                return CardBack(root, new Vector3(offset * 1.12f, -offset * offset * 0.06f, i * 0.05f), Quaternion.Euler(-62, 0, 0) * Quaternion.Euler(0, offset * 6, 0));
            }).ToArray();
            var pile = root.gameObject.AddComponent<CardPileView>();
            AssetWriter.Set(pile, ("backs", backs));
            return pile;
        }

        static GraveyardView BuildGraveyard(Transform table, TableCard cardPrefab)
        {
            var root = Point(table, "Graveyard", new Vector3(10.9f, TableTop, -2.4f));
            root.localScale = Vector3.one * PlayerCardScale;
            WorldModel("graveyard", root, Vector3.zero);
            var pile = Point(root, "Pile", new Vector3(0, 0.12f, -0.1f));
            var view = root.gameObject.AddComponent<GraveyardView>();
            AssetWriter.Set(view, ("cardPrefab", cardPrefab), ("pile", pile));
            return view;
        }

        // ---- UI, laid out on a 1920x1080 reference. Everything sits in a corner; the middle belongs to the table. ----

        const float Margin = 36;
        static readonly Color Glass = new Color(0.1f, 0.065f, 0.045f, 0.62f);
        internal static readonly Color Cream = new Color(1, 0.95f, 0.84f);

        static MatchController BuildUi(ArenaView arena, Camera camera)
        {
            EventSystem();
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

            var bannerPanel = Corner(Image(canvas, "Banner", Vector2.one, Vector2.zero, new Vector2(230, 52), PlaceholderArt.Rounded, Glass), Vector2.one);
            var banner = Label(bannerPanel.transform, "Label", Center, Vector2.zero, new Vector2(200, 40), "Sıra sende", 26, Cream);

            var endTurn = BuildEndTurn(canvas);
            var hand = BuildHand(canvas, cardPrefab, controller, drawQueue.transform, overlay);
            var notice = Label(canvas, "Notice", Center, new Vector2(0, 40), new Vector2(900, 60), "", 38, new Color(1, 0.93f, 0.75f));
            notice.gameObject.AddComponent<Outline>().effectColor = Color.black;

            var result = Image(canvas, "Result", Center, Vector2.zero, Vector2.zero, null, new Color(0, 0, 0, 0.6f), raycast: true);
            Stretch(result.rectTransform);
            var resultLabel = Label(result.transform, "Label", Center, new Vector2(0, 60), new Vector2(900, 160), "", 110, Cream);
            var playAgain = Button(result.transform, "Play Again", Center, new Vector2(-170, -80), new Vector2(300, 80), "Tekrar oyna", 34);
            var toMenu = Button(result.transform, "To Menu", Center, new Vector2(170, -80), new Vector2(300, 80), "Ana menü", 34);
            result.gameObject.SetActive(false);

            var hud = canvas.gameObject.AddComponent<MatchHud>();
            AssetWriter.Set(hud,
                ("hand", hand), ("opponentHand", opponentHand), ("drawQueue", drawQueue), ("graveyard", graveyard),
                ("playerRow", playerRow), ("opponentRow", opponentRow),
                ("playerPlaque", playerPlaque), ("opponentPlaque", opponentPlaque),
                ("overlay", overlay), ("banner", banner), ("endTurn", endTurn), ("notice", notice),
                ("resultPanel", result.gameObject), ("resultLabel", resultLabel), ("playAgain", playAgain), ("toMenu", toMenu));
            BuildPauseMenu(canvas);

            var boardInput = input.gameObject.AddComponent<BoardInput>();
            AssetWriter.Set(boardInput, ("controller", controller), ("arena", arena), ("overlay", overlay),
                ("playerRow", playerRow), ("opponentRow", opponentRow), ("opponentPlaque", opponentPlaque));

            var highlighter = controller.gameObject.AddComponent<BoardHighlighter>();
            AssetWriter.Set(highlighter, ("arena", arena), ("hud", hud), ("overlay", overlay));

            AssetWriter.Set(controller,
                ("playerDeck", SampleCardGenerator.LoadDeck("PlayerDeck")),
                ("opponentDeck", SampleCardGenerator.LoadDeck("OpponentDeck")),
                ("arena", arena), ("hud", hud), ("boardInput", boardInput), ("highlighter", highlighter));
            return controller;
        }

        /// <summary>Menu button in the top right corner, and the menu on a canvas of its own above everything.</summary>
        static void BuildPauseMenu(Transform hud)
        {
            var open = Button(hud, "Menu", Vector2.one, Vector2.zero, new Vector2(140, 50), "Menü", 24);
            Corner(open, Vector2.one, 62);
            var navigation = open.navigation;
            navigation.mode = Navigation.Mode.None; // Escape opens it; focus stays with the match.
            open.navigation = navigation;

            var canvas = ScreenCanvas("Pause Menu", order: 10);
            var dim = Image(canvas, "Panel", Center, Vector2.zero, Vector2.zero, null, new Color(0, 0, 0, 0.6f), raycast: true);
            Stretch(dim.rectTransform);
            var paper = Panel(dim.transform, "Window", Center, Vector2.zero, new Vector2(780, 640), new Color(0.2f, 0.13f, 0.09f)).transform;
            Label(paper, "Title", Top, new Vector2(0, -60), new Vector2(600, 70), "Mola", 50, Cream);
            MenuSceneBuilder.BuildVolume(paper, new Vector2(0, 30));
            var resume = Button(paper, "Resume", Bottom, new Vector2(-170, 80), new Vector2(300, 80), "Devam et", 32);
            var leave = Button(paper, "Leave", Bottom, new Vector2(170, 80), new Vector2(300, 80), "Ana menü", 32);
            AssetWriter.Set(canvas.gameObject.AddComponent<PauseMenu>(), ("open", open), ("panel", dim.gameObject),
                ("resume", resume), ("leave", leave), ("behind", hud.gameObject.AddComponent<CanvasGroup>()));
            dim.gameObject.SetActive(false);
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

        internal static CardView CardPrefab() => AssetWriter.GetOrCreatePrefab(Prefabs + "Card.prefab", () =>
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
        }).GetComponent<CardView>();

        static UnitBadge BadgePrefab() => AssetWriter.GetOrCreatePrefab(Prefabs + "UnitBadge.prefab", () =>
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
        }).GetComponent<UnitBadge>();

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

        static NexusPlaque BuildPlaque(Transform canvas, string name, Vector2 corner, string owner)
        {
            var root = Corner(Rect(canvas, name, corner, Vector2.zero, new Vector2(290, 84)), corner);
            var highlight = Image(root, "Highlight", Center, Vector2.zero, Vector2.zero, PlaceholderArt.Rounded, Color.white);
            Stretch(highlight.rectTransform, -7);
            highlight.enabled = false;
            var content = Stretch(Rect(root, "Content", Center, Vector2.zero, Vector2.zero));
            var glass = Image(content, "Glass", Center, Vector2.zero, Vector2.zero, PlaceholderArt.Rounded, new Color(Glass.r, Glass.g, Glass.b, 0.78f));
            Stretch(glass.rectTransform);
            Label(content, "Name", new Vector2(0, 1), new Vector2(75, -28), new Vector2(110, 34), owner, 24, new Color(1, 0.95f, 0.84f, 0.8f), TextAnchor.MiddleLeft);
            Image(content, "Heart", Vector2.one, new Vector2(-126, -29), new Vector2(26, 26), PlaceholderArt.Heart, new Color(1, 0.35f, 0.32f));
            var hp = Label(content, "Hp", Vector2.one, new Vector2(-64, -28), new Vector2(92, 40), "5000", 32, Cream, TextAnchor.MiddleRight);

            var track = Image(content, "Track", Bottom, new Vector2(0, 21), new Vector2(254, 12), null, new Color(0, 0, 0, 0.45f));
            var bar = Image(track.transform, "Bar", Center, Vector2.zero, Vector2.zero, null, new Color(0.86f, 0.24f, 0.2f));
            Stretch(bar.rectTransform);

            var plaque = root.gameObject.AddComponent<NexusPlaque>();
            AssetWriter.Set(plaque, ("hpLabel", hp), ("bar", bar.rectTransform), ("highlight", highlight), ("content", content));
            return plaque;
        }

        static Button BuildEndTurn(Transform canvas)
        {
            var corner = new Vector2(1, 0);
            var fill = Corner(Image(canvas, "End Turn", corner, Vector2.zero, new Vector2(230, 72), PlaceholderArt.Rounded, new Color(0.93f, 0.68f, 0.27f), raycast: true), corner);
            var button = fill.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            Stretch(Label(fill.transform, "Label", Center, Vector2.zero, Vector2.zero, "Turu bitir", 29, Ink).rectTransform, 8);
            return button;
        }

        static HandView BuildHand(Transform canvas, CardView cardPrefab, MatchController controller, Transform drawOrigin, ArenaOverlay overlay)
        {
            var root = Rect(canvas, "Hand", Bottom, Vector2.zero, Vector2.zero);
            var fan = Rect(root, "Fan", Center, new Vector2(0, 106), Vector2.zero);
            fan.localScale = Vector3.one * 1.2f;

            // One switch above the end-turn button: units on the left, spells on the right.
            var corner = new Vector2(1, 0);
            var switchBack = Corner(Image(canvas, "Unit Spell Toggle", corner, Vector2.zero, new Vector2(230, 52), PlaceholderArt.Rounded,
                new Color(Glass.r, Glass.g, Glass.b, 0.78f), raycast: true), corner, 88);
            var toggle = switchBack.gameObject.AddComponent<Button>();
            toggle.targetGraphic = switchBack;
            var knob = Image(switchBack.transform, "Knob", Center, new Vector2(-56, 0), new Vector2(108, 42), PlaceholderArt.Rounded, new Color(0.62f, 0.4f, 0.2f));
            var units = Label(switchBack.transform, "Units", Center, new Vector2(-56, 0), new Vector2(100, 34), "Birim", 23, Cream);
            var spells = Label(switchBack.transform, "Spells", Center, new Vector2(56, 0), new Vector2(100, 34), "Büyü", 23, Cream);

            var hand = root.gameObject.AddComponent<HandView>();
            AssetWriter.Set(hand, ("cardPrefab", cardPrefab), ("controller", controller), ("fan", fan), ("drawOrigin", drawOrigin), ("overlay", overlay),
                ("toggle", toggle), ("toggleKnob", knob.rectTransform), ("unitsLabel", units), ("spellsLabel", spells), ("knobTravel", 56f));
            return hand;
        }

        /// <summary>Values set by hand on the old scene's Match Controller. A rebuild carries them over.</summary>
        sealed class MatchSettings
        {
            static readonly string[] Numbers = { "nexusHp", "seed", "slotPause", "opponentThinkTime" };
            static readonly string[] References = { "playerDeck", "opponentDeck" };

            readonly System.Collections.Generic.List<(string name, object value)> _fields = new System.Collections.Generic.List<(string, object)>();
            readonly System.Collections.Generic.List<(string name, string path)> _decks = new System.Collections.Generic.List<(string, string)>();

            public static MatchSettings ReadFrom(string scenePath)
            {
                var settings = new MatchSettings();
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null) return settings;
                var open = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(scenePath);
                bool opened = !open.isLoaded;
                var scene = opened ? EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive) : open;
                var controller = scene.GetRootGameObjects().Select(o => o.GetComponentInChildren<MatchController>()).FirstOrDefault(c => c != null);
                if (controller != null)
                {
                    var serialized = new SerializedObject(controller);
                    foreach (string name in Numbers)
                    {
                        var property = serialized.FindProperty(name);
                        settings._fields.Add((name, property.propertyType == SerializedPropertyType.Integer ? (object)property.intValue : property.floatValue));
                    }
                    foreach (string name in References)
                    {
                        var deck = serialized.FindProperty(name).objectReferenceValue;
                        // The path, because switching scenes unloads the asset.
                        if (deck != null) settings._decks.Add((name, AssetDatabase.GetAssetPath(deck)));
                    }
                }
                if (opened) EditorSceneManager.CloseScene(scene, true);
                return settings;
            }

            public void ApplyTo(MatchController controller)
            {
                AssetWriter.Set(controller, _fields.ToArray());
                AssetWriter.Set(controller, _decks.Select(d => (d.name, (object)BlenderImport.Load<DeckData>(d.path))).ToArray());
            }
        }
    }
}
