using System;
using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>The three saves of the campaign. An empty one starts a new game, the others go on. Emptying one is asked first.</summary>
    public sealed class SlotScreen : MonoBehaviour
    {
        [SerializeField] SlotCard[] slots;
        [SerializeField] Button back;
        [Tooltip("Only there when something went wrong.")]
        [SerializeField] Text message;
        [Tooltip("The three saves. Switched off while the question is open.")]
        [SerializeField] CanvasGroup content;
        [Header("Question before a slot is emptied")]
        [SerializeField] GameObject question;
        [SerializeField] Text questionTitle;
        [SerializeField] Text questionText;
        [SerializeField] Button yes;
        [SerializeField] Text yesLabel;
        [SerializeField] Button no;

        ProgressionRules _rules;
        int _asked;

        /// <summary>One screen back.</summary>
        public event Action Closed;

        internal IReadOnlyList<SlotCard> Slots => slots;
        internal Button BackButton => back;
        internal Button YesButton => yes;
        internal Button NoButton => no;
        internal bool Asks => question.activeSelf;
        internal string Message => message.text;

        void Awake()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                int slot = i;
                slots[i].PlayAsked += () => Play(slot);
                slots[i].ClearAsked += () => Ask(slot);
            }
            back.onClick.AddListener(() => Closed?.Invoke());
            yes.onClick.AddListener(Clear);
            no.onClick.AddListener(() => CloseQuestion(slots[_asked].ClearButton));
        }

        void OnEnable() => Loc.LanguageChanged += Refresh;

        void OnDisable()
        {
            Loc.LanguageChanged -= Refresh;
            question.SetActive(false); // It lies beside this screen, not in it.
        }

        /// <summary>Opens on the run that was played last.</summary>
        public void Open(ProgressionRules rules)
        {
            _rules = rules;
            gameObject.SetActive(true);
            message.text = "";
            question.SetActive(false);
            content.interactable = true;
            Refresh();
            Focus(slots.OrderBy(s => s.Summary.State == SlotState.Unreadable).ThenByDescending(s => s.Summary.LastPlayed ?? DateTime.MinValue).First());
        }

        void Refresh()
        {
            if (_rules == null) return;
            for (int i = 0; i < slots.Length; i++) slots[i].Show(i, SaveSlots.Describe(i, _rules));
        }

        void Play(int slot)
        {
            if (slots[slot].Summary.State == SlotState.Empty ? GameFlow.NewRun(slot) : GameFlow.ContinueRun(slot, _rules)) return;
            Refresh(); // The files changed since the screen was opened, or the disk is full.
            message.text = Loc.T("slot.failed");
            Focus(slots[slot]);
        }

        void Ask(int slot)
        {
            _asked = slot;
            var summary = slots[slot].Summary;
            questionTitle.text = Loc.T("slot.clear.title", slot + 1);
            questionText.text = summary.State == SlotState.Used
                ? Loc.T("slot.clear.text", SlotCard.NameOf(summary.PlayerName), summary.Percent, summary.Cards) : Loc.T("slot.clear.broken");
            yesLabel.text = Loc.T("slot.clear.yes");
            content.interactable = false;
            question.SetActive(true);
            EventSystem.current.SetSelectedGameObject(no.gameObject); // A second Enter must not empty anything.
        }

        void Clear()
        {
            bool done = SaveSlots.Clear(_asked);
            Refresh();
            message.text = done ? "" : Loc.T("slot.failed");
            CloseQuestion(done ? slots[_asked].PlayButton : slots[_asked].ClearButton);
        }

        void CloseQuestion(Selectable next)
        {
            question.SetActive(false);
            content.interactable = true;
            EventSystem.current.SetSelectedGameObject(next.gameObject);
        }

        internal void Escape()
        {
            if (Asks) CloseQuestion(slots[_asked].ClearButton);
            else Closed?.Invoke();
        }

        static void Focus(SlotCard slot) =>
            EventSystem.current.SetSelectedGameObject((slot.PlayButton.gameObject.activeSelf ? slot.PlayButton : slot.ClearButton).gameObject);
    }
}
