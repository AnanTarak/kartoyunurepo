using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Arena;
using PatatesJoe.Audio;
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
    // The scene with the map. The map lies like a diorama on a dark table of the tavern: X to the right, the way along Z.
    static partial class CampaignBuilder
    {
        public const string ScenePath = "Assets/Scenes/Campaign.unity";
        const string Art = "Assets/Art/UI/Campaign/";
        const int IgnoreRaycast = 2;
        /// <summary>Half the width of the map, and the height of the table it lies on.</summary>
        const float HalfWidth = 13, TableTop = -1.2f;

        internal static void BuildIfMissing()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) Build();
            else Update();
        }

        /// <summary>Candle light and the signs of the bosses for a scene from before them. Running it again changes nothing.</summary>
        [MenuItem("Mashed!/25. Macera Haritasına Mum Işığı ve Boss Ekle", priority = 25)]
        internal static void Update()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AddBossTo(AssetDatabase.GetAssetPath(StopPrefab()));
            SceneEdit.InScene(ScenePath, scene => LightTheMap(scene) | AddBossTo(SceneEdit.Find<ChapterPanel>(scene)));
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Mashed!/16. Macera Sahnesini Baştan Kur", priority = 16)]
        static void Rebuild()
        {
            if (!Application.isBatchMode)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
                    !EditorUtility.DisplayDialog("Macera sahnesi zaten var",
                        ScenePath + " baştan kurulacak. Sahnede elle yaptığın değişiklikler silinir.", "Baştan kur", "Vazgeç"))
                    return;
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            }
            Build();
            ProjectSetup.Apply();
        }

        static void Build()
        {
            var before = EditorSceneManager.GetSceneManagerSetup();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Campaign").transform;
            var map = PlaceMap(root);
            var view = BuildCamera(root);
            BuildTable(root);
            var way = Point(root, "Way", Vector3.zero).gameObject.AddComponent<DashedWay>();
            var renderer = way.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = AssetWriter.GetOrCreate(Art + "way.mat", () => new Material(Shader.Find("PatatesJoe/SpellParticle")));
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            foreach (var part in root.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = IgnoreRaycast;
            BuildUi(map, view, way, BuildPawn(root));
            ProjectSetup.AddMusic(MusicTrack.Menu);
            AddBossTo(AssetDatabase.GetAssetPath(StopPrefab()));
            AddBossTo(SceneEdit.Find<ChapterPanel>(scene));
            LightTheMap(scene);
            AssetWriter.EnsureFolder(ScenePath);
            EditorSceneManager.SaveScene(scene, ScenePath);
            if (before.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(before);
            Debug.Log($"Mashed!: {ScenePath} hazır.");
        }

        // ---- 3D ----

        static CampaignCamera BuildCamera(Transform root)
        {
            var camera = new GameObject("Campaign Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
            camera.transform.SetParent(root, false);
            camera.transform.SetPositionAndRotation(new Vector3(0, 25, -12), Quaternion.Euler(53, 0, 0));
            camera.nearClipPlane = 1;
            camera.farClipPlane = 160;
            camera.clearFlags = CameraClearFlags.SolidColor;
            // Its light is in CampaignBuilder.Light.cs.
            return camera.gameObject.AddComponent<CampaignCamera>();
        }

        /// <summary>Boards beside and below the map, never under it, with what the guests left lying there.</summary>
        static void BuildTable(Transform root)
        {
            var table = Point(root, "Table", Vector3.up * TableTop);
            var wood = AssetWriter.GetOrCreate(Art + "table.mat", () =>
            {
                var material = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                {
                    mainTexture = BlenderImport.Load<Texture2D>(WorldArt.Art + "Textures/wood.png"),
                    mainTextureScale = new Vector2(3, 24),
                    color = new Color(0.3f, 0.19f, 0.14f)
                };
                material.SetFloat("_Smoothness", 0.15f);
                return material;
            });
            const float width = 36, south = -40, north = 240;
            foreach (int side in new[] { -1, 1 })
                PlaceholderArt.Shape(table, PrimitiveType.Cube, new Vector3(side * (HalfWidth + width / 2), -0.5f, (south + north) / 2), new Vector3(width, 1, north - south), wood);
            PlaceholderArt.Shape(table, PrimitiveType.Cube, new Vector3(0, -0.5f, (south - 4) / 2), new Vector3(HalfWidth * 2, 1, -4 - south), wood);

            var props = Point(table, "Props", Vector3.zero);
            for (int i = 0; i < 12; i++)
            {
                int side = i % 2 == 0 ? 1 : -1;
                var at = new Vector3(side * (HalfWidth + 3.6f + i % 3 * 0.7f), 0, 10 + i * 16);
                GameObject prop;
                if (i % 3 == 0) prop = PotArt.Piece("pot_candles", props, at);
                else if (i % 3 == 1) prop = (GameObject)PrefabUtility.InstantiatePrefab(BlenderImport.Load<GameObject>("Assets/Prefabs/Pub/Pint.prefab"), props);
                else prop = WorldModel("card", props, at);
                prop.transform.localPosition = at + Vector3.up * (i % 3 == 2 ? 0.05f : 0);
                prop.transform.localScale *= i % 3 == 0 ? 1 : i % 3 == 1 ? 2.2f : 1.4f;
                prop.transform.localRotation = Quaternion.Euler(0, i * 47, 0) * prop.transform.localRotation;
            }
        }

        static Transform BuildPawn(Transform root)
        {
            var pawn = Point(root, "Pawn", Vector3.zero);
            var joe = (GameObject)PrefabUtility.InstantiatePrefab(BlenderImport.Load<GameObject>("Assets/Prefabs/Potatoes/patates_joe.prefab"), pawn);
            joe.transform.localRotation = Turned; // It looks at the player.
            joe.transform.localScale *= 1.7f;
            joe.AddComponent<MenuPotato>();
            foreach (var part in pawn.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = IgnoreRaycast;
            return pawn;
        }

        // ---- The map ----

        static CampaignMap PlaceMap(Transform root)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CampaignArt.Prefab);
            return prefab != null ? ((GameObject)PrefabUtility.InstantiatePrefab(prefab, root)).GetComponent<CampaignMap>() : StandIn(root);
        }

        /// <summary>Flat ground with the stops where they belong, for a project without the modelled map.</summary>
        static CampaignMap StandIn(Transform root)
        {
            const int count = 20;
            var map = Point(root, "Campaign Map (stand-in)", Vector3.zero).gameObject.AddComponent<CampaignMap>();
            var ground = new[] { (-4f, 55f, new Color(0.3f, 0.42f, 0.2f)), (55, 96, new Color(0.24f, 0.45f, 0.5f)), (96, 141, new Color(0.55f, 0.55f, 0.28f)), (141, 183, new Color(0.55f, 0.53f, 0.5f)), (183, 215, new Color(0.86f, 0.87f, 0.9f)) };
            foreach (var (from, to, color) in ground)
                PlaceholderArt.Shape(map.transform, PrimitiveType.Cube, new Vector3(0, -1, (from + to) / 2), new Vector3(HalfWidth * 2, 2, to - from), PlaceholderArt.Solid(color));

            var stops = new Transform[count];
            for (int i = 0; i < count; i++) stops[i] = Point(map.transform, "Stop " + (i + 1), new Vector3(7 * Mathf.Sin(i * 0.9f), 0, 6 + 9 * i));
            var paths = new List<Transform>();
            for (int i = 0; i + 1 < count; i++)
            {
                var path = Point(map.transform, "Path " + (i + 1), Vector3.zero);
                for (int p = 1; p < 10; p++) Point(path, "Point", new Vector3(7 * Mathf.Sin((i + p / 10f) * 0.9f), 0, 6 + 9 * (i + p / 10f)));
                paths.Add(path);
            }
            AssetWriter.Set(map, ("stops", stops), ("paths", paths.ToArray()));
            return map;
        }

        // ---- UI ----

        static void BuildUi(CampaignMap map, CampaignCamera view, DashedWay way, Transform pawn)
        {
            EventSystem();
            var canvas = ScreenCanvas("Campaign UI");
            var content = Stretch(Rect(canvas, "Content", Center, Vector2.zero, Vector2.zero));
            var group = content.gameObject.AddComponent<CanvasGroup>();

            var handle = Image(content, "Map Handle", Center, Vector2.zero, Vector2.zero, null, Color.clear, raycast: true);
            Stretch(handle.rectTransform);
            var drag = handle.gameObject.AddComponent<MapDrag>();
            AssetWriter.Set(drag, ("view", view));
            var more = Display(handle.transform, "More To Come", Center, Vector2.zero, new Vector2(620, 80), "Devamı gelecek...", 50, Cream);
            var ink = more.gameObject.AddComponent<Outline>();
            ink.effectColor = Coal;
            ink.effectDistance = new Vector2(3, -3);

            Vector2 left = new Vector2(0, 1), right = Vector2.one;
            var back = Button(content, "Back", left, new Vector2(152, -58), new Vector2(240, 64), "Ana menü", 28);
            var deck = Button(content, "Deck", left, new Vector2(152, -134), new Vector2(240, 64), "Desten", 28);
            var level = Level(content, right, new Vector2(-172, -78));
            var medals = ShopBuilder.Counter(content, "Medals", right, new Vector2(-172, -162), new Vector2(290, 52), 30);
            var pots = Pots(content, left, new Vector2(152, -216), new Vector2(240, 76));

            var controller = canvas.gameObject.AddComponent<CampaignController>();
            AssetWriter.Set(controller,
                ("progression", ProgressionAssets.Rules()), ("map", map), ("view", view), ("way", way), ("pawn", pawn), ("handle", drag),
                ("stopPrefab", StopPrefab()), ("content", group), ("panel", BuildPanel(canvas)), ("back", back), ("deck", deck), ("pots", pots),
                ("medals", medals), ("level", level), ("moreLabel", more.rectTransform));
        }

        static ChapterPanel BuildPanel(Transform canvas)
        {
            var screen = MenuSceneBuilder.Dim(canvas, "Chapter", 0.5f);
            var window = Panel(screen, "Window", Center, Vector2.zero, new Vector2(940, 760)).transform;
            var heading = Label(window, "Heading", Top, new Vector2(0, -44), new Vector2(800, 40), "", 28, Cream);
            var title = Display(window, "Title", Top, new Vector2(0, -100), new Vector2(860, 76), "", 54, Amber);
            var won = Label(window, "Won", Vector2.one, new Vector2(-96, -44), new Vector2(160, 40), "✓ Kazanıldı", 24, new Color(0.62f, 0.95f, 0.5f)).gameObject;

            var (playerLevel, playerHp) = Side("Player", "Sen", -218);
            var (rivalLevel, rivalHp) = Side("Rival", "Rakip", 218);
            Display(window, "Versus", Top, new Vector2(0, -230), new Vector2(80, 60), "vs", 40, Ember);

            Label(window, "Strength", Top, new Vector2(-190, -352), new Vector2(200, 40), "Rakibin gücü", 27, Cream, TextAnchor.MiddleRight);
            var pips = Enumerable.Range(0, 5).Select(i =>
            {
                var edge = Image(window, "Pip " + (i + 1), Top, new Vector2(-54 + i * 52, -352), new Vector2(44, 36), UiArt.Plate, Coal);
                var fill = Image(edge.transform, "Fill", Center, Vector2.zero, Vector2.zero, UiArt.Plate, Ember);
                Stretch(fill.rectTransform, 4);
                return fill;
            }).ToArray();
            var hint = Label(window, "Hint", Top, new Vector2(0, -444), new Vector2(820, 120), "", 28, Cream);

            var reward = Image(window, "Reward", Bottom, new Vector2(0, 176), new Vector2(820, 76), UiArt.Plate, Coal);
            Label(reward.transform, "Text", new Vector2(0, 0.5f), new Vector2(164, 0), new Vector2(280, 50), "Kazanırsan", 28, Cream);
            Image(reward.transform, "Medal", new Vector2(0, 0.5f), new Vector2(378, 0), new Vector2(56, 56), UiArt.Medal, Color.white);
            var medals = Display(reward.transform, "Medals", new Vector2(0, 0.5f), new Vector2(474, 0), new Vector2(120, 56), "", 38, Amber, TextAnchor.MiddleLeft);
            var xp = Display(reward.transform, "XP", new Vector2(0, 0.5f), new Vector2(660, 0), new Vector2(230, 56), "", 38, Amber);

            var fight = Button(window, "Fight", Bottom, new Vector2(-170, 74), new Vector2(400, 96), "Savaş!", 50, ButtonStyle.Primary);
            var back = Button(window, "Back", Bottom, new Vector2(230, 74), new Vector2(300, 80), "Geri", 34);

            var panel = screen.gameObject.AddComponent<ChapterPanel>();
            AssetWriter.Set(panel, ("heading", heading), ("title", title), ("wonMark", won), ("playerLevel", playerLevel), ("playerHp", playerHp),
                ("rivalLevel", rivalLevel), ("rivalHp", rivalHp), ("pips", pips), ("hint", hint), ("medals", medals), ("xp", xp), ("fight", fight), ("back", back));
            screen.gameObject.SetActive(false);
            return panel;

            (Text, Text) Side(string name, string who, float x)
            {
                var plate = Image(window, name, Top, new Vector2(x, -230), new Vector2(330, 150), UiArt.Plate, Coal);
                Display(plate.transform, "Who", Top, new Vector2(0, -28), new Vector2(300, 40), who, 30, Amber);
                Image(plate.transform, "Heart", Center, new Vector2(-72, -8), new Vector2(46, 46), PlaceholderArt.Heart, new Color(0.93f, 0.25f, 0.2f));
                var hp = Display(plate.transform, "Player HP", Center, new Vector2(38, -8), new Vector2(160, 56), "", 44, Cream, TextAnchor.MiddleLeft);
                var level = Label(plate.transform, "Level", Bottom, new Vector2(0, 26), new Vector2(300, 34), "", 24, Cream);
                return (level, hp);
            }
        }

        /// <summary>A coin with a wavy edge, like a sliced potato.</summary>
        static Sprite Coin => Disc("coin", 0.93f, 0.035f);
        static Sprite Round => Disc("disc", 0.97f, 0);

        static Sprite Disc(string name, float radius, float wave)
        {
            const int size = 256;
            string path = $"{Art}{name}.png";
            AssetWriter.GetOrCreatePng(path, () => PlaceholderArt.Draw(size, (x, y) =>
            {
                float u = (x + 0.5f) / size * 2 - 1, v = (y + 0.5f) / size * 2 - 1;
                float edge = radius + wave * Mathf.Cos(Mathf.Atan2(v, u) * 14);
                return new Color(1, 1, 1, Mathf.Clamp01(0.5f - (Mathf.Sqrt(u * u + v * v) - edge) * size / 2));
            }), importer =>
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
            });
            return BlenderImport.Load<Sprite>(path);
        }

        static CampaignStop StopPrefab() => AssetWriter.GetOrCreatePrefab("Assets/Prefabs/UI/CampaignStop.prefab", () =>
        {
            var root = Image(null, "CampaignStop", Center, Vector2.zero, new Vector2(112, 112), null, Color.clear, raycast: true);
            var pulse = Image(root.transform, "Pulse", Center, Vector2.zero, new Vector2(112, 112), Round, Amber);
            var body = Rect(root.transform, "Body", Center, Vector2.zero, new Vector2(112, 112));
            var focus = Image(body, "Focus", Center, Vector2.zero, new Vector2(128, 128), Coin, UiFactory.Focus);
            Image(body, "Edge", Center, Vector2.zero, new Vector2(112, 112), Coin, Coal);
            var rim = Image(body, "Rim", Center, Vector2.zero, new Vector2(100, 100), Coin, Ember);
            var face = Image(body, "Face", Center, Vector2.zero, new Vector2(76, 76), Round, Plum);
            var number = Display(body, "Number", Center, new Vector2(0, 1), new Vector2(66, 56), "", 44, Cream);
            var won = Badge("Won", new Color(0.2f, 0.5f, 0.16f));
            Label(won, "Label", Center, Vector2.zero, new Vector2(34, 34), "✓", 27, Color.white);
            var padlock = Badge("Padlock", new Color(0.3f, 0.27f, 0.3f));
            Image(padlock, "Icon", Center, Vector2.zero, new Vector2(24, 24), UiArt.Lock, Cream);

            var stop = root.gameObject.AddComponent<CampaignStop>();
            stop.transition = Selectable.Transition.None;
            stop.targetGraphic = root;
            AssetWriter.Set(stop, ("body", body), ("rim", rim), ("face", face), ("number", number), ("wonMark", won.parent.gameObject),
                ("padlock", padlock.parent.gameObject), ("pulse", pulse), ("focusFrame", focus.gameObject));
            var serialized = new SerializedObject(stop);
            SetLook(0, new Color(0.42f, 0.39f, 0.42f), new Color(0.25f, 0.22f, 0.25f), new Color(0.72f, 0.68f, 0.68f));
            SetLook(1, Amber, Ember, Coal);
            SetLook(2, Rust, Plum, Amber);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            focus.gameObject.SetActive(false);
            return root.gameObject;

            Transform Badge(string name, Color color)
            {
                var edge = Image(body, name, new Vector2(1, 0), new Vector2(-16, 18), new Vector2(44, 44), Round, Coal);
                return Image(edge.transform, "Fill", Center, Vector2.zero, new Vector2(36, 36), Round, color).transform;
            }

            void SetLook(int state, Color rimColor, Color faceColor, Color numberColor)
            {
                var look = serialized.FindProperty("looks").GetArrayElementAtIndex(state);
                look.FindPropertyRelative("rim").colorValue = rimColor;
                look.FindPropertyRelative("face").colorValue = faceColor;
                look.FindPropertyRelative("number").colorValue = numberColor;
            }
        }).GetComponent<CampaignStop>();
    }
}
