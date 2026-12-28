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

        /// <summary>
        /// A deck for a player who has not built one: everything they own, the rarest first, as far as it fits. It breaks the
        /// rules while they own too few units.
        /// </summary>
        public static DeckData Ready(CardCollection collection, UnlockState unlocks)
        {
            var owned = collection.InOrder().Where(unlocks.IsUnlocked).ToArray();
            return Create(owned.OfType<PotatoCardData>().Take(DeckRules.MaxUnits), owned.OfType<SpellCardData>().Take(DeckRules.MaxSpells));
        }

        /// <summary>The cards as printed.</summary>
        public PlayerDeck ToPlayerDeck() => new PlayerDeck(
            units.Select(u => u.ToDefinition()).ToArray(),
            spells.Select(s => s.ToDefinition()).ToArray());

        /// <summary>With the upgrades of each unit.</summary>
        public PlayerDeck ToPlayerDeck(EconomyConfig economy, System.Func<PotatoCardData, int> eliteOf) => new PlayerDeck(
            units.Select(u => (unit: u, elite: eliteOf(u))).Select(u => u.unit.ToDefinition(u.elite, economy.StatMultiplier(u.elite))).ToArray(),
            spells.Select(s => s.ToDefinition()).ToArray());
    }

    /// <summary>
    /// Finds a card asset from the definition id carried by events and views. With the collection it knows every card, so
    /// nothing it lists tells which of them are in a deck.
    /// </summary>
    public sealed class CardCatalog
    {
        readonly Dictionary<string, CardData> _cards = new Dictionary<string, CardData>();
        readonly Dictionary<string, SynergyGroupSO> _synergies = new Dictionary<string, SynergyGroupSO>();

        public CardCatalog(CardCollection collection, params DeckData[] decks) : this(collection.InOrder().Concat(decks.SelectMany(CardsOf))) { }

        public CardCatalog(params DeckData[] decks) : this(decks.SelectMany(CardsOf)) { }

        CardCatalog(IEnumerable<CardData> cards)
        {
            foreach (var card in cards) _cards[card.Id] = card;
            foreach (var unit in _cards.Values.OfType<PotatoCardData>())
                foreach (var group in unit.SynergyGroups)
                    if (group != null) _synergies[group.Id] = group;
        }

        static IEnumerable<CardData> CardsOf(DeckData deck) => deck.Units.Cast<CardData>().Concat(deck.Spells);

        public PotatoCardData Unit(string id) => (PotatoCardData)_cards[id];
        public SpellCardData Spell(string id) => (SpellCardData)_cards[id];
        public SynergyGroupSO Synergy(string id) => _synergies[id];
        /// <summary>All units it knows that belong to the group.</summary>
        public IEnumerable<PotatoCardData> Members(string synergyId) => _cards.Values.OfType<PotatoCardData>()
            .Where(u => u.SynergyGroups.Any(g => g != null && g.Id == synergyId));
    }
}
