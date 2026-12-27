using PatatesJoe.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PatatesJoe.EditorTools
{
    /// <summary>Short-hands for building uGUI hierarchies from editor code.</summary>
    static class UiFactory
    {
        public static readonly Color Ink = new Color(0.2f, 0.13f, 0.08f);
        public static readonly Color Paper = new Color(0.92f, 0.875f, 0.77f);
        public static readonly Color Blood = new Color(0.72f, 0.13f, 0.1f);

        // Screen UI, in the colours of the logo: near-black ink, hot fills, and a cold blue that only means focus.
        public static readonly Color Coal = new Color(0.11f, 0.06f, 0.085f);
        public static readonly Color Night = new Color(0.125f, 0.07f, 0.1f, 0.96f);
        public static readonly Color Plum = new Color(0.27f, 0.13f, 0.2f);
        public static readonly Color Rust = new Color(0.62f, 0.24f, 0.11f);
        public static readonly Color Ember = new Color(1, 0.52f, 0.13f);
        public static readonly Color Amber = new Color(1, 0.83f, 0.36f);
        public static readonly Color Cream = new Color(1, 0.95f, 0.84f);
        public static readonly Color Focus = new Color(0.44f, 0.94f, 1);

        public enum ButtonStyle { Primary, Secondary, Tab }

        public static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        public static readonly Vector2 Top = new Vector2(0.5f, 1);
        public static readonly Vector2 Bottom = new Vector2(0.5f, 0);

        /// <summary>Anchor is a point on the parent; position is measured from it.</summary>
        public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        public static RectTransform Stretch(RectTransform rect, float inset = 0)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * inset;
            rect.offsetMax = Vector2.one * -inset;
            return rect;
        }

        public static Image Image(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
            Sprite sprite, Color color, bool raycast = false)
        {
            var image = Rect(parent, name, anchor, position, size).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null && sprite.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        public static Text Label(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
            string text, int fontSize, Color color, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var label = Rect(parent, name, anchor, position, size).gameObject.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.text = text;
            label.fontStyle = FontStyle.Bold;
            label.fontSize = fontSize;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 8;
            label.resizeTextMaxSize = fontSize;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>Title, button or number in the display font: capitals only, in the shapes of the logo.</summary>
        public static Text Display(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
            string text, int fontSize, Color color, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var label = Label(parent, name, anchor, position, size, text, fontSize, color, alignment);
            label.font = UiArt.Display;
            label.fontStyle = FontStyle.Normal; // It has one weight, and that is heavy.
            return label;
        }

        /// <summary>Dark window: ink edge, burnt orange line. Returns the fill, which is where content goes.</summary>
        public static Image Panel(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var edge = Image(parent, name, anchor, position, size, UiArt.Plate, Coal, raycast: true);
            var line = Image(edge.transform, "Line", Center, Vector2.zero, size, UiArt.Plate, Rust);
            Stretch(line.rectTransform, 4);
            var fill = Image(edge.transform, "Fill", Center, Vector2.zero, size, UiArt.Plate, Night);
            Stretch(fill.rectTransform, 8);
            return fill;
        }

        public static Button Button(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
            string text, int fontSize, ButtonStyle style = ButtonStyle.Secondary)
        {
            var root = Rect(parent, name, anchor, position, size);
            float edge = size.y < 56 ? 3 : 5;
            float lip = edge + 2; // The face stands this much above the lower edge.

            var focus = Image(root, "Focus", Center, Vector2.zero, size, UiArt.Plate, Focus);
            Stretch(focus.rectTransform, -edge - 2);
            focus.gameObject.SetActive(false);
            Stretch(Image(root, "Edge", Center, Vector2.zero, size, UiArt.Plate, Coal, raycast: true).rectTransform);
            var place = Stretch(Rect(root, "Place", Center, Vector2.zero, size), edge);
            place.offsetMin += Vector2.up * lip;
            var content = Stretch(Rect(place, "Face", Center, Vector2.zero, size));
            var rim = Image(content, "Rim", Center, Vector2.zero, size, UiArt.Plate, Amber);
            Stretch(rim.rectTransform);
            var fill = Image(content, "Fill", Center, Vector2.zero, size, UiArt.Key, Ember);
            Stretch(fill.rectTransform, edge - 2);
            var label = Display(content, "Label", Center, Vector2.zero, size, text, fontSize, Coal);
            Stretch(label.rectTransform, 4);

            var button = root.gameObject.AddComponent<InkButton>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = fill;
            AssetWriter.Set(button, ("face", fill), ("rim", rim), ("label", label), ("content", content), ("sink", lip - 1), ("focusFrame", focus.gameObject));
            Style(button, style);
            return button;
        }

        /// <summary>Every label keeps at least 4.5:1 against its face.</summary>
        static void Style(InkButton button, ButtonStyle style)
        {
            bool bright = style == ButtonStyle.Primary;
            if (bright) SetLook("normal", Ember, Amber, Coal);
            else SetLook("normal", Plum, Ember, Cream);
            if (bright) SetLook("hover", new Color(1, 0.7f, 0.2f), new Color(1, 0.96f, 0.78f), Coal);
            else SetLook("hover", new Color(0.68f, 0.13f, 0.12f), Amber, Color.white);
            if (bright) SetLook("pressed", new Color(0.95f, 0.4f, 0.1f), Ember, Coal);
            else SetLook("pressed", new Color(0.42f, 0.08f, 0.1f), Ember, Cream);
            // The open tab cannot be pressed: it is marked, not faded.
            if (style == ButtonStyle.Tab) SetLook("disabled", Ember, Amber, Coal);
            else SetLook("disabled", new Color(0.2f, 0.14f, 0.17f), new Color(0.36f, 0.28f, 0.29f), new Color(0.62f, 0.55f, 0.53f));

            void SetLook(string look, Color face, Color rim, Color label)
            {
                var serialized = new SerializedObject(button);
                serialized.FindProperty(look + ".face").colorValue = face;
                serialized.FindProperty(look + ".rim").colorValue = rim;
                serialized.FindProperty(look + ".label").colorValue = label;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>For sliders and switches: cream, amber under the pointer, and in the focus colour when focused.</summary>
        static void Focusable(Selectable control)
        {
            var colors = control.colors;
            colors.normalColor = Cream;
            colors.highlightedColor = Amber;
            colors.pressedColor = Ember;
            colors.selectedColor = Focus;
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
            control.colors = colors;
        }

        /// <summary>Handle on a bar, 0 to 1.</summary>
        public static Slider Slider(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var root = Rect(parent, name, anchor, position, size);
            var track = Image(root, "Track", Center, Vector2.zero, Vector2.zero, UiArt.Plate, new Color(0, 0, 0, 0.55f), raycast: true);
            Stretch(track.rectTransform);
            track.rectTransform.offsetMin = new Vector2(0, size.y * 0.28f);
            track.rectTransform.offsetMax = new Vector2(0, -size.y * 0.28f);
            var area = Stretch(Rect(root, "Area", Center, Vector2.zero, Vector2.zero));
            area.offsetMin = new Vector2(size.y / 2, 0);
            area.offsetMax = new Vector2(-size.y / 2, 0);
            var fill = Image(area, "Fill", Center, Vector2.zero, Vector2.zero, UiArt.Plate, Ember);
            fill.rectTransform.sizeDelta = new Vector2(size.y * 0.4f, -size.y * 0.66f);
            var handle = Image(area, "Handle", Center, Vector2.zero, new Vector2(size.y * 0.72f, 0), UiArt.Plate, Coal, raycast: true);
            var knob = Image(handle.transform, "Knob", Center, Vector2.zero, Vector2.zero, UiArt.Key, Color.white);
            Stretch(knob.rectTransform, 4);

            var slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = knob;
            slider.value = 1;
            Focusable(slider);
            return slider;
        }

        public static Toggle Toggle(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, string text, int fontSize, Color color)
        {
            var root = Image(parent, name, anchor, position, size, null, Color.clear, raycast: true);
            var edge = Image(root.transform, "Edge", new Vector2(0, 0.5f), new Vector2(size.y / 2, 0), Vector2.one * size.y * 0.8f, null, Coal);
            var box = Image(edge.transform, "Box", Center, Vector2.zero, Vector2.zero, null, Color.white);
            Stretch(box.rectTransform, 4);
            var mark = Image(box.transform, "Mark", Center, Vector2.zero, Vector2.one * size.y * 0.42f, UiArt.Plate, new Color(0.8f, 0.2f, 0.1f));
            Label(root.transform, "Label", new Vector2(0, 0.5f), new Vector2(size.y + 14 + (size.x - size.y - 14) / 2, 0), new Vector2(size.x - size.y - 14, size.y), text, fontSize, color, TextAnchor.MiddleLeft);
            var toggle = root.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = box;
            toggle.graphic = mark;
            Focusable(toggle);
            return toggle;
        }

        /// <summary>Vertical list or grid behind a mask. Returns the scroll view; add rows to its content.</summary>
        public static ScrollRect Scroll(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var view = Image(parent, name, anchor, position, size, UiArt.Plate, new Color(0, 0, 0, 0.35f), raycast: true);
            view.gameObject.AddComponent<RectMask2D>();
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.scrollSensitivity = 40;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.viewport = view.rectTransform;
            view.gameObject.AddComponent<PatatesJoe.UI.ScrollToSelected>();
            return scroll;
        }

        /// <summary>Content of a scroll view: full width, grows downwards with its children.</summary>
        public static RectTransform ScrollContent(ScrollRect scroll, string name)
        {
            var content = Rect(scroll.transform, name, Top, Vector2.zero, Vector2.zero);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;
            return content;
        }

        /// <summary>Screen canvas on a 1920x1080 reference that never cuts anything off.</summary>
        public static Transform ScreenCanvas(string name, int order = 0)
        {
            var root = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            return root.transform;
        }

        public static void EventSystem() =>
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule))
                .GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }
}
