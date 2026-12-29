using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core;
using PatatesJoe.Data;

namespace PatatesJoe.UI
{
    /// <summary>
    /// The developer's sandbox: a deck and card levels for each side. It lives only in memory, and so does the progress the
    /// match goes by meanwhile. While <see cref="GameFlow.Sandbox"/> holds one, no save is read or written.
    /// </summary>
    sealed class SandboxMatch
    {
        /// <summary>A single potato is enough to try something out; the hand has no room for more than the usual deck.</summary>
        public const int MinUnits = 1;

        sealed class Side
        {
            public readonly List<CardData> Cards = new List<CardData>();
            public readonly Dictionary<string, int> Elite = new Dictionary<string, int>();
            public DeckData Deck;
        }

        /// <summary>Put over the match by its controller. The scene of the set-up knows the prefab.</summary>
        public SandboxPanel Panel;

        readonly Side _one = new Side(), _two = new Side();
        PlayerProgress _progress;

        Side Of(PlayerSide side) => side == PlayerSide.One ? _one : _two;

        /// <summary>Every card open, no file behind it.</summary>
        public PlayerProgress Progress(ProgressionRules rules) => _progress = _progress ?? PlayerProgress.Everything(rules);

        public bool Has(PlayerSide side, CardData card) => Of(side).Cards.Contains(card);
        public int UnitCount(PlayerSide side) => Of(side).Cards.Count(c => c is PotatoCardData);
        public int SpellCount(PlayerSide side) => Of(side).Cards.Count(c => c is SpellCardData);

        /// <summary>Both sides have a deck to play with.</summary>
        public bool IsReady => UnitCount(PlayerSide.One) >= MinUnits && UnitCount(PlayerSide.Two) >= MinUnits;

        /// <summary>Puts a card in or takes it out. False when the deck is full.</summary>
        public bool Toggle(PlayerSide side, CardData card)
        {
            var own = Of(side);
            if (!own.Cards.Remove(card))
            {
                bool full = card is PotatoCardData ? UnitCount(side) >= DeckRules.MaxUnits : SpellCount(side) >= DeckRules.MaxSpells;
                if (full) return false;
                own.Cards.Add(card);
            }
            own.Deck = null;
            return true;
        }

        public void SetDeck(PlayerSide side, IEnumerable<CardData> cards)
        {
            Of(side).Cards.Clear();
            Of(side).Deck = null;
            foreach (var card in cards) if (!Has(side, card)) Toggle(side, card);
        }

        public DeckData DeckOf(PlayerSide side)
        {
            var own = Of(side);
            if (own.Deck == null) own.Deck = DeckData.Create(own.Cards.OfType<PotatoCardData>(), own.Cards.OfType<SpellCardData>());
            return own.Deck;
        }

        /// <summary>Upgrades of a unit on this side, 0 to the highest. Joe too: here he is a test like any other card.</summary>
        public int EliteOf(PlayerSide side, PotatoCardData card) => Of(side).Elite.TryGetValue(card.Id, out int elite) ? elite : 0;

        public void SetElite(PlayerSide side, PotatoCardData card, int elite) => Of(side).Elite[card.Id] = elite;
    }
}
