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
            transform.localPosition = _restPosition + Random.insideUnitSphere * _shake;
        }
    }
}
