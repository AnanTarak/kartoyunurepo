using System;
using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core;
using UnityEngine;

namespace PatatesJoe.Data
{
    /// <summary>
    /// How the rival's deck is put together. Each match draws a new one from the whole collection, also from cards the player
    /// has not unlocked.
    /// </summary>
    [CreateAssetMenu(fileName = "RivalDeckRules", menuName = "Mashed!/Rival Deck Rules")]
    public sealed class RivalDeckRules : ScriptableObject
    {
        [Serializable]
        public sealed class CardWeight
        {
            public CardData card;
            [Tooltip("Among the cards of its rarity. 2: twice as often, 0.5: half as often, 0: never.")]
            [Min(0)] public float multiplier = 1;
        }

        [SerializeField] CardCollection collection;
        [Header("Size of the deck")]
        [Tooltip("Fewest and most units. A deck always has 8 to 20, whatever is entered here.")]
        [SerializeField] Vector2Int units = new Vector2Int(DeckRules.MinUnits, DeckRules.MaxUnits);
        [Tooltip("Fewest and most spells. A deck always has 0 to 6, whatever is entered here.")]
        [SerializeField] Vector2Int spells = new Vector2Int(DeckRules.MinSpells, DeckRules.MaxSpells);
        [Tooltip("From this many (X) to this many (Y) more units, and more spells, than the player has. Below zero: fewer. -20 and 20: the size of the player's deck does not matter.")]
        [SerializeField] Vector2Int sizeDifference = new Vector2Int(-1, 0);
        [Header("Chances, as weights")]
        [Tooltip("Shared by the cards of this rarity that are not in the deck yet. More weight on the rarer cards: a stronger rival.")]
        [SerializeField, Min(0)] float common = 85;
        [SerializeField, Min(0)] float rare = 11;
        [SerializeField, Min(0)] float veryRare = 3;
        [SerializeField, Min(0)] float legendary = 1;
        [Tooltip("How closely the rival keeps up with the rarer cards of the player. 0: only the weights above count. 1: units and spells are as rare as the player's, and the weights are what every rival gets at least.")]
        [SerializeField, Range(0, 1)] float playerInfluence = 1;
        [Tooltip("A unit comes this many times as often for each of its synergy groups that is in the deck already. 1: groups do not matter.")]
        [SerializeField, Min(1)] float synergy = 1.5f;
        [Tooltip("Optional: cards the rival should have more or less often than others of their rarity.")]
        [SerializeField] List<CardWeight> cards = new List<CardWeight>();

        /// <summary>A valid deck that lives only in memory; whoever asked for it destroys it. The same random numbers give the same deck.</summary>
        public DeckData Build(IRandom random, DeckData playerDeck)
        {
            var deck = DeckData.Create(
                Draw(random, collection.Units, units, playerDeck.Units, DeckRules.MinUnits, DeckRules.MaxUnits),
                Draw(random, collection.Spells, spells, playerDeck.Spells, DeckRules.MinSpells, DeckRules.MaxSpells));
            deck.name = "Rival's deck";
            return deck;
        }

        T[] Draw<T>(IRandom random, IEnumerable<T> all, Vector2Int range, IReadOnlyList<T> players, int min, int max) where T : CardData
        {
            var pool = all.Where(c => c != null && !IsStory(c)).ToArray();
            int from = Mathf.Clamp(range.x, min, max);
            int count = DeckDraw.Size(random, players.Count + Mathf.Clamp(sizeDifference.x, -max, max),
                players.Count + Mathf.Clamp(sizeDifference.y, -max, max), from, Mathf.Clamp(range.y, from, max));
            var chances = new DeckChances { RarityWeight = r => WeightOf(r), Influence = Mathf.Clamp01(playerInfluence), Synergy = synergy };
            var candidates = pool.Select(c => new DeckCandidate(c.Rarity, MultiplierOf(c), GroupsOf(c))).ToArray();
            return DeckDraw.Cards(random, candidates, count, min, chances, players.Select(c => c.Rarity)).Select(i => pool[i]).ToArray();
        }

        /// <summary>The potatoes of the story fight for the player alone. A deck that was put together by hand goes through here too.</summary>
        public static DeckData WithoutStory(DeckData deck)
        {
            if (!deck.Units.Any(IsStory)) return deck;
            var copy = DeckData.Create(deck.Units.Where(u => !IsStory(u)), deck.Spells);
            copy.name = deck.name;
            return copy;
        }

        static bool IsStory(CardData card) => card is PotatoCardData unit && unit.IsStoryCard;

        float WeightOf(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Common: return common;
                case Rarity.Rare: return rare;
                case Rarity.VeryRare: return veryRare;
                default: return legendary;
            }
        }

        float MultiplierOf(CardData card) => cards.FirstOrDefault(c => c.card == card)?.multiplier ?? 1;

        static string[] GroupsOf(CardData card) => card is PotatoCardData unit
            ? unit.SynergyGroups.Where(g => g != null).Select(g => g.Id).Distinct().ToArray() : Array.Empty<string>();
    }
}
