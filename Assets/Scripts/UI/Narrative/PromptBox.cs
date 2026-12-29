using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>Key and caption beside the thing it is for: [E] Topla. Follows it over the screen.</summary>
    public sealed class PromptBox : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        [SerializeField] RectTransform box;
        [SerializeField] Text keyLabel;
        [SerializeField] Text caption;
        [Tooltip("From the target to the left edge of the box, in canvas units.")]
        [SerializeField] Vector2 beside = new Vector2(56, 30);

        string _caption;
        Vector3 _target;

        public bool IsShown => _caption != null;
        internal string CaptionText => IsShown ? caption.text : "";
        internal string KeyCap => keyLabel.text;
        internal RectTransform Box => box;

        void Awake() => group.alpha = 0;
        void OnEnable() => Loc.LanguageChanged += Refresh;
        void OnDisable() => Loc.LanguageChanged -= Refresh;

        public void Show(string captionKey, Vector3 target)
        {
            _target = target;
            if (_caption == captionKey) return;
            _caption = captionKey;
            keyLabel.text = NarrativeInput.InteractKey;
            Refresh();
        }

        public void Hide() => _caption = null;

        void Refresh()
        {
            if (_caption != null) caption.text = Loc.T(_caption);
        }

        void LateUpdate()
        {
            group.alpha = Mathf.MoveTowards(group.alpha, IsShown ? 1 : 0, Time.unscaledDeltaTime * 8);
            var view = Camera.main;
            if (group.alpha <= 0 || view == null) return;
            var parent = (RectTransform)box.parent;
            var at = view.WorldToViewportPoint(_target);
            if (at.z < 0) return;
            var size = parent.rect.size;
            var half = box.rect.size / 2 + Vector2.one * 24;
            var place = Vector2.Scale(new Vector2(at.x - 0.5f, at.y - 0.5f), size) + beside + new Vector2(box.rect.width / 2, 0);
            // Never under the edge of the picture.
            box.anchoredPosition = new Vector2(Mathf.Clamp(place.x, -size.x / 2 + half.x, size.x / 2 - half.x), Mathf.Clamp(place.y, -size.y / 2 + half.y, size.y / 2 - half.y));
        }
    }
}
