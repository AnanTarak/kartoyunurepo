using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>
    /// The pieces of the broken pot. They fly by simple sums instead of physics, so they behave the same at any time scale,
    /// and stay lying where they fall until the next pot.
    /// </summary>
    public sealed class ShardBurst : MonoBehaviour
    {
        const float Gravity = 14, LongestStep = 1 / 60f;
        /// <summary>The pot is this far open in the very first picture, so that a hit-stop shows gaps and not a whole pot.</summary>
        const float Gap = 0.07f;
        /// <summary>Drives pieces off the middle of the stand: that place belongs to the potato.</summary>
        const float Clearing = 16;

        [SerializeField] Transform[] pieces;
        [Tooltip("Half the thickness of a piece lying flat.")]
        [SerializeField] float thickness = 0.07f;
        [Tooltip("The stand is this wide around the pot. Pieces further out fall down to the table.")]
        [SerializeField] float standRadius = 1.12f;
        [Tooltip("Height of the stand above the table.")]
        [SerializeField] float standHeight = 0.8f;

        struct Flight
        {
            public Vector3 Place, Speed, Axis, Outside;
            public Quaternion Turn;
            public float Spin;
            public bool Rests;
        }

        Flight[] _flights;
        (Vector3 place, Quaternion turn)[] _home;

        public bool IsOut { get; private set; }

        void Awake()
        {
            _flights = new Flight[pieces.Length];
            _home = new (Vector3, Quaternion)[pieces.Length];
            for (int i = 0; i < pieces.Length; i++) _home[i] = (pieces[i].localPosition, pieces[i].localRotation);
            if (!IsOut) Gather();
        }

        /// <summary>Back in one piece, and out of sight.</summary>
        public void Gather()
        {
            IsOut = false;
            for (int i = 0; i < pieces.Length; i++)
            {
                pieces[i].localPosition = _home[i].place;
                pieces[i].localRotation = _home[i].turn;
                pieces[i].gameObject.SetActive(false);
            }
        }

        /// <summary>The pot flies apart, away from this point.</summary>
        public void Burst(Vector3 center, float speed)
        {
            Gather();
            IsOut = true;
            for (int i = 0; i < pieces.Length; i++)
            {
                var piece = pieces[i];
                piece.gameObject.SetActive(true);
                var away = piece.position - center;
                _flights[i] = new Flight
                {
                    Place = piece.position + away.normalized * Gap, Turn = piece.rotation,
                    Outside = Quaternion.Inverse(piece.rotation) * new Vector3(away.x, 0, away.z).normalized,
                    Axis = Random.onUnitSphere, Spin = Random.Range(120, 420) * (0.5f + speed * 0.12f),
                    Speed = Away(away, speed) + Vector3.up * (speed * Random.Range(0.35f, 0.75f))
                };
            }
            Place();
        }

        /// <summary>A second blow for pieces that are out already.</summary>
        public void Push(Vector3 center, float speed)
        {
            for (int i = 0; i < _flights.Length; i++)
            {
                _flights[i].Speed += Away(_flights[i].Place - center, speed) + Vector3.up * (speed * Random.Range(0.3f, 0.6f));
                _flights[i].Rests = false;
            }
        }

        /// <summary>Slower towards the camera, so that no piece covers the picture.</summary>
        static Vector3 Away(Vector3 from, float speed)
        {
            from.y *= 0.4f;
            var direction = from.normalized;
            if (direction.z < 0) direction.z *= 0.45f;
            return direction * (speed * Random.Range(0.7f, 1.25f));
        }

        void Update()
        {
            if (!IsOut) return;
            float rest = Mathf.Min(Time.deltaTime, 0.25f);
            for (; rest > 0; rest -= LongestStep) Step(Mathf.Min(rest, LongestStep));
            Place();
        }

        void Place()
        {
            for (int i = 0; i < pieces.Length; i++) pieces[i].SetPositionAndRotation(_flights[i].Place, _flights[i].Turn);
        }

        void Step(float dt)
        {
            var stand = transform.position;
            for (int i = 0; i < _flights.Length; i++)
            {
                ref var f = ref _flights[i];
                if (f.Rests) continue;
                f.Speed += Vector3.down * (Gravity * dt);
                f.Place += f.Speed * dt;
                f.Turn = Quaternion.AngleAxis(f.Spin * dt, f.Axis) * f.Turn;

                var off = f.Place - stand;
                bool onStand = new Vector2(off.x, off.z).magnitude < standRadius && off.y > -standHeight * 0.5f;
                // To the side rather than towards the camera.
                if (onStand) f.Speed += new Vector3(off.x < 0 ? -1 : 1, 0, off.z * 0.5f) * (Clearing * dt);
                float floor = stand.y + thickness - (onStand ? 0 : standHeight);
                if (f.Place.y > floor) continue;
                f.Place.y = floor;
                f.Speed = new Vector3(f.Speed.x * 0.5f, Mathf.Abs(f.Speed.y) * 0.32f, f.Speed.z * 0.5f);
                f.Spin *= 0.45f;
                // Tips over onto its inside or its back, whichever is nearer.
                var outside = f.Turn * f.Outside;
                f.Turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(outside, outside.y > 0 ? Vector3.up : Vector3.down), 0.6f) * f.Turn;
                f.Rests = f.Speed.sqrMagnitude < 0.15f;
            }
        }
    }
}
