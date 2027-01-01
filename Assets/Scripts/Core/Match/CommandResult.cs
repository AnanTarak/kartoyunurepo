namespace PatatesJoe.Core
{
    /// <summary>Why a player command was refused. A refused command changes nothing.</summary>
    public enum CommandResult
    {
        Ok,
        MatchNotRunning,
        /// <summary>Sent from inside an event callback, while the previous command still resolves.</summary>
        StillResolving,
        NotYourTurn,
        CardNotInHand,
        InvalidSlot,
        InvalidAttacker,
        AttackerExhausted,
        InvalidTarget,
        PlayerGuarded
    }
}
