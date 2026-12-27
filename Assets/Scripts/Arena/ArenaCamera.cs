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
        float _shake;

        void Awake()
        {
            _camera = GetComponent<Camera>();
            _restPosition = transform.localPosition;
        }

        public void Shake(float strength) => _shake = Mathf.Max(_shake, strength);

        void LateUpdate()
        {
            float half = Mathf.Tan(designFov * 0.5f * Mathf.Deg2Rad);
            if (_camera.aspect < DesignAspect) half *= DesignAspect / _camera.aspect;
            _camera.fieldOfView = 2 * Mathf.Atan(half) * Mathf.Rad2Deg;

            _shake = Mathf.MoveTowards(_shake, 0, Time.deltaTime * 0.6f);
            var sway = new Vector3(drift.x * Mathf.Sin(Time.unscaledTime * 0.17f), drift.y * Mathf.Sin(Time.unscaledTime * 0.23f));
            transform.localPosition = _restPosition + sway + Random.insideUnitSphere * _shake;
        }
    }
}
