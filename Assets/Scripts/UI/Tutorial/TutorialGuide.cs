using System.Collections;
using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Core.Events;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// Patates Joe beside the table of the first match: says what to do next and frames where. It only watches the match and
    /// never sends a command. His speech bubble takes no click except on its two buttons, so the player can always do something
    /// else. A line that needs reading in the rival's turn holds the match, but not for longer than <see cref="longestHold"/>.
    /// Lives in a prefab in Resources and comes with <see cref="Join"/>.
    /// </summary>
    public sealed class TutorialGuide : MonoBehaviour
    {
        const string Prefab = "TutorialGuide";
        const PlayerSide Me = PlayerSide.One, Rival = PlayerSide.Two;

        [SerializeField] CanvasGroup group;
        [SerializeField] RectTransform bubble;
        [SerializeField] Text body;
        [SerializeField] Text counter;
        [Tooltip("Only for lines that are read, not for those that ask for a move.")]
        [SerializeField] Button next;
        [SerializeField] Button skip;
        [Tooltip("Goes around the thing the line is about.")]
        [SerializeField] RectTransform marker;
        [SerializeField, Min(1)] float longestHold = 25;
        [Header("Before and after the match")]
        [SerializeField] DialogueScript before;
        [Tooltip("Instead of the first, when the match was lost before.")]
        [SerializeField] DialogueScript again;
        [SerializeField] DialogueScript won;
        [SerializeField] DialogueScript lost;

        readonly TutorialCourse _course = new TutorialCourse();
        readonly Vector3[] _corners = new Vector3[4];
        MatchController _match;
        Canvas _canvas;
        CanvasGroup _hud;
        DialogueBox _box;
        DialogueRun _talk;
        bool _holds, _started, _couldAct;
        float _held, _shownFor;

        internal TutorialCourse Course => _course;
        /// <summary>The lesson on the screen. Null: he says nothing.</summary>
        internal Lesson? Shown { get; private set; }
        internal bool Skipped { get; private set; }
        internal bool Holds => _holds;
        internal bool IsTalking => _talk != null && !_talk.Done;
        internal string BodyText => body.text;
        internal Button NextButton => next;
        internal Button SkipButton => skip;
        internal RectTransform Bubble => bubble;
        internal RectTransform Marker => marker;
        internal bool Visible => group.alpha > 0;

        /// <summary>Null, and a match without a guide, when the prefab is missing.</summary>
        internal static TutorialGuide Join(MatchController match)
        {
            var prefab = Resources.Load<TutorialGuide>(Prefab);
            if (prefab == null)
            {
                Debug.LogError($"No '{Prefab}' in Resources. Run the menu 'Mashed! > 21'.");
                return null;
            }
            var guide = Instantiate(prefab);
            guide.name = prefab.name;
            guide._match = match;
            guide._hud = match.Hud.GetComponent<CanvasGroup>();
            guide._course.Partner = view => FindPair(view, match.Catalog.Unit);
            match.StepPlayed += guide.Hear;
            return guide;
        }

        void Awake()
        {
            _canvas = GetComponent<Canvas>();
            next.onClick.AddListener(() => { if (Shown is Lesson lesson) Finish(lesson); });
            skip.onClick.AddListener(Skip);
            Hide();
        }

        /// <summary>The match is set up anew, or the scene goes. Whatever is held is given back.</summary>
        internal void Leave()
        {
            StopAllCoroutines();
            if (_match != null) _match.StepPlayed -= Hear;
            _match = null;
            if (IsTalking && _box != null) _box.Close();
            Hide();
            Hold(false);
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (_match != null) _match.StepPlayed -= Hear;
            Hold(false);
        }

        // ---- Before and after ----

        /// <summary>Whose deck this is. Yield it before the first turn.</summary>
        internal IEnumerator Introduce(bool lostBefore)
        {
            yield return Say(lostBefore && again != null ? again : before);
            _started = true;
        }

        internal IEnumerator SayGoodbye(bool hasWon)
        {
            Hide();
            Hold(false);
            _started = false;
            if (!Skipped) yield return Say(hasWon ? won : lost);
        }

        IEnumerator Say(DialogueScript script)
        {
            if (script == null || (_box = DialogueBox.Get()) == null) yield break;
            _talk = _box.Play(script, pausesWithGame: true);
            yield return _talk;
        }

        /// <summary>For good, as far as this match goes.</summary>
        void Skip()
        {
            Skipped = true;
            _course.FinishAll();
            Hide();
            Hold(false);
        }

        // ---- The lessons ----

        void Hear(GameEvent gameEvent) => _course.Hear(gameEvent, _match.StepView);

        void Finish(Lesson lesson)
        {
            _course.Finish(lesson);
            Refresh();
        }

        void LateUpdate()
        {
            if (_match == null || !_started || Skipped) return;
            if (_couldAct && !_match.CanAct && Shown is Lesson read) _course.PlayedOn(read);
            _couldAct = _match.CanAct;
            Refresh();
            if (Shown == null) return;

            // The pause menu, the page of a card in the same corner, the bottle and the moon's show come first.
            bool behind = Time.timeScale <= 0 || _match.Hud.Inspect != null && _match.Hud.Inspect.IsOpen;
            group.alpha = behind ? 0 : _hud != null ? _hud.alpha : 1;
            group.blocksRaycasts = group.interactable = group.alpha > 0.5f;
            marker.gameObject.SetActive(!behind && marker.gameObject.activeSelf);
            if (behind) return;
            _shownFor += Time.unscaledDeltaTime;
            bubble.localScale = Vector3.one * Mathf.LerpUnclamped(0.94f, 1, Arena.Tween.EaseOutBack(Mathf.Clamp01(_shownFor / 0.2f)));
            if (_holds && (_held += Time.unscaledDeltaTime) >= longestHold) Finish(Shown.Value);
            else Frame();
        }

        void Refresh()
        {
            // While the match is between two moves only what is on the table counts, not what the rules know already.
            var lesson = _course.Next(_match.CanAct ? _match.Match.GetView(Me) : _match.Hud.Shown, _match.CanAct);
            if (lesson == null)
            {
                if (Shown != null) Hide();
                Hold(false);
                return;
            }
            // In the player's own turn everything waits anyway.
            Hold(!_match.CanAct && TutorialCourse.IsRead(lesson.Value));
            if (Shown != lesson)
            {
                Shown = lesson;
                _shownFor = 0;
                bool reads = TutorialCourse.IsRead(lesson.Value);
                next.gameObject.SetActive(reads);
                counter.text = Loc.T("tutorial.count", TutorialCourse.All.ToList().IndexOf(lesson.Value) + 1, TutorialCourse.All.Count);
                var events = EventSystem.current;
                if (reads && events != null && events.currentSelectedGameObject == null) events.SetSelectedGameObject(next.gameObject);
            }
            body.text = TextOf(lesson.Value);
        }

        void Hide()
        {
            Shown = null;
            group.alpha = 0;
            group.blocksRaycasts = group.interactable = false;
            marker.gameObject.SetActive(false);
            var events = EventSystem.current; // Enter must not press a button that is gone.
            if (events != null && events.currentSelectedGameObject == next.gameObject) events.SetSelectedGameObject(null);
        }

        void Hold(bool on)
        {
            if (on == _holds) return;
            _holds = on;
            _held = 0;
            if (on) MatchNarrative.Hold();
            else MatchNarrative.Release();
        }

        MatchView View => _match.Match.GetView(Me);

        string TextOf(Lesson lesson)
        {
            var catalog = _match.Catalog;
            switch (lesson)
            {
                case Lesson.Place: return Loc.T(_match.Selected?.UnitCard != null ? "tutorial.place.slot" : "tutorial.place", NameOf(CardToPlace(View)));
                case Lesson.Protection: return Loc.T("tutorial.protection", Mathf.RoundToInt((float)_match.Hud.Shown.Self.Board.Where(u => u != null).Max(u => u.Protection) * 100));
                case Lesson.AttackUnit: return Loc.T(_match.Selected?.IsAttack == true ? "tutorial.attack_unit.target" : "tutorial.attack_unit");
                case Lesson.AttackPlayer: return Loc.T(_match.Selected?.IsAttack == true ? "tutorial.attack_player.target" : "tutorial.attack_player");
                case Lesson.Guard: return Loc.T("tutorial.guard", NameOf(_match.Hud.Shown.Self.Board.FirstOrDefault(u => u != null && u.Passive == PassiveType.GuardPlayer)));
                case Lesson.Spell:
                    return Loc.T(_match.Selected?.Spell != null ? "tutorial.spell.target" : _match.Hud.Hand.ShowingSpells ? "tutorial.spell.card" : "tutorial.spell");
                case Lesson.Cooldown: return Loc.T("tutorial.cooldown", View.Self.SpellCooldown.Select(s => s.CooldownLeft).DefaultIfEmpty(0).Max());
                case Lesson.Synergy:
                    var pair = _course.PartnerIn(View);
                    if (_match.Hud.Hand.ShowingSpells) return Loc.T("tutorial.synergy.units");
                    return Loc.T("tutorial.synergy", NameOf(pair.ToPlay), NameOf(pair.Other), catalog.Synergy(pair.GroupId).DisplayName);
                default: return Loc.T("tutorial." + Key(lesson));
            }
        }

        static string Key(Lesson lesson) => lesson == Lesson.Goal ? "goal" : lesson == Lesson.Hand ? "hand" : lesson == Lesson.EndTurn ? "end_turn"
            : lesson == Lesson.SynergyWorks ? "synergy_works" : "farewell";

        string NameOf(UnitView unit) => unit == null ? "" : _match.Catalog.Unit(unit.DefinitionId).DisplayName;

        /// <summary>The guard first: its passive is the easiest to notice.</summary>
        static UnitView CardToPlace(MatchView view) => view.Hand.OrderByDescending(u => u.Passive == PassiveType.GuardPlayer).FirstOrDefault();

        /// <summary>Two different cards of a group that needs two: one on the board and one in the hand, else both in the hand.</summary>
        public static SynergyPair FindPair(MatchView view, System.Func<string, PotatoCardData> cardOf)
        {
            var board = view.Self.Board.Where(u => u != null).ToArray();
            foreach (var others in new[] { board, view.Hand.ToArray() })
                foreach (var other in others)
                    foreach (var group in cardOf(other.DefinitionId).SynergyGroups.Where(g => g != null && g.Tiers.Count > 0 && g.Tiers[0].requiredUnits == 2))
                    {
                        var card = view.Hand.FirstOrDefault(u => u.DefinitionId != other.DefinitionId && cardOf(u.DefinitionId).SynergyGroups.Contains(group));
                        if (card != null) return new SynergyPair { ToPlay = card, Other = other, GroupId = group.Id };
                    }
            return null;
        }

        // ---- The frame around what he talks about ----

        void Frame()
        {
            var place = Target(Shown.Value);
            marker.gameObject.SetActive(place != null);
            if (place == null) return;
            float breath = 6 + 5 * Mathf.Sin(Time.unscaledTime * 5);
            marker.anchoredPosition = place.Value.center;
            marker.sizeDelta = place.Value.size + Vector2.one * 2 * breath;
        }

        Rect? Target(Lesson lesson)
        {
            var hud = _match.Hud;
            var chosen = _match.Selected;
            var view = _match.CanAct ? View : hud.Shown;
            switch (lesson)
            {
                case Lesson.Goal: return Around(hud.OpponentPlaque.Rect);
                case Lesson.Hand: return Around(hud.Hand.VisibleCards.Select(c => c.Card.Rect).ToArray());
                case Lesson.Place: return chosen?.UnitCard != null ? Place(Me, Free(view)) : Card(CardToPlace(view)?.Id);
                case Lesson.Protection: return Place(Me, SlotOf(view.Self, u => u.Protection > 0));
                case Lesson.AttackUnit: return chosen?.IsAttack == true ? Place(Rival, Weakest(view.Opponent)) : Place(Me, SlotOf(view.Self, u => u.CanAttack));
                case Lesson.AttackPlayer: return chosen?.IsAttack == true ? Around(hud.OpponentPlaque.Rect) : Place(Me, SlotOf(view.Self, u => u.CanAttack));
                case Lesson.Guard: return Place(Me, SlotOf(view.Self, u => u.Passive == PassiveType.GuardPlayer));
                case Lesson.Spell:
                    if (chosen?.Spell != null) return chosen.Spell.Target == SpellTarget.EnemyUnit ? Place(Rival, Weakest(view.Opponent)) : Place(Me, SlotOf(view.Self, _ => true));
                    return hud.Hand.ShowingSpells ? Card(TutorialCourse.SpellToCast(view)?.Id) : Around((RectTransform)hud.Hand.Toggle.transform);
                case Lesson.Cooldown: return Around((RectTransform)hud.Hand.Toggle.transform);
                case Lesson.EndTurn: return Around((RectTransform)hud.EndTurnButton.transform);
                case Lesson.Synergy:
                    if (chosen?.UnitCard != null) return Place(Me, Free(view));
                    return hud.Hand.ShowingSpells ? Around((RectTransform)hud.Hand.Toggle.transform) : Card(_course.PartnerIn(view)?.ToPlay.Id);
                case Lesson.SynergyWorks: return Around(hud.PlayerSynergies.Rows.Where(r => r.View.IsActive).Select(r => (RectTransform)r.transform).Take(1).ToArray());
                default: return null;
            }
        }

        static int Free(MatchView view) => view.Self.Board.ToList().IndexOf(null);

        static int SlotOf(PlayerView player, System.Func<UnitView, bool> which) => player.Board.ToList().FindIndex(u => u != null && which(u));

        static int Weakest(PlayerView player) => player.Board.ToList().IndexOf(player.Board.Where(u => u != null).OrderBy(u => u.DamageToKill).FirstOrDefault());

        Rect? Card(int? id)
        {
            var card = _match.Hud.Hand.VisibleCards.FirstOrDefault(c => c.Id == id);
            return card == null || card.IsDragging ? null : Around(card.Card.Rect);
        }

        /// <summary>Around UI of the match, in the units of this canvas.</summary>
        Rect? Around(params RectTransform[] parts)
        {
            if (parts.Length == 0) return null;
            var area = new Bounds();
            bool first = true;
            foreach (var part in parts)
            {
                var from = part.GetComponentInParent<Canvas>().rootCanvas;
                part.GetWorldCorners(_corners);
                foreach (var corner in _corners) Add(ref area, ref first, RectTransformUtility.WorldToScreenPoint(from.renderMode == RenderMode.ScreenSpaceOverlay ? null : from.worldCamera, corner));
            }
            return new Rect(area.min, area.size);
        }

        /// <summary>Around a figure, or around the empty ground where one can stand.</summary>
        Rect? Place(PlayerSide side, int slot)
        {
            if (slot < 0) return null;
            var arena = _match.Arena;
            var ground = arena.Slot(side, slot).transform.position;
            float reach = 0.9f * arena.UnitScale;
            var area = new Bounds();
            bool first = true;
            foreach (var offset in new[] { Vector3.left, Vector3.right, Vector3.back })
            {
                Add(ref area, ref first, _match.Hud.Overlay.WorldToScreen(ground + offset * reach * (offset == Vector3.back ? 1.35f : 1))); // The badge lies in front.
                Add(ref area, ref first, _match.Hud.Overlay.WorldToScreen(ground + offset * reach + Vector3.up * 1.25f * arena.UnitScale));
            }
            return new Rect(area.min, area.size);
        }

        void Add(ref Bounds area, ref bool first, Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screen,
                _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera, out var point);
            if (first) area = new Bounds(point, Vector3.zero);
            else area.Encapsulate(point);
            first = false;
        }
    }
}
