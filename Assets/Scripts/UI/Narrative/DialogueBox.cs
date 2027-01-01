using System;
using System.Collections;
using System.Collections.Generic;
using PatatesJoe.Audio;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>A script that is being played. Yield it to wait until the player has read or skipped it.</summary>
    public sealed class DialogueRun : CustomYieldInstruction
    {
        public bool Done { get; internal set; }
        /// <summary>The player did not want to read to the end. All signals have been given nevertheless.</summary>
        public bool Skipped { get; internal set; }
        /// <summary>The box went away with its scene, or somebody closed it.</summary>
        public bool Cancelled { get; internal set; }
        public override bool keepWaiting => !Done;
    }

    /// <summary>
    /// The window in which somebody speaks: name, portrait, letters that appear one by one. It lives in a prefab in Resources
    /// and comes into any scene with <see cref="Get"/>. It runs on unscaled time.
    /// While it is open, and until the key that closed it is up again, no click and no submit reaches anything behind it.
    /// </summary>
    public sealed class DialogueBox : MonoBehaviour
    {
        const string Prefab = "DialogueBox";
        /// <summary>Longest wait for a key to come up, for somebody who leans on the keyboard.</summary>
        const float ReleaseLimit = 0.6f;
        static readonly List<RaycastResult> Hits = new List<RaycastResult>();

        [SerializeField] CanvasGroup group;
        [SerializeField] GraphicRaycaster raycaster;
        [SerializeField] RectTransform window;
        [SerializeField] Text speakerName;
        [Tooltip("Hidden when nobody in particular speaks.")]
        [SerializeField] GameObject namePlate;
        [Tooltip("With its frame. Hidden when the line has no portrait.")]
        [SerializeField] GameObject portraitFrame;
        [SerializeField] Image portrait;
        [SerializeField] Text body;
        [Tooltip("Left edge of the text without a portrait. With one it is where it stands in the prefab.")]
        [SerializeField] float wideLeft = 48;
        [SerializeField] RectTransform nextMark;
        [Header("Row of buttons")]
        [SerializeField] Button skip;
        [Tooltip("Grows from the left while the key is held.")]
        [SerializeField] RectTransform skipFill;
        [SerializeField] Button fast;
        [SerializeField] Button speedButton;
        [SerializeField] Text speedLabel;
        [SerializeField] Button voiceButton;
        [SerializeField] Text voiceLabel;
        [SerializeField] AudioSource voice;
        [Header("Pace")]
        [SerializeField, Min(1)] float lettersPerSecond = 44;
        [SerializeField, Min(0)] float sentencePause = 0.24f;
        [SerializeField, Min(0)] float commaPause = 0.09f;
        [Tooltip("Fast-forward: times the speed, and seconds a full line stays.")]
        [SerializeField, Min(1)] float fastFactor = 6;
        [SerializeField, Min(0)] float fastStay = 0.16f;
        [Tooltip("Seconds the skip key has to be held.")]
        [SerializeField, Min(0)] float skipHold = 0.7f;

        DialogueRun _run;
        DialogueCast _cast;
        DialogueLine _line;
        TypedText _text;
        EventSystem _guarded;
        bool _navigation, _pausesWithGame, _skipClicked, _fastOn;
        float _held, _textLeft, _markHome;
        int _blips;

        /// <summary>Open, or still keeping the last key away from the game.</summary>
        public bool IsOpen => _run != null;
        /// <summary>The words of the line, without tags.</summary>
        internal string LineText => _text != null ? _text.Plain : "";
        internal string CurrentKey => _line != null ? _line.Key : null;
        internal string SpeakerText => speakerName.text;
        internal string BodyText => body.text;
        internal bool IsTyping { get; private set; }
        internal bool Visible => group.alpha > 0;
        internal Button SkipButton => skip;
        internal Button FastButton => fast;
        internal Button SpeedButton => speedButton;
        internal Button VoiceButton => voiceButton;

        /// <summary>A line begins.</summary>
        public event Action<DialogueLine> LineShown;
        /// <summary>See <see cref="DialogueLine.Signal"/>.</summary>
        public event Action<string> Signalled;

        /// <summary>The box of the active scene. Made when it is asked for the first time.</summary>
        public static DialogueBox Get()
        {
            var box = FindAnyObjectByType<DialogueBox>(FindObjectsInactive.Exclude);
            if (box != null) return box;
            var prefab = Resources.Load<DialogueBox>(Prefab);
            if (prefab == null)
            {
                Debug.LogError($"No '{Prefab}' in Resources. Run the menu 'Mashed! > 17'.");
                return null;
            }
            box = Instantiate(prefab);
            box.name = prefab.name;
            return box;
        }

        void Awake()
        {
            _textLeft = body.rectTransform.offsetMin.x;
            _markHome = nextMark.anchoredPosition.y;
            skip.onClick.AddListener(() => _skipClicked = true);
            fast.onClick.AddListener(() => _fastOn = !_fastOn);
            speedButton.onClick.AddListener(() =>
            {
                DialogueSettings.Speed = (TextSpeed)(((int)DialogueSettings.Speed + 1) % 4);
                RefreshLabels();
            });
            voiceButton.onClick.AddListener(() =>
            {
                DialogueSettings.Voice = !DialogueSettings.Voice;
                RefreshLabels();
            });
            Hide();
        }

        void OnEnable()
        {
            Loc.LanguageChanged += RefreshLabels;
            RefreshLabels();
        }

        /// <summary>Also when the scene goes: nobody may wait for it, and the event system gets its keys back.</summary>
        void OnDisable()
        {
            Loc.LanguageChanged -= RefreshLabels;
            Close();
        }

        void RefreshLabels()
        {
            speedLabel.text = Loc.T("dialogue.speed", Loc.T("dialogue.speed." + DialogueSettings.Speed.ToString().ToLowerInvariant()));
            voiceLabel.text = Loc.T(DialogueSettings.Voice ? "dialogue.voice.on" : "dialogue.voice.off");
        }

        /// <summary>
        /// Plays a script; one that is running is ended first. cast: null takes the names of the run. autoAdvance: seconds a
        /// full line stays before it goes on by itself, 0 waits for the player. pausesWithGame: hides and waits while the time
        /// scale is 0, for lines during a match, where that is the pause menu.
        /// </summary>
        public DialogueRun Play(DialogueScript script, DialogueCast cast = null, float autoAdvance = 0, bool pausesWithGame = false)
        {
            Close();
            _cast = cast ?? DialogueCast.OfRun;
            _pausesWithGame = pausesWithGame;
            _skipClicked = _fastOn = false;
            _held = 0;
            var run = _run = new DialogueRun();
            StartCoroutine(Run(run, script.Lines, autoAdvance));
            return run;
        }

        /// <summary>Ends whatever is running, at once.</summary>
        public void Close()
        {
            if (_run == null) return;
            StopAllCoroutines();
            _run.Cancelled = true;
            End(_run);
        }

        void End(DialogueRun run)
        {
            _run = null;
            Hide();
            Guard(false);
            run.Done = true;
        }

        void Hide()
        {
            group.alpha = 0;
            raycaster.enabled = group.blocksRaycasts = false;
            IsTyping = false;
        }

        // ---- Playing ----

        IEnumerator Run(DialogueRun run, IReadOnlyList<DialogueLine> lines, float autoAdvance)
        {
            Guard(true);
            raycaster.enabled = group.blocksRaycasts = true;
            Fill(0);
            int next = 0;
            for (; next < lines.Count && !run.Skipped; next++)
            {
                Show(lines[next]);
                StartCoroutine(Appear(next == 0));
                yield return null; // The press that opened the box, or finished the line before, belongs to that.
                yield return Type(run, lines[next]);
                Signal(lines[next]);
                if (run.Skipped) continue;
                nextMark.gameObject.SetActive(true);
                yield return Wait(run, autoAdvance);
            }
            for (; next < lines.Count; next++) Signal(lines[next]);

            group.alpha = 0;
            for (float limit = ReleaseLimit; NarrativeInput.AnyHeld && limit > 0; limit -= Time.unscaledDeltaTime) yield return null;
            yield return null; // The frame in which it came up still counts as a click for others.
            End(run);
        }

        void Show(DialogueLine line)
        {
            _line = line;
            _text = new TypedText(Loc.T(line.Key, _cast.Player));
            speakerName.text = line.Speaker != null ? line.Speaker.NameIn(_cast) : "";
            namePlate.SetActive(line.Speaker != null);
            bool face = line.Portrait != null;
            portraitFrame.SetActive(face);
            portrait.sprite = line.Portrait;
            portrait.rectTransform.localScale = new Vector3(line.Speaker != null && line.Speaker.Mirrored ? -1 : 1, 1, 1);
            body.rectTransform.offsetMin = new Vector2(face ? _textLeft : wideLeft, body.rectTransform.offsetMin.y);
            body.text = _text.UpTo(0);
            nextMark.gameObject.SetActive(false);
            _blips = 0;
            LineShown?.Invoke(line);
        }

        void Signal(DialogueLine line)
        {
            if (string.IsNullOrEmpty(line.Signal)) return;
            Signalled?.Invoke(line.Signal);
            // The signal may have been that somebody has said his name.
            if (line == _line && line.Speaker != null) speakerName.text = line.Speaker.NameIn(_cast);
        }

        IEnumerator Type(DialogueRun run, DialogueLine line)
        {
            IsTyping = true;
            float due = 0;
            int shown = 0;
            while (shown < _text.Length)
            {
                if (Paused())
                {
                    yield return null;
                    continue;
                }
                if (Skips(run) || Advances) break;
                bool rushed = Fast;
                due += Step * lettersPerSecond * line.Speed * DialogueSettings.Factor(DialogueSettings.Speed) * (rushed ? fastFactor : 1);
                int before = shown;
                while (due >= 1 && shown < _text.Length)
                {
                    char letter = _text[shown++];
                    due -= 1;
                    if (!rushed) due -= PauseAfter(letter, shown) * lettersPerSecond;
                }
                if (float.IsPositiveInfinity(due) || float.IsNaN(due)) shown = _text.Length;
                if (shown != before)
                {
                    body.text = _text.UpTo(shown);
                    Speak(line.Speaker, before, shown);
                }
                yield return null;
            }
            body.text = _text.UpTo(_text.Length);
            IsTyping = false;
            yield return null; // The press that finished it is used up.
        }

        /// <summary>Seconds. Only at the end of a word: not inside "1.5", and once after "...".</summary>
        float PauseAfter(char letter, int next)
        {
            if (next >= _text.Length || !char.IsWhiteSpace(_text[next])) return 0;
            return ".!?…:".IndexOf(letter) >= 0 ? sentencePause : ",;".IndexOf(letter) >= 0 ? commaPause : 0;
        }

        IEnumerator Wait(DialogueRun run, float autoAdvance)
        {
            float stood = 0;
            while (true)
            {
                if (!Paused())
                {
                    if (Skips(run) || Advances) yield break;
                    stood += Step;
                    if (Fast && stood >= fastStay || autoAdvance > 0 && stood >= autoAdvance) yield break;
                    nextMark.anchoredPosition = new Vector2(nextMark.anchoredPosition.x, _markHome + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4)) * 9);
                }
                yield return null;
            }
        }

        /// <summary>A key, or a click on anything but a button.</summary>
        bool Advances => NarrativeInput.AdvancePressed || NarrativeInput.ClickPressed && ClickIsForText();

        /// <summary>
        /// The box covers the whole screen, so a click belongs to the text if the topmost thing under it is a part of the box
        /// without a function of its own. A window above it (name entry, pause menu) keeps its clicks, empty places included.
        /// </summary>
        bool ClickIsForText()
        {
            var events = EventSystem.current;
            if (events == null || Cursor.lockState == CursorLockMode.Locked) return true; // Nothing on the screen can be hit.
            events.RaycastAll(new PointerEventData(events) { position = NarrativeInput.Pointer }, Hits);
            var top = Hits.Count > 0 ? Hits[0].gameObject : null;
            Hits.Clear();
            return top != null && top.transform.IsChildOf(transform) && ExecuteEvents.GetEventHandler<IPointerClickHandler>(top) == null;
        }

        bool Fast => _fastOn || NarrativeInput.FastHeld;

        /// <summary>A hitch must not swallow half a line.</summary>
        static float Step => Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        bool Skips(DialogueRun run)
        {
            _held = NarrativeInput.SkipHeld ? _held + Step : 0;
            Fill(skipHold > 0 ? Mathf.Clamp01(_held / skipHold) : 0);
            if (!_skipClicked && (_held <= 0 || _held < skipHold)) return run.Skipped;
            return run.Skipped = true;
        }

        void Fill(float share) => skipFill.localScale = new Vector3(share, 1, 1);

        IEnumerator Appear(bool first)
        {
            if (!first) yield break;
            group.alpha = 1;
            for (float t = 0; t < 1; t += Step / 0.18f)
            {
                window.localScale = Vector3.one * Mathf.LerpUnclamped(0.94f, 1, Arena.Tween.EaseOutBack(t));
                yield return null;
            }
            window.localScale = Vector3.one;
        }

        void Speak(DialogueSpeaker speaker, int from, int to)
        {
            if (speaker == null || speaker.Blips.Length == 0 || !DialogueSettings.Voice) return;
            for (int i = from; i < to; i++)
            {
                if (!char.IsLetterOrDigit(_text[i]) || _blips++ % 3 != 0) continue;
                // By the letter, so that the same word sounds the same.
                var clip = speaker.Blips[_text[i] % speaker.Blips.Length];
                if (clip == null) continue;
                voice.pitch = speaker.Pitch * (1 + (_text[i] * 7 % 11 / 10f - 0.5f) * 2 * speaker.PitchSpread);
                voice.PlayOneShot(clip, speaker.Volume * GameVolume.EffectsGain);
                return;
            }
        }

        // ---- What is behind it ----

        /// <summary>During a match the pause menu wins: the box makes room for it, and gives it the keys.</summary>
        bool Paused()
        {
            bool paused = _pausesWithGame && Time.timeScale <= 0;
            if (paused == !raycaster.enabled) return paused;
            raycaster.enabled = group.blocksRaycasts = !paused;
            group.alpha = paused ? 0 : 1;
            Guard(!paused);
            return paused;
        }

        /// <summary>Space, Enter and the gamepad press whatever the event system has selected. Not while somebody speaks.</summary>
        void Guard(bool on)
        {
            if (on == (_guarded != null)) return;
            if (on)
            {
                _guarded = EventSystem.current;
                if (_guarded == null) return;
                _navigation = _guarded.sendNavigationEvents;
                _guarded.sendNavigationEvents = false;
            }
            else
            {
                _guarded.sendNavigationEvents = _navigation;
                _guarded = null;
            }
        }
    }
}
