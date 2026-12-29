using System;
using System.Globalization;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>One save on the slot screen: what is in it, the way into it, and the way to empty it.</summary>
    public sealed class SlotCard : MonoBehaviour
    {
        [SerializeField] Text title;
        [Tooltip("What is shown of a run. Hidden while the slot is empty or broken.")]
        [SerializeField] GameObject details;
        [SerializeField] Text playerName;
        [SerializeField] Text percent;
        [Tooltip("Its right anchor moves with the percentage.")]
        [SerializeField] RectTransform fill;
        [SerializeField] Text cards;
        [SerializeField] Text level;
        [SerializeField] Text medals;
        [SerializeField] Text played;
        [Tooltip("Says that the slot is empty or cannot be read.")]
        [SerializeField] Text note;
        [SerializeField] Button play;
        [SerializeField] Text playLabel;
        [SerializeField] Button clear;

        public event Action PlayAsked, ClearAsked;

        internal SlotSummary Summary { get; private set; }
        internal Button PlayButton => play;
        internal Button ClearButton => clear;
        internal string PlayText => playLabel.text;
        internal bool ShowsDetails => details.activeSelf;
        internal string Text => string.Join("\n", title.text, playerName.text, percent.text, cards.text, level.text, medals.text, played.text);
        internal string NoteText => note.text;

        void Awake()
        {
            play.onClick.AddListener(() => PlayAsked?.Invoke());
            clear.onClick.AddListener(() => ClearAsked?.Invoke());
        }

        public void Show(int slot, SlotSummary summary)
        {
            Summary = summary;
            bool used = summary.State == SlotState.Used;
            title.text = Loc.T("slot.title", slot + 1);
            details.SetActive(used);
            note.gameObject.SetActive(!used);
            note.text = used ? "" : Loc.T(summary.State == SlotState.Empty ? "slot.empty" : "slot.unreadable");
            playLabel.text = Loc.T(used ? "slot.continue" : "slot.new");
            play.gameObject.SetActive(summary.State != SlotState.Unreadable);
            clear.gameObject.SetActive(summary.State != SlotState.Empty);
            if (!used) return;

            playerName.text = NameOf(summary.PlayerName);
            percent.text = Loc.T("slot.percent", summary.Percent);
            fill.anchorMax = new Vector2(summary.Percent / 100f, fill.anchorMax.y);
            cards.text = Loc.T("slot.cards", summary.Cards, summary.AllCards);
            level.text = summary.XpNeeded > 0 ? Loc.T("slot.level", summary.Level, Number(summary.Xp), Number(summary.XpNeeded)) : Loc.T("slot.levelMax", summary.Level);
            medals.text = Number(summary.Medals);
            played.text = summary.LastPlayed is DateTime time ? Loc.T("slot.played", time.ToString("d MMM yyyy HH:mm", Culture)) : "";
        }

        /// <summary>Before the player has typed a name, and in a run from before the names.</summary>
        internal static string NameOf(string name) => string.IsNullOrWhiteSpace(name) ? Loc.T("slot.noName") : name;

        static CultureInfo Culture => CultureInfo.GetCultureInfo(Loc.Language);

        static string Number(int value) => value.ToString("N0", Culture);
    }
}
