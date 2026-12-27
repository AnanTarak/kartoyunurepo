using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core;
using UnityEngine;

namespace PatatesJoe.Data
{
    [CreateAssetMenu(fileName = "Deck", menuName = "Mashed!/Deck")]
    public sealed class DeckData : ScriptableObject
    {
        [SerializeField] PotatoCardData[] units = new PotatoCardData[0];
        [SerializeField] SpellCardData[] spells = new SpellCardData[0];

        public IReadOnlyList<PotatoCardData> Units => units;
        public IReadOnlyList<SpellCardData> Spells => spells;

        /// <summary>Whether the deck is allowed into a match.</summary>
        public DeckCheck Check() => DeckRules.Check(units.Length, spells.Length);

        /// <summary>A deck that lives only in memory, e.g. one read from the player's save file.</summary>
        public static DeckData Create(IEnumerable<PotatoCardData> units, IEnumerable<SpellCardData> spells)
        {
            var deck = CreateInstance<DeckData>();
            deck.name = "Player's own deck";
            deck.hideFlags = HideFlags.DontSave; // Survives the change from menu to match.
            deck.units = units.ToArray();
            deck.spells = spells.ToArray();
            return deck;
        }

        public PlayerDeck ToPlayerDeck() => new PlayerDeck(
            units.Select(u => u.ToDefinition()).ToArray(),
            spells.Select(s => s.ToDefinition()).ToArray());
    }

    /// <summary>Finds a card asset from the definition id carried by events and views.</summary>
    public sealed class CardCatalog
    {
        readonly Dictionary<string, CardData> _cards = new Dictionary<string, CardData>();
        readonly Dictionary<string, SynergyGroupSO> _synergies = new Dictionary<string, SynergyGroupSO>();

        public CardCatalog(params DeckData[] decks)
        {
            foreach (var deck in decks)
                foreach (var card in deck.Units.Cast<CardData>().Concat(deck.Spells))
                    _cards[card.Id] = card;
            foreach (var unit in _cards.Values.OfType<PotatoCardData>())
                foreach (var group in unit.SynergyGroups)
                    if (group != null) _synergies[group.Id] = group;
        }

        public PotatoCardData Unit(string id) => (PotatoCardData)_cards[id];
        public SpellCardData Spell(string id) => (SpellCardData)_cards[id];
        public SynergyGroupSO Synergy(string id) => _synergies[id];
        /// <summary>Units of these decks that belong to the group.</summary>
        public IEnumerable<PotatoCardData> Members(string synergyId) => _cards.Values.OfType<PotatoCardData>()
            .Where(u => u.SynergyGroups.Any(g => g != null && g.Id == synergyId));
    }
}
