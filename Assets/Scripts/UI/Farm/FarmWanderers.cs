using System.Collections;
using System.Collections.Generic;
using PatatesJoe.Arena;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace PatatesJoe.UI
{
    /// <summary>
    /// The potatoes of the player stroll through the field when it is only a place to visit: they walk, stop, look around, hop,
    /// turn to each other and to the player. Everything they need they find themselves; nothing knows about them. They have no
    /// colliders, so they can never be in the player's way: they step aside instead.
    /// </summary>
    public sealed class FarmWanderers : MonoBehaviour
    {
        const int IgnoreRaycast = 2;

        [SerializeField] ProgressionRules progression;
        [SerializeField] FarmGround ground;
        [Tooltip("So many at once. A player who owns more meets others on every visit.")]
        [SerializeField, Min(0)] int most = 12;
        [Header("Looks")]
        [Tooltip("Of the card's model. Patates Joe has 0.68.")]
        [SerializeField, Min(0.1f)] float size = 0.6f;
        [Tooltip("How much they differ in size and in tempo.")]
        [SerializeField, Range(0, 0.5f)] float variety = 0.12f;
        [Tooltip("Beyond this distance from the player they throw no shadow.")]
        [SerializeField, Min(0)] float shadowsUpTo = 13;
        [Header("Tempo")]
        [SerializeField, Min(0.05f)] float speed = 0.62f;
        [Tooltip("Seconds of a rest, from-to.")]
        [SerializeField] Vector2 rest = new Vector2(1.2f, 4.5f);
        [Tooltip("Length of a walk, from-to.")]
        [SerializeField] Vector2 walk = new Vector2(1.2f, 5);
        [Tooltip("Upwards, in metres per second.")]
        [SerializeField, Min(0)] float hop = 1.7f;
        [Header("Company")]
        [Tooltip("Turns to the player and hops when he comes this near, then not again for a while.")]
        [SerializeField, Min(0)] float greetsAt = 2.4f;
        [SerializeField] Vector2 greetsAgainAfter = new Vector2(14, 26);
        [Tooltip("Steps aside when he comes this near.")]
        [SerializeField, Min(0)] float makesRoomAt = 1;
        [Tooltip("Two that rest this near to each other may have a chat.")]
        [SerializeField, Min(0)] float chatsAt = 2.2f;
        [Tooltip("From the middle of one to the middle of the next.")]
        [SerializeField, Min(0)] float apart = 0.72f;
        [Header("Kept free, in metres around")]
        [SerializeField, Min(0)] float aroundJoe = 2;
        [SerializeField, Min(0)] float aroundTheDoor = 1.5f;
        [SerializeField, Min(0)] float aroundPotatoes = 0.5f;

        internal enum Mood { Resting, Walking, Greeting, Chatting }

        internal sealed class Wanderer
        {
            public PotatoCardData Card;
            public Transform Root, Model;
            public Renderer[] Renderers;
            public Vector3 Size;
            public Vector2 At;
            public bool HasShadow = true;
            internal Mood Mood;
            internal Vector2 Goal;
            internal Wanderer Partner;
            internal float Pace, Phase, Yaw, Looks, Left, NextGlance, GreetsFrom, Speed, Stride, Lift, Rise, Wobble;
            internal int Hops;
        }

        readonly List<Wanderer> _wanderers = new List<Wanderer>();
        FarmWalker _player;
        FarmPotato[] _potatoes = new FarmPotato[0];
        Vector2[] _potatoesAt = new Vector2[0];
        Vector2 _joe, _door, _playerAt;
        float _time;

        internal IReadOnlyList<Wanderer> All => _wanderers;
        internal int Most { get => most; set => most = value; }
        internal FarmGround Ground => ground;
        internal float Apart => apart;
        /// <summary>Everybody who comes today is there.</summary>
        internal bool IsReady { get; private set; }

        IEnumerator Start()
        {
            var farm = FindAnyObjectByType<FarmController>();
            // The first meeting is with Joe alone.
            if (!SaveSlots.Run.introDone || farm == null || ground == null || ground.IsEmpty || progression == null)
            {
                IsReady = true;
                enabled = false;
                yield break;
            }
            _player = farm.Walker;
            _playerAt = Flat(_player.transform.position);
            _joe = Flat(farm.Joe.transform.position);
            _door = Flat(farm.Door.position);
            _potatoes = farm.Potatoes;
            _potatoesAt = new Vector2[_potatoes.Length];
            for (int i = 0; i < _potatoes.Length; i++) _potatoesAt[i] = Flat(_potatoes[i].transform.position);

            var guests = Owned();
            for (int i = 0; i < guests.Count && _wanderers.Count < most; i++)
            {
                // Any of those that are left, so that it is never the same company.
                int pick = Random.Range(i, guests.Count);
                (guests[i], guests[pick]) = (guests[pick], guests[i]);
                if (!FindPlace(out var at)) break;
                Add(guests[i], at);
                if (i % 2 == 1) yield return null; // The screen is still black: no need to hold it up.
            }
            IsReady = true;
        }

        List<PotatoCardData> Owned()
        {
            var owned = new List<PotatoCardData>();
            if (progression.Collection == null) return owned;
            var unlocks = GameFlow.Progress(progression).Unlocks;
            foreach (var unit in progression.Collection.Units)
                if (unit != null && !unit.IsStoryCard && unit.Skin.baseRig != null && unlocks.IsUnlocked(unit)) owned.Add(unit);
            return owned;
        }

        /// <summary>Free, not before the player's nose, and not on top of anybody.</summary>
        bool FindPlace(out Vector2 at)
        {
            for (int tries = 0; tries < 400; tries++)
            {
                at = ground.MiddleOf(Random.Range(0, ground.Width), Random.Range(0, ground.Depth));
                if (!ground.IsFree(at) || IsKeptFree(at) || Vector2.Distance(at, _playerAt) < 2.5f) continue;
                // They spread out as long as there is room.
                if (NearestTo(at, null) > Mathf.Max(apart * 1.2f, 2.4f * (1 - tries / 200f))) return true;
            }
            at = default;
            return false;
        }

        void Add(PotatoCardData card, Vector2 at)
        {
            var root = new GameObject(card.DisplayName).transform;
            root.SetParent(transform, false);
            var model = Instantiate(card.Skin.baseRig, root, false);
            if (model.TryGetComponent(out PotatoRig rig)) rig.ApplySkin(card.Skin);
            foreach (var part in root.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = IgnoreRaycast;
            foreach (var collider in root.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            var one = new Wanderer
            {
                Card = card,
                Root = root,
                Model = model.transform,
                Renderers = root.GetComponentsInChildren<Renderer>(true),
                Size = model.transform.localScale * (size * Random.Range(1 - variety * 0.5f, 1 + variety * 0.5f)),
                At = at,
                Pace = Random.Range(1 - variety * 2, 1 + variety * 2),
                Phase = Random.value * 10,
                Yaw = Random.Range(0, 360f),
                Left = Random.Range(0, rest.y)
            };
            one.Looks = one.Yaw;
            _wanderers.Add(one);
            Show(one);
        }

        void Update() => Step(Mathf.Min(Time.deltaTime, 0.1f));

        /// <summary>Time goes by for all of them.</summary>
        internal void Step(float seconds)
        {
            if (_player == null) return;
            _time += seconds;
            _playerAt = Flat(_player.transform.position);
            foreach (var one in _wanderers)
            {
                Decide(one, seconds);
                Move(one, seconds);
                Show(one);
            }
        }

        // ---- What they do ----

        void Decide(Wanderer one, float seconds)
        {
            one.Left -= seconds;
            float toPlayer = Vector2.Distance(one.At, _playerAt);
            if (toPlayer < makesRoomAt && one.Mood != Mood.Walking && StepAside(one)) return;
            // Not while he is talking to somebody else.
            if (toPlayer < greetsAt && _time > one.GreetsFrom && !_player.Held)
            {
                Leave(one);
                one.Mood = Mood.Greeting;
                one.Left = Random.Range(1.4f, 2.4f);
                one.Hops = 2;
                one.GreetsFrom = _time + Random.Range(greetsAgainAfter.x, greetsAgainAfter.y);
                return;
            }

            switch (one.Mood)
            {
                case Mood.Greeting:
                    one.Looks = YawTo(one.At, _playerAt);
                    if (one.Left < 0) Rest(one);
                    break;
                case Mood.Chatting:
                    one.Looks = YawTo(one.At, one.Partner.At);
                    if (one.Hops == 0 && Random.value < seconds * 0.25f) one.Hops = 1;
                    if (one.Left < 0) Rest(one);
                    break;
                case Mood.Resting:
                    if (one.Left < 0) GoOn(one);
                    else if (_time > one.NextGlance)
                    {
                        one.Looks = one.Yaw + Random.Range(-70f, 70f);
                        one.NextGlance = _time + Random.Range(0.8f, 2.6f) / one.Pace;
                    }
                    break;
            }
        }

        /// <summary>The rest is over: a hop, a chat, or somewhere else.</summary>
        void GoOn(Wanderer one)
        {
            float mood = Random.value;
            if (mood < 0.14f)
            {
                one.Hops = Random.Range(1, 3);
                Rest(one);
                return;
            }
            if (mood < 0.4f)
                foreach (var other in _wanderers)
                {
                    if (other == one || other.Mood != Mood.Resting || Vector2.Distance(one.At, other.At) > chatsAt) continue;
                    (one.Partner, other.Partner) = (other, one);
                    one.Mood = other.Mood = Mood.Chatting;
                    one.Left = other.Left = Random.Range(2.5f, 6);
                    return;
                }
            // Far from the player they tend to come nearer, or he would walk through an empty field.
            float now = Vector2.Distance(one.At, _playerAt);
            for (int tries = 0; tries < 14; tries++)
            {
                float turn = Random.Range(0, 2 * Mathf.PI);
                var goal = one.At + new Vector2(Mathf.Sin(turn), Mathf.Cos(turn)) * Random.Range(walk.x, walk.y);
                if (tries < 7 && now > 8 && Vector2.Distance(goal, _playerAt) > now) continue;
                if (Go(one, goal)) return;
            }
            Rest(one);
        }

        /// <summary>Away from the player, the straighter the better. False when it is cornered: then he walks through.</summary>
        bool StepAside(Wanderer one)
        {
            var away = one.At - _playerAt;
            float turn = away.sqrMagnitude > 0.0001f ? Mathf.Atan2(away.x, away.y) : Random.Range(0, 2 * Mathf.PI);
            for (int tries = 0; tries < 26; tries++)
            {
                // Up to a right angle to either side; with little room a shorter way has to do.
                int fan = tries % 13;
                float aside = turn + (fan % 2 == 0 ? 1 : -1) * ((fan + 1) / 2) * 0.26f;
                if (!Go(one, one.At + new Vector2(Mathf.Sin(aside), Mathf.Cos(aside)) * (tries < 13 ? 1.3f : 0.7f))) continue;
                one.Partner = null;
                return true;
            }
            return false;
        }

        bool Go(Wanderer one, Vector2 goal)
        {
            if (!ground.IsClear(one.At, goal) || IsKeptFree(one.At, goal) || NearestTo(goal, one) < apart) return false;
            one.Goal = goal;
            one.Mood = Mood.Walking;
            return true;
        }

        void Rest(Wanderer one)
        {
            Leave(one);
            one.Mood = Mood.Resting;
            one.Left = Random.Range(rest.x, rest.y) / one.Pace;
            one.NextGlance = _time + Random.Range(0.3f, 1.2f);
        }

        /// <summary>Ends a chat for both.</summary>
        void Leave(Wanderer one)
        {
            var partner = one.Partner;
            one.Partner = null;
            if (partner == null || partner.Partner != one) return;
            partner.Partner = null;
            if (partner.Mood == Mood.Chatting)
            {
                partner.Mood = Mood.Resting;
                partner.Left = Random.Range(0.3f, 1.5f);
            }
        }

        // ---- How they do it ----

        void Move(Wanderer one, float seconds)
        {
            float wanted = 0;
            if (one.Mood == Mood.Walking)
            {
                one.Looks = YawTo(one.At, one.Goal);
                // First it turns, then it walks.
                float ahead = Mathf.Cos(Mathf.DeltaAngle(one.Yaw, one.Looks) * Mathf.Deg2Rad);
                bool hurries = Vector2.Distance(one.At, _playerAt) < makesRoomAt * 1.5f;
                wanted = speed * one.Pace * (hurries ? 2 : 1) * Mathf.Clamp01(ahead * 1.4f - 0.4f);
            }
            one.Speed = Mathf.MoveTowards(one.Speed, wanted, seconds * 2.5f);
            if (one.Mood == Mood.Walking)
            {
                var next = Vector2.MoveTowards(one.At, one.Goal, one.Speed * seconds);
                // The way was looked over in steps, which may miss the corner of something.
                if (!ground.IsFree(next) || IsTaken(one, next)) Rest(one);
                else
                {
                    one.Stride += Vector2.Distance(one.At, next);
                    one.At = next;
                    if (Vector2.Distance(next, one.Goal) < 0.02f) Rest(one);
                }
            }
            float turned = Mathf.DeltaAngle(one.Yaw, one.Looks);
            one.Yaw += turned * (1 - Mathf.Exp(-5 * one.Pace * seconds));

            if (one.Lift > 0 || one.Rise > 0)
            {
                one.Rise -= 9 * seconds;
                one.Lift += one.Rise * seconds;
                if (one.Lift > 0) return;
                one.Lift = one.Rise = 0;
                one.Wobble = 1;
            }
            else if (one.Hops > 0 && one.Wobble < 0.6f && Mathf.Abs(turned) < 40)
            {
                one.Hops--;
                one.Rise = hop * Random.Range(0.85f, 1.1f);
            }
            one.Wobble = Mathf.MoveTowards(one.Wobble, 0, seconds * 2.4f);
        }

        void Show(Wanderer one)
        {
            // They have no legs to speak of: from one foot to the other, like penguins.
            float step = one.Stride / (size * 0.42f) * Mathf.PI, going = Mathf.Clamp01(one.Speed / speed);
            float bounce = Mathf.Abs(Mathf.Sin(step)) * 0.05f * going;
            float breathe = Mathf.Sin(_time * 2.4f * one.Pace + one.Phase) * 0.018f * (1 - going) - Mathf.Sin(one.Wobble * Mathf.PI * 3) * one.Wobble * 0.12f;
            one.Root.SetPositionAndRotation(new Vector3(one.At.x, ground.HeightAt(one.At) + one.Lift + bounce, one.At.y), Quaternion.Euler(0, one.Yaw, 0));
            one.Model.localRotation = Quaternion.Euler(4 * going, 0, Mathf.Sin(step) * 7 * going);
            one.Model.localScale = Vector3.Scale(one.Size, new Vector3(1 - breathe, 1 + breathe, 1 - breathe));

            bool shadow = Vector2.Distance(one.At, _playerAt) < shadowsUpTo;
            if (shadow == one.HasShadow) return;
            one.HasShadow = shadow;
            foreach (var renderer in one.Renderers) renderer.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        // ---- Where nobody may be ----

        /// <summary>By somebody it would walk into. Whoever is too near already may still walk away.</summary>
        bool IsTaken(Wanderer one, Vector2 next)
        {
            foreach (var other in _wanderers)
                if (other != one && Nears(other.At, apart)) return true;
            return Nears(_playerAt, makesRoomAt * 0.8f);

            bool Nears(Vector2 point, float radius)
            {
                float then = Vector2.Distance(point, next);
                return then < radius && then < Vector2.Distance(point, one.At);
            }
        }

        float NearestTo(Vector2 at, Wanderer except)
        {
            float nearest = float.MaxValue;
            foreach (var other in _wanderers)
                if (other != except) nearest = Mathf.Min(nearest, Vector2.Distance(other.At, at));
            return nearest;
        }

        bool IsKeptFree(Vector2 at) => IsKeptFree(at, at);

        /// <summary>The way leads past Joe, the door or a potato that lies there, nearer than it should.</summary>
        bool IsKeptFree(Vector2 from, Vector2 to)
        {
            if (Distance(_joe) < aroundJoe || Distance(_door) < aroundTheDoor) return true;
            for (int i = 0; i < _potatoesAt.Length; i++)
                if (!_potatoes[i].Taken && Distance(_potatoesAt[i]) < aroundPotatoes) return true;
            return false;

            float Distance(Vector2 point)
            {
                var way = to - from;
                float along = way.sqrMagnitude > 0 ? Mathf.Clamp01(Vector2.Dot(point - from, way) / way.sqrMagnitude) : 0;
                return Vector2.Distance(point, from + way * along);
            }
        }

        static Vector2 Flat(Vector3 at) => new Vector2(at.x, at.z);

        static float YawTo(Vector2 from, Vector2 to) => Mathf.Atan2(to.x - from.x, to.y - from.y) * Mathf.Rad2Deg;
    }
}
