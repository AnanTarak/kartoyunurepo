namespace PatatesJoe.Core
{
    /// <summary>A mood that hangs over the whole arena while its source lives. Append new entries, never reorder.</summary>
    public enum WorldStateKind
    {
        None = 0,
        FullMoon = 1
    }

    public enum WorldStateEnd
    {
        /// <summary>It began, it did not end.</summary>
        None,
        /// <summary>The source died or changed sides.</summary>
        SourceLost,
        /// <summary>A counter cleared it.</summary>
        Dispelled
    }
}
