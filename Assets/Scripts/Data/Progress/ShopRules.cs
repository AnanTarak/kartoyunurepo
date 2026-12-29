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
        PotOnly = 1,
        /// <summary>Joins in the story, neither sold nor in a pot. Follows from <see cref="PotatoCardData.IsStoryCard"/>, not from the table.</summary>
        Story = 2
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
            [Tooltip("0: the price of its rarity. Any other number is a price of its own for this card.")]
            [Min(0)] public int price;
            [Tooltip("PotOnly: exclusive to pots, never for sale. Units only; a spell is always for sale.")]
            public UnlockSource source;
        }

        [Header("Medals for a finished match")]
        [SerializeField, Min(0)] int medalsForWin = 60;
        [SerializeField, Min(0)] int medalsForLoss = 60;
        [Header("Prices in medals, units and spells alike")]
        [SerializeField, Min(0)] int potPrice = 700;
        [SerializeField, Min(0)] int common = 200;
        [SerializeField, Min(0)] int rare = 500;
        [SerializeField, Min(0)] int veryRare = 1500;
        [SerializeField, Min(0)] int legendary = 3000;
        [Header("Per card: what only pots have, and prices of its own")]
        [SerializeField] List<Entry> cards = new List<Entry>();

        public int PotPrice => potPrice;
        public int MedalsFor(bool won) => won ? medalsForWin : medalsForLoss;

        public int PriceOf(CardData card)
        {
            int own = Find(card)?.price ?? 0;
            return own > 0 ? own : PriceOf(card.Rarity);
        }

        public int PriceOf(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Common: return common;
                case Rarity.Rare: return rare;
                case Rarity.VeryRare: return veryRare;
                default: return legendary;
            }
        }

        /// <summary>Pots hold units only, so a spell that is not for sale could never be had.</summary>
        public UnlockSource SourceOf(CardData card) =>
            !(card is PotatoCardData unit) ? UnlockSource.ShopOrPot
            : unit.IsStoryCard ? UnlockSource.Story : Find(card)?.source ?? UnlockSource.ShopOrPot;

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
            }
            foreach (Rarity rarity in Enum.GetValues(typeof(Rarity)))
                if (PriceOf(rarity) <= 0) yield return $"'{rarity}' nadirliğindeki kartlar bedava: fiyatı 0.";
            if (potPrice <= 0) yield return "Saksı bedava: fiyatı 0.";
            if (medalsForWin <= 0 && medalsForLoss <= 0) yield return "Maçlar hiç madalya vermiyor.";
        }

        void OnValidate()
        {
            foreach (string problem in Problems()) Debug.LogWarning($"{name}: {problem}", this);
        }
    }
}
