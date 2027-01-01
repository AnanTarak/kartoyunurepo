using System;
using System.Collections;
using PatatesJoe.Arena;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    public enum StopState { Locked, Next, Won }

    /// <summary>
    /// A stop on the map: numbered medallion that stays at its place in the 3D world. A locked one can be looked at with the
    /// keyboard, but not opened; that is up to <see cref="CampaignController"/>. The stop of a boss is larger, red, and wears a
    /// crown in every state.
    /// </summary>
    public sealed class CampaignStop : Button
    {
        [Serializable]
        public struct Look
        {
            public Color rim, face, number;
        }

        [Header("One look per state: locked, next, won")]
        [SerializeField] Look[] looks = new Look[3];
        [Header("Parts")]
        [SerializeField] RectTransform body;
        [SerializeField] Graphic rim;
        [SerializeField] Graphic face;
        [SerializeField] Text number;
        [SerializeField] GameObject wonMark;
        [SerializeField] GameObject padlock;
        [Tooltip("Grows and fades around the stop the player has to win next.")]
        [SerializeField] Graphic pulse;
        [SerializeField] GameObject focusFrame;
        [Header("A boss waits here")]
        [Tooltip("Locked, next, won, as above.")]
        [SerializeField] Look[] bossLooks = new Look[3];
        [Tooltip("Times the size of a plain stop.")]
        [SerializeField, Min(1)] float bossSize = 1.5f;
        [Tooltip("Of the crown: locked, next, won.")]
        [SerializeField] Color[] bossMarkColors = { new Color(0.72f, 0.6f, 0.6f), Color.white, new Color(0.92f, 0.84f, 0.8f) };
        [SerializeField] Graphic bossMark;
        [Tooltip("The shape with spikes, and the parts of the medallion that take it.")]
        [SerializeField] Sprite bossCoin;
        [SerializeField] Image[] coins = new Image[0];

        bool _pointerOver, _focusByPointer;
        float _size = 1;

        public int Index { get; private set; }
        public bool IsBoss { get; private set; }
        public StopState State { get; private set; }
        public bool ShowsFocus => focusFrame.activeSelf;
        internal Graphic Rim => rim;
        internal Graphic Face => face;
        internal Graphic Number => number;
        internal Graphic BossMark => bossMark;

        /// <summary>Reached with keyboard or gamepad, not with the pointer.</summary>
        public event Action<CampaignStop> Reached;

        public void Init(int index, bool boss = false)
        {
            Index = index;
            IsBoss = boss;
            number.text = (index + 1).ToString();
            if (bossMark != null) bossMark.gameObject.SetActive(boss);
            if (!boss || bossCoin == null) return;
            foreach (var coin in coins) coin.sprite = bossCoin;
        }

        public void SetState(StopState state)
        {
            State = state;
            var look = (IsBoss ? bossLooks : looks)[(int)state];
            rim.color = look.rim;
            face.color = look.face;
            number.color = look.number;
            if (bossMark != null) bossMark.color = bossMarkColors[(int)state];
            wonMark.SetActive(state == StopState.Won);
            padlock.SetActive(state == StopState.Locked);
            pulse.gameObject.SetActive(state == StopState.Next);
        }

        /// <summary>Jumps up in its new state.</summary>
        public IEnumerator Pop(StopState state)
        {
            SetState(state);
            yield return Tween.Run(0.35f, t => body.localScale = Vector3.one * (_size * (1 + 0.45f * Tween.Arc(t))));
        }

        /// <summary>Shakes its head: not yet.</summary>
        public void Refuse()
        {
            StopAllCoroutines();
            StartCoroutine(Tween.Run(0.3f, t => body.anchoredPosition = Vector2.right * (Mathf.Sin(t * 30) * 8 * (1 - t))));
        }

        /// <summary>Puts it at a point of the picture, 0 to 1, whatever the resolution is.</summary>
        public void Place(Vector2 viewport, float size)
        {
            var rect = (RectTransform)transform;
            rect.anchorMin = rect.anchorMax = viewport;
            rect.localScale = Vector3.one * (size * (IsBoss ? bossSize : 1));
        }

        void Update()
        {
            if (State != StopState.Next || pulse == null) return;
            float t = Mathf.Repeat(Time.unscaledTime / 1.4f, 1);
            pulse.rectTransform.localScale = Vector3.one * (1 + 0.55f * t);
            var color = pulse.color;
            color.a = 0.85f * (1 - t);
            pulse.color = color;
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            if (body == null) return; // Still being built.
            _size = state == SelectionState.Pressed ? 0.93f : _pointerOver || state == SelectionState.Selected && !_focusByPointer ? 1.1f : 1;
            body.localScale = Vector3.one * _size;
            focusFrame.SetActive(state == SelectionState.Selected && !_focusByPointer);
        }

        public override void OnPointerEnter(PointerEventData eventData)
        {
            _pointerOver = true;
            base.OnPointerEnter(eventData);
        }

        public override void OnPointerExit(PointerEventData eventData)
        {
            _pointerOver = false;
            base.OnPointerExit(eventData);
        }

        public override void OnSelect(BaseEventData eventData)
        {
            _focusByPointer = eventData is PointerEventData;
            base.OnSelect(eventData);
            if (!_focusByPointer) Reached?.Invoke(this);
        }

        protected override void OnDisable()
        {
            _pointerOver = false;
            base.OnDisable();
        }
    }
}
