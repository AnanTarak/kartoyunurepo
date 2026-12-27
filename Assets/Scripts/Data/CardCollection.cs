using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PatatesJoe.Data
{
    /// <summary>
    /// Every card a player may put in a deck. The editor keeps it up to date when a card asset is added or deleted
    /// (CardCollectionUpdater), and referencing it from the menu scene is what brings the cards into a build.
    /// </summary>
    public sealed class CardCollection : ScriptableObject
    {
        [SerializeField] PotatoCardData[] units = new PotatoCardData[0];
        [SerializeField] SpellCardData[] spells = new SpellCardData[0];

        public IReadOnlyList<PotatoCardData> Units => units;
        public IReadOnlyList<SpellCardData> Spells => spells;

        /// <summary>Units, then spells, the rarest first. The order of the deck builder and the almanac.</summary>
        public IEnumerable<CardData> InOrder()
        {
            var turkish = System.StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"), true);
            return units.Where(u => u != null).OrderByDescending(u => u.Rarity).ThenBy(u => u.DisplayName, turkish).Cast<CardData>()
                .Concat(spells.Where(s => s != null).OrderByDescending(s => s.Rarity));
        }

        /// <summary>Every unit of a synergy group.</summary>
        public IEnumerable<PotatoCardData> Members(SynergyGroupSO group) => units.Where(u => u != null && u.SynergyGroups.Contains(group));

        public PotatoCardData Unit(string id) => units.FirstOrDefault(u => u != null && u.Id == id);
        public SpellCardData Spell(string id) => spells.FirstOrDefault(s => s != null && s.Id == id);
    }
}
