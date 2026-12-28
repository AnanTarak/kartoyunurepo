using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>
    /// Keeps the 16:9 framing visible at any aspect ratio, matching a CanvasScaler set to Expand,
    /// so nothing on the table is cut off.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class ArenaCamera : MonoBehaviour
    {
        const float DesignAspect = 16f / 9f;

        [Tooltip("Vertical field of view at 16:9.")]
        [SerializeField] float designFov = 34;

        [Tooltip("How far the view sways to the side and up, in units. For scenes nobody plays in.")]
        [SerializeField] Vector2 drift;

        Camera _camera;
        Vector3 _restPosition;
        Quaternion _restRotation;
        float _shake;
        // A close shot, and how far the camera is on its way there.
        Vector3 _shotPosition;
        Quaternion _shotRotation = Quaternion.identity;
        float _shotFov, _shotWeight;
        bool _wasAway;

        void Awake()
        {
            _camera = GetComponent<Camera>();
            _restPosition = transform.localPosition;
            _restRotation = transform.localRotation;
        }

        /// <summary>Leaves the place at the table for a shot in the scene. Weight 0 is the table, 1 the shot.</summary>
        public void Frame(Vector3 position, Vector3 lookAt, float fov, float weight)
        {
            _shotPosition = transform.parent != null ? transform.parent.InverseTransformPoint(position) : position;
            _shotRotation = Quaternion.LookRotation(lookAt - position);
            _shotFov = fov;
            _shotWeight = weight;
        }

        /// <summary>Back at the table at once, and still.</summary>
        public void Release() => _shotWeight = _shake = 0;

        public void Shake(float strength) => _shake = Mathf.Max(_shake, strength);

        void LateUpdate()
        {
            float half = Mathf.Tan(Mathf.Lerp(designFov, _shotFov, _shotWeight) * 0.5f * Mathf.Deg2Rad);
            if (_camera.aspect < DesignAspect) half *= DesignAspect / _camera.aspect;
            _camera.fieldOfView = 2 * Mathf.Atan(half) * Mathf.Rad2Deg;

            _shake = Mathf.MoveTowards(_shake, 0, Time.deltaTime * 0.6f);
            var sway = new Vector3(drift.x * Mathf.Sin(Time.unscaledTime * 0.17f), drift.y * Mathf.Sin(Time.unscaledTime * 0.23f));
            transform.localPosition = Vector3.Lerp(_restPosition + sway, _shotPosition, _shotWeight) + Random.insideUnitSphere * _shake;
            if (_shotWeight > 0 || _wasAway) transform.localRotation = Quaternion.Slerp(_restRotation, _shotRotation, _shotWeight);
            _wasAway = _shotWeight > 0;
        }
    }
}
