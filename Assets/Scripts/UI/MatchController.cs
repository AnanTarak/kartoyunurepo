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
        /// <summary>The player's side, near the camera.</summary>
        const PlayerSide Me = PlayerSide.One;

        readonly struct Step
        {
            /// <summary>Null marks the end of a command: everything has settled.</summary>
            public readonly GameEvent Event;
            public readonly MatchView View;
            /// <summary>Sandbox only: the same moment seen from the far side.</summary>
            public readonly MatchView Far;
            public Step(GameEvent gameEvent, MatchView view, MatchView far) { Event = gameEvent; View = view; Far = far; }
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
        /// <summary>Set while the running match is the tutorial, with the guide beside it.</summary>
        TutorialRules _tutorial;
        TutorialGuide _guide;
        IRandom _rivalLuck;
        /// <summary>For the match that has just ended.</summary>
        MatchReward _earned;
        /// <summary>The whole match UI. It steps aside for the bottle and the moon.</summary>
        CanvasGroup _hudGroup;

        internal MatchStateMachine Match { get; private set; }
        internal MatchHud Hud => hud;
        internal ArenaView Arena => arena;
        internal CardCatalog Catalog => _catalog;
        internal TutorialGuide Guide => _guide;
        /// <summary>The match at the moment of the event that is shown.</summary>
        internal MatchView StepView { get; private set; }
        internal BoardHighlighter Highlighter => highlighter;
        internal DeckData RivalDeck => Sandbox != null ? Sandbox.DeckOf(PlayerSide.Two) : _tutorial != null ? _tutorial.RivalDeck : FixedRival != null ? FixedRival : _drawnRival;
        /// <summary>For tests: the rival plays this deck from the next match on.</summary>
        internal DeckData FixedRival
        {
            get => _fixedRival;
            set => _fixedRival = value != null ? RivalDeckRules.WithoutStory(value) : null;
        }

        DeckData _fixedRival;

        /// <summary>The developer's sandbox: both sides are played by hand, nothing is paid and nothing is saved.</summary>
        static SandboxMatch Sandbox => GameFlow.Sandbox;
        /// <summary>Who plays with mouse and hand now. Outside of the sandbox always the player.</summary>
        internal PlayerSide Acting => Sandbox != null && Match != null ? Match.ActiveSide : Me;
        internal SandboxPanel SandboxPanel { get; private set; }
        /// <summary>For tests: this side begins, whatever the bottle would say. Null: the bottle decides.</summary>
        internal static PlayerSide? FixedFirst { get; set; }
        /// <summary>For tests: player HP of both sides, whatever level and chapter say.</summary>
        internal int? FixedPlayerHp { get; set; }
        internal BottleSpin Bottle => bottle;
        internal MoonSign MoonOf(PlayerSide side) => side == Me ? myMoon : rivalMoon;

        /// <summary>True when every event has been shown and the player may act.</summary>
        public bool CanAct { get; private set; }

        /// <summary>Raised right before an event is shown.</summary>
        internal event Action<GameEvent> StepPlayed;

        void Start()
        {
            hud.EndTurnButton.onClick.AddListener(() => Submit(m => m.EndTurn(Acting)));
            hud.PlayAgainButton.onClick.AddListener(StartNewMatch);
            hud.ToMenuButton.onClick.AddListener(GameFlow.LeaveMatch);
            _hudGroup = hud.GetComponent<CanvasGroup>();
            if (GameFlow.Chapter != null) hud.ToMenuButton.GetComponentInChildren<Text>(true).text = "Haritaya dön";
            else if (GameFlow.HasRun) hud.ToMenuButton.GetComponentInChildren<Text>(true).text = Loc.T("hub.back");
            if (Sandbox != null)
            {
                if (!Sandbox.IsReady)
                {
                    GameFlow.OpenSandbox();
                    return;
                }
                if (Sandbox.Panel != null) (SandboxPanel = Instantiate(Sandbox.Panel)).Init(this, StartNewMatch);
            }
            StartNewMatch();
        }

        /// <summary>False: back to the deck builder, which says what is wrong with the deck.</summary>
        bool DeckIsReady()
        {
            if (GameFlow.Chapter == 0 && GameFlow.Tutorial(progression) != null || PlayerDeck.Check().IsValid) return true;
            Debug.LogWarning("The match did not start: " + TurkishText.Describe(PlayerDeck.Check()) + ".");
            GameFlow.OpenHub(HubPage.DeckBuilder);
            return false;
        }

        DeckData PlayerDeck => _tutorial != null ? _tutorial.PlayerDeck : GameFlow.PlayerDeck != null ? GameFlow.PlayerDeck : playerDeck;

        PlayerProgress Progress => GameFlow.Progress(progression);

        /// <summary>The chapter that is played. Null outside of the campaign.</summary>
        CampaignRules.Chapter Chapter => GameFlow.Chapter is int index ? progression.Campaign.Chapters[index] : null;

        void OnDestroy()
        {
            Destroy(_drawnRival);
            if (_guide != null) _guide.Leave();
            MatchNarrative.ReleaseAll(); // Whoever was talking is gone with the scene.
        }

        void StartNewMatch()
        {
            _tutorial = null; // After it has been won the player's own deck counts again.
            if (Sandbox == null && !DeckIsReady()) return;
            StartMatch(seed != 0 ? seed : Environment.TickCount);
        }

        public void StartMatch(int seed)
        {
            StopAllCoroutines();
            if (_guide != null) _guide.Leave();
            _guide = null;
            MatchNarrative.ReleaseAll();
            _steps.Clear();
            SetCanAct(false);

            Destroy(_drawnRival);
            var chapter = Chapter;
            _tutorial = GameFlow.Chapter == 0 ? GameFlow.Tutorial(progression) : null;
            if (_tutorial != null) seed = _tutorial.Seed;
            _drawnRival = Sandbox != null || _tutorial != null ? null : (chapter?.rival != null ? chapter.rival : rivalRules).Build(new SeededRandom((ulong)seed + 2), PlayerDeck);
            _catalog = new CardCatalog(progression.Collection, PlayerDeck, RivalDeck);
            if (bottle != null) bottle.Hide();
            arena.ResetArena(_catalog);
            hud.ResetHud();
            Select(null);
            EndHover();

            _bot = new SimpleBot(PlayerSide.Two, new SeededRandom((ulong)seed + 1));
            var economy = progression.Economy;
            var luck = new SeededRandom((ulong)seed + 3);
            Match = new MatchStateMachine(new MatchConfig(FixedPlayerHp ?? _tutorial?.PlayerHp ?? Progress.PlayerHp, boardSlots: arena.SlotCount,
                    playerHpTwo: FixedPlayerHp ?? _tutorial?.RivalHp ?? chapter?.rivalHp, deployProtection: economy.DeployProtection, shuffleDecks: _tutorial == null),
                PlayerDeck.ToPlayerDeck(economy, u => _tutorial != null ? 0 : Sandbox?.EliteOf(Me, u) ?? Progress.EliteOf(u)),
                RivalDeck.ToPlayerDeck(economy, u => Sandbox?.EliteOf(PlayerSide.Two, u) ?? (_tutorial != null ? 0 : EliteOf(chapter, luck))), (ulong)seed);
            Match.Events.Subscribe(Me, Enqueue);
            Render(Now(null)); // An empty table behind the bottle, not the end of the last match.
            var first = FixedFirst ?? _tutorial?.First ?? (Sandbox != null || luck.NextInt(2) == 0 ? Me : PlayerSide.Two);
            Match.Start(first);
            Enqueue(null);
            _rivalLuck = luck;
            if (_tutorial != null) _guide = TutorialGuide.Join(this);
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

        void Enqueue(GameEvent gameEvent) => _steps.Enqueue(Now(gameEvent));

        Step Now(GameEvent gameEvent) => new Step(gameEvent, Match.GetView(Me), Sandbox != null ? Match.GetView(PlayerSide.Two) : null);

        IEnumerator Run(PlayerSide first)
        {
            if (_guide != null) yield return _guide.Introduce(SaveSlots.Run.tutorial == TutorialState.Played);
            if (bottle != null && Sandbox == null) yield return bottle.Spin(first == Me);
            Say(MatchCue.Started, first);
            while (MatchNarrative.IsTalking) yield return null;
            while (true)
            {
                while (_steps.Count > 0) yield return Play(_steps.Dequeue());
                while (MatchNarrative.IsTalking) yield return null;

                if (Match.Phase == MatchPhase.GameOver)
                {
                    if (Sandbox != null)
                    {
                        if (SandboxPanel != null) SandboxPanel.ShowResult(Match.Winner);
                        yield break;
                    }
                    Say(Match.Winner == Me ? MatchCue.Won : MatchCue.Lost, Match.Winner ?? PlayerSide.Two);
                    if (_guide != null) yield return _guide.SayGoodbye(Match.Winner == Me);
                    while (MatchNarrative.IsTalking) yield return null;
                    hud.ShowResult(Match.Winner == Me, _earned, Progress);
                    arena.Audio.Play(sounds.MedalEarned);
                    yield break;
                }

                if (Match.ActiveSide == Acting)
                {
                    SetCanAct(true);
                    while (_steps.Count == 0) yield return null;
                }
                else
                {
                    yield return new WaitForSeconds(opponentThinkTime);
                    if (_tutorial != null && _tutorial.RivalIdles(Match.GetView(PlayerSide.Two), _rivalLuck)) Submit(m => m.EndTurn(PlayerSide.Two));
                    else Submit(_bot.Act);
                }
            }
        }

        IEnumerator Play(Step step)
        {
            StepView = step.View;
            StepPlayed?.Invoke(step.Event);
            var acting = ActingView(step);
            Render(step); // A summoned card is seated in its slot here...
            hud.React(step.Event);
            highlighter.SetView(acting, _catalog);
            if (step.Event is UnitSummoned) yield return new WaitForSeconds(slotPause);
            if (step.Event is UnitDrawn) yield return new WaitForSeconds(0.08f);

            yield return arena.Play(step.Event, step.View); // ...and its figure spawns here.
            arena.Refresh(step.View);
            highlighter.SetView(acting, _catalog); // Figures that just arrived may be under the pointer.
            Tell(step);
            while (MatchNarrative.IsTalking) yield return null;
        }

        /// <summary>The match as the side sees it that plays by hand at this moment.</summary>
        static MatchView ActingView(Step step) => step.Far != null && step.View.ActiveSide == PlayerSide.Two ? step.Far : step.View;

        void Render(Step step)
        {
            var view = step.View;
            if (step.Far != null) hud.Hand.Instead = ActingView(step);
            if (step.Far != null && hud.Inspect != null) hud.Inspect.Instead = ActingView(step);
            hud.Render(view, _catalog);
            if (SandboxPanel != null) SandboxPanel.Render(view, step.Far, _catalog);
            if (myMoon != null) myMoon.Render(view.Self, true, _catalog);
            if (rivalMoon != null) rivalMoon.Render(view.Opponent, false, _catalog);
        }

        // ---- What the dialogue may comment on. Without a listener nothing waits. ----

        /// <summary>The cue that belongs to an event, once it has been shown.</summary>
        void Tell(Step step)
        {
            switch (step.Event)
            {
                case TurnStarted turn: Say(turn.Side == Me ? MatchCue.MyTurn : MatchCue.RivalTurn, turn.Side); break;
                case UnitSummoned summoned: Say(MatchCue.UnitSummoned, summoned.Side, summoned.DefinitionId); break;
                case UnitDied died: Say(MatchCue.UnitDied, died.Side, CardOf(died.UnitId, step.View)); break;
                case BoardWiped wiped: Say(MatchCue.BoardWiped, wiped.WipedSide, CardOf(wiped.SourceId, step.View)); break;
            }
        }

        /// <summary>Nobody talks in the sandbox, and in the tutorial only the guide does. Whoever listens holds the match with <see cref="MatchNarrative.Hold"/>.</summary>
        void Say(MatchCue cue, PlayerSide side, string card = null)
        {
            // Chapter 1 once more: the tutorial was the first match, so nobody may greet this one as such.
            if (cue == MatchCue.Started && GameFlow.Chapter == 0 && SaveSlots.Run.tutorial == TutorialState.Played) return;
            if (Sandbox == null && _tutorial == null) MatchNarrative.Raise(new MatchCueInfo(cue, side, card, GameFlow.Chapter));
        }

        /// <summary>Null when it is nowhere that the player can see.</summary>
        static string CardOf(int unitId, MatchView view) => new[] { view.Self, view.Opponent }
            .SelectMany(p => p.Board.Concat(p.Graveyard)).FirstOrDefault(u => u != null && u.Id == unitId)?.DefinitionId;

        /// <summary>Clicks shorten the moon's show and the oil, and the UI makes room for it and for the bottle.</summary>
        void Update()
        {
            var night = arena.Night;
            if (SkipInput.Pressed) arena.Skip();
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
                if (Match.Phase == MatchPhase.GameOver && _tutorial != null) GameFlow.FinishTutorial();
                // Before the last blow is shown: who leaves while it plays has still finished the match.
                if (Match.Phase == MatchPhase.GameOver && Sandbox == null) _earned = Progress.RewardMatch(Match.Winner == Me, GameFlow.Chapter);
                Enqueue(null);
                Select(null);
                SetCanAct(false); // At once, so a second click in this frame does nothing.
            }
            else
            {
                hud.ShowNotice(TurkishText.Describe(result));
            }
            return result;
        }

        /// <summary>Sandbox: another upgrade for a unit of the running match, at once. Its deck keeps it for the next match.</summary>
        internal bool SetElite(PlayerSide owner, UnitView unit, int elite)
        {
            if (Sandbox == null || !CanAct) return false;
            var card = _catalog.Unit(unit.DefinitionId);
            elite = Mathf.Clamp(elite, 0, progression.Economy.MaxElite);
            if (elite == unit.Elite || !Match.ReplaceDefinition(unit.Id, card.ToDefinition(elite, progression.Economy.StatMultiplier(elite)))) return false;
            Sandbox.SetElite(owner, card, elite);
            Enqueue(null);
            Select(null);
            SetCanAct(false);
            return true;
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
            var attacker = Match.GetView(Acting).Self.Board[slot];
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

            bool sameUnit = Selected != null && Selected.IsAttack && target.Side == Acting && target.Slot == Selected.AttackerSlot;
            Select(null);
            if (!sameUnit && target.Slot >= 0 && target.Side == Acting) SelectAttacker(target.Slot);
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
            var me = Acting;
            var view = Match.GetView(me);
            var player = target.Side == me ? view.Self : view.Opponent;
            int? targetId = target.Slot >= 0 ? player.Board[target.Slot]?.Id : null;

            if (selection.UnitCard != null)
            {
                if (target.Slot < 0 || target.Side != me) return false;
                Submit(m => m.PlayUnit(me, selection.UnitCard.Id, target.Slot));
                return true;
            }
            if (selection.Spell != null)
            {
                bool untargeted = selection.Spell.Target == SpellTarget.None;
                if (untargeted ? !target.Board : targetId == null) return false;
                Submit(m => m.CastSpell(me, selection.Spell.Id, untargeted ? null : targetId));
                return true;
            }

            int attackerId = view.Self.Board[selection.AttackerSlot].Id;
            if (target.OpponentPlayer)
            {
                var result = Submit(m => m.AttackPlayer(me, attackerId));
                if (result == CommandResult.PlayerGuarded) arena.PlayPassive(GuardOf(view.Opponent));
                return true;
            }
            if (targetId == null || target.Side == me) return false;
            Submit(m => m.AttackUnit(me, attackerId, targetId.Value));
            return true;
        }

        static int GuardOf(PlayerView player) => player.Board.First(u => u != null && u.Passive == PassiveType.GuardPlayer).Id;
    }
}
