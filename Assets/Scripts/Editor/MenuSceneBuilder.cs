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
    /// <summary>Builds the main menu scene: potatoes on the pub table, title, deck builder and settings.</summary>
    public static class MenuSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/MainMenu.unity";
        const string Prefabs = "Assets/Prefabs/UI/";
        static readonly Color Dark = new Color(0.13f, 0.085f, 0.06f, 0.94f);

        [MenuItem("Mashed!/6. Ana Menü Sahnesini Kur", priority = 6)]
        public static void Build()
        {
            if (!Application.isBatchMode)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
                    !EditorUtility.DisplayDialog("Ana menü sahnesi zaten var",
                        ScenePath + " baştan kurulacak. Sahnede elle yaptığın değişiklikler silinir.", "Baştan kur", "Vazgeç"))
                    return;
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            }

            SampleCardGenerator.Generate();
            WorldArt.Connect();
            PubArt.Connect();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildStage();
            BuildUi();
            ProjectSetup.AddMusic(MusicTrack.Menu);
            AssetWriter.EnsureFolder(ScenePath);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"Mashed!: {ScenePath} hazır.");
        }

        // ---- 3D ----

        static void BuildStage()
        {
            var camera = new GameObject("Menu Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
            camera.transform.SetPositionAndRotation(new Vector3(-1, 5.6f, -21), Quaternion.Euler(6, 0, 0));
            camera.fieldOfView = 42;
            camera.farClipPlane = 200;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.09f, 0.055f, 0.04f);

            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1, 0.9f, 0.76f);
            light.intensity = 1.35f;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(48, -30, 0);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.46f, 0.42f, 0.38f);

            PubArt.Place(withService: false);
            var stage = Point(null, "Table", Vector3.zero);
            WorldModel("tavern_table", stage, Vector3.zero);
            WorldModel("table_props", stage, new Vector3(0, -0.35f, 0));

            foreach (var (id, x, z, scale, turn) in new[]
            {
                ("patates_joe", 4.4f, -4.5f, 2.5f, -10f), ("viking", 1.2f, -1.5f, 2.4f, 4f), ("buyucu", 8.2f, -2, 2.4f, -20f),
                ("sevimli", 2.3f, -7.4f, 1.6f, 2f), ("kovboy", 6.7f, -7, 1.6f, -18f)
            })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Potatoes/{id}.prefab");
                if (prefab == null) continue;
                var potato = (GameObject)PrefabUtility.InstantiatePrefab(prefab, stage);
                potato.transform.localPosition = new Vector3(x, -0.35f, z);
                potato.transform.localRotation = Quaternion.Euler(0, 180 - turn, 0) * potato.transform.localRotation;
                potato.transform.localScale *= scale;
                AssetWriter.Set(potato.AddComponent<MenuPotato>(), ("phase", x * 1.7f), ("hopEvery", 5 + scale));
            }
        }

        // ---- UI ----

        static Sprite Logo
        {
            get
            {
                const string path = "Assets/Art/UI/logo.png";
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = true;
                    importer.SaveAndReimport();
                }
                return BlenderImport.Load<Sprite>(path);
            }
        }

        static void BuildUi()
        {
            EventSystem();
            var canvas = ScreenCanvas("Menu UI");

            var start = Stretch(Rect(canvas, "Start Screen", Center, Vector2.zero, Vector2.zero));
            var logo = Image(start, "Logo", new Vector2(0, 1), new Vector2(500, -215), new Vector2(880, 300), Logo, Color.white);
            logo.preserveAspect = true;
            var left = new Vector2(0, 0.5f);
            var play = Button(start, "Play", left, new Vector2(480, 70), new Vector2(430, 104), "Oyna", 48);
            var build = Button(start, "Build Deck", left, new Vector2(480, -55), new Vector2(430, 84), "Deste Oluştur", 36);
            var settings = Button(start, "Settings", left, new Vector2(480, -157), new Vector2(430, 84), "Ses Ayarları", 36);
            var quit = Button(start, "Quit", left, new Vector2(480, -259), new Vector2(430, 84), "Çıkış", 36);
            var statusBack = Image(start, "Deck Status", new Vector2(0, 0), new Vector2(480, 110), new Vector2(560, 84), PlaceholderArt.Rounded, new Color(0.1f, 0.065f, 0.045f, 0.78f));
            var status = Label(statusBack.transform, "Label", Center, Vector2.zero, new Vector2(530, 74), "", 27, Cream);

            var settingsScreen = Dim(canvas, "Settings Screen", 0.55f);
            var window = Panel(settingsScreen, "Window", Center, Vector2.zero, new Vector2(780, 600), Dark).transform;
            Label(window, "Title", Top, new Vector2(0, -60), new Vector2(600, 70), "Ses Ayarları", 46, Cream);
            BuildVolume(window, new Vector2(0, 20));
            var close = Button(window, "Close", Bottom, new Vector2(0, 75), new Vector2(300, 80), "Geri", 32);

            var builder = BuildDeckBuilder(canvas);
            settingsScreen.gameObject.SetActive(false);
            builder.gameObject.SetActive(false);

            AssetWriter.Set(canvas.gameObject.AddComponent<MainMenu>(),
                ("collection", CardCollectionUpdater.Refresh()), ("defaultDeck", SampleCardGenerator.LoadDeck("PlayerDeck")),
                ("startScreen", start.gameObject), ("deckBuilder", builder), ("settingsScreen", settingsScreen.gameObject),
                ("play", play), ("buildDeck", build), ("settings", settings), ("quit", quit), ("deckStatus", status), ("closeSettings", close));
        }

        static Transform Dim(Transform canvas, string name, float alpha)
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

            var left = Panel(content, "Collection", new Vector2(0, 0.5f), new Vector2(620, 0), new Vector2(1240, 1010), Dark).transform;
            Label(left, "Title", new Vector2(0, 1), new Vector2(230, -52), new Vector2(400, 64), "Koleksiyon", 42, Cream, TextAnchor.MiddleLeft);
            var units = Button(left, "Units Tab", Vector2.one, new Vector2(-370, -52), new Vector2(220, 62), "Birimler", 29);
            var spells = Button(left, "Spells Tab", Vector2.one, new Vector2(-138, -52), new Vector2(220, 62), "Büyüler", 29);
            var scroll = Scroll(left, "Cards", Bottom, new Vector2(0, 458), new Vector2(1200, 880));
            var unitGrid = Grid(scroll, "Units");
            var spellGrid = Grid(scroll, "Spells");

            var right = Panel(content, "Deck", new Vector2(1, 0.5f), new Vector2(-290, 0), new Vector2(580, 1010), Dark).transform;
            Label(right, "Title", new Vector2(0, 1), new Vector2(200, -52), new Vector2(340, 64), "Desten", 42, Cream, TextAnchor.MiddleLeft);
            var unitCount = Label(right, "Unit Count", Top, new Vector2(0, -112), new Vector2(520, 44), "", 31, Cream, TextAnchor.MiddleLeft);
            var spellCount = Label(right, "Spell Count", Top, new Vector2(0, -156), new Vector2(520, 44), "", 31, Cream, TextAnchor.MiddleLeft);
            var message = Label(right, "Message", Top, new Vector2(0, -202), new Vector2(520, 44), "", 26, Cream, TextAnchor.MiddleLeft);
            var list = Scroll(right, "Rows", Top, new Vector2(0, -510), new Vector2(540, 560));
            var rows = ScrollContent(list, "Content");
            var column = rows.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(8, 8, 8, 8);
            column.spacing = 5;
            column.childControlHeight = column.childForceExpandHeight = false;
            var save = Button(right, "Save", Bottom, new Vector2(-135, 135), new Vector2(256, 80), "Kaydet", 34);
            var back = Button(right, "Back", Bottom, new Vector2(135, 135), new Vector2(256, 80), "Geri", 34);
            var clear = Button(right, "Clear", Bottom, new Vector2(-135, 50), new Vector2(256, 62), "Temizle", 26);
            var useDefault = Button(right, "Default", Bottom, new Vector2(135, 50), new Vector2(256, 62), "Hazır deste", 26);

            var confirm = Dim(screen, "Confirm", 0.6f);
            var question = Panel(confirm, "Window", Center, Vector2.zero, new Vector2(720, 320), Dark).transform;
            Label(question, "Text", Top, new Vector2(0, -100), new Vector2(640, 110), "Değişiklikler kaydedilmedi.\nYine de çıkılsın mı?", 32, Cream);
            var stay = Button(question, "Stay", Bottom, new Vector2(-160, 80), new Vector2(290, 80), "Düzenle", 30);
            var leave = Button(question, "Leave", Bottom, new Vector2(160, 80), new Vector2(290, 80), "Kaydetmeden çık", 30);
            confirm.gameObject.SetActive(false);

            var view = screen.gameObject.AddComponent<DeckBuilderView>();
            AssetWriter.Set(view,
                ("cardPrefab", DeckCardPrefab()), ("unitGrid", unitGrid), ("spellGrid", spellGrid), ("collectionScroll", scroll),
                ("unitsTab", units), ("spellsTab", spells), ("rowPrefab", RowPrefab()), ("rows", rows),
                ("unitCount", unitCount), ("spellCount", spellCount), ("message", message),
                ("save", save), ("clear", clear), ("useDefault", useDefault), ("back", back),
                ("content", content.gameObject.AddComponent<CanvasGroup>()),
                ("confirmPanel", confirm.gameObject), ("confirmLeave", leave), ("confirmStay", stay));
            return view;
        }

        static RectTransform Grid(ScrollRect scroll, string name)
        {
            var content = ScrollContent(scroll, name);
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(174, 243);
            grid.spacing = new Vector2(18, 20);
            grid.padding = new RectOffset(20, 20, 20, 20);
            grid.childAlignment = TextAnchor.UpperCenter;
            return content;
        }

        static DeckCard DeckCardPrefab() => AssetWriter.GetOrCreatePrefab(Prefabs + "DeckCard.prefab", () =>
        {
            // The frame takes the pointer and shows the focus.
            var root = Image(null, "DeckCard", Center, Vector2.zero, new Vector2(174, 243), PlaceholderArt.Rounded, new Color(1, 0.86f, 0.45f), raycast: true);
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
            view.transform.localScale = Vector3.one * 1.08f;

            // On the corner of the drawing, where it covers no text.
            var mark = Image(root.transform, "In Deck", Vector2.one, new Vector2(-30, -124), new Vector2(38, 38), PlaceholderArt.Circle, new Color(0.2f, 0.5f, 0.16f));
            Label(mark.transform, "Label", Center, Vector2.zero, new Vector2(32, 32), "✓", 25, Color.white);
            mark.gameObject.SetActive(false);
            AssetWriter.Set(root.gameObject.AddComponent<DeckCard>(), ("view", view), ("button", button), ("inDeckMark", mark.gameObject));
            return root.gameObject;
        }).GetComponent<DeckCard>();

        static Button RowPrefab() => AssetWriter.GetOrCreatePrefab(Prefabs + "DeckRow.prefab", () =>
        {
            var button = Button(null, "DeckRow", Center, Vector2.zero, new Vector2(510, 42), "Kart", 24);
            button.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
            var cross = Label(button.transform, "Remove", new Vector2(1, 0.5f), new Vector2(-24, 0), new Vector2(30, 34), "×", 26, Blood);
            cross.transform.SetAsLastSibling();
            return button.gameObject;
        }).GetComponent<Button>();
    }
}
