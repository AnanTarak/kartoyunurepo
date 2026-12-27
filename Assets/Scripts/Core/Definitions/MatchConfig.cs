namespace PatatesJoe.Core
{
    public sealed class MatchConfig
    {
        public const int DefaultNexusHp = 5000;

        public int NexusHp { get; }
        public int HandSize { get; }
        public int BoardSlots { get; }

        /// <summary>Owner turn starts a dead unit waits before re-entering the draw queue.</summary>
        public int GraveyardTurns { get; }

        /// <summary>If true, an attacked unit strikes back at the same time.</summary>
        public bool DefenderRetaliates { get; }

        public MatchConfig(int nexusHp = DefaultNexusHp, int handSize = 4, int boardSlots = 4,
            int graveyardTurns = 2, bool defenderRetaliates = false)
        {
            NexusHp = nexusHp;
            HandSize = handSize;
            BoardSlots = boardSlots;
            GraveyardTurns = graveyardTurns;
            DefenderRetaliates = defenderRetaliates;
        }
    }
}
