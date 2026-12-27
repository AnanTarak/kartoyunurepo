namespace PatatesJoe.Core
{
    /// <summary>How many cards a deck may hold. The deck builder, the save file and the match all ask here.</summary>
    public static class DeckRules
    {
        public const int MinUnits = 8, MaxUnits = 20;
        public const int MinSpells = 0, MaxSpells = 6;

        public static DeckCheck Check(int units, int spells) => new DeckCheck(units, spells);
    }

    /// <summary>Result of <see cref="DeckRules.Check"/>. At most one of missing and extra is above zero per kind.</summary>
    public readonly struct DeckCheck
    {
        public readonly int Units, Spells;

        internal DeckCheck(int units, int spells)
        {
            Units = units;
            Spells = spells;
        }

        public int MissingUnits => Above(DeckRules.MinUnits, Units);
        public int ExtraUnits => Above(Units, DeckRules.MaxUnits);
        public int MissingSpells => Above(DeckRules.MinSpells, Spells);
        public int ExtraSpells => Above(Spells, DeckRules.MaxSpells);

        public bool UnitsValid => MissingUnits == 0 && ExtraUnits == 0;
        public bool SpellsValid => MissingSpells == 0 && ExtraSpells == 0;
        public bool IsValid => UnitsValid && SpellsValid;

        static int Above(int a, int b) => a > b ? a - b : 0;
    }
}
