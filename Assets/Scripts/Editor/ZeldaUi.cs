using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// The frame language of dialogue, slots, hub and sandbox: chiselled gold on ink, with stones at the corners. The pictures
    /// come from BlenderSource/build_frames.py.
    /// </summary>
    static class ZeldaUi
    {
        /// <summary>Pictures are twice their size on screen.</summary>
        const int Sharpness = 200;
        /// <summary>Corner sizes in pixels, as in build_frames.py.</summary>
        const int WindowCorner = 152, SlipCorner = 64, BannerCorner = 46, KeyCorner = 50, StripCorner = 30;
        /// <summary>A window lower or narrower than this gets the slim frame.</summary>
        const float SlipBelow = 200;
        /// <summary>From the outer edge to the thin line, inside of which content goes.</summary>
        const float WindowInset = 20, SlipInset = 11;

        static Sprite Window => Picture("frame", WindowCorner);
        static Sprite Slip => Picture("slip", SlipCorner);
        static Sprite Banner => Picture("banner", BannerCorner);
        static Sprite Cap => Picture("key", KeyCorner);
        static Sprite Strip => Picture("strip", StripCorner);
        static Sprite Gem => Picture("gem");
        static Sprite Crest => Picture("crest");
        static Sprite Glow => Picture("glow");
        static Sprite Grain => Picture("grain", tiles: true);

        /// <summary>Import settings of the pictures. Safe to run again; each frame also asks for its own.</summary>
        internal static void Install()
        {
            foreach (var picture in new[] { Window, Slip, Banner, Cap, Strip, Gem, Crest, Glow, Grain })
                if (picture == null) throw new System.IO.FileNotFoundException("Run BlenderSource/build_frames.py");
        }

        /// <summary>
        /// Ornamented window. Returns the inside, which is where content goes: it ends at the thin line, 20 from the outer edge (11
        /// for a slim one). Text keeps 4.5:1 on it in Cream, Amber and Ember. Keep a corner of 45 free of text.
        /// </summary>
        public static Image Frame(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            bool slim = IsBelow(size.x) || IsBelow(size.y);
            float inset = slim ? SlipInset : WindowInset;
            var root = UiFactory.Image(parent, name, anchor, position, size, slim ? Slip : Window, Color.white, raycast: true);
            FitCorners(root, size, slim ? SlipCorner : WindowCorner);

            var grain = UiFactory.Image(root.transform, "Grain", UiFactory.Center, Vector2.zero, size, Grain, new Color(1, 0.6f, 0.4f, 0.045f));
            grain.type = Image.Type.Tiled;
            UiFactory.Stretch(grain.rectTransform, inset + 2);
            if (size.x >= 560 && size.y >= 240)
                UiFactory.Image(root.transform, "Crest", UiFactory.Bottom, new Vector2(0, 9), new Vector2(116, 43.5f), Crest, Color.white);

            var fill = UiFactory.Image(root.transform, "Fill", UiFactory.Center, Vector2.zero, size, Glow, new Color(0.44f, 0.2f, 0.25f, 0.5f));
            UiFactory.Stretch(fill.rectTransform, inset);
            return fill;

            bool IsBelow(float length) => length > 0 && length < SlipBelow; // 0: it is stretched afterwards.
        }

        /// <summary>Small banner for the name of who speaks, or the title of a window. Returns its text.</summary>
        public static Text NamePlate(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, string text, int fontSize = 30)
        {
            var root = UiFactory.Image(parent, name, anchor, position, size, Banner, Color.white);
            FitCorners(root, size, BannerCorner);
            var stone = new Vector2(0.55f, 0.55f) * Mathf.Clamp(size.y, 36, 84);
            UiFactory.Image(root.transform, "Left", new Vector2(0, 0.5f), new Vector2(4, 0), stone, Gem, Color.white);
            UiFactory.Image(root.transform, "Right", new Vector2(1, 0.5f), new Vector2(-4, 0), stone, Gem, Color.white);
            var fill = UiFactory.Stretch(UiFactory.Rect(root.transform, "Fill", UiFactory.Center, Vector2.zero, size));
            var label = UiFactory.Display(fill, "Label", UiFactory.Center, Vector2.zero, size, text, fontSize, UiFactory.Amber);
            UiFactory.Stretch(label.rectTransform, Mathf.Min(10, size.y * 0.2f));
            // Clear of the stones.
            label.rectTransform.offsetMin = new Vector2(stone.x * 0.5f + 6, label.rectTransform.offsetMin.y);
            label.rectTransform.offsetMax = new Vector2(-stone.x * 0.5f - 6, label.rectTransform.offsetMax.y);
            return label;
        }

        /// <summary>
        /// Key cap with a caption beside it: [E] Konuş. Returns the root; the texts are its children "Cap/Key" and "Caption". It
        /// is as wide as its texts, also when they change, and grows from its middle.
        /// </summary>
        public static RectTransform KeyPrompt(Transform parent, string name, Vector2 anchor, Vector2 position, string key, string caption)
        {
            var root = UiFactory.Rect(parent, name, anchor, position, new Vector2(320, 64));
            // The cap stands out of the strip above and below.
            var strip = UiFactory.Image(root, "Strip", UiFactory.Center, Vector2.zero, root.sizeDelta, Strip, Color.white);
            UiFactory.Stretch(strip.rectTransform);
            strip.rectTransform.offsetMin = new Vector2(8, 8);
            strip.rectTransform.offsetMax = new Vector2(0, -8);
            strip.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

            var cap = UiFactory.Image(root, "Cap", new Vector2(0, 0.5f), new Vector2(32, 0), new Vector2(64, 64), Cap, Color.white);
            Row(cap.gameObject, 15, 15, 7, 16);
            cap.gameObject.AddComponent<LayoutElement>().minWidth = 64;
            var letter = UiFactory.Display(cap.transform, "Key", UiFactory.Center, Vector2.zero, new Vector2(48, 48), key, 32, UiFactory.Coal);
            var label = UiFactory.Label(root, "Caption", new Vector2(0, 0.5f), new Vector2(196, 0), new Vector2(248, 48), caption, 28, UiFactory.Cream, TextAnchor.MiddleLeft);
            foreach (var text in new[] { letter, label })
            {
                text.resizeTextForBestFit = false; // The prompt fits the text, not the other way round.
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.verticalOverflow = VerticalWrapMode.Overflow;
            }

            Row(root.gameObject, 0, 26, 0, 0).spacing = 14;
            root.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            LayoutRebuilder.ForceRebuildLayoutImmediate(root);
            return root;
        }

        /// <summary>The label takes its text from the table, and follows the language. Returns the label.</summary>
        public static Text Localize(Text label, string key)
        {
            if (!label.TryGetComponent(out LocText text)) text = label.gameObject.AddComponent<LocText>();
            AssetWriter.Set(text, ("key", key));
            label.text = Loc.T(key);
            return label;
        }

        static HorizontalLayoutGroup Row(GameObject target, int left, int right, int top, int bottom)
        {
            var row = target.AddComponent<HorizontalLayoutGroup>();
            row.padding = new RectOffset(left, right, top, bottom);
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = true;
            return row;
        }

        /// <summary>Where two corners do not fit next to each other, both get smaller and keep their shape.</summary>
        static void FitCorners(Image image, Vector2 size, int corner)
        {
            float least = Mathf.Min(size.x > 0 ? size.x : float.MaxValue, size.y > 0 ? size.y : float.MaxValue);
            image.pixelsPerUnitMultiplier = Mathf.Max(1, 2f * corner / (Sharpness / 100f) / least);
        }

        static Sprite Picture(string name, int corner = 0, bool tiles = false) => UiArt.Load("Zelda/" + name, corner, Sharpness, tiles);
    }
}
