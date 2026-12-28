using System;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// One card in the grid of the deck builder, the almanac or the shop. What a click does is up to them; a right click asks
    /// for the card's almanac page.
    /// </summary>
    public sealed class DeckCard : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] CardView view;
        [SerializeField] Button button;
        [Tooltip("Tick shown on cards that are in the deck.")]
        [SerializeField] GameObject inDeckMark;

        public CardData Card { get; private set; }
        public Button Button => button;
        public bool InDeck => inDeckMark.activeSelf;
        public bool IsLocked { get; private set; }

        /// <summary>Clicked with the right button.</summary>
        public event Action<CardData> Inspected;

        public void Init(CardData card, Action<CardData> clicked)
        {
            Card = card;
            SetLocked(false);
            view.SetRaycastTarget(false); // The button takes the pointer.
            button.onClick.AddListener(() => clicked(card));
        }

        /// <summary>Locked: silhouette, name and a hint how to get the card.</summary>
        public void SetLocked(bool locked, string hint = "")
        {
            IsLocked = locked;
            if (locked) view.ShowLocked(Card, hint);
            else view.ShowCard(Card);
        }

        public void SetDimmed(bool dimmed) => view.SetDimmed(dimmed);

        /// <summary>The card whose page is open.</summary>
        public void SetOpen(bool open) => view.SetGlow(open ? new Color(1, 0.62f, 0.15f) : Color.clear, 6);

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Right) Inspected?.Invoke(Card);
        }

        public void SetInDeck(bool inDeck)
        {
            inDeckMark.SetActive(inDeck);
            view.SetGlow(inDeck ? new Color(0.45f, 0.95f, 0.35f) : Color.clear, 5);
        }
    }
}
