using System;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// Before an online match. There is no server yet: the match is against a rival of this computer, and the window says so.
    /// It is played with the deck of the run that is loaded and pays like any match outside of a chapter.
    /// </summary>
    public sealed class OnlinePanel : MonoBehaviour
    {
        [SerializeField] Text text;
        [SerializeField] Text deck;
        [SerializeField] Button start;
        [SerializeField] Text startLabel;
        [SerializeField] Button back;

        enum Step { Match, Deck, Run }

        Step _next;
        DeckData _deck;

        public event Action Closed;
        /// <summary>There is no run yet, and the player wants to choose one.</summary>
        public event Action RunAsked;

        public bool IsOpen => gameObject.activeSelf;
        internal Button StartButton => start;
        internal Button BackButton => back;
        internal string Text => text.text + "\n" + deck.text;

        void Awake()
        {
            start.onClick.AddListener(GoOn);
            back.onClick.AddListener(Close);
        }

        /// <summary>A match needs a run that is past its first pots, because it is played with the run's own deck.</summary>
        internal static bool IsPlayable(ProgressionRules rules) =>
            GameFlow.HasRun && SaveSlots.Run.introDone && GameFlow.Progress(rules).StarterDone;

        public void Open(ProgressionRules rules)
        {
            _deck = IsPlayable(rules) ? new DeckStorage().Current(GameFlow.Progress(rules), out _) : null;
            var check = _deck != null ? _deck.Check() : default;
            _next = _deck == null ? Step.Run : check.IsValid ? Step.Match : Step.Deck;
            text.text = Loc.T(_next == Step.Run ? "online.needsRun" : "online.honest");
            deck.text = _deck == null ? "" : Loc.T("online.deck", SlotCard.NameOf(SaveSlots.Run.playerName), check.Units, check.Spells)
                + (check.IsValid ? "" : "\n" + TurkishText.Describe(check));
            startLabel.text = Loc.T(_next == Step.Run ? "online.chooseRun" : _next == Step.Deck ? "online.fixDeck" : "online.start");
            gameObject.SetActive(true);
            EventSystem.current.SetSelectedGameObject(start.gameObject);
        }

        void GoOn()
        {
            if (_next == Step.Match) GameFlow.StartMatch(_deck);
            else if (_next == Step.Deck) GameFlow.OpenHub(HubPage.DeckBuilder);
            else
            {
                gameObject.SetActive(false);
                RunAsked?.Invoke();
            }
        }

        public void Close()
        {
            if (!IsOpen) return;
            gameObject.SetActive(false);
            Closed?.Invoke();
        }
    }
}
