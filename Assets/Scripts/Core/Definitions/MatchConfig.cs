namespace PatatesJoe.Core
{
    public sealed class MatchConfig
    {
        public const int DefaultNexusHp = 5000;

        public int NexusHp { get; }
        readonly int _nexusHpTwo;
        public int HandSize { get; }
        public int BoardSlots { get; }

        /// <summary>Owner turn starts a dead unit waits before re-entering the draw queue.</summary>
        public int GraveyardTurns { get; }

        /// <summary>If true, an attacked unit strikes back at the same time.</summary>
        public bool DefenderRetaliates { get; }

        public MatchConfig(int nexusHp = DefaultNexusHp, int handSize = 4, int boardSlots = 4,
            int graveyardTurns = 2, bool defenderRetaliates = false, int? nexusHpTwo = null)
        {
            NexusHp = nexusHp;
            _nexusHpTwo = nexusHpTwo ?? nexusHp;
            HandSize = handSize;
            BoardSlots = boardSlots;
            GraveyardTurns = graveyardTurns;
            DefenderRetaliates = defenderRetaliates;
        }

        /// <summary>Starting and maximum HP of a side. The account level sets the player's, the chapter the rival's.</summary>
        public int NexusHpOf(PlayerSide side) => side == PlayerSide.One ? NexusHp : _nexusHpTwo;
    }
}
