using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Core;
using UnityEngine;

namespace PatatesJoe.Data
{
    /// <summary>
    /// The first match of a new run, set up beforehand: both decks in the order in which they are drawn, and who begins. The
    /// player's cards are borrowed, so they may be ones the player does not own; collection and deck of the run stay as they are.
    /// </summary>
    [CreateAssetMenu(fileName = "TutorialRules", menuName = "Mashed!/Tutorial Rules")]
    public sealed class TutorialRules : ScriptableObject
    {
        [Tooltip("The first four units are the opening hand, the others follow one by one.")]
        [SerializeField] DeckData playerDeck;
        [SerializeField] DeckData rivalDeck;
        [SerializeField] bool playerBegins = true;
        [Tooltip("0: what the account level gives.")]
        [SerializeField, Min(0)] int playerHp;
        [Tooltip("0: what the chapter says.")]
        [SerializeField, Min(0)] int rivalHp;
        [Tooltip("Chance and the moves of the rival. The same every time.")]
        [SerializeField] int seed = 7;

        [Tooltip("How often the rival lets a move go by, once it has a unit on the board. So that somebody who is still reading does not fall behind.")]
        [SerializeField, Range(0, 1)] float rivalIdles = 0.4f;

        public DeckData PlayerDeck => playerDeck;
        public DeckData RivalDeck => rivalDeck;
        public PlayerSide First => playerBegins ? PlayerSide.One : PlayerSide.Two;
        public int Seed => seed;
        public int? PlayerHp => playerHp > 0 ? playerHp : (int?)null;
        public int? RivalHp => rivalHp > 0 ? rivalHp : (int?)null;

        /// <summary>The rival ends its turn now instead of making a move. Asked before each of them.</summary>
        public bool RivalIdles(MatchView rival, IRandom luck) => luck.NextDouble() < rivalIdles && rival.Self.Board.Any(u => u != null);

        /// <summary>Without two valid decks there is no tutorial: the first chapter is then a match like any other.</summary>
        public bool IsReady => playerDeck != null && rivalDeck != null && playerDeck.Check().IsValid && rivalDeck.Check().IsValid;

        internal IEnumerable<string> Problems()
        {
            if (!IsReady) yield return "İki desteden biri eksik ya da kurallara uymuyor: eğitim maçı hiç açılmaz.";
        }

        void OnValidate()
        {
            foreach (string problem in Problems()) Debug.LogWarning($"{name}: {problem}", this);
        }
    }
}
