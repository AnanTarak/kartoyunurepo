using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>Scrolls just far enough that a control reached by keyboard or gamepad is visible.</summary>
    [RequireComponent(typeof(ScrollRect))]
    public sealed class ScrollToSelected : MonoBehaviour
    {
        const float Margin = 20;

        [Tooltip("Extra space to keep in sight below a control, for the tag under a card.")]
        [SerializeField, Min(0)] float below;

        ScrollRect _scroll;
        GameObject _last;

        void Awake() => _scroll = GetComponent<ScrollRect>();

        void LateUpdate()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == _last) return;
            _last = selected;
            var content = _scroll.content;
            if (selected == null || content == null || !selected.transform.IsChildOf(content)) return;

            var view = _scroll.viewport.rect;
            var item = RectTransformUtility.CalculateRelativeRectTransformBounds(_scroll.viewport, selected.transform);
            float move = 0;
            if (item.max.y > view.yMax - Margin) move = view.yMax - Margin - item.max.y;
            else if (item.min.y < view.yMin + Margin + below) move = view.yMin + Margin + below - item.min.y;
            content.anchoredPosition += Vector2.up * move;
        }
    }
}
