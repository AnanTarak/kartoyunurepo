using System;
using System.Collections;
using PatatesJoe.Arena;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>The empty bottle on the table that says who begins. Only shows what the match has already drawn.</summary>
    public sealed class BottleSpin : MonoBehaviour
    {
        [SerializeField] ArenaCamera arenaCamera;
        [SerializeField] AudioManager audioManager;
        [Tooltip("Barrel lid and bottle. Switched off while it is not needed.")]
        [SerializeField] Transform stage;
        [Tooltip("Its neck points along Z.")]
        [SerializeField] Transform bottle;
        [Header("The result in words")]
        [SerializeField] CanvasGroup sign;
        [SerializeField] Text label;
        [SerializeField] string playerText = "İlk hamle sende!";
        [SerializeField] string rivalText = "İlk hamle rakibin!";
        [SerializeField] Color playerColor = new Color(0.72f, 1, 0.55f);
        [SerializeField] Color rivalColor = new Color(1, 0.62f, 0.4f);
        [Header("Timing, in seconds")]
        [SerializeField, Min(0.01f)] float arriveSeconds = 0.5f;
        [Tooltip("From the push until it lies still.")]
        [SerializeField, Min(0.1f)] float spinSeconds = 3.2f;
        [Tooltip("Rocks a little after it has stopped.")]
        [SerializeField, Min(0.01f)] float settleSeconds = 0.5f;
        [SerializeField, Min(0)] float resultSeconds = 1.2f;
        [SerializeField, Min(0.01f)] float leaveSeconds = 0.35f;
        [Tooltip("A click or a key makes the rest run this many times as fast.")]
        [SerializeField, Min(1)] float hurry = 7;
        [Header("Spin")]
        [Tooltip("Whole turns before it slows down for good.")]
        [SerializeField, Min(0)] int turns = 5;
        [Tooltip("The last stretch, where it almost stops and then creeps on.")]
        [SerializeField, Range(0, 170)] float hesitation = 58;
        [Tooltip("Never points exactly at anybody: off by up to this much.")]
        [SerializeField, Range(0, 40)] float inaccuracy = 13;
        [SerializeField, Range(0, 15)] float rock = 4;
        [Header("Camera, seen from the bottle")]
        [SerializeField] Vector3 shot = new Vector3(0, 13, -15);
        [SerializeField, Range(0, 1)] float shotWeight = 0.75f;
        [Header("Sounds. Empty: silent.")]
        [SerializeField] AudioClip spinSound;
        [SerializeField] AudioClip stopSound;

        /// <summary>Share of the time the free spin takes; from <see cref="CreepFrom"/> on it also creeps.</summary>
        const float SpinPart = 0.74f, CreepFrom = 0.62f;

        float _pace;

        public bool IsShown => stage.gameObject.activeSelf;
        /// <summary>0 to 1: how far it has taken the screen for itself. The match UI gives way to it.</summary>
        public float Drama { get; private set; }
        internal string Text => sign.alpha > 0 ? label.text : "";
        /// <summary>Where the neck points, in the world.</summary>
        internal Vector3 Neck => bottle.forward;

        void Awake() => Hide();

        /// <summary>At once, for a new match.</summary>
        public void Hide()
        {
            Drama = sign.alpha = 0;
            stage.gameObject.SetActive(false);
            if (arenaCamera != null) arenaCamera.Release();
        }

        /// <summary>The rest runs fast.</summary>
        public void Skip() => _pace = hurry;

        /// <summary>Spins, comes to rest with its neck towards the player or the rival, and says it in words.</summary>
        public IEnumerator Spin(bool playerBegins)
        {
            _pace = 1;
            float end = (playerBegins ? 180 : 0) + UnityEngine.Random.Range(-inaccuracy, inaccuracy);
            float start = end - hesitation - 360 * turns;
            label.text = playerBegins ? playerText : rivalText;
            label.color = playerBegins ? playerColor : rivalColor;
            stage.gameObject.SetActive(true);
            Turn(start);

            yield return Run(arriveSeconds, t =>
            {
                Look(Mathf.SmoothStep(0, 1, t));
                Drama = Mathf.Clamp01(t * 2);
                stage.localPosition = Vector3.up * (9 * (1 - Tween.EaseIn(Mathf.Clamp01(t * 1.25f))));
                float bounce = Mathf.Clamp01((t - 0.8f) * 5);
                bottle.localPosition = Vector3.up * (0.35f * Tween.Arc(bounce));
            });

            audioManager.Play(spinSound);
            yield return Run(spinSeconds, t =>
            {
                float free = Mathf.Clamp01(t / SpinPart), creep = Mathf.Clamp01((t - CreepFrom) / (1 - CreepFrom));
                Turn(start + 360 * turns * (1 - Mathf.Pow(1 - free, 2.3f)) + hesitation * Mathf.SmoothStep(0, 1, creep));
            });
            audioManager.Play(stopSound);

            yield return Run(settleSeconds, t =>
            {
                Turn(end + rock * Mathf.Sin(t * Mathf.PI * 3) * (1 - t) * (1 - t));
                Announce(t * 2);
            });
            yield return Run(resultSeconds, _ => { });
            yield return Run(leaveSeconds, t =>
            {
                Look(1 - Mathf.SmoothStep(0, 1, t));
                Drama = 1 - t;
                sign.alpha = 1 - t;
                stage.localPosition = Vector3.up * (11 * Tween.EaseIn(t));
            });
            Hide();
        }

        void Turn(float degrees) => bottle.localRotation = Quaternion.Euler(0, degrees, 0);

        void Look(float weight) => arenaCamera.Frame(transform.position + shot, transform.position, 44, weight * shotWeight);

        /// <summary>Pops up like a stamp.</summary>
        void Announce(float t)
        {
            t = Mathf.Clamp01(t);
            sign.alpha = Mathf.Clamp01(t * 3);
            sign.transform.localScale = Vector3.one * Mathf.LerpUnclamped(1.5f, 1, Tween.EaseOutBack(t));
        }

        /// <summary>Like <see cref="Tween.Run"/>, but it can be hurried on the way.</summary>
        IEnumerator Run(float seconds, Action<float> step)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime * _pace)
            {
                step(t / seconds);
                yield return null;
                if (SkipInput.Pressed) Skip();
            }
            step(1);
        }
    }
}
