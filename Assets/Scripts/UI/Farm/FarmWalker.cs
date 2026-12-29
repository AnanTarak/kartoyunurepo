using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PatatesJoe.UI
{
    /// <summary>
    /// The player in the field, seen from inside: walks and looks, nothing else. No jump, no body. While <see cref="Held"/>
    /// it takes no input and the pointer is free for the screens above it.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class FarmWalker : MonoBehaviour
    {
        const float Gravity = -12;

        [SerializeField] Transform eye;
        [SerializeField, Min(0.1f)] float speed = 2.7f;
        [Tooltip("Seconds until it walks at full speed.")]
        [SerializeField, Min(0.01f)] float ease = 0.14f;
        [Tooltip("Degrees per pixel of the mouse, and per second of the stick.")]
        [SerializeField, Min(0)] float mouseTurn = 0.085f;
        [SerializeField, Min(0)] float stickTurn = 130;
        [SerializeField, Range(10, 89)] float steepest = 72;
        [Tooltip("How far the view goes up and down with the steps.")]
        [SerializeField, Min(0)] float bob = 0.022f;

        CharacterController _body;
        Vector3 _home, _eyeHome, _lean;
        Vector2 _velocity;
        float _yaw, _pitch, _steps, _swing, _fall;
        int _ignoreMouse;
        bool _held = true;

        public Transform Eye => eye;
        public float Speed => speed;

        public bool Held
        {
            get => _held;
            set
            {
                _held = value;
                _velocity = Vector2.zero;
                Cursor.lockState = value ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = value;
                // The jump of the pointer to the middle is no look around.
                _ignoreMouse = 2;
            }
        }

        void Awake()
        {
            _body = GetComponent<CharacterController>();
            _home = transform.position;
            _eyeHome = eye.localPosition;
            _yaw = transform.eulerAngles.y;
            _pitch = Mathf.DeltaAngle(0, eye.localEulerAngles.x);
        }

        void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Update()
        {
            if (!_held)
            {
                Look(LookInput());
                Walk(MoveInput(), Time.deltaTime);
            }
            _swing = Mathf.MoveTowards(_swing, Mathf.Clamp01(_velocity.magnitude / speed), Time.deltaTime * 5);
            eye.localPosition = _eyeHome + transform.InverseTransformVector(_lean) + Vector3.up * (Mathf.Sin(_steps * 4.4f) * bob * _swing);
        }

        static Vector2 MoveInput()
        {
            var move = Vector2.zero;
            var keys = Keyboard.current;
            if (keys != null)
            {
                move.x = Sign(keys.dKey.isPressed || keys.rightArrowKey.isPressed, keys.aKey.isPressed || keys.leftArrowKey.isPressed);
                move.y = Sign(keys.wKey.isPressed || keys.upArrowKey.isPressed, keys.sKey.isPressed || keys.downArrowKey.isPressed);
            }
            if (Gamepad.current != null) move += Gamepad.current.leftStick.ReadValue();
            return Vector2.ClampMagnitude(move, 1);

            float Sign(bool plus, bool minus) => (plus ? 1 : 0) - (minus ? 1 : 0);
        }

        /// <summary>Degrees in this frame.</summary>
        Vector2 LookInput()
        {
            var look = Vector2.zero;
            if (_ignoreMouse > 0) _ignoreMouse--;
            else if (Mouse.current != null) look = Mouse.current.delta.ReadValue() * mouseTurn;
            if (Gamepad.current != null) look += Gamepad.current.rightStick.ReadValue() * (stickTurn * Time.deltaTime);
            return look;
        }

        internal void Look(Vector2 degrees)
        {
            _yaw += degrees.x;
            _pitch = Mathf.Clamp(_pitch - degrees.y, -steepest, steepest);
            transform.rotation = Quaternion.Euler(0, _yaw, 0);
            eye.localRotation = Quaternion.Euler(_pitch, 0, 0);
        }

        internal void Walk(Vector2 move, float seconds)
        {
            _velocity = Vector2.MoveTowards(_velocity, move * speed, speed / ease * seconds);
            _fall = _body.isGrounded ? -1 : _fall + Gravity * seconds;
            var before = transform.position;
            _body.Move(transform.TransformVector(new Vector3(_velocity.x, _fall, _velocity.y)) * seconds);
            var way = transform.position - before;
            _steps += new Vector2(way.x, way.z).magnitude;
            // Nothing leads there, but nobody shall fall for ever.
            if (transform.position.y < -4) Place(_home);
        }

        internal void Place(Vector3 at)
        {
            _body.enabled = false;
            transform.position = at;
            _body.enabled = true;
            _fall = 0;
        }

        // ---- Led by a scene ----

        /// <summary>Turns the view gently to a point in the world.</summary>
        public IEnumerator TurnTo(Vector3 point, float seconds, Vector3 lean = default)
        {
            var from = Quaternion.Euler(_pitch, _yaw, 0);
            var leanFrom = _lean;
            var toward = Quaternion.LookRotation(point - (transform.position + _eyeHome + lean));
            for (float t = 0; t < 1; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / Mathf.Max(0.01f, seconds))
            {
                float s = Mathf.SmoothStep(0, 1, t);
                _lean = Vector3.Lerp(leanFrom, lean, s);
                Face(Quaternion.Slerp(from, toward, s));
                yield return null;
            }
            _lean = lean;
            Face(toward);
        }

        /// <summary>Back to standing upright.</summary>
        public IEnumerator Straighten(float seconds)
        {
            var from = _lean;
            for (float t = 0; t < 1; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / Mathf.Max(0.01f, seconds))
            {
                _lean = Vector3.Lerp(from, Vector3.zero, Mathf.SmoothStep(0, 1, t));
                yield return null;
            }
            _lean = Vector3.zero;
        }

        void Face(Quaternion view)
        {
            var angles = view.eulerAngles;
            _yaw = angles.y;
            _pitch = Mathf.DeltaAngle(0, angles.x);
            Look(Vector2.zero);
        }
    }
}
