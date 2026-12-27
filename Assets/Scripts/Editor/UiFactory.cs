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
        public static readonly Color Wood = new Color(0.36f, 0.23f, 0.13f);
        public static readonly Color Blood = new Color(0.72f, 0.13f, 0.1f);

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

        /// <summary>Paper panel with a dark edge. Returns the paper, which is where content goes.</summary>
        public static Image Panel(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
            Color fill, bool raycast = false, float edge = 4)
        {
            var frame = Image(parent, name, anchor, position, size, PlaceholderArt.Rounded, Wood, raycast);
            var paper = Image(frame.transform, "Fill", Center, Vector2.zero, size, PlaceholderArt.Rounded, fill);
            Stretch(paper.rectTransform, edge);
            return paper;
        }

        public static Button Button(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
            string text, int fontSize)
        {
            var fill = Panel(parent, name, anchor, position, size, new Color(0.79f, 0.6f, 0.36f), raycast: true, edge: 5);
            var button = fill.transform.parent.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            Focusable(button);
            Stretch(Label(fill.transform, "Label", Center, Vector2.zero, size, text, fontSize, Ink).rectTransform, 6);
            return button;
        }

        /// <summary>Hover lightens a control a little, keyboard or gamepad focus a lot.</summary>
        public static void Focusable(Selectable control)
        {
            var colors = control.colors;
            colors.colorMultiplier = 1.4f;
            colors.normalColor = Gray(0.714f);
            colors.highlightedColor = Gray(0.8f);
            colors.pressedColor = Gray(0.6f);
            colors.selectedColor = Gray(1);
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
            control.colors = colors;

            static Color Gray(float value) => new Color(value, value, value, 1);
        }

        /// <summary>Handle on a bar, 0 to 1.</summary>
        public static Slider Slider(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var root = Rect(parent, name, anchor, position, size);
            var track = Image(root, "Track", Center, Vector2.zero, Vector2.zero, PlaceholderArt.Rounded, new Color(0, 0, 0, 0.5f), raycast: true);
            Stretch(track.rectTransform);
            track.rectTransform.offsetMin = new Vector2(0, size.y * 0.3f);
            track.rectTransform.offsetMax = new Vector2(0, -size.y * 0.3f);
            var area = Stretch(Rect(root, "Area", Center, Vector2.zero, Vector2.zero));
            area.offsetMin = new Vector2(size.y / 2, 0);
            area.offsetMax = new Vector2(-size.y / 2, 0);
            var fill = Image(area, "Fill", Center, Vector2.zero, Vector2.zero, PlaceholderArt.Rounded, new Color(0.93f, 0.68f, 0.27f));
            fill.rectTransform.sizeDelta = new Vector2(0, -size.y * 0.6f);
            var handle = Image(area, "Handle", Center, Vector2.zero, new Vector2(size.y, 0), PlaceholderArt.Circle, new Color(1, 0.95f, 0.84f), raycast: true);

            var slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.value = 1;
            Focusable(slider);
            return slider;
        }

        public static Toggle Toggle(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, string text, int fontSize, Color color)
        {
            var root = Image(parent, name, anchor, position, size, null, Color.clear, raycast: true);
            var box = Image(root.transform, "Box", new Vector2(0, 0.5f), new Vector2(size.y / 2, 0), Vector2.one * size.y * 0.8f, PlaceholderArt.Rounded, new Color(0.79f, 0.6f, 0.36f));
            var mark = Image(box.transform, "Mark", Center, Vector2.zero, Vector2.one * size.y * 0.44f, PlaceholderArt.Circle, Ink);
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
            var view = Image(parent, name, anchor, position, size, PlaceholderArt.Rounded, new Color(0, 0, 0, 0.3f), raycast: true);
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
