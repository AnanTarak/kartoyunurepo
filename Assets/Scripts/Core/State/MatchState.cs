namespace PatatesJoe.Core
{
    sealed class MatchState
    {
        readonly PlayerState[] _players;

        public MatchConfig Config { get; }
        public IRandom Random { get; }
        public PlayerSide ActiveSide { get; set; }
        public int TurnNumber { get; set; }
        public PlayerSide? Winner { get; set; }
        /// <summary>Kept up to date by <see cref="WorldStateSystem"/>.</summary>
        public WorldStateKind World { get; set; }

        public PlayerState Active => this[ActiveSide];
        public PlayerState this[PlayerSide side] => _players[(int)side];

        public MatchState(MatchConfig config, IRandom random)
        {
            Config = config;
            Random = random;
            _players = new[]
            {
                new PlayerState(PlayerSide.One, config),
                new PlayerState(PlayerSide.Two, config)
            };
        }

        public bool IsOnBoard(UnitCard unit) => this[unit.Controller].SlotOf(unit) >= 0;

        public UnitCard FindOnBoard(int unitId)
        {
            foreach (var player in _players)
                foreach (var unit in player.Board)
                    if (unit != null && unit.Id == unitId)
                        return unit;
            return null;
        }
    }
}
