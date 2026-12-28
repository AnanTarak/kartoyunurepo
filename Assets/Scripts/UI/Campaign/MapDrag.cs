using System;
using PatatesJoe.Arena;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PatatesJoe.UI
{
    /// <summary>
    /// The whole screen as a handle for the map: mouse, finger and wheel. The stops are its children, so a drag may also
    /// begin on one of them.
    /// </summary>
    public sealed class MapDrag : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IScrollHandler
    {
        [SerializeField] CampaignCamera view;
        [Tooltip("Units per step of the wheel, as the UI counts them.")]
        [SerializeField] float wheel = 1.5f;

        /// <summary>The player moved the map by hand.</summary>
        public event Action Moved;

        public void OnPointerDown(PointerEventData eventData) => view.Hold();

        public void OnPointerUp(PointerEventData eventData) => view.Release();

        public void OnDrag(PointerEventData eventData)
        {
            view.Drag(view.GroundZ(eventData.position - eventData.delta) - view.GroundZ(eventData.position));
            Moved?.Invoke();
        }

        public void OnScroll(PointerEventData eventData)
        {
            view.Scroll(Mathf.Clamp(eventData.scrollDelta.y, -6, 6) * wheel);
            Moved?.Invoke();
        }

        void OnDisable() => view.Release();
    }
}
