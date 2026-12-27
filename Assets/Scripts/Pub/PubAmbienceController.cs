using System;
using System.Collections;
using System.Linq;
using PatatesJoe.Audio;
using UnityEngine;
using Random = UnityEngine.Random;

namespace PatatesJoe.Pub
{
    /// <summary>
    /// Every now and then a server walks up to the table, leaves a pint, and later fetches it again. Knows nothing about
    /// the match: no rules, turns or input. The pub has no colliders, so it cannot get in the way of the pointer either.
    /// </summary>
    public sealed class PubAmbienceController : MonoBehaviour
    {
        [Serializable]
        public sealed class PintSpot
        {
            [Tooltip("Where the pint stands on the table.")]
            public Transform place;
            [Tooltip("Way from the bar to the table. The server stops at the last point.")]
            public Transform[] route;

            [NonSerialized] public GameObject Pint;
            [NonSerialized] public float FetchAt;
        }

        [SerializeField] PubNpc server;
        [SerializeField] GameObject pintPrefab;
        [SerializeField] PintSpot[] spots = new PintSpot[0];

        [Header("Pace, in seconds. Picked at random between X and Y.")]
        [SerializeField] Vector2 firstVisit = new Vector2(10, 18);
        [SerializeField] Vector2 pauseBetweenVisits = new Vector2(20, 40);
        [Tooltip("How long a pint stays before the server may fetch it.")]
        [SerializeField] Vector2 pintStays = new Vector2(25, 50);
        [Tooltip("In units of the pub. Its scale is added by itself.")]
        [SerializeField, Min(0.1f)] float walkSpeed = 7;

        [Header("Sounds, optional")]
        [SerializeField] AudioClip putDownClip;
        [SerializeField] AudioClip pickUpClip;
        [SerializeField, Range(0, 1)] float volume = 0.5f;

        AudioSource _audio;
        Vector3 _home;
        Quaternion _homeRotation;

        public event Action<Transform> PintServed;
        public event Action<Transform> PintTaken;

        public int PintsOnTable => spots.Count(s => s.Pint != null);
        /// <summary>The server is on its way.</summary>
        public bool Visiting { get; private set; }

        void Awake()
        {
            _home = server.transform.position;
            _homeRotation = server.transform.rotation;
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
        }

        void OnEnable() => StartCoroutine(Loop());

        void OnDisable()
        {
            // Switched off mid-walk: put the server back, so the next start is clean.
            StopAllCoroutines();
            Visiting = false;
            if (server == null) return; // The scene is closing.
            server.Walking = server.Carrying = false;
            server.Reach = 0;
            server.transform.SetPositionAndRotation(_home, _homeRotation);
            foreach (Transform held in server.Hand) Destroy(held.gameObject);
        }

        IEnumerator Loop()
        {
            yield return new WaitForSeconds(Random.Range(firstVisit.x, firstVisit.y));
            while (true)
            {
                yield return Visit();
                yield return new WaitForSeconds(Random.Range(pauseBetweenVisits.x, pauseBetweenVisits.y));
            }
        }

        /// <summary>Fetches a pint that stood long enough, else brings one to a free spot. Skips the visit if there is neither.</summary>
        IEnumerator Visit()
        {
            var spot = spots.FirstOrDefault(s => s.Pint != null && Time.time >= s.FetchAt);
            bool fetch = spot != null;
            if (!fetch)
            {
                var free = spots.Where(s => s.Pint == null).ToArray();
                if (free.Length == 0) yield break;
                spot = free[Random.Range(0, free.Length)];
            }

            Visiting = true;
            GameObject carried = fetch ? null : Hold(Instantiate(pintPrefab));
            yield return Walk(spot.route.Select(p => p.position).ToArray());
            yield return Turn(spot.place.position);
            yield return Lean(0, 1);

            if (fetch)
            {
                carried = Hold(spot.Pint);
                spot.Pint = null;
                Play(pickUpClip);
                PintTaken?.Invoke(spot.place);
            }
            else
            {
                carried.transform.SetParent(spot.place, true);
                yield return Glide(carried.transform);
                spot.Pint = carried;
                spot.FetchAt = Time.time + Random.Range(pintStays.x, pintStays.y);
                carried = null;
                server.Carrying = false;
                Play(putDownClip);
                PintServed?.Invoke(spot.place);
            }

            yield return Lean(1, 0);
            yield return Walk(spot.route.Reverse().Skip(1).Select(p => p.position).Append(_home).ToArray());
            if (carried != null) Destroy(carried);
            server.Carrying = false;
            for (float t = 0; t < 1; t += Time.deltaTime * 2)
            {
                server.transform.rotation = Quaternion.Slerp(server.transform.rotation, _homeRotation, t);
                yield return null;
            }
            server.transform.rotation = _homeRotation;
            Visiting = false;
        }

        GameObject Hold(GameObject pint)
        {
            pint.transform.SetParent(server.Hand, false);
            pint.transform.localPosition = Vector3.zero;
            pint.transform.localRotation = Quaternion.identity;
            server.Carrying = true;
            return pint;
        }

        /// <summary>The last bit from the hand to the exact place.</summary>
        static IEnumerator Glide(Transform pint)
        {
            var from = pint.localPosition;
            var turn = pint.localRotation;
            for (float t = 0; t < 1; t += Time.deltaTime * 4)
            {
                pint.localPosition = Vector3.Lerp(from, Vector3.zero, Mathf.SmoothStep(0, 1, t));
                pint.localRotation = Quaternion.Slerp(turn, Quaternion.identity, t);
                yield return null;
            }
            pint.localPosition = Vector3.zero;
            pint.localRotation = Quaternion.identity;
            pint.localScale = Vector3.one;
        }

        IEnumerator Walk(Vector3[] points)
        {
            server.Walking = true;
            var body = server.transform;
            float scale = body.lossyScale.x;
            foreach (var point in points)
                while ((body.position - point).sqrMagnitude > 0.0001f)
                {
                    float step = walkSpeed * scale * Time.deltaTime;
                    var direction = point - body.position;
                    body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(Flat(direction)), 1 - Mathf.Exp(-7 * Time.deltaTime));
                    body.position = Vector3.MoveTowards(body.position, point, step);
                    server.Walked(Mathf.Min(step, direction.magnitude) / scale);
                    yield return null;
                }
            server.Walking = false;
        }

        IEnumerator Turn(Vector3 towards)
        {
            var body = server.transform;
            var from = body.rotation;
            var to = Quaternion.LookRotation(Flat(towards - body.position));
            for (float t = 0; t < 1; t += Time.deltaTime * 3)
            {
                body.rotation = Quaternion.Slerp(from, to, t);
                yield return null;
            }
            body.rotation = to;
        }

        IEnumerator Lean(float from, float to)
        {
            for (float t = 0; t < 1; t += Time.deltaTime * 1.6f)
            {
                server.Reach = Mathf.Lerp(from, to, Mathf.SmoothStep(0, 1, t));
                yield return null;
            }
            server.Reach = to;
            yield return new WaitForSeconds(0.15f);
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0;
            return v.sqrMagnitude > 0.0001f ? v : Vector3.forward;
        }

        void Play(AudioClip clip)
        {
            if (clip != null) _audio.PlayOneShot(clip, volume * GameVolume.EffectsGain);
        }
    }
}
