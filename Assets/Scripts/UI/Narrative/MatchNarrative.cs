using System;
using PatatesJoe.Core;
using UnityEngine;

namespace PatatesJoe.UI
{
    public enum MatchCue { Started, MyTurn, RivalTurn, UnitSummoned, UnitDied, BoardWiped, Won, Lost }

    /// <summary>One moment of a match that somebody may want to say something about.</summary>
    public readonly struct MatchCueInfo
    {
        public readonly MatchCue Cue;
        /// <summary>Whose turn, unit or result it is.</summary>
        public readonly PlayerSide Side;
        /// <summary>Id of the card asset, or null.</summary>
        public readonly string CardId;
        /// <summary>Chapter of the campaign from 0, or null.</summary>
        public readonly int? Chapter;

        public MatchCueInfo(MatchCue cue, PlayerSide side, string cardId = null, int? chapter = null)
        {
            Cue = cue;
            Side = side;
            CardId = cardId;
            Chapter = chapter;
        }
    }

    /// <summary>
    /// The hook between a match and the dialogue. MatchController raises the cues and waits while <see cref="IsTalking"/>; a
    /// script that wants to speak listens to <see cref="Cue"/> and calls <see cref="Hold"/> and <see cref="Release"/>. The match
    /// knows nothing about dialogues, and without a listener nothing changes.
    /// </summary>
    public static class MatchNarrative
    {
        static int _holds;

        public static event Action<MatchCueInfo> Cue;

        public static bool IsTalking => _holds > 0;

        public static void Raise(MatchCueInfo cue) => Cue?.Invoke(cue);

        public static void Hold() => _holds++;

        public static void Release() => _holds = Mathf.Max(0, _holds - 1);

        /// <summary>A scene change must not leave a match waiting.</summary>
        public static void ReleaseAll() => _holds = 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset()
        {
            _holds = 0;
            Cue = null;
        }
    }
}
