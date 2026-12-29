using UnityEngine;

namespace PatatesJoe.UI
{
    /// <summary>Patates Joe in the field: breathes, looks at whoever comes near, is lifted up and hops down again.</summary>
    public sealed class FarmJoe : MonoBehaviour
    {
        [SerializeField] Transform model;
        [Tooltip("Height of his face above the ground.")]
        [SerializeField, Min(0)] float face = 0.5f;
        [SerializeField, Min(0)] float liftHeight = 0.42f;
        [Tooltip("Turns to the player from this distance on.")]
        [SerializeField, Min(0)] float notices = 5;

        Vector3 _home, _size;
        float _height, _speed, _wobble;
        bool _lifted;

        public Transform Watches { get; set; }
        public Vector3 Face => transform.position + Vector3.up * face;
        internal bool IsLifted => _lifted;

        void Awake()
        {
            _home = model.localPosition;
            _size = model.localScale;
        }

        /// <summary>The player picks him up.</summary>
        public void Lift() => _lifted = true;

        /// <summary>He jumps out of the hand.</summary>
        public void PutDown()
        {
            if (!_lifted) return;
            _lifted = false;
            _speed = 1.6f;
        }

        public void Hop()
        {
            if (!_lifted && _height <= 0) _speed = 1.9f;
        }

        void Update()
        {
            float step = Time.deltaTime;
            if (_lifted)
            {
                _height = Mathf.Lerp(_height, liftHeight, 1 - Mathf.Exp(-6 * step));
                _speed = 0;
            }
            else if (_height > 0 || _speed > 0)
            {
                _speed -= 9 * step;
                _height += _speed * step;
                if (_height <= 0)
                {
                    _height = _speed = 0;
                    _wobble = 1;
                }
            }
            _wobble = Mathf.MoveTowards(_wobble, 0, step * 2.2f);
            float breathe = Mathf.Sin(Time.time * 2.4f) * 0.018f - Mathf.Sin(_wobble * Mathf.PI * 3) * _wobble * 0.14f;
            model.localPosition = _home + Vector3.up * _height;
            model.localScale = Vector3.Scale(_size, new Vector3(1 - breathe, 1 + breathe, 1 - breathe));

            if (Watches == null) return;
            var way = Watches.position - transform.position;
            way.y = 0;
            if (way.magnitude < notices && way.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(way), 1 - Mathf.Exp(-4 * step));
        }
    }
}
