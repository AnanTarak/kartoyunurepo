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
        public const int CurrentVersion = 3;

        public int version = CurrentVersion;
        /// <summary>Set to true by hand to own every card while testing.</summary>
        public bool unlockEverything;
        /// <summary>Card ids, units and spells. The spells that are open from the start are not in here.</summary>
        public List<string> unlocked = new List<string>();
        public int medals;
        /// <summary>Pots of the first run that are broken, see <see cref="PotRules.StarterPots"/>.</summary>
        public int starterPotsOpened;
        /// <summary>Paid for in the shop or won with a new level, and not broken yet.</summary>
        public int boughtPots;
        /// <summary>The first run is over, and stays so when the number of starter pots is changed later.</summary>
        public bool starterDone;

        // ---- Since version 3 ----

        /// <summary>Units with copies or upgrades. Whether a card is owned at all is only in <see cref="unlocked"/>.</summary>
        public List<CardCopies> copies = new List<CardCopies>();
        public int level = 1;
        /// <summary>Within the level.</summary>
        public int xp;
        /// <summary>Chapters won in a row from the first. The next one is open.</summary>
        public int chaptersWon;
    }

    [Serializable]
    public sealed class CardCopies
    {
        public string id;
        /// <summary>Copies on top of the card itself that no upgrade has used up yet.</summary>
        public int extra;
        public int elite;
    }
}
