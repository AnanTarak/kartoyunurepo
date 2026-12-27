using PatatesJoe.Core;
using UnityEngine;

namespace PatatesJoe.Data
{
    /// <summary>Fields shared by every card asset. Rules numbers reach the core via ToDefinition().</summary>
    public abstract class CardData : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Stable key used by events, saves and decks. Do not change after release.")]
        [SerializeField] string id;
        [SerializeField] string displayName;
        [SerializeField] Rarity rarity;

        [Header("Presentation")]
        [SerializeField, TextArea] string description;
        [Tooltip("Short quote printed at the bottom of the card. Empty: only the description is shown.")]
        [SerializeField] string flavorQuote = "";
        [SerializeField] Sprite artwork;

        public string Id => id;
        public string DisplayName => displayName;
        public Rarity Rarity => rarity;
        public string Description => description;
        public string FlavorQuote => flavorQuote;
        public Sprite Artwork => artwork;
        public abstract CardType Type { get; }

        protected virtual void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(id)) id = name;
        }
    }
}
