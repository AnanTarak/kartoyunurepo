using PatatesJoe.Arena;
using PatatesJoe.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PatatesJoe.UI
{
    /// <summary>
    /// Full-screen surface behind the other UI. Finds what is under the pointer (3D card, figure or the opponent's
    /// plaque) and reports hovering, clicks and drags from the player's units to the controller. The left button plays,
    /// the right one only asks what something is.
    /// </summary>
    public sealed class BoardInput : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler,
        IPointerClickHandler, IPointerMoveHandler, IPointerExitHandler
    {
        [SerializeField] MatchController controller;
        [SerializeField] ArenaView arena;
        [SerializeField] ArenaOverlay overlay;
        [SerializeField] BoardRowView playerRow;
        [SerializeField] BoardRowView opponentRow;
        [SerializeField] PlayerPlaque opponentPlaque;

        int _attackerSlot;

        /// <summary>An attack arrow is being drawn.</summary>
        internal bool IsDragging { get; private set; }

        internal Ray RayAt(Vector2 screen) => overlay.ScreenRay(screen);

        public HoverTarget Pick(Vector2 screen, Camera uiCamera)
        {
            var target = HoverTarget.Nothing;
            target.Board = screen.y > Screen.height * 0.25f; // Above the hand.
            var enemy = controller.Acting == PlayerSide.One ? opponentPlaque : controller.Hud.PlayerPlaque;
            target.OpponentPlayer = RectTransformUtility.RectangleContainsScreenPoint(enemy.Rect, screen, uiCamera);
            if (!target.OpponentPlayer && TryPickSlot(screen, out var side, out int slot))
            {
                target.Side = side;
                target.Slot = slot;
            }
            return target;
        }

        bool TryPickSlot(Vector2 screen, out PlayerSide side, out int slot)
        {
            // A figure may stand in front of a card, so it goes first.
            if (TryPickArenaSlot(screen, out side, out slot)) return true;
            var ray = overlay.ScreenRay(screen);
            side = PlayerSide.One;
            if (playerRow.TryPick(ray, out slot)) return true;
            side = PlayerSide.Two;
            return opponentRow.TryPick(ray, out slot);
        }

        bool TryPickArenaSlot(Vector2 screen, out PlayerSide side, out int slot)
        {
            side = default;
            slot = -1;
            float best = float.MaxValue;
            foreach (var candidate in new[] { PlayerSide.One, PlayerSide.Two })
                for (int i = 0; i < arena.SlotCount; i++)
                {
                    // Distance to the standing figure, from its feet to its head.
                    var ground = arena.Slot(candidate, i).transform.position;
                    var feet = overlay.WorldToScreen(ground);
                    var head = overlay.WorldToScreen(ground + Vector3.up * arena.UnitScale);
                    float radius = Vector2.Distance(feet, overlay.WorldToScreen(ground + Vector3.right * (0.8f * arena.UnitScale)));
                    float distance = DistanceToSegment(screen, feet, head);
                    if (distance > radius || distance >= best) continue;
                    best = distance;
                    side = candidate;
                    slot = i;
                }
            return slot >= 0;
        }

        static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            float t = Mathf.Clamp01(Vector2.Dot(point - a, b - a) / Mathf.Max(0.001f, (b - a).sqrMagnitude));
            return Vector2.Distance(point, Vector2.Lerp(a, b, t));
        }

        // ---- Hover and click ----

        public void OnPointerMove(PointerEventData eventData)
        {
            if (!eventData.dragging) controller.Hover(eventData.position, eventData.enterEventCamera);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!eventData.dragging) controller.EndHover();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Right) controller.InspectBoard(eventData.position, eventData.pressEventCamera);
            else if (eventData.button == PointerEventData.InputButton.Left && !eventData.dragging) controller.ClickBoard(eventData.position, eventData.pressEventCamera);
        }

        // ---- Attack drag ----

        public void OnBeginDrag(PointerEventData eventData)
        {
            var from = Pick(eventData.pressPosition, eventData.pressEventCamera);
            if (eventData.button != PointerEventData.InputButton.Left || from.Slot < 0 || from.Side != controller.Acting || !controller.SelectAttacker(from.Slot))
            {
                eventData.pointerDrag = null;
                return;
            }
            _attackerSlot = from.Slot;
            IsDragging = true;
        }

        public void OnDrag(PointerEventData eventData)
        {
            controller.Hover(eventData.position, eventData.pressEventCamera);
            overlay.ShowArrow(
                overlay.WorldToScreen(arena.Slot(controller.Acting, _attackerSlot).transform.position + Vector3.up * (0.6f * arena.UnitScale)),
                eventData.position);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            IsDragging = false;
            overlay.HideArrow();
            controller.Drop(eventData.position, eventData.pressEventCamera);
        }
    }
}
