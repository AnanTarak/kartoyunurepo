using System;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>One card in the deck builder's collection. A click puts it in the deck or takes it out.</summary>
    public sealed class DeckCard : MonoBehaviour
    {
        [SerializeField] CardView view;
        [SerializeField] Button button;
        [Tooltip("Tick shown on cards that are in the deck.")]
        [SerializeField] GameObject inDeckMark;

        public CardData Card { get; private set; }
        public Button Button => button;
        public bool InDeck => inDeckMark.activeSelf;

        public void Init(CardData card, Action<CardData> clicked)
        {
            Card = card;
            view.ShowCard(card);
            view.SetRaycastTarget(false); // The button takes the pointer.
            button.onClick.AddListener(() => clicked(card));
        }

        public void SetInDeck(bool inDeck)
        {
            inDeckMark.SetActive(inDeck);
            view.SetGlow(inDeck ? new Color(0.45f, 0.95f, 0.35f) : Color.clear, 5);
        }
    }
}
