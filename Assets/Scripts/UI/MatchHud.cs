using System.Collections;
using PatatesJoe.Arena;
using PatatesJoe.Core;
using PatatesJoe.Core.Events;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>Draws a <see cref="MatchView"/>. Holds no match state of its own.</summary>
    public sealed class MatchHud : MonoBehaviour
    {
        [SerializeField] HandView hand;
        [SerializeField] CardPileView opponentHand;
        [SerializeField] CardPileView drawQueue;
        [SerializeField] GraveyardView graveyard;
        [SerializeField] BoardRowView playerRow;
        [SerializeField] BoardRowView opponentRow;
        [SerializeField] PlayerPlaque playerPlaque;
        [SerializeField] PlayerPlaque opponentPlaque;
        [SerializeField] SynergyPanel playerSynergies;
        [SerializeField] SynergyPanel opponentSynergies;
        [SerializeField] ArenaOverlay overlay;
        [Tooltip("Opened with the right mouse button. Optional.")]
        [SerializeField] CardInspectPopup inspect;
        [SerializeField] Text banner;
        [SerializeField] Button endTurn;
        [SerializeField] Text notice;
        [Header("Match result")]
        [SerializeField] GameObject resultPanel;
        [SerializeField] Text resultLabel;
        [SerializeField] Text medalsEarned;
        [SerializeField] Text medalsTotal;
        [Tooltip("XP bar and the reward for a new level. Optional.")]
        [SerializeField] LevelProgress levelProgress;
        [Tooltip("Knows the account level on the player's plaque. Optional.")]
        [SerializeField] ProgressionRules progression;
        [SerializeField] Button playAgain;
        [SerializeField] Button toMenu;

        Coroutine _notice;

        public HandView Hand => hand;
        public CardPileView OpponentHand => opponentHand;
        public CardPileView DrawQueue => drawQueue;
        public GraveyardView Graveyard => graveyard;
        public PlayerPlaque PlayerPlaque => playerPlaque;
        public PlayerPlaque OpponentPlaque => opponentPlaque;
        internal ArenaOverlay Overlay => overlay;
        public SynergyPanel PlayerSynergies => playerSynergies;
        public SynergyPanel OpponentSynergies => opponentSynergies;
        public CardInspectPopup Inspect => inspect;
        /// <summary>The match as it is on the screen now. The rules may be some steps ahead.</summary>
        public MatchView Shown { get; private set; }
        /// <summary>Whose turn it is. The sandbox names the side instead.</summary>
        internal Text Banner => banner;
        public Button EndTurnButton => endTurn;
        public Button PlayAgainButton => playAgain;
        public Button ToMenuButton => toMenu;
        public bool ResultShown => resultPanel.activeSelf;
        internal LevelProgress LevelProgress => levelProgress;
        internal string MedalText => medalsEarned.text + " / " + medalsTotal.text;

        public BoardRowView Row(PlayerSide side) => side == PlayerSide.One ? playerRow : opponentRow;

        public void ResetHud()
        {
            resultPanel.SetActive(false);
            notice.text = "";
            overlay.HideArrow();
            if (inspect != null) inspect.Close();
            if (progression != null) playerPlaque.SetLevel(GameFlow.Progress(progression).Level);
        }

        public void Render(MatchView view, CardCatalog catalog)
        {
            Shown = view;
            if (inspect != null) inspect.Render(view, catalog);
            hand.Render(view, catalog);
            opponentHand.Render(view.Opponent.HandCount);
            drawQueue.Render(view.Self.DrawQueueCount);
            graveyard.Render(view.Self.Graveyard, catalog);
            playerRow.Render(view.Self, catalog);
            opponentRow.Render(view.Opponent, catalog);
            playerPlaque.Render(view.Self.PlayerHp, view.Self.PlayerMaxHp);
            opponentPlaque.Render(view.Opponent.PlayerHp, view.Opponent.PlayerMaxHp);
            playerSynergies.Render(view.Self, catalog);
            opponentSynergies.Render(view.Opponent, catalog);
            overlay.Render(view);
            bool mine = view.ActiveSide == view.Viewer;
            banner.text = mine ? "Sıra sende" : "Rakip oynuyor";
            banner.color = mine ? new Color(0.72f, 1f, 0.55f) : new Color(1f, 0.95f, 0.84f, 0.8f);
        }

        public void React(GameEvent gameEvent)
        {
            if (gameEvent is PlayerDamaged hit)
                (hit.Side == PlayerSide.One ? playerPlaque : opponentPlaque).Shake();
            if (gameEvent is SynergyChanged change && change.Tier > change.PreviousTier)
                (change.Side == PlayerSide.One ? playerSynergies : opponentSynergies).Pop(change.GroupId);
        }

        public void SetInteractable(bool interactable) => endTurn.interactable = interactable;

        public void ShowNotice(string message)
        {
            if (_notice != null) StopCoroutine(_notice);
            _notice = StartCoroutine(NoticeRoutine(message));
        }

        IEnumerator NoticeRoutine(string message)
        {
            notice.text = message;
            var color = notice.color;
            yield return Tween.Run(2, t => notice.color = new Color(color.r, color.g, color.b, 1 - Tween.EaseIn(t)));
            notice.text = "";
            notice.color = new Color(color.r, color.g, color.b, 1);
        }

        /// <summary>The end of the match, with what it paid and what the player has now.</summary>
        public void ShowResult(bool won, MatchReward reward, PlayerProgress progress)
        {
            resultLabel.text = won ? "KAZANDIN!" : "KAYBETTİN";
            medalsEarned.text = "+" + TurkishText.Medals(reward.Medals);
            medalsTotal.text = "Toplam: " + TurkishText.Number(progress.Medals);
            resultPanel.SetActive(true);
            if (levelProgress != null) levelProgress.Show(reward.Gain, progress, playerPlaque);
        }
    }
}
