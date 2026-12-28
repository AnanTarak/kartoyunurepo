using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>
    /// Looks down on the campaign map and moves along it only, from south to north. Knows no input: MapDrag and the selected
    /// stop tell it where to go. The ends of the map stop it, at every aspect ratio.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CampaignCamera : MonoBehaviour
    {
        const float DesignAspect = 16f / 9f;

        [Tooltip("Vertical field of view at 16:9. Narrower screens see as much to the sides, and more to the north.")]
        [SerializeField] float designFov = 35;
        [Tooltip("First Z of the ground that may come into view: the southern edge of the map.")]
        [SerializeField] float south = -4;
        [Tooltip("Z of the ground in the middle of the picture at the northern end. What lies beyond is fog.")]
        [SerializeField] float north = 184;
        [Tooltip("Seconds of the way to a stop that is chosen by keyboard or gamepad.")]
        [SerializeField, Min(0.01f)] float glideTime = 0.3f;
        [Tooltip("How soon the map comes to rest after a push. Higher is sooner.")]
        [SerializeField, Min(0.1f)] float friction = 4;

        Camera _camera;
        float _focus, _target, _speed;
        bool _gliding, _held;

        /// <summary>Z of the ground in the middle of the picture.</summary>
        public float Focus => _focus;
        public float Min { get; private set; }
        public float Max { get; private set; }
        public Camera View => _camera;

        void Awake()
        {
            _camera = GetComponent<Camera>();
            Fit();
        }

        /// <summary>There at once.</summary>
        public void Jump(float z)
        {
            _gliding = false;
            _speed = 0;
            Place(z);
        }

        public void GlideTo(float z)
        {
            _target = Mathf.Clamp(z, Min, Max);
            _gliding = true;
        }

        /// <summary>From the wheel: the way adds up while it still moves.</summary>
        public void Scroll(float way) => GlideTo((_gliding ? _target : _focus) + way);

        /// <summary>A finger lies on the map: it stands still.</summary>
        public void Hold()
        {
            _held = true;
            _gliding = false;
            _speed = 0;
        }

        public void Drag(float way)
        {
            // Remembered for the push at the end. A finger that rests before it lets go gives none, see LateUpdate.
            _speed = Mathf.Lerp(_speed, way / Mathf.Max(0.001f, Time.unscaledDeltaTime), 0.5f);
            Place(_focus + way);
        }

        public void Release() => _held = false;

        /// <summary>Z of the ground under a point of the screen.</summary>
        public float GroundZ(Vector2 screen)
        {
            var ray = _camera.ScreenPointToRay(screen);
            return ray.direction.y > -0.01f ? Max : ray.origin.z - ray.direction.z * ray.origin.y / ray.direction.y;
        }

        void LateUpdate()
        {
            Fit();
            float step = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float slower = Mathf.Exp(-friction * step);
            if (_gliding)
            {
                Place(Mathf.SmoothDamp(_focus, _target, ref _speed, glideTime, Mathf.Infinity, step));
                if (Mathf.Abs(_target - _focus) > 0.01f) return;
                _gliding = false;
                _speed = 0;
            }
            else if (_held)
            {
                _speed *= slower;
            }
            else
            {
                Place(_focus + _speed * step);
                _speed = Mathf.Abs(_speed) < 0.05f ? 0 : _speed * slower;
            }
        }

        /// <summary>The picture is as wide as at 16:9 on narrower screens too. The southern end of the way follows from what it shows.</summary>
        void Fit()
        {
            float half = Mathf.Tan(designFov * 0.5f * Mathf.Deg2Rad);
            if (_camera.aspect < DesignAspect) half *= DesignAspect / _camera.aspect;
            _camera.fieldOfView = 2 * Mathf.Atan(half) * Mathf.Rad2Deg;

            Min = south + Reach(0) - Reach(0.5f * _camera.fieldOfView);
            Max = north;
            Place(_focus);
        }

        /// <summary>How far north of the camera the ground is hit this many degrees below the middle of the picture.</summary>
        float Reach(float below) => transform.position.y / Mathf.Tan((transform.eulerAngles.x + below) * Mathf.Deg2Rad);

        void Place(float focus)
        {
            _focus = Mathf.Clamp(focus, Min, Max);
            if (_focus != focus) _speed = 0;
            var at = transform.position;
            transform.position = new Vector3(at.x, at.y, _focus - Reach(0));
        }
    }
}
