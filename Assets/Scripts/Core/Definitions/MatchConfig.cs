namespace PatatesJoe.Core
{
    public sealed class MatchConfig
    {
        public const int DefaultPlayerHp = 5000;

        public int PlayerHp { get; }
        readonly int _playerHpTwo;
        public int HandSize { get; }
        public int BoardSlots { get; }

        /// <summary>Owner turn starts a dead unit waits before re-entering the draw queue.</summary>
        public int GraveyardTurns { get; }

        /// <summary>If true, an attacked unit strikes back at the same time.</summary>
        public bool DefenderRetaliates { get; }

        /// <summary>
        /// Share of every damage that a unit is spared after it was played from the hand or came back from the graveyard, until
        /// its player's next turn starts. 0: none.
        /// </summary>
        public double DeployProtection { get; }

        /// <summary>False: both decks are drawn in the order they are given in, for a match that is set up beforehand.</summary>
        public bool ShuffleDecks { get; }

        public MatchConfig(int playerHp = DefaultPlayerHp, int handSize = 4, int boardSlots = 4,
            int graveyardTurns = 2, bool defenderRetaliates = false, int? playerHpTwo = null,
            double deployProtection = 0, bool shuffleDecks = true)
        {
            PlayerHp = playerHp;
            _playerHpTwo = playerHpTwo ?? playerHp;
            HandSize = handSize;
            BoardSlots = boardSlots;
            GraveyardTurns = graveyardTurns;
            DefenderRetaliates = defenderRetaliates;
            DeployProtection = System.Math.Max(0, System.Math.Min(1, deployProtection));
            ShuffleDecks = shuffleDecks;
        }

        /// <summary>Starting and maximum HP of a side. The account level sets the player's, the chapter the rival's.</summary>
        public int PlayerHpOf(PlayerSide side) => side == PlayerSide.One ? PlayerHp : _playerHpTwo;
    }
}
