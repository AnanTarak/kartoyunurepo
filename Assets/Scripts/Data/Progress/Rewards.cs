namespace PatatesJoe.Data
{
    /// <summary>What an amount of XP did to the account.</summary>
    public readonly struct XpGain
    {
        public readonly int Xp;
        public readonly int LevelsGained;
        /// <summary>Medals and pots for the new levels.</summary>
        public readonly int Medals, Pots;

        public XpGain(int xp, int levelsGained, int medals, int pots)
        {
            Xp = xp;
            LevelsGained = levelsGained;
            Medals = medals;
            Pots = pots;
        }
    }

    /// <summary>What a finished match paid.</summary>
    public readonly struct MatchReward
    {
        /// <summary>For the match itself, without those for a new level.</summary>
        public readonly int Medals;
        public readonly XpGain Gain;

        public MatchReward(int medals, XpGain gain)
        {
            Medals = medals;
            Gain = gain;
        }
    }

    // Shown to the player through TurkishText.
    public enum UpgradeResult { Ok, NotOwned, NotEnoughCopies, Highest,
        /// <summary>Joe stays as he is, see <see cref="PotatoCardData.IsStoryCard"/>.</summary>
        Story }
}
