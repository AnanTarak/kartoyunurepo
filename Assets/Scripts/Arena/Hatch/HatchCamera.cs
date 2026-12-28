using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>
    /// Carries the camera of the pot scene: rests in front of the pot, creeps in while it charges, and moves aside for the
    /// potato, so that its page fits next to it. Aspect ratio and shaking are the ArenaCamera's work, its child.
    /// </summary>
    public sealed class HatchCamera : MonoBehaviour
    {
        [SerializeField] HatchClock clock;
        [SerializeField] ArenaCamera arenaCamera;
        [SerializeField] Camera view;
        [Tooltip("Seconds the camera takes to follow, roughly.")]
        [SerializeField, Min(0.01f)] float smoothing = 0.2f;

        [Header("When the potato is out")]
        [Tooltip("Where it stands in the picture, from the left and from the bottom. The right 45 percent belong to its page.")]
        [SerializeField] Vector2 heroAt = new Vector2(0.31f, 0.44f);
        [Tooltip("How far away it is, in units.")]
        [SerializeField] float heroDistance = 6.1f;

        Vector3 _rest, _speed;
        float _push;
        Transform _stand;
        float _middle, _back;

        public Camera View => view;

        void Awake() => _rest = transform.position;

        /// <summary>Back in front of the pot.</summary>
        public void Rest() => (_push, _stand) = (0, null);

        /// <summary>Closer to the pot by this many units.</summary>
        public void Push(float units) => _push = units;

        /// <summary>Puts whoever stands here to the left of the page. Middle is the height of its middle above the stand,
        /// back is how much further away than usual the camera stays.</summary>
        public void Show(Transform stand, float middle, float back = 0) => (_stand, _middle, _back) = (stand, middle, back);

        public void Shake(float strength) => arenaCamera.Shake(strength);

        void LateUpdate() => transform.position = Vector3.SmoothDamp(transform.position, Goal, ref _speed, smoothing, Mathf.Infinity, clock.Delta);

        Vector3 Goal
        {
            get
            {
                if (_stand == null) return _rest + transform.forward * _push;
                float distance = heroDistance + _back;
                float high = 2 * distance * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad), wide = high * view.aspect;
                return _stand.position + Vector3.up * _middle - transform.forward * distance
                    + transform.right * ((0.5f - heroAt.x) * wide) + transform.up * ((0.5f - heroAt.y) * high);
            }
        }
    }
}
