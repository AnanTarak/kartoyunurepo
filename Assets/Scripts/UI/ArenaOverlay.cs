using System.Collections;
using System.Collections.Generic;
using PatatesJoe.Arena;
using PatatesJoe.Core;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>UI pinned to the 3D arena: stat badges, floating numbers and the targeting arrow.</summary>
    public sealed class ArenaOverlay : MonoBehaviour
    {
        [SerializeField] ArenaView arena;
        [SerializeField] Camera arenaCamera;
        [SerializeField] UnitBadge badgePrefab;
        [SerializeField] Text popupPrefab;
        [SerializeField] RectTransform arrow;

        readonly Dictionary<int, UnitBadge> _badges = new Dictionary<int, UnitBadge>();
        Canvas _canvas;

        Camera UiCamera => _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;

        void Awake()
        {
            _canvas = GetComponentInParent<Canvas>().rootCanvas;
            arrow.gameObject.SetActive(false);
        }

        void OnEnable() => arena.PopupRequested += ShowPopup;
        void OnDisable() => arena.PopupRequested -= ShowPopup;

        public Vector2 WorldToScreen(Vector3 world) => arenaCamera.WorldToScreenPoint(world);

        public Ray ScreenRay(Vector2 screen) => arenaCamera.ScreenPointToRay(screen);

        public Vector2 ScreenToLocal(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)transform, screen, UiCamera, out var local);
            return local;
        }

        // ---- Badges ----

        public void Render(MatchView view)
        {
            var alive = new HashSet<int>();
            foreach (var player in new[] { view.Self, view.Opponent })
                foreach (var unit in player.Board)
                {
                    if (unit == null) continue;
                    alive.Add(unit.Id);
                    if (!_badges.TryGetValue(unit.Id, out var badge))
                        _badges[unit.Id] = badge = Instantiate(badgePrefab, transform, false);
                    bool ready = unit.CanAttack && player.Side == view.ActiveSide;
                    badge.Show(unit, ready, statusBelow: player == view.Opponent);
                }

            foreach (int id in new List<int>(_badges.Keys))
            {
                if (alive.Contains(id)) continue;
                Destroy(_badges[id].gameObject);
                _badges.Remove(id);
            }
        }

        /// <summary>Null for a unit that is not on the board.</summary>
        internal UnitBadge Badge(int unitId) => _badges.TryGetValue(unitId, out var badge) ? badge : null;

        public void SetForecast(int unitId, string text)
        {
            if (_badges.TryGetValue(unitId, out var badge)) badge.SetForecast(text);
        }

        void LateUpdate()
        {
            float near = arenaCamera.WorldToViewportPoint(arena.Slot(PlayerSide.One, 0).transform.position).z;
            foreach (var pair in _badges)
            {
                bool standing = arena.Figures.TryGetValue(pair.Key, out var figure);
                pair.Value.gameObject.SetActive(standing);
                if (!standing) continue;
                // Towards the camera from the feet, i.e. on the front edge of the pedestal.
                var foot = figure.transform.position + Vector3.back * (0.6f * arena.UnitScale);
                ((RectTransform)pair.Value.transform).anchoredPosition = ScreenToLocal(WorldToScreen(foot));
                // The far row is drawn smaller, and so are its badges, or neighbours would overlap.
                pair.Value.transform.localScale = Vector3.one * Mathf.Min(1, near / arenaCamera.WorldToViewportPoint(foot).z);
            }
        }

        // ---- Popups ----

        void ShowPopup(Vector3 world, string text, Color color) => StartCoroutine(PopupRoutine(world, text, color));

        IEnumerator PopupRoutine(Vector3 world, string text, Color color)
        {
            var popup = Instantiate(popupPrefab, transform, false);
            popup.text = text;
            var start = ScreenToLocal(WorldToScreen(world));
            yield return Tween.Run(0.9f, t =>
            {
                popup.rectTransform.anchoredPosition = start + Vector2.up * (90 * Tween.EaseOut(t));
                popup.transform.localScale = Vector3.one * Mathf.Lerp(1.4f, 1, Tween.EaseOut(t));
                popup.color = new Color(color.r, color.g, color.b, 1 - Tween.EaseIn(t));
            });
            Destroy(popup.gameObject);
        }

        // ---- Arrow ----

        public void ShowArrow(Vector2 fromScreen, Vector2 toScreen)
        {
            var from = ScreenToLocal(fromScreen);
            var delta = ScreenToLocal(toScreen) - from;
            arrow.gameObject.SetActive(true);
            arrow.SetAsLastSibling();
            arrow.anchoredPosition = from;
            arrow.sizeDelta = new Vector2(delta.magnitude, arrow.sizeDelta.y);
            arrow.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }

        public void HideArrow() => arrow.gameObject.SetActive(false);
    }
}
