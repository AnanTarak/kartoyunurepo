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

        public PotatoCardData Unit(string id) => units.FirstOrDefault(u => u != null && u.Id == id);
        public SpellCardData Spell(string id) => spells.FirstOrDefault(s => s != null && s.Id == id);
    }
}
