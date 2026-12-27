using PatatesJoe.Arena;
using PatatesJoe.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PatatesJoe.UI
{
    /// <summary>A card in the player's fan. Click it to select it, or drag it; the right button
    /// opens its almanac page. Glides to wherever the fan puts it.</summary>
    [RequireComponent(typeof(CardView))]
    public sealed class HandCard : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler,
        IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        const float GlideSpeed = 14;

        public CardView Card { get; private set; }
        public int Id { get; private set; }
        /// <summary>Null for spells.</summary>
        public UnitView Unit { get; private set; }
        /// <summary>Null for unit cards.</summary>
        public SpellView Spell { get; private set; }
        public bool IsHovered { get; private set; }
        public bool IsDragging => _dragging;
        public bool IsSelected { get; private set; }

        MatchController _controller;
        bool _dragging;
        Vector2 _targetPosition;
        float _targetAngle;
        float _targetScale = 1;

        void Awake()
        {
            Card = GetComponent<CardView>();
            ShowState();
        }

        public void Init(MatchController controller, int id)
        {
            _controller = controller;
            Id = id;
        }

        public void SetContent(UnitView unit, SpellView spell)
        {
            Unit = unit;
            Spell = spell;
        }

        public void SetSelected(bool selected)
        {
            IsSelected = selected;
            ShowState();
        }

        void SetHovered(bool hovered)
        {
            IsHovered = hovered;
            ShowState();
        }

        /// <summary>Thin white edge for hover, thick coloured one for the selected card.</summary>
        void ShowState()
        {
            var state = IsSelected ? Highlight.Selected : IsHovered ? Highlight.Hover : Highlight.None;
            Card.SetGlow(HighlightStyle.ColorOf(state), IsSelected ? 9 : 4);
        }

        public void MoveTo(Vector2 position, float angle, float scale)
        {
            _targetPosition = position;
            _targetAngle = angle;
            _targetScale = scale;
        }

        void Update()
        {
            if (_dragging) return;
            float t = 1 - Mathf.Exp(-GlideSpeed * Time.deltaTime);
            var rect = Card.Rect;
            rect.anchoredPosition = Vector2.Lerp(rect.anchoredPosition, _targetPosition, t);
            rect.localRotation = Quaternion.Slerp(rect.localRotation, Quaternion.Euler(0, 0, _targetAngle), t);
            rect.localScale = Vector3.Lerp(rect.localScale, Vector3.one * _targetScale, t);
        }

        public void OnPointerEnter(PointerEventData eventData) => SetHovered(true);
        public void OnPointerExit(PointerEventData eventData) => SetHovered(false);

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Right) _controller.Inspect(this);
            else if (eventData.button == PointerEventData.InputButton.Left && !eventData.dragging) _controller.ClickCard(this);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || !_controller.SelectCard(this))
            {
                eventData.pointerDrag = null; // Cancels OnDrag and OnEndDrag.
                return;
            }
            _dragging = true;
            SetHovered(false);
            Card.SetRaycastTarget(false);
            transform.SetAsLastSibling();
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * 0.6f;
        }

        public void OnDrag(PointerEventData eventData)
        {
            // Held below the pointer, so the card does not hide the target it is over.
            var grip = eventData.position + Vector2.down * (Screen.height * 0.085f);
            RectTransformUtility.ScreenPointToWorldPointInRectangle(
                (RectTransform)transform.parent, grip, eventData.pressEventCamera, out var world);
            transform.position = world;
            _controller.Hover(eventData.position, eventData.pressEventCamera);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            _dragging = false;
            Card.SetRaycastTarget(true);
            _controller.Drop(eventData.position, eventData.pressEventCamera);
        }
    }
}
