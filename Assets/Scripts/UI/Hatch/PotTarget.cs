using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// Takes every press that is not on a button of the pot scene: click or tap anywhere, Enter and gamepad through the focus.
    /// </summary>
    public sealed class PotTarget : Selectable, ISubmitHandler
    {
        /// <summary>Where on the screen, or null when the press has no place.</summary>
        public event Action<Vector2?> Pressed;

        public override void OnPointerDown(PointerEventData eventData)
        {
            base.OnPointerDown(eventData);
            if (eventData.button == PointerEventData.InputButton.Left) Pressed?.Invoke(eventData.position);
        }

        public void OnSubmit(BaseEventData eventData) => Pressed?.Invoke(null);
    }
}
