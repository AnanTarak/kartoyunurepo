using System.Collections;
using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// The field. For a new run it is the beginning of the story: the player meets Patates Joe, tells his name and gets him
    /// into the deck. Afterwards it is a place to visit, with the hub behind the door of the house.
    /// The first meeting is played from its beginning until it has been finished once, whatever a broken off try has saved.
    /// </summary>
    public sealed class FarmController : MonoBehaviour
    {
        enum State { Arriving, Free, Busy, Leaving }

        /// <summary>Signals of the dialogues, see <see cref="DialogueLine.Signal"/>.</summary>
        public const string JoeKnown = "joe_known", JoeUp = "joe_up", JoeDown = "joe_down", JoeHop = "joe_hop";

        [SerializeField] ProgressionRules progression;
        [SerializeField] FarmWalker walker;
        [SerializeField] FarmJoe joe;
        [SerializeField] FarmPotato[] potatoes;
        [Tooltip("In front of the house. Leads to the hub.")]
        [SerializeField] Transform door;
        [Header("What is said")]
        [SerializeField] DialogueScript firstSight;
        [SerializeField] DialogueScript talk;
        [SerializeField] DialogueScript afterName;
        [Tooltip("One of them per talk, shuffled, once Joe is a friend.")]
        [SerializeField] DialogueScript[] visits;
        [Header("Screen")]
        [SerializeField] PromptBox prompt;
        [SerializeField] QuestBanner quest;
        [SerializeField] NameEntry nameEntry;
        [SerializeField] ScreenFade fade;
        [SerializeField] CanvasGroup gain;
        [SerializeField] Text gainLabel;
        [SerializeField] CanvasGroup hint;
        [SerializeField] GameObject leavePanel;
        [SerializeField] Button leaveButton;
        [SerializeField] Button stayButton;
        [Header("Distances")]
        [Tooltip("Here the player stops when he sees Joe for the first time.")]
        [SerializeField, Min(0)] float sightRadius = 4.4f;
        [SerializeField, Min(0)] float reach = 1.9f;
        [SerializeField, Min(0)] float talkReach = 2.6f;

        State _state = State.Arriving;
        DialogueCast _cast;
        bool _intro, _seen;
        float _gainTime = -9, _walked;

        /// <summary>Which of the visits comes next. Lives as long as the game runs, so that a walk to the hub and back repeats nothing.</summary>
        internal static ShuffleBag Talks { get; set; } = NewBag();

        internal FarmWalker Walker => walker;
        internal FarmJoe Joe => joe;
        internal FarmPotato[] Potatoes => potatoes;
        internal Transform Door => door;
        internal PromptBox Prompt => prompt;
        internal QuestBanner Quest => quest;
        internal NameEntry NameEntry => nameEntry;
        internal ScreenFade Fade => fade;
        internal string GainText => gain.alpha > 0 ? gainLabel.text : "";
        internal GameObject LeavePanel => leavePanel;
        internal Button LeaveButton => leaveButton;
        internal Button StayButton => stayButton;
        internal bool IsFree => _state == State.Free;
        internal bool IsIntro => _intro;

        /// <summary>Of this visit. Not saved and worth nothing.</summary>
        public int Collected { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetTalks() => Talks = NewBag();

        static ShuffleBag NewBag() => new ShuffleBag(new SeededRandom((ulong)System.DateTime.Now.Ticks));

        void Awake()
        {
            leaveButton.onClick.AddListener(() => GameFlow.OpenMenu());
            stayButton.onClick.AddListener(() => ShowLeave(false));
            leavePanel.SetActive(false);
            nameEntry.gameObject.SetActive(false);
            gain.alpha = hint.alpha = 0;
            fade.Set(1);
        }

        IEnumerator Start()
        {
            _intro = !SaveSlots.Run.introDone;
            // Names are told anew: what an earlier try has saved only fills in the field.
            _cast = _intro ? new DialogueCast() : DialogueCast.OfRun;
            joe.Watches = walker.transform;
            walker.Held = true;
            yield return null; // The first frame of a scene is a long one.
            yield return fade.To(0, 1.1f);
            walker.Held = false;
            _state = State.Free;
        }

        void Update()
        {
            ShowGain();
            if (_state == State.Leaving && leavePanel.activeSelf && NarrativeInput.BackPressed)
            {
                ShowLeave(false);
                return;
            }
            if (_state != State.Free)
            {
                prompt.Hide();
                hint.alpha = Mathf.MoveTowards(hint.alpha, 0, Time.deltaTime * 4);
                return;
            }
            _walked += Time.deltaTime;
            hint.alpha = Mathf.MoveTowards(hint.alpha, _walked < 7 ? 1 : 0, Time.deltaTime * 2);

            if (NarrativeInput.BackPressed)
            {
                if (_intro) ShowLeave(true);
                else Leave();
                return;
            }
            if (_intro && !_seen && Distance(joe.transform.position) < sightRadius)
            {
                StartCoroutine(FirstSight());
                return;
            }
            Offer();
        }

        // ---- What is within reach ----

        void Offer()
        {
            float best = float.MaxValue;
            FarmPotato potato = null;
            bool toJoe = false, toDoor = false;
            string caption = null;
            var at = Vector3.zero;

            foreach (var candidate in potatoes)
                if (!candidate.Taken && Near(candidate.transform.position, reach)) (potato, caption, at) = (candidate, "farm.prompt.collect", candidate.transform.position + Vector3.up * 0.12f);
            // Before the first sight there is nobody to talk to.
            if ((!_intro || _seen) && Near(joe.transform.position, talkReach)) (potato, toJoe, caption, at) = (null, true, "farm.prompt.talk", joe.Face + walker.Eye.right * 0.32f);
            if (!_intro && Near(door.position, reach)) (potato, toJoe, toDoor, caption, at) = (null, false, true, "farm.prompt.home", door.position + Vector3.up * 1.2f);

            if (caption == null)
            {
                prompt.Hide();
                return;
            }
            prompt.Show(caption, at);
            if (!NarrativeInput.InteractPressed) return;
            if (potato != null) Collect(potato);
            else if (toJoe) StartCoroutine(_intro ? Meeting() : Visit());
            else if (toDoor) Leave();

            // The nearest that is not behind the player.
            bool Near(Vector3 point, float radius)
            {
                float distance = Distance(point);
                var way = point - walker.Eye.position;
                if (distance > radius || distance >= best || distance > 0.6f && Vector3.Dot(way.normalized, walker.Eye.forward) < 0.25f) return false;
                best = distance;
                return true;
            }
        }

        float Distance(Vector3 point)
        {
            var way = point - walker.transform.position;
            return new Vector2(way.x, way.z).magnitude;
        }

        internal void Collect(FarmPotato potato)
        {
            if (potato.Taken) return;
            StartCoroutine(potato.Collect(walker.Eye));
        }

        void ShowGain()
        {
            // Counted when it has arrived before the eye.
            int shown = potatoes.Count(p => p.Shown);
            if (Collected < shown)
            {
                Collected = shown;
                gainLabel.text = Loc.T("farm.gain", 1);
                _gainTime = Time.time;
            }
            float age = Time.time - _gainTime;
            gain.alpha = age < 0.12f ? age / 0.12f : Mathf.Clamp01((1.5f - age) / 0.4f);
            gain.transform.localPosition = new Vector3(0, -118 + 34 * Mathf.Clamp01(age / 1.5f), 0);
        }

        // ---- The story ----

        IEnumerator FirstSight()
        {
            _state = State.Busy;
            _seen = true;
            walker.Held = true;
            yield return walker.TurnTo(joe.Face, 0.9f);
            yield return Say(firstSight);
            quest.Give("quest.talk_to_potato");
            walker.Held = false;
            _state = State.Free;
        }

        IEnumerator Meeting()
        {
            _state = State.Busy;
            walker.Held = true;
            quest.Complete();
            yield return Kneel();
            yield return Say(talk);

            // Between two scripts, so that no skipping leads past it.
            string name = null;
            nameEntry.Open(SaveSlots.Run.playerName, typed => name = typed);
            while (name == null) yield return null;
            _cast.PlayerName = SaveSlots.Run.playerName = name;
            SaveSlots.SaveRun();

            yield return Say(afterName);
            yield return fade.To(1, 1);
            GameFlow.FinishIntro(progression);
        }

        IEnumerator Visit()
        {
            _state = State.Busy;
            walker.Held = true;
            yield return Kneel();
            if (visits.Length > 0) yield return Say(visits[Talks.Next(visits.Length)]);
            yield return walker.Straighten(0.4f);
            walker.Held = false;
            _state = State.Free;
        }

        /// <summary>Down to him, but not into him.</summary>
        IEnumerator Kneel()
        {
            var away = walker.transform.position - joe.transform.position;
            away.y = 0;
            away = away.sqrMagnitude > 0.01f ? away.normalized : -joe.transform.forward;
            var place = joe.transform.position + away * 1.75f;
            var lean = new Vector3(place.x - walker.transform.position.x, -0.58f, place.z - walker.transform.position.z);
            // The box covers the lower third: he has to stand above it.
            yield return walker.TurnTo(joe.Face + Vector3.down * 0.16f, 0.8f, lean);
        }

        IEnumerator Say(DialogueScript script)
        {
            var box = DialogueBox.Get();
            box.Signalled += Hear;
            yield return box.Play(script, _cast);
            box.Signalled -= Hear;
        }

        void Hear(string signal)
        {
            switch (signal)
            {
                case JoeUp: joe.Lift(); break;
                case JoeDown: joe.PutDown(); break;
                case JoeHop: joe.Hop(); break;
                case JoeKnown:
                    _cast.JoeKnown = SaveSlots.Run.joeKnown = true;
                    SaveSlots.SaveRun();
                    break;
            }
        }

        // ---- Away from here ----

        void Leave()
        {
            _state = State.Leaving;
            prompt.Hide();
            walker.Held = true;
            StartCoroutine(Go());

            IEnumerator Go()
            {
                yield return fade.To(1, 0.35f);
                GameFlow.OpenHub();
            }
        }

        /// <summary>In the middle of the first meeting there is no hub yet, only the menu. The run is kept and starts here again.</summary>
        void ShowLeave(bool show)
        {
            leavePanel.SetActive(show);
            walker.Held = show;
            _state = show ? State.Leaving : State.Free;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(show ? stayButton.gameObject : null);
        }
    }
}
