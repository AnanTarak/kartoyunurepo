using System;
using System.Collections.Generic;
using PatatesJoe.Core;
using UnityEngine;

namespace PatatesJoe.UI
{
    /// <summary>When somebody says something during a match, and what.</summary>
    [Serializable]
    public sealed class MatchRemark
    {
        public enum Whose { Either, Player, Rival }

        [Tooltip("Key in the text tables.")]
        [SerializeField] string key;
        [SerializeField] DialogueSpeaker speaker;
        [Header("When")]
        [SerializeField] MatchCue cue;
        [Tooltip("Whose turn, unit or result it has to be.")]
        [SerializeField] Whose side;
        [Tooltip("Name of the card asset. Empty: any.")]
        [SerializeField] string cardId;
        [Tooltip("Chapter of the campaign, from 1. 0: every match.")]
        [SerializeField, Min(0)] int chapter;
        [SerializeField, Range(0, 1)] float chance = 1;
        [SerializeField] bool oncePerMatch = true;

        public string Key => key;
        public DialogueSpeaker Speaker => speaker;
        public float Chance => chance;
        public bool OncePerMatch => oncePerMatch;

        public MatchRemark() { }

        public MatchRemark(string key, DialogueSpeaker speaker, MatchCue cue, Whose side = Whose.Either, string cardId = "", int chapter = 0, float chance = 1, bool oncePerMatch = true)
        {
            (this.key, this.speaker, this.cue, this.side, this.cardId) = (key, speaker, cue, side, cardId);
            (this.chapter, this.chance, this.oncePerMatch) = (chapter, chance, oncePerMatch);
        }

        /// <summary>The player is side one.</summary>
        public bool Fits(MatchCueInfo info) =>
            info.Cue == cue
            && (side == Whose.Either || side == Whose.Player == (info.Side == PlayerSide.One))
            && (string.IsNullOrEmpty(cardId) || cardId == info.CardId)
            && (chapter == 0 || info.Chapter == chapter - 1);
    }

    /// <summary>All remarks of the arena. The first that fits speaks, so the special ones come first.</summary>
    [CreateAssetMenu(menuName = "Mashed!/Maç Diyalogları", fileName = "MatchDialogue")]
    public sealed class MatchDialogueSet : ScriptableObject
    {
        [Tooltip("Seconds a line stays before it goes by itself: a match never waits for somebody who does not read.")]
        [SerializeField, Min(0.5f)] float stay = 2.2f;
        [SerializeField] MatchRemark[] remarks = new MatchRemark[0];

        public float Stay => stay;
        public IReadOnlyList<MatchRemark> Remarks => remarks;

        /// <summary>For tests and for the first set.</summary>
        public static MatchDialogueSet Of(float stay, params MatchRemark[] remarks)
        {
            var set = CreateInstance<MatchDialogueSet>();
            (set.stay, set.remarks) = (stay, remarks);
            return set;
        }
    }
}
