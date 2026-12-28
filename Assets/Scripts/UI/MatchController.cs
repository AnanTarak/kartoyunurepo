using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Arena;
using PatatesJoe.Audio;
using PatatesJoe.Core;
using PatatesJoe.Core.Events;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.UI;

namespace PatatesJoe.UI
{
    /// <summary>
    /// Connects the headless match to the scene. The rules resolve a command instantly; each event is
    /// queued with a snapshot of the board at that moment and played back one by one.
    /// </summary>
    public sealed class MatchController : MonoBehaviour
    {
        const PlayerSide Me = PlayerSide.One;

        readonly struct Step
        {
            /// <summary>Null marks the end of a command: everything has settled.</summary>
            public readonly GameEvent Event;
            public readonly MatchView View;
            public Step(GameEvent gameEvent, MatchView view) { Event = gameEvent; View = view; }
        }

        [Tooltip("Used when this scene is opened directly. From the main menu the player's own deck is used.")]
        [SerializeField] DeckData playerDeck;
        [Tooltip("Draws a new deck for the rival before every match.")]
        [SerializeField] RivalDeckRules rivalRules;
        [Tooltip("Pays the medals after a match, and knows all cards.")]
        [SerializeField] ProgressionRules progression;
        [SerializeField] HatchSounds sounds;
        [SerializeField] ArenaView arena;
        [SerializeField] MatchHud hud;
        [SerializeField] BoardInput boardInput;
        [SerializeField] BoardHighlighter highlighter;
        [Tooltip("Spun before the first turn. Empty: the match starts at once.")]
        [SerializeField] BottleSpin bottle;
        [Tooltip("Beside the plaques, while the full moon is up. Optional.")]
        [SerializeField] MoonSign myMoon;
        [SerializeField] MoonSign rivalMoon;
        [Header("Pace")]
        [Tooltip("0 picks a new seed every match.")]
        [SerializeField] int seed;
        [Tooltip("How long a card rests in its slot before the figure drops into the arena.")]
        [SerializeField] float slotPause = 0.3f;
        [SerializeField] float opponentThinkTime = 1;

        readonly Queue<Step> _steps = new Queue<Step>();
        CardCatalog _catalog;
        SimpleBot _bot;
        DeckData _drawnRival;
        /// <summary>For the match that has just ended.</summary>
        MatchReward _earned;
        /// <summary>The whole match UI. It steps aside for the bottle and the moon.</summary>
        CanvasGroup _hudGroup;

        internal MatchStateMachine Match { get; private set; }
        internal MatchHud Hud => hud;
        internal ArenaView Arena => arena;
        internal BoardHighlighter Highlighter => highlighter;
        internal DeckData RivalDeck => FixedRival != null ? FixedRival : _drawnRival;
        /// <summary>For tests: the rival plays this deck from the next match on.</summary>
        internal DeckData FixedRival { get; set; }
        /// <summary>For tests: this side begins, whatever the bottle would say. Null: the bottle decides.</summary>
        internal static PlayerSide? FixedFirst { get; set; }
        /// <summary>For tests: Nexus HP of both sides, whatever level and chapter say.</summary>
        internal int? FixedNexusHp { get; set; }
        internal BottleSpin Bottle => bottle;
        internal MoonSign MoonOf(PlayerSide side) => side == Me ? myMoon : rivalMoon;

        /// <summary>True when every event has been shown and the player may act.</summary>
        public bool CanAct { get; private set; }

        /// <summary>Raised right before an event is shown.</summary>
        internal event Action<GameEvent> StepPlayed;

        void Start()
        {
            hud.EndTurnButton.onClick.AddListener(() => Submit(m => m.EndTurn(Me)));
            hud.PlayAgainButton.onClick.AddListener(StartNewMatch);
            hud.ToMenuButton.onClick.AddListener(() => GameFlow.LeaveMatch());
            _hudGroup = hud.GetComponent<CanvasGroup>();
            if (GameFlow.Chapter != null) hud.ToMenuButton.GetComponentInChildren<Text>(true).text = "Haritaya dön";
            if (!PlayerDeck.Check().IsValid)
            {
                Debug.LogWarning("The match did not start: " + TurkishText.Describe(PlayerDeck.Check()) + ".");
                GameFlow.OpenMenu(MenuPage.DeckBuilder);
                return;
            }
            StartNewMatch();
        }

        DeckData PlayerDeck => GameFlow.PlayerDeck != null ? GameFlow.PlayerDeck : playerDeck;

        PlayerProgress Progress => GameFlow.Progress(progression);

        /// <summary>The chapter that is played. Null outside of the campaign.</summary>
        CampaignRules.Chapter Chapter => GameFlow.Chapter is int index ? progression.Campaign.Chapters[index] : null;

        void OnDestroy() => Destroy(_drawnRival);

        void StartNewMatch() => StartMatch(seed != 0 ? seed : Environment.TickCount);

        public void StartMatch(int seed)
        {
            StopAllCoroutines();
            _steps.Clear();
            SetCanAct(false);

            Destroy(_drawnRival);
            var chapter = Chapter;
            _drawnRival = (chapter?.rival != null ? chapter.rival : rivalRules).Build(new SeededRandom((ulong)seed + 2), PlayerDeck);
            _catalog = new CardCatalog(progression.Collection, PlayerDeck, RivalDeck);
            if (bottle != null) bottle.Hide();
            arena.ResetArena(_catalog);
            hud.ResetHud();
            Select(null);
            EndHover();

            _bot = new SimpleBot(PlayerSide.Two, new SeededRandom((ulong)seed + 1));
            var economy = progression.Economy;
            var luck = new SeededRandom((ulong)seed + 3);
            Match = new MatchStateMachine(new MatchConfig(FixedNexusHp ?? Progress.NexusHp, boardSlots: arena.SlotCount,
                    nexusHpTwo: FixedNexusHp ?? chapter?.rivalNexusHp),
                PlayerDeck.ToPlayerDeck(economy, Progress.EliteOf), RivalDeck.ToPlayerDeck(economy, _ => EliteOf(chapter, luck)), (ulong)seed);
            Match.Events.Subscribe(Me, e => _steps.Enqueue(new Step(e, Match.GetView(Me))));
            Render(Match.GetView(Me)); // An empty table behind the bottle, not the end of the last match.
            var first = FixedFirst ?? (luck.NextInt(2) == 0 ? Me : PlayerSide.Two);
            Match.Start(first);
            _steps.Enqueue(new Step(null, Match.GetView(Me)));
            StartCoroutine(Run(first));
        }

        /// <summary>How often a unit of the rival is upgraded: one throw per level, until one fails.</summary>
        static int EliteOf(CampaignRules.Chapter chapter, IRandom random)
        {
            int elite = 0;
            if (chapter != null)
                while (elite < chapter.highestElite && random.NextDouble() < chapter.eliteChance) elite++;
            return elite;
        }

        // ---- Playback ----

        IEnumerator Run(PlayerSide first)
        {
            if (bottle != null) yield return bottle.Spin(first == Me);
            while (true)
            {
                while (_steps.Count > 0) yield return Play(_steps.Dequeue());

                if (Match.Phase == MatchPhase.GameOver)
                {
                    hud.ShowResult(Match.Winner == Me, _earned, Progress);
                    arena.Audio.Play(sounds.MedalEarned);
                    yield break;
                }

                if (Match.ActiveSide == Me)
                {
                    SetCanAct(true);
                    while (_steps.Count == 0) yield return null;
                }
                else
                {
                    yield return new WaitForSeconds(opponentThinkTime);
                    Submit(_bot.Act);
                }
            }
        }

        IEnumerator Play(Step step)
        {
            StepPlayed?.Invoke(step.Event);
            Render(step.View); // A summoned card is seated in its slot here...
            hud.React(step.Event);
            highlighter.SetView(step.View, _catalog);
            if (step.Event is UnitSummoned) yield return new WaitForSeconds(slotPause);
            if (step.Event is UnitDrawn) yield return new WaitForSeconds(0.08f);

            yield return arena.Play(step.Event, step.View); // ...and its figure spawns here.
            arena.Refresh(step.View);
            highlighter.SetView(step.View, _catalog); // Figures that just arrived may be under the pointer.
        }

        void Render(MatchView view)
        {
            hud.Render(view, _catalog);
            if (myMoon != null) myMoon.Render(view.Self, true, _catalog);
            if (rivalMoon != null) rivalMoon.Render(view.Opponent, false, _catalog);
        }

        /// <summary>Clicks shorten the moon's show, and the UI makes room for it and for the bottle.</summary>
        void Update()
        {
            var night = arena.Night;
            if (night != null && night.IsPlaying && SkipInput.Pressed) night.Skip();
            if (_hudGroup == null) return;
            float drama = Mathf.Max(night != null ? night.Drama : 0, bottle != null ? bottle.Drama : 0);
            _hudGroup.alpha = 1 - drama;
            _hudGroup.blocksRaycasts = drama < 0.5f;
        }

        internal CommandResult Submit(Func<MatchStateMachine, CommandResult> command)
        {
            var result = command(Match);
            if (result == CommandResult.Ok)
            {
                // Before the last blow is shown: who leaves while it plays has still finished the match.
                if (Match.Phase == MatchPhase.GameOver) _earned = Progress.RewardMatch(Match.Winner == Me, GameFlow.Chapter);
                _steps.Enqueue(new Step(null, Match.GetView(Me)));
                Select(null);
                SetCanAct(false); // At once, so a second click in this frame does nothing.
            }
            else
            {
                hud.ShowNotice(TurkishText.Describe(result));
            }
            return result;
        }

        void SetCanAct(bool canAct)
        {
            CanAct = canAct;
            hud.SetInteractable(canAct);
        }

        // ---- Selection: click a card or unit and then its target, or drag it there ----

        internal Selection Selected { get; private set; }

        void Select(Selection selection)
        {
            Selected = selection;
            hud.Hand.SetSelected(selection?.CardId ?? 0);
            highlighter.SetSelection(selection);
        }

        internal void Hover(Vector2 screen, Camera uiCamera) => highlighter.SetHover(boardInput.Pick(screen, uiCamera));

        internal void EndHover() => highlighter.SetHover(HoverTarget.Nothing);

        internal bool SelectCard(HandCard card)
        {
            if (!CanAct || (card.Spell != null && card.Spell.CooldownLeft > 0)) return false;
            Select(new Selection { UnitCard = card.Unit, Spell = card.Spell });
            return true;
        }

        internal bool SelectAttacker(int slot)
        {
            var attacker = Match.GetView(Me).Self.Board[slot];
            if (!CanAct || attacker == null) return false;
            if (!attacker.CanAttack)
            {
                hud.ShowNotice(TurkishText.Describe(CommandResult.AttackerExhausted));
                return false;
            }
            Select(new Selection { AttackerSlot = slot });
            return true;
        }

        internal void ClickCard(HandCard card)
        {
            if (Selected != null && Selected.CardId == card.Id) Select(null); // A second click puts it back.
            else SelectCard(card);
        }

        internal void ClickBoard(Vector2 screen, Camera uiCamera)
        {
            var target = boardInput.Pick(screen, uiCamera);
            if (Selected != null && Use(target)) return;

            bool sameUnit = Selected != null && Selected.IsAttack && target.Side == Me && target.Slot == Selected.AttackerSlot;
            Select(null);
            if (!sameUnit && target.Slot >= 0 && target.Side == Me) SelectAttacker(target.Slot);
        }

        // ---- Right click: what is this? Never touches the match or the selection, and works in the rival's turn too. ----

        /// <summary>A card held under the pointer would be dropped blind, so not during a drag.</summary>
        bool CanInspect => hud.Inspect != null && !boardInput.IsDragging && !hud.Hand.VisibleCards.Any(c => c.IsDragging);

        internal void Inspect(HandCard card)
        {
            if (!CanInspect) return;
            if (card.Unit != null) hud.Inspect.ShowUnit(card.Id);
            else hud.Inspect.ShowSpell(card.Id);
        }

        /// <summary>A unit of either side or a card on the grave. Anywhere else closes the page.</summary>
        internal void InspectBoard(Vector2 screen, Camera uiCamera)
        {
            if (!CanInspect || hud.Shown == null) return;
            var target = boardInput.Pick(screen, uiCamera);
            var side = target.Side == Me ? hud.Shown.Self : hud.Shown.Opponent;
            var unit = target.Slot >= 0 ? side.Board[target.Slot] : hud.Graveyard.Pick(boardInput.RayAt(screen));
            if (unit != null) hud.Inspect.ShowUnit(unit.Id);
            else hud.Inspect.Close();
        }

        /// <summary>End of a drag. Released over nothing useful: the card glides back.</summary>
        internal void Drop(Vector2 screen, Camera uiCamera)
        {
            if (Selected != null) Use(boardInput.Pick(screen, uiCamera));
            Select(null);
            EndHover();
        }

        /// <summary>Sends the command for the selection on this target. False if they do not go together.</summary>
        bool Use(HoverTarget target)
        {
            var selection = Selected;
            var view = Match.GetView(Me);
            var player = target.Side == Me ? view.Self : view.Opponent;
            int? targetId = target.Slot >= 0 ? player.Board[target.Slot]?.Id : null;

            if (selection.UnitCard != null)
            {
                if (target.Slot < 0 || target.Side != Me) return false;
                Submit(m => m.PlayUnit(Me, selection.UnitCard.Id, target.Slot));
                return true;
            }
            if (selection.Spell != null)
            {
                bool untargeted = selection.Spell.Target == SpellTarget.None;
                if (untargeted ? !target.Board : targetId == null) return false;
                Submit(m => m.CastSpell(Me, selection.Spell.Id, untargeted ? null : targetId));
                return true;
            }

            int attackerId = view.Self.Board[selection.AttackerSlot].Id;
            if (target.OpponentNexus)
            {
                var result = Submit(m => m.AttackNexus(Me, attackerId));
                if (result == CommandResult.NexusGuarded) arena.PlayPassive(GuardOf(view.Opponent));
                return true;
            }
            if (targetId == null || target.Side == Me) return false;
            Submit(m => m.AttackUnit(Me, attackerId, targetId.Value));
            return true;
        }

        static int GuardOf(PlayerView player) => player.Board.First(u => u != null && u.Passive == PassiveType.GuardNexus).Id;
    }
}
