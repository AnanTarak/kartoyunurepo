using System;
using System.Collections;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>One unit standing in the arena. Moves by code, so it works with an unanimated rig.</summary>
    public sealed class PotatoFigure : MonoBehaviour
    {
        Transform _model;
        GameObject _flames, _poison;
        ShieldBubble _bubble;
        Vector3 _home;
        float _scale = 1;
        float _idlePhase;
        bool _busy;
        bool _flinching;
        float _lift;
        FigureOutline _outline;

        public Highlight Highlight { get; private set; }
        public Vector3 Home => _home;
        public bool IsPoisoned => _poison != null && _poison.activeSelf;
        public bool IsShielded => _bubble != null && _bubble.IsOn;

        /// <summary>True while a move started by an event is still playing.</summary>
        public bool IsBusy => _busy;

        public Vector3 Head => transform.position + Vector3.up * (1.1f * _scale);
        /// <summary>Where attacks leave from and land.</summary>
        public Vector3 Chest => transform.position + Vector3.up * (0.6f * _scale);

        /// <summary>Builds the card's potato, dressed, with its status effects. Call <see cref="Drop"/> to let it land.</summary>
        public static PotatoFigure Spawn(PotatoCardData card, PotatoRig defaultRig, ArenaEffects effects, Transform parent,
            Vector3 home, Quaternion facing, float scale)
        {
            var figure = new GameObject(card.DisplayName).AddComponent<PotatoFigure>();
            figure.transform.SetParent(parent, false);

            var prefab = card.Skin.baseRig != null ? card.Skin.baseRig : defaultRig.gameObject;
            var rig = Instantiate(prefab, figure.transform, false).GetComponent<PotatoRig>();
            rig.ApplySkin(card.Skin);

            figure._scale = scale;
            figure._model = rig.transform;
            figure._home = home;
            figure._idlePhase = home.x;
            figure.transform.localScale = Vector3.one * scale;
            figure.transform.SetPositionAndRotation(home, facing);
            effects.AddStatus(figure);
            return figure;
        }

        internal void SetStatus(GameObject flames, GameObject poison, ShieldBubble bubble)
        {
            _flames = flames;
            _poison = poison;
            _bubble = bubble;
        }

        /// <summary>Lets <see cref="SetHighlight"/> draw a line around the figure.</summary>
        public void AddOutline(Material mask, Material line)
        {
            _outline = gameObject.AddComponent<FigureOutline>();
            _outline.Build(_model, mask, line);
        }

        /// <summary>Hover lifts a little with a thin line, selection rises higher with a thick one.</summary>
        public void SetHighlight(Highlight highlight)
        {
            if (Highlight == highlight) return;
            Highlight = highlight;
            if (_outline != null) _outline.Show(highlight);
        }

        void Update()
        {
            if (_busy) return;
            float breathe = Mathf.Sin(Time.time * 2.5f + _idlePhase) * 0.025f;
            _model.localScale = new Vector3(1 - breathe, 1 + breathe, 1 - breathe);

            _lift = Mathf.Lerp(_lift, HighlightStyle.LiftOf(Highlight), 1 - Mathf.Exp(-14 * Time.deltaTime));
            if (!_flinching) _model.localPosition = Vector3.up * _lift;
        }

        /// <summary>Everything that lasts, as the rules see it now.</summary>
        public void ShowStatus(UnitView unit)
        {
            SetBurning(unit.BurnTurns > 0);
            SetPoisoned(unit.PoisonTurns > 0);
            SetShielded(unit.Shield > 0);
        }

        public void SetBurning(bool burning) { if (_flames != null) _flames.SetActive(burning && !IsSunk); }

        public void SetPoisoned(bool poisoned) { if (_poison != null) _poison.SetActive(poisoned && !IsSunk); }

        /// <summary>Switching it off bursts the bubble.</summary>
        public void SetShielded(bool shielded) { if (_bubble != null) _bubble.Set(shielded && !IsSunk); }

        public void FlashShield() { if (_bubble != null) _bubble.Flash(); }

        public IEnumerator Drop() => Drop(BattleStyle.Plain, null);

        /// <summary>landed is called as it touches the ground.</summary>
        public IEnumerator Drop(BattleStyle.Entrance entrance, Action landed)
        {
            _busy = true;
            yield return Tween.Run(entrance.dropSeconds, t =>
                transform.position = _home + Vector3.up * (entrance.dropHeight * (1 - Tween.EaseIn(t))));
            landed?.Invoke();
            yield return Tween.Run(0.2f, t => Squash(Tween.Arc(t) * entrance.squash));
            _busy = false;
        }

        /// <summary>
        /// Gone at once, so that the blow meets nothing, then back beside its place, and home with a step. Whatever move it was
        /// in ends here. Smoke is up to the caller: gone is called where it was, back where it appears.
        /// </summary>
        public IEnumerator Dodge(float seconds, Vector2 step, Action<Vector3> gone, Action<Vector3> back)
        {
            StopAllCoroutines(); // Its way home after an attack, for example.
            _busy = true;
            _flinching = false;
            gone(Chest);
            transform.localScale = Vector3.zero;
            yield return new WaitForSeconds(seconds);

            _model.localPosition = Vector3.zero;
            _model.localRotation = Quaternion.identity;
            var side = _home + transform.rotation * new Vector3(step.x, 0, -step.y) * _scale;
            transform.position = side;
            back(Chest);
            yield return Tween.Run(0.14f, t => transform.localScale = new Vector3(1.2f - 0.2f * t, 0.7f + 0.3f * Tween.EaseOutBack(t), 1.2f - 0.2f * t) * _scale);
            yield return Tween.Run(0.2f, t => transform.position = Vector3.Lerp(side, _home, Tween.EaseOut(t)) + Vector3.up * (Tween.Arc(t) * 0.35f));
            _busy = false;
        }

        // ---- Held by a show, see ArenaNight ----

        /// <summary>lying: flat on its back, stiff as a board. howl: head thrown back, body stretched.</summary>
        public void Pose(float lying, Quaternion facing, float howl)
        {
            _busy = true;
            transform.SetPositionAndRotation(_home, facing);
            _model.localPosition = Vector3.up * (0.34f * Mathf.Sin(lying * Mathf.PI * 0.5f));
            _model.localRotation = Quaternion.Euler(-88 * lying - 34 * howl, 0, 0);
            Squash(-0.18f * howl);
        }

        public void EndPose(Quaternion facing)
        {
            Pose(0, facing, 0);
            _busy = false;
        }

        /// <summary>A point given for a potato 1 unit tall, where it is now.</summary>
        public Vector3 OnModel(Vector3 point) => _model.TransformPoint(point);

        /// <summary>
        /// Jumps up to the target, high for a slam. Call <see cref="ReturnHome"/> afterwards. A second strike in the same
        /// attack starts from where the figure is.
        /// </summary>
        public IEnumerator Strike(Vector3 target, bool slam)
        {
            _busy = true;
            var from = transform.position;
            var back = from + (_home - target).normalized * (0.35f * _scale);
            var hit = target + (_home - target).normalized * (0.85f * _scale);
            float distance = Vector3.Distance(from, hit);
            float height = slam ? 2.6f : 0.35f + distance * 0.1f;
            yield return Tween.Run(slam ? 0.2f : 0.13f, t =>
            {
                transform.position = Vector3.Lerp(from, back, Tween.EaseOut(t));
                Squash(Tween.EaseOut(t) * (slam ? 0.22f : 0.1f));
            });
            yield return Tween.Run((slam ? 0.26f : 0.12f) + distance * 0.012f, t =>
            {
                transform.position = Vector3.Lerp(back, hit, slam ? t : Tween.EaseIn(t)) + Vector3.up * (Tween.Arc(t) * height);
                Squash(-0.14f * Tween.Arc(t));
            });
            Squash(slam ? 0.3f : 0);
        }

        /// <summary>Above zero flat and wide, below zero tall and thin.</summary>
        void Squash(float amount) => _model.localScale = new Vector3(1 + amount, 1 - amount, 1 + amount);

        public IEnumerator ReturnHome()
        {
            var from = transform.position;
            float distance = Vector3.Distance(from, _home);
            yield return Tween.Run(0.2f + distance * 0.02f, t =>
                transform.position = Vector3.Lerp(from, _home, Tween.EaseOut(t)) + Vector3.up * (Tween.Arc(t) * 0.4f));
            _busy = false;
        }

        /// <summary>Leans back before a throw or a shot. Ends as it lets go.</summary>
        public IEnumerator Aim(Vector3 target, float seconds)
        {
            _busy = true;
            var back = (_home - target).normalized * (0.25f * _scale);
            yield return Tween.Run(seconds, t =>
            {
                transform.position = _home + back * Tween.EaseOut(t);
                _model.localRotation = Quaternion.Euler(-14 * Tween.EaseOut(t), 0, 0);
            });
        }

        /// <summary>Snaps forward after letting go, then settles.</summary>
        public IEnumerator Recover()
        {
            var from = transform.position;
            yield return Tween.Run(0.22f, t =>
            {
                transform.position = Vector3.Lerp(from, _home, Tween.EaseOutBack(t));
                _model.localRotation = Quaternion.Euler(Mathf.Lerp(-14, 0, Tween.EaseOutBack(t)), 0, 0);
            });
            _busy = false;
        }

        public IEnumerator Flinch()
        {
            _flinching = true;
            yield return Tween.Run(0.2f, t =>
                _model.localPosition = Vector3.right * (Mathf.Sin(t * 30) * 0.12f * (1 - t)));
            _flinching = false;
        }

        /// <summary>Looks another way without leaving its place.</summary>
        public IEnumerator TurnTo(Quaternion facing, float seconds)
        {
            var from = transform.rotation;
            yield return Tween.Run(seconds, t => transform.rotation = Quaternion.Slerp(from, facing, Tween.EaseOut(t)));
        }

        /// <summary>A small happy jump on the spot.</summary>
        public IEnumerator Cheer()
        {
            _flinching = true;
            yield return Tween.Run(0.4f, t => _model.localPosition = Vector3.up * (Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2)) * 0.28f * (1 - 0.5f * t)));
            _flinching = false;
        }

        /// <summary>Changes sides: hops to a new slot and turns around.</summary>
        public IEnumerator HopTo(Vector3 home, Quaternion facing)
        {
            _busy = true;
            var from = transform.position;
            var fromFacing = transform.rotation;
            _home = home;
            yield return Tween.Run(0.6f, t =>
            {
                transform.position = Vector3.Lerp(from, home, t) + Vector3.up * (Tween.Arc(t) * 1.8f);
                transform.rotation = Quaternion.Slerp(fromFacing, facing, t);
            });
            _busy = false;
        }

        /// <summary>Under the hot oil. It only leaves the arena when the rules say that it died.</summary>
        public bool IsSunk { get; private set; }
        Quaternion _dry;

        /// <summary>Goes under where it stands. Whatever move it was in ends here.</summary>
        public void Sink()
        {
            if (IsSunk) return;
            StopAllCoroutines();
            Settle();
            SetHighlight(Highlight.None);
            SetBurning(false);
            SetPoisoned(false);
            SetShielded(false);
            IsSunk = _busy = true;
            _dry = transform.rotation;
            StartCoroutine(Sinking());
        }

        IEnumerator Sinking()
        {
            float tilt = Mathf.Sin(_home.x * 7) < 0 ? -24 : 24;
            yield return Tween.Run(0.3f, t =>
            {
                transform.position = _home + new Vector3(0.35f * t, -1.7f * _scale * Tween.EaseIn(t), 0);
                transform.rotation = Quaternion.Euler(0, 0, -tilt * t) * _dry;
            });
            // Deep down, so that its badge leaves the picture as well.
            transform.SetPositionAndRotation(_home + Vector3.down * 60, _dry);
            transform.localScale = Vector3.zero;
        }

        /// <summary>The oil has gone and it still lives.</summary>
        public void Surface()
        {
            if (!IsSunk) return;
            StopAllCoroutines();
            Settle();
            IsSunk = _busy = false;
            transform.SetPositionAndRotation(_home, _dry);
            transform.localScale = Vector3.one * _scale;
        }

        void Settle()
        {
            _flinching = false;
            _model.localPosition = Vector3.zero;
            _model.localRotation = Quaternion.identity;
            Squash(0);
        }

        public IEnumerator Die(DeathStyle style)
        {
            _busy = true;
            SetShielded(false);
            var from = transform.position;
            var away = -transform.forward; // Whatever hit it came from the front.
            switch (style)
            {
                case DeathStyle.Burst:
                    yield return Tween.Run(0.22f, t =>
                        transform.localScale = Vector3.one * (_scale * (1 + 0.45f * Tween.EaseIn(t) + 0.05f * Mathf.Sin(t * 60))));
                    break;
                case DeathStyle.Melt:
                    yield return Tween.Run(0.6f, t =>
                    {
                        float rest = 1 - Tween.EaseIn(t);
                        transform.localScale = new Vector3(1 + 0.7f * t, Mathf.Max(0.02f, rest), 1 + 0.7f * t) * _scale;
                    });
                    break;
                case DeathStyle.FlyOff:
                    yield return Tween.Run(0.6f, t =>
                    {
                        transform.position = from + away * (4 * t) + Vector3.up * (5.5f * Tween.EaseOut(t));
                        _model.localRotation = Quaternion.Euler(-900 * t, 0, 0);
                        transform.localScale = Vector3.one * (_scale * (1 - Tween.EaseIn(t)));
                    });
                    break;
                case DeathStyle.Vanish:
                    yield return Tween.Run(0.16f, t =>
                        transform.localScale = new Vector3(1 - Tween.EaseIn(t), 1 + 0.5f * t, 1 - Tween.EaseIn(t)) * _scale);
                    break;
                default:
                    yield return Tween.Run(0.3f, t => _model.localRotation = Quaternion.Euler(-85 * Tween.EaseIn(t), 0, 0));
                    yield return Tween.Run(0.25f, t => transform.localScale = Vector3.one * (_scale * (1 - Tween.EaseIn(t))));
                    break;
            }
        }
    }
}
