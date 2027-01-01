using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Arena;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// The campaign map: puts the stops on the 3D map, shows how far the player has come and starts the matches. What is won
    /// is up to <see cref="PlayerProgress"/>; the map only shows it, and shows a new stop opening once.
    /// </summary>
    [DefaultExecutionOrder(10)] // After the camera, so that the stops do not trail behind the ground.
    public sealed class CampaignController : MonoBehaviour
    {
        [SerializeField] ProgressionRules progression;
        [SerializeField] CampaignMap map;
        [SerializeField] CampaignCamera view;
        [SerializeField] DashedWay way;
        [Tooltip("The potato that stands at the player's stop.")]
        [SerializeField] Transform pawn;
        [Tooltip("How far past its stop the potato waits, so that the medallion does not hide it. 1: at the next stop.")]
        [SerializeField, Range(0, 0.9f)] float pawnLead = 0.26f;
        [Tooltip("The same at a boss, whose medallion is larger and wears a crown.")]
        [SerializeField, Range(0, 0.9f)] float bossPawnLead = 0.42f;
        [Tooltip("The same at the last stop, where the way ends.")]
        [SerializeField] Vector3 pawnPlaceAtEnd = new Vector3(0, 0, 2.3f);
        [SerializeField] MapDrag handle;
        [SerializeField] CampaignStop stopPrefab;
        [Tooltip("Everything but the chapter's window. Switched off while that is open.")]
        [SerializeField] CanvasGroup content;
        [SerializeField] ChapterPanel panel;
        [Header("Top of the screen")]
        [SerializeField] Button back;
        [SerializeField] Button deck;
        [SerializeField] WaitingPots pots;
        [SerializeField] MedalCounter medals;
        [SerializeField] LevelPlate level;
        [Header("Where the map ends")]
        [SerializeField] RectTransform moreLabel;
        [Tooltip("In the middle of the map, this far from the last stop.")]
        [SerializeField] Vector3 morePlace = new Vector3(0, 1.5f, 9.5f);
        [Header("Pace")]
        [Tooltip("How far north of the player's stop the picture is centred: what lies ahead counts more than what is behind.")]
        [SerializeField] float lookAhead = 5;
        [SerializeField, Min(0)] float walkTime = 1.3f;

        readonly List<CampaignStop> _stops = new List<CampaignStop>();
        int _chapter;
        /// <summary>The focus came from the pointer: it follows the map instead of holding it.</summary>
        bool _roaming;

        PlayerProgress Progress => GameFlow.Progress(progression);
        internal IReadOnlyList<CampaignStop> Stops => _stops;
        internal ChapterPanel Panel => panel;
        internal CampaignCamera View => view;
        internal MapDrag Handle => handle;
        internal DashedWay Way => way;
        internal Button BackButton => back;
        internal WaitingPots Pots => pots;
        internal LevelPlate Level => level;
        internal bool IsUnlocking { get; private set; }

        void Awake()
        {
            back.onClick.AddListener(() => GameFlow.GoHome());
            if (GameFlow.HasRun) back.GetComponentInChildren<Text>(true).text = Loc.T("hub.back");
            deck.onClick.AddListener(() => GameFlow.GoHome(HubPage.DeckBuilder));
            handle.Moved += () => _roaming = true;
            panel.FightAsked += Fight;
            panel.Closed += () =>
            {
                content.interactable = true;
                Focus(_stops[_chapter]);
            };
            panel.gameObject.SetActive(false);
        }

        void Start()
        {
            int count = Mathf.Min(map.Stops.Count, progression.Campaign.Chapters.Count);
            for (int i = 0; i < count; i++) _stops.Add(CreateStop(i));
            way.Build(Enumerable.Range(0, count - 1).Select(Stretch));
            ShowHeader();

            int won = Mathf.Min(Progress.ChaptersWon, count);
            int shown = Mathf.Min(GameFlow.ChaptersShown ?? won, won);
            GameFlow.ChaptersShown = won; // Now, so that it is shown once even when the player leaves in the middle.
            ShowProgress(shown);

            // After a lost or repeated match the map opens where that was fought.
            int start = shown < won ? shown : Mathf.Min(GameFlow.Chapter ?? won, count - 1);
            view.Jump(PictureOf(start));
            LinkHeader(_stops[start]);
            Focus(_stops[start]);
            if (shown < won) StartCoroutine(Unlock(shown, won));
        }

        // ---- The map ----

        CampaignStop CreateStop(int index)
        {
            var stop = Instantiate(stopPrefab, handle.transform, false);
            stop.name = "Stop " + (index + 1);
            stop.Init(index, progression.Campaign.Chapters[index].boss);
            stop.onClick.AddListener(() => Open(stop));
            stop.Reached += Reach;
            if (index > 0)
            {
                Link(stop, back, deck, null, _stops[index - 1]);
                Link(_stops[index - 1], back, deck, stop, index > 1 ? _stops[index - 2] : null);
            }
            return stop;
        }

        static void Link(Selectable from, Selectable left, Selectable right, Selectable up, Selectable down) =>
            from.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = left, selectOnRight = right, selectOnUp = up, selectOnDown = down };

        /// <summary>From the buttons at the top one comes back to where one was.</summary>
        void LinkHeader(CampaignStop stop)
        {
            Link(back, null, stop, null, deck);
            Link(deck, null, stop, back, pots.gameObject.activeSelf ? pots.Button : (Selectable)stop);
            Link(pots.Button, null, stop, deck, stop);
        }

        Vector3[] Stretch(int index)
        {
            var points = new List<Vector3> { map.Stops[index].position };
            if (index < map.Paths.Count) points.AddRange(map.Paths[index].Cast<Transform>().Select(p => p.position));
            points.Add(map.Stops[index + 1].position);
            return points.ToArray();
        }

        float PictureOf(int stop) => map.Stops[stop].position.z + lookAhead;

        /// <summary>As if this many chapters were won.</summary>
        void ShowProgress(int won)
        {
            for (int i = 0; i < _stops.Count; i++) _stops[i].SetState(i < won ? StopState.Won : i == won ? StopState.Next : StopState.Locked);
            Walk(Mathf.Min(won, _stops.Count - 1));
        }

        void Walk(float stops)
        {
            way.Fill(stops);
            int from = Mathf.Clamp((int)stops, 0, _stops.Count - 1), to = Mathf.Min(from + 1, _stops.Count - 1);
            float lead = Mathf.Lerp(LeadAt(from), LeadAt(to), stops - from);
            float place = stops + lead, end = _stops.Count - 1;
            float beyond = lead > 0 ? Mathf.Clamp01((place - end) / lead) : 0;
            float further = pawnLead > 0 ? LeadAt(_stops.Count - 1) / pawnLead : 1;
            pawn.position = way.PointAt(Mathf.Min(place, end)) + pawnPlaceAtEnd * (beyond * further);

            float LeadAt(int stop) => _stops[stop].IsBoss ? bossPawnLead : pawnLead;
        }

        IEnumerator Unlock(int from, int to)
        {
            IsUnlocking = true;
            yield return new WaitForSeconds(0.35f);
            for (int i = from; i < to; i++)
            {
                yield return _stops[i].Pop(StopState.Won);
                if (i + 1 >= _stops.Count) break;
                if (!_roaming) view.GlideTo(PictureOf(i + 1));
                yield return Tween.Run(walkTime, t => Walk(i + Mathf.SmoothStep(0, 1, t)));
                yield return _stops[i + 1].Pop(StopState.Next);
                if (!_roaming && !panel.IsOpen && EventSystem.current.currentSelectedGameObject == _stops[i].gameObject) Focus(_stops[i + 1]);
            }
            IsUnlocking = false;
        }

        void LateUpdate()
        {
            KeepFocus();
            float middle = view.View.WorldToViewportPoint(new Vector3(0, 0, view.Focus)).z;
            for (int i = 0; i < _stops.Count; i++)
            {
                var at = view.View.WorldToViewportPoint(map.Stops[i].position);
                bool visible = at.z > 1;
                _stops[i].Place(visible ? (Vector2)at : new Vector2(0.5f, -2), visible ? Mathf.Clamp(middle / at.z, 0.7f, 1.2f) : 1);
            }
            var last = map.Stops[map.Stops.Count - 1].position;
            var end = view.View.WorldToViewportPoint(new Vector3(0, last.y, last.z) + morePlace);
            moreLabel.anchorMin = moreLabel.anchorMax = end.z > 1 ? (Vector2)end : new Vector2(0.5f, 3);
        }

        // ---- Focus ----

        static void Focus(Selectable control) => EventSystem.current.SetSelectedGameObject(control.gameObject);

        void Reach(CampaignStop stop)
        {
            _roaming = false;
            LinkHeader(stop);
            view.GlideTo(PictureOf(stop.Index));
        }

        /// <summary>
        /// A click on the map takes the focus away, and then keyboard and gamepad would be dead. The stop in the middle of the
        /// picture gets it, without a frame.
        /// </summary>
        void KeepFocus()
        {
            var current = EventSystem.current.currentSelectedGameObject;
            if (current == null)
            {
                if (panel.IsOpen)
                {
                    Focus(panel.FightButton);
                    return;
                }
                _roaming = true;
            }
            if (!_roaming || panel.IsOpen) return;
            var nearest = _stops.OrderBy(s => Mathf.Abs(Mathf.Clamp(PictureOf(s.Index), view.Min, view.Max) - view.Focus)).First();
            if (current == nearest.gameObject) return;
            LinkHeader(nearest);
            EventSystem.current.SetSelectedGameObject(nearest.gameObject, new PointerEventData(EventSystem.current));
        }

        // ---- Chapters ----

        internal void Open(CampaignStop stop)
        {
            if (stop.State == StopState.Locked)
            {
                stop.Refuse();
                return;
            }
            _chapter = stop.Index;
            content.interactable = false;
            panel.Open(Progress, _chapter);
        }

        void Fight()
        {
            // The deck builder says what is wrong with the deck.
            if (!GameFlow.StartMatch(new DeckStorage().Current(Progress, out _), _chapter)) GameFlow.GoHome(HubPage.DeckBuilder);
        }

        // ---- Top of the screen ----

        void ShowHeader()
        {
            medals.Show(Progress.Medals);
            level.Show(Progress);
            pots.Show(Progress);
        }

        void Update()
        {
            if (BackKey.Pressed) Escape();
        }

        internal void Escape()
        {
            if (panel.IsOpen) panel.Close();
            else GameFlow.GoHome();
        }
    }
}
