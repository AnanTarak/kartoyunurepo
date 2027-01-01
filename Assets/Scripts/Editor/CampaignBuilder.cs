using System;
using PatatesJoe.Arena;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static PatatesJoe.EditorTools.SceneEdit;
using static PatatesJoe.EditorTools.UiFactory;
using Object = UnityEngine.Object;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// The campaign: its chapters, and in the menu scene the choice of a mode, the account level and the way to pots that
    /// wait. MenuSceneBuilder calls it too. The scene with the map is in CampaignBuilder.Scene.cs.
    /// </summary>
    static partial class CampaignBuilder
    {
        internal static CampaignRules Rules() => CampaignChapters.Rules();

        /// <summary>Menu scene. Adds what is missing and leaves everything else where it is. False when nothing was.</summary>
        internal static bool AddTo(MainMenu menu)
        {
            bool changed = false;
            var left = new Vector2(0, 0.5f);
            // Beside the buttons, in the free places right of the column.
            Add("level", () => Level(StartScreen(menu), left, new Vector2(645, 32)));
            Add("pots", () => Pots(StartScreen(menu), left, new Vector2(607, -128), new Vector2(270, 76)));
            if (!IsSet(menu, "modeScreen"))
            {
                AddModes(menu);
                changed = true;
            }
            return changed;

            void Add(string field, Func<Object> create)
            {
                if (IsSet(menu, field)) return;
                AssetWriter.Set(menu, (field, create()));
                changed = true;
            }
        }

        static Transform StartScreen(MainMenu menu) =>
            ((GameObject)new SerializedObject(menu).FindProperty("startScreen").objectReferenceValue).transform;

        // ---- Choice of a mode ----

        static void AddModes(MainMenu menu)
        {
            var (screen, campaign, online, close) = Modes(menu.transform);
            screen.SetSiblingIndex(StartScreen(menu).GetSiblingIndex() + 1);
            AssetWriter.Set(menu, ("modeScreen", screen.gameObject), ("campaign", campaign), ("online", online), ("closeModes", close));
        }

        /// <summary>The two posters and the way back. The menu and the hub have them.</summary>
        internal static (Transform screen, Button campaign, Button online, Button close) Modes(Transform canvas)
        {
            var screen = MenuSceneBuilder.Dim(canvas, "Mode Screen", 0.62f);
            Display(screen, "Title", Center, new Vector2(0, 404), new Vector2(1200, 84), "Nasıl oynayalım?", 64, Amber);

            var campaign = Plate(screen, "Campaign", -330, "Macera", "20 bölüm, tek yol, bol patates.", ButtonStyle.Primary);
            var land = Picture(campaign, new Color(0.36f, 0.5f, 0.24f));
            // The way through the picture, as on the map.
            var way = new[] { new Vector2(-226, -104), new Vector2(-172, -92), new Vector2(-120, -106), new Vector2(118, -112), new Vector2(172, -92), new Vector2(214, -58), new Vector2(226, -8), new Vector2(204, 40), new Vector2(158, 70) };
            for (int i = 0; i < way.Length; i++)
            {
                var ahead = i + 1 < way.Length ? way[i + 1] - way[i] : way[i] - way[i - 1];
                var dash = Image(land, "Dash", Center, way[i], new Vector2(38, 16), UiArt.Plate, Coal);
                Stretch(Image(dash.transform, "Fill", Center, Vector2.zero, Vector2.zero, UiArt.Plate, Amber).rectTransform, 4);
                dash.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(ahead.y, ahead.x) * Mathf.Rad2Deg);
            }
            Potato(land, "viking", new Vector2(-150, 6), 176, Color.white);
            Potato(land, "buyucu", new Vector2(92, 36), 170, Color.white);
            Potato(land, "patates_joe", new Vector2(-14, -28), 236, Color.white);

            var online = Plate(screen, "Online", 330, "Online", "Başka patateslere karşı.", ButtonStyle.Secondary);
            var ring = Picture(online, new Color(0.2f, 0.14f, 0.2f));
            var faded = new Color(0.5f, 0.45f, 0.5f);
            Potato(ring, "ninja", new Vector2(-126, -10), 210, faded);
            Potato(ring, "kovboy", new Vector2(126, -10), 210, faded).transform.localScale = new Vector3(-1, 1, 1);
            var sign = Image(ring, "Soon", Center, new Vector2(0, -4), new Vector2(330, 84), UiArt.Plate, Coal);
            Stretch(Image(sign.transform, "Line", Center, Vector2.zero, Vector2.zero, UiArt.Plate, Amber).rectTransform, 4);
            Stretch(Image(sign.transform, "Fill", Center, Vector2.zero, Vector2.zero, UiArt.Plate, Plum).rectTransform, 8);
            Image(sign.transform, "Padlock", new Vector2(0, 0.5f), new Vector2(48, 2), new Vector2(40, 40), UiArt.Lock, Amber);
            Display(sign.transform, "Label", Center, new Vector2(24, 0), new Vector2(250, 64), "Yakında", 42, Cream);
            sign.transform.localRotation = Quaternion.Euler(0, 0, 5);

            var close = Button(screen, "Close Modes", Center, new Vector2(0, -412), new Vector2(300, 80), "Geri", 34);
            screen.gameObject.SetActive(false);
            return (screen, campaign, online, close);
        }

        /// <summary>A button as large as a poster: picture above, name and a line below.</summary>
        static Button Plate(Transform screen, string name, float x, string title, string line, ButtonStyle style)
        {
            var plate = Button(screen, name, Center, new Vector2(x, 0), new Vector2(600, 640), title, 72, style);
            var label = plate.GetComponentInChildren<Text>();
            label.rectTransform.offsetMin = new Vector2(20, 84);
            label.rectTransform.offsetMax = new Vector2(-20, -434);
            Label(label.transform.parent, "Line", Bottom, new Vector2(0, 58), new Vector2(520, 44), line, 27, label.color);
            return plate;
        }

        static Transform Picture(Button plate, Color color)
        {
            var face = plate.GetComponentInChildren<Text>().transform.parent;
            var edge = Image(face, "Picture", Top, new Vector2(0, -226), new Vector2(544, 400), UiArt.Plate, Coal);
            var fill = Image(edge.transform, "Fill", Center, Vector2.zero, Vector2.zero, UiArt.Plate, color);
            Stretch(fill.rectTransform, 6);
            fill.gameObject.AddComponent<Mask>();
            return fill.transform;
        }

        static Image Potato(Transform parent, string card, Vector2 position, float size, Color color)
        {
            var potato = Image(parent, card, Center, position, Vector2.one * size, BlenderImport.Load<Sprite>($"Assets/Art/Cards/{card}.png"), color);
            potato.preserveAspect = true;
            return potato;
        }

        // ---- Parts that the menu and the map share ----

        internal static LevelPlate Level(Transform parent, Vector2 anchor, Vector2 position)
        {
            var plate = Image(parent, "Level", anchor, position, new Vector2(290, 104), UiArt.Plate, Coal);
            var level = Display(plate.transform, "Level", new Vector2(0, 1), new Vector2(88, -30), new Vector2(144, 40), "", 28, Amber, TextAnchor.MiddleLeft);
            Image(plate.transform, "Heart", Vector2.one, new Vector2(-116, -30), new Vector2(32, 32), PlaceholderArt.Heart, new Color(0.93f, 0.25f, 0.2f));
            var hp = Display(plate.transform, "Player HP", Vector2.one, new Vector2(-54, -30), new Vector2(84, 40), "", 26, Cream, TextAnchor.MiddleLeft);
            var track = Image(plate.transform, "Track", Bottom, new Vector2(0, 32), new Vector2(262, 36), UiArt.Plate, Plum);
            var area = Stretch(Rect(track.transform, "Area", Center, Vector2.zero, Vector2.zero), 4);
            var fill = Image(area, "Fill", Center, Vector2.zero, Vector2.zero, null, Rust);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(0.5f, 1);
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            var xp = Label(track.transform, "XP", Center, Vector2.zero, new Vector2(250, 30), "", 19, Cream);
            var view = plate.gameObject.AddComponent<LevelPlate>();
            AssetWriter.Set(view, ("level", level), ("playerHp", hp), ("xp", xp), ("fill", fill.rectTransform));
            return view;
        }

        internal static WaitingPots Pots(Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var button = Button(parent, "Waiting Pots", anchor, position, size, "", 27, ButtonStyle.Primary);
            var label = button.GetComponentInChildren<Text>();
            label.rectTransform.offsetMin = new Vector2(size.y * 0.8f, 4);
            Image(label.transform.parent, "Icon", new Vector2(0, 0.5f), new Vector2(size.y * 0.46f, 1), Vector2.one * size.y * 0.66f, UiArt.Pot, Color.white);
            var pots = button.gameObject.AddComponent<WaitingPots>();
            AssetWriter.Set(pots, ("button", button), ("label", label));
            button.gameObject.SetActive(false);
            return pots;
        }
    }
}
