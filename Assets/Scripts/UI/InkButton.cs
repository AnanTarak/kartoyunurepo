using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// A button cut out of ink: dark edge, coloured rim and a face that sinks into the edge when pressed. Keyboard and
    /// gamepad focus is a frame around it, so it cannot be mistaken for the pointer resting on it.
    /// </summary>
    public sealed class InkButton : Button
    {
        [Serializable]
        public struct Look
        {
            public Color face;
            public Color rim;
            public Color label;
        }

        [SerializeField] Look normal;
        [SerializeField] Look hover;
        [SerializeField] Look pressed;
        [SerializeField] Look disabled;
        [Header("Parts")]
        [SerializeField] Graphic face;
        [SerializeField] Graphic rim;
        [SerializeField] Graphic label;
        [Tooltip("Rim, face and label. Moves down while pressed.")]
        [SerializeField] RectTransform content;
        [SerializeField] float sink = 4;
        [SerializeField] GameObject focusFrame;

        bool _pointerOver;
        bool _focusByPointer;

        public bool ShowsFocus => focusFrame.activeSelf;

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            if (face == null) return; // Still being built.
            // Behind a dialog the whole screen is blocked. That says nothing about this button, so it keeps its colours.
            var look = state == SelectionState.Disabled && !interactable ? disabled
                : state == SelectionState.Pressed ? pressed
                : _pointerOver || state == SelectionState.Highlighted ? hover : normal;
            face.color = look.face;
            rim.color = look.rim;
            label.color = look.label;
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, state == SelectionState.Pressed ? -sink : 0);
            focusFrame.SetActive(state == SelectionState.Selected && !_focusByPointer);
        }

        public override void OnPointerEnter(PointerEventData eventData)
        {
            _pointerOver = true;
            base.OnPointerEnter(eventData);
        }

        public override void OnPointerExit(PointerEventData eventData)
        {
            _pointerOver = false;
            base.OnPointerExit(eventData);
        }

        public override void OnSelect(BaseEventData eventData)
        {
            _focusByPointer = eventData is PointerEventData;
            base.OnSelect(eventData);
        }

        protected override void OnDisable()
        {
            _pointerOver = false;
            base.OnDisable();
        }
    }
}
