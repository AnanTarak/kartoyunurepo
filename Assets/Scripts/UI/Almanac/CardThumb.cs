using System;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>Small picture and name of a related card. Locked cards show their silhouette. A click opens the card's page.</summary>
    public sealed class CardThumb : MonoBehaviour
    {
        [SerializeField] Button button;
        [SerializeField] Image artwork;
        [SerializeField] Text title;

        public CardData Card { get; private set; }
        public bool IsLocked { get; private set; }
        internal Button Button => button;

        public event Action<CardData> Clicked;

        void Awake() => button.onClick.AddListener(() => Clicked?.Invoke(Card));

        public void Show(CardData card, bool locked)
        {
            Card = card;
            IsLocked = locked;
            artwork.sprite = card.Artwork;
            artwork.enabled = card.Artwork != null;
            artwork.color = locked ? CardView.Silhouette : Color.white;
            title.text = card.DisplayName;
        }
    }
}
