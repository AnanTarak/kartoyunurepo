using PatatesJoe.Arena;
using PatatesJoe.Audio;
using PatatesJoe.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using static PatatesJoe.EditorTools.SceneEdit;
using static PatatesJoe.EditorTools.UiFactory;

namespace PatatesJoe.EditorTools
{
    // The hub: a corner of the room with the hearth, Joe and the pots, and the ways out of it.
    static partial class SlotHubBuilder
    {
        static void BuildHub()
        {
            BuildHome();
            BuildHubUi();
            ProjectSetup.AddMusic(MusicTrack.Menu);
        }

        /// <summary>What stands on the floor and on the table, in the units of the pub: its table is 5.4 high.</summary>
        static readonly (string model, float x, float y, float z, float size, float turn)[] Things =
        {
            ("pot", -4.6f, 0, 19.6f, 2.3f, 20), ("pot", -7.2f, 0, 17.9f, 2, -35), ("pot", -5, 0, 16.4f, 1.7f, 70),
            ("pot_candles", 3.1f, 5.4f, 18.6f, 1, 0), ("pot", -1.1f, 5.4f, 18.3f, 1.25f, 10)
        };

        /// <summary>
        /// The room of the pub on its day off: no guests, the hearth burns, and Joe waits on the table between his pots. The
        /// right third of the picture belongs to the buttons.
        /// </summary>
        internal static void BuildHome()
        {
            var camera = new GameObject("Hub Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
            camera.transform.SetPositionAndRotation(new Vector3(3, 14, -8), Quaternion.Euler(16, 0, 0));
            camera.fieldOfView = 40;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.03f, 0.04f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.3f, 0.25f, 0.27f);

            var room = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Pub/PubRoom.prefab"));
            room.transform.localPosition = Vector3.zero;
            room.transform.localScale = Vector3.one;
            foreach (var part in room.GetComponentsInChildren<Transform>())
                if (part.name == "Guests") part.gameObject.SetActive(false);

            var things = MatchSceneBuilder.Point(null, "Home", Vector3.zero);
            foreach (var (model, x, y, z, size, turn) in Things)
            {
                var thing = PotArt.Piece(model, MatchSceneBuilder.Point(things, model, new Vector3(x, y, z)), Vector3.zero).transform.parent;
                thing.localScale = Vector3.one * size;
                thing.localRotation = Quaternion.Euler(0, turn, 0);
                foreach (var part in thing.GetComponentsInChildren<Transform>())
                    if (part.name.StartsWith("crack_") || part.name.StartsWith("shard_")) part.gameObject.SetActive(false); // Still whole.
            }
            var joe = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Potatoes/patates_joe.prefab"), things);
            joe.name = "Joe";
            joe.transform.localPosition = new Vector3(1, 5.4f, 17.2f);
            joe.transform.localRotation = Quaternion.Euler(0, 180, 0);
            joe.transform.localScale = Vector3.one * 2.2f;
            joe.AddComponent<MenuPotato>();
        }

        static void BuildHubUi()
        {
            EventSystem();
            var canvas = ScreenCanvas("Hub UI");
            var home = Stretch(Rect(canvas, "Home Screen", Center, Vector2.zero, Vector2.zero));
            var left = new Vector2(0, 1);
            var name = ZeldaUi.NamePlate(home, "Player Name", left, new Vector2(270, -76), new Vector2(460, 88), "", 42);
            var level = CampaignBuilder.Level(home, left, new Vector2(185, -186));
            var medals = ShopBuilder.Counter(home, "Medals", left, new Vector2(446, -164), new Vector2(200, 58), 32);
            var statusBack = Image(home, "Deck Status", left, new Vector2(270, -286), new Vector2(460, 76), UiArt.Plate, Coal);
            var status = Label(statusBack.transform, "Label", Center, Vector2.zero, new Vector2(436, 68), "", 23, Cream);
            var pots = CampaignBuilder.Pots(home, left, new Vector2(210, -376), new Vector2(340, 84));

            // The ways out, in one column at the right edge. The room has the rest of the picture.
            var ways = ZeldaUi.Frame(home, "Ways", new Vector2(1, 0.5f), new Vector2(-290, 0), new Vector2(480, 860)).transform;
            ZeldaUi.Localize(ZeldaUi.NamePlate(ways, "Title", Top, new Vector2(0, -2), new Vector2(240, 72), "", 38), "hub.title");
            var map = Way("Map", "hub.map", -148, 116, 52, ButtonStyle.Primary);
            var modes = Way("Modes", "hub.modes", -274, 88, 38);
            var deck = Way("Deck", "hub.deck", -380, 88, 38);
            var shop = Way("Shop", "hub.shop", -486, 88, 38);
            var field = Way("Field", "hub.field", -592, 88, 34);
            var toMenu = Way("To Menu", "hub.menu", -724, 76, 30);

            var (modeScreen, campaign, online, closeModes) = CampaignBuilder.Modes(canvas);
            var hub = canvas.gameObject.AddComponent<HubController>();
            AssetWriter.Set(hub, ("progression", ProgressionAssets.Rules()), ("homeScreen", home.gameObject), ("modeScreen", modeScreen.gameObject),
                ("playerName", name), ("medals", medals), ("level", level), ("pots", pots), ("deckStatus", status),
                ("map", map), ("modes", modes), ("deck", deck), ("openShop", shop), ("field", field), ("toMenu", toMenu),
                ("locks", new[] { ShopBuilder.Padlock(map), ShopBuilder.Padlock(modes), ShopBuilder.Padlock(deck), ShopBuilder.Padlock(shop) }),
                ("campaign", campaign), ("online", online), ("onlinePoster", Poster(online)), ("closeModes", closeModes),
                ("posters", Group(modeScreen)), ("onlinePanel", BuildOnline(canvas)));
            AddNameEdit(hub);

            Button Way(string way, string key, float y, float height, int size, ButtonStyle style = ButtonStyle.Secondary) =>
                Labelled(Button(ways, way, Top, new Vector2(0, y), new Vector2(390, height), "", size, style), key);
        }

        // ---- Changing the name ----

        /// <summary>Adds pencil and window to the hub that exists and changes nothing else. For -executeMethod.</summary>
        internal static void AddNameEdit() => InScene(HubPath, scene => AddNameEdit(Find<HubController>(scene)));

        /// <summary>False when both are there.</summary>
        static bool AddNameEdit(HubController hub)
        {
            bool changed = false;
            var fields = new SerializedObject(hub);
            if (!IsSet(hub, "home"))
            {
                AssetWriter.Set(hub, ("home", Group(((GameObject)fields.FindProperty("homeScreen").objectReferenceValue).transform)));
                changed = true;
            }
            if (!IsSet(hub, "editName"))
            {
                // Beside the plate, wherever that has been moved: label, inside, plate.
                var plate = (RectTransform)((Text)fields.FindProperty("playerName").objectReferenceValue).transform.parent.parent;
                const float size = 68, gap = 30; // The stone at the end of the plate stands out of it.
                var place = plate.anchoredPosition + Vector2.right * (plate.sizeDelta.x / 2 + gap + size / 2);
                AssetWriter.Set(hub, ("editName", IconButton(plate.parent, "Edit Name", plate.anchorMin, place, size, UiArt.Load("Hub/edit"))));
                changed = true;
            }
            if (!IsSet(hub, "nameEntry"))
            {
                AssetWriter.Set(hub, ("nameEntry", BuildNameWindow(hub.transform)));
                changed = true;
            }
            return changed;
        }

        /// <summary>A button with a white icon instead of a word. The icon takes the colours of the label.</summary>
        static Button IconButton(Transform parent, string name, Vector2 anchor, Vector2 position, float size, Sprite icon)
        {
            var button = Button(parent, name, anchor, position, Vector2.one * size, "", 20);
            var word = button.GetComponentInChildren<Text>();
            var picture = Image(word.transform.parent, "Icon", Center, Vector2.zero, Vector2.one * size * 0.62f, icon, Cream);
            AssetWriter.Set(button, ("label", picture));
            Object.DestroyImmediate(word.gameObject);
            return button;
        }

        /// <summary>The window in which the farm asks for the name, with texts of its own and a way out.</summary>
        static NameEntry BuildNameWindow(Transform canvas)
        {
            var entry = FarmSceneBuilder.BuildNameEntry(canvas);
            var inside = entry.transform.Find("Window/Frame/Fill");
            ZeldaUi.Localize(entry.transform.Find("Window/Title").GetComponentInChildren<Text>(true), "hub.name.title");
            var line = ZeldaUi.Localize(inside.Find("Line").GetComponent<Text>(), "hub.name.line");
            ZeldaUi.Localize(inside.Find("Hint").GetComponent<Text>(), "hub.name.hint");

            var confirm = (RectTransform)inside.Find("Confirm");
            var cancel = Labelled(Button(inside, "Cancel", Bottom, new Vector2(-170, confirm.anchoredPosition.y), confirm.sizeDelta, "", 34), "hub.name.cancel");
            confirm.anchoredPosition = new Vector2(170, confirm.anchoredPosition.y);
            ZeldaUi.Localize(confirm.GetComponentInChildren<Text>(true), "hub.name.save");
            AssetWriter.Set(entry, ("cancel", cancel), ("line", line.GetComponent<LocText>()));
            return entry;
        }
    }
}
