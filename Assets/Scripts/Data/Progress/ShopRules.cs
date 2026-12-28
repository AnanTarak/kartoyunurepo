using System;
using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core;
using UnityEngine;

namespace PatatesJoe.Data
{
    // Values are serialized: append new entries, never reorder.
    public enum UnlockSource
    {
        /// <summary>Sold for medals, and a unit also comes out of pots.</summary>
        ShopOrPot = 0,
        /// <summary>Never sold. The shop shows it as a silhouette with a hint.</summary>
        PotOnly = 1
    }

    /// <summary>
    /// Prices, exclusives and what a match pays. A table of its own, so that no card asset has to be touched for it.
    /// </summary>
    [CreateAssetMenu(fileName = "ShopRules", menuName = "Mashed!/Shop Rules")]
    public sealed class ShopRules : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public CardData card;
            [Min(0)] public int price;
            [Tooltip("PotOnly: exclusive to pots, never for sale. Units only; a spell is always for sale.")]
            public UnlockSource source;
        }

        [Header("Medals for a finished match")]
        [SerializeField, Min(0)] int medalsForWin = 60;
        [SerializeField, Min(0)] int medalsForLoss = 25;
        [Header("Prices in medals")]
        [SerializeField, Min(0)] int potPrice = 75;
        [SerializeField] List<Entry> cards = new List<Entry>();
        [Header("Price of a card that is not in the list")]
        [SerializeField, Min(0)] int common = 60;
        [SerializeField, Min(0)] int rare = 100;
        [SerializeField, Min(0)] int veryRare = 150;
        [SerializeField, Min(0)] int legendary = 200;

        public int PotPrice => potPrice;
        public int MedalsFor(bool won) => won ? medalsForWin : medalsForLoss;

        public int PriceOf(CardData card)
        {
            var entry = Find(card);
            if (entry != null) return entry.price;
            switch (card.Rarity)
            {
                case Rarity.Common: return common;
                case Rarity.Rare: return rare;
                case Rarity.VeryRare: return veryRare;
                default: return legendary;
            }
        }

        /// <summary>Pots hold units only, so a spell that is not for sale could never be had.</summary>
        public UnlockSource SourceOf(CardData card) =>
            card is PotatoCardData ? Find(card)?.source ?? UnlockSource.ShopOrPot : UnlockSource.ShopOrPot;

        Entry Find(CardData card) => cards.FirstOrDefault(e => e.card == card);

        /// <summary>What is wrong with the table in the Inspector, in the designer's language. The game copes with all of it.</summary>
        internal IEnumerable<string> Problems()
        {
            foreach (var lines in cards.Where(e => e.card != null).GroupBy(e => e.card))
            {
                var used = lines.First();
                if (lines.Count() > 1) yield return $"'{lines.Key.name}' listede {lines.Count()} kez var. Yalnızca ilk satır geçerli.";
                if (lines.Key is SpellCardData && used.source == UnlockSource.PotOnly)
                    yield return $"'{lines.Key.name}' bir büyü. Saksıdan büyü çıkmaz, bu yüzden yine de satılır.";
                else if (used.price <= 0 && used.source != UnlockSource.PotOnly) yield return $"'{lines.Key.name}' bedava: fiyatı 0.";
            }
            if (potPrice <= 0) yield return "Saksı bedava: fiyatı 0.";
        }

        void OnValidate()
        {
            foreach (string problem in Problems()) Debug.LogWarning($"{name}: {problem}", this);
        }
    }
}
