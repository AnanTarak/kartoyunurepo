using System;
using System.Collections.Generic;

namespace PatatesJoe.Data
{
    /// <summary>
    /// What collection.json holds. Append fields only: a field that an older file lacks keeps its default here. The deck
    /// has a file of its own (<see cref="DeckStorage"/>).
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 2;

        public int version = CurrentVersion;
        /// <summary>Set to true by hand to own every card while testing.</summary>
        public bool unlockEverything;
        /// <summary>Card ids, units and spells. The spells that are open from the start are not in here.</summary>
        public List<string> unlocked = new List<string>();
        public int medals;
        /// <summary>Pots of the first run that are broken, see <see cref="PotRules.StarterPots"/>.</summary>
        public int starterPotsOpened;
        /// <summary>Paid for in the shop and not broken yet.</summary>
        public int boughtPots;
        /// <summary>The first run is over, and stays so when the number of starter pots is changed later.</summary>
        public bool starterDone;
    }
}
