using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Arena;
using PatatesJoe.Core;
using PatatesJoe.Core.Events;
using PatatesJoe.UI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>Plays the real Match scene. Build it first with "Mashed! / 2. Maç Sahnesini Kur".</summary>
    public sealed class MatchSceneTests
    {
        const PlayerSide Me = PlayerSide.One;
        const PlayerSide Rival = PlayerSide.Two;

        MatchController _controller;
        ArenaOverlay _overlay;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            Time.timeScale = 15;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Scenes/Match.unity", new LoadSceneParameters(LoadSceneMode.Single));
            _controller = Object.FindAnyObjectByType<MatchController>();
            _overlay = Object.FindAnyObjectByType<ArenaOverlay>();
            yield return WaitForMyTurn();
        }

        [TearDown]
        public void RestoreTime() => Time.timeScale = 1;

        IEnumerator WaitForMyTurn()
        {
            float deadline = Time.realtimeSinceStartup + 30;
            while (!_controller.CanAct && !_controller.Hud.ResultShown)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "playback is stuck");
                yield return null;
            }
        }

        // ---- Pointer helpers ----

        static Vector2 ScreenOf(Component ui) => RectTransformUtility.WorldToScreenPoint(null, ui.transform.position);

        Vector2 ScreenOfArena(PlayerSide side, int slot) =>
            _overlay.WorldToScreen(_controller.Arena.Slot(side, slot).transform.position + Vector3.up * 0.4f);

        Vector2 ScreenOfCard(PlayerSide side, int slot) => _overlay.WorldToScreen(_controller.Hud.Row(side).Slot(slot).position);

        static void Drag(GameObject source, Vector2 from, Vector2 to)
        {
            var pointer = new PointerEventData(EventSystem.current)
            {
                pressPosition = from, position = from, pointerDrag = source
            };
            ExecuteEvents.Execute(source, pointer, ExecuteEvents.beginDragHandler);
            if (pointer.pointerDrag == null) return; // The drag was refused.
            pointer.position = to;
            ExecuteEvents.Execute(source, pointer, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(source, pointer, ExecuteEvents.endDragHandler);
        }

        void DragFirstCardTo(Vector2 target)
        {
            var card = _controller.Hud.Hand.VisibleCards.First();
            Drag(card.gameObject, ScreenOf(card), target);
        }

        // ---- Tests ----

        [UnityTest]
        public IEnumerator SlotIndicesRunLeftToRightInTheRulesTheArenaAndTheUi()
        {
            Assert.AreEqual(4, _controller.Arena.SlotCount);
            foreach (var side in new[] { Me, Rival })
            {
                Assert.AreEqual(_controller.Arena.SlotCount, _controller.Match.GetView(Me).Self.Board.Count);
                Assert.AreEqual(_controller.Arena.SlotCount, _controller.Hud.Row(side).SlotCount);
                for (int i = 1; i < _controller.Arena.SlotCount; i++)
                {
                    Assert.Greater(ScreenOfArena(side, i).x, ScreenOfArena(side, i - 1).x);
                    Assert.Greater(ScreenOfCard(side, i).x, ScreenOfCard(side, i - 1).x);
                }
            }
            yield break;
        }

        [UnityTest]
        public IEnumerator DraggedCardIsSeatedInItsSlotBeforeTheFigureSpawns([Values(false, true)] bool dropOnArena)
        {
            const int slot = 2;
            int figuresWhenSeated = -1;
            _controller.StepPlayed += e =>
            {
                if (e is UnitSummoned s && s.Side == Me) _controller.StartCoroutine(Observe());
            };
            IEnumerator Observe()
            {
                yield return null;
                if (_controller.Hud.Row(Me).Card(slot).gameObject.activeSelf)
                    figuresWhenSeated = _controller.Arena.Figures.Count;
            }

            Time.timeScale = 1; // So the pause between seat and spawn spans several frames.
            DragFirstCardTo(dropOnArena ? ScreenOfArena(Me, slot) : ScreenOfCard(Me, slot));
            yield return new WaitForSeconds(0.8f);
            Time.timeScale = 15;

            Assert.AreEqual(0, figuresWhenSeated, "card first, figure second");
            int id = _controller.Match.GetView(Me).Self.Board[slot].Id;
            Assert.IsTrue(_controller.Arena.Figures.ContainsKey(id));
        }

        [UnityTest]
        public IEnumerator DroppingACardOnNothingPutsItBack()
        {
            DragFirstCardTo(new Vector2(2, Screen.height / 2f));
            yield return null;
            Assert.IsTrue(_controller.CanAct);
            Assert.AreEqual(4, _controller.Hud.Hand.VisibleCards.Count());
        }

        [UnityTest]
        public IEnumerator DraggingAFigureOntoTheRivalPlaqueAttacksThePlayer()
        {
            // Open with the sniper: any other lone unit dies to the bot's projectiles on its first turn.
            // Look for a match that deals one and where the bot does not answer with a guard.
            MatchView view = null;
            for (int seed = 1; seed <= 20; seed++)
            {
                _controller.StartMatch(seed);
                yield return WaitForMyTurn();
                view = _controller.Match.GetView(Me);
                var sniper = view.Hand.FirstOrDefault(u => u.Passive == PassiveType.InterceptProjectile);
                if (sniper == null) continue;

                var card = _controller.Hud.Hand.VisibleCards.First(c => c.Id == sniper.Id);
                Drag(card.gameObject, ScreenOf(card), ScreenOfArena(Me, 0));
                yield return null;
                yield return WaitForMyTurn();
                view = _controller.Match.GetView(Me);
                if (Usable(view)) break;
            }
            Assert.IsTrue(Usable(view), "no usable match in 20 seeds");

            var input = Object.FindAnyObjectByType<BoardInput>();
            Drag(input.gameObject, ScreenOfArena(Me, 0), ScreenOf(_controller.Hud.OpponentPlaque));
            yield return null;
            yield return WaitForMyTurn();
            int hp = _controller.Match.GetView(Me).Opponent.PlayerHp;
            Assert.AreEqual(view.Opponent.PlayerHp - view.Self.Board[0].Attack, hp);
            Assert.AreEqual(hp.ToString(), _controller.Hud.OpponentPlaque.HpText);

            bool Usable(MatchView v) =>
                v.Self.Board[0] != null && v.Self.Board[0].CanAttack && !v.Opponent.PlayerGuarded;
        }

        static void Click(GameObject target, Vector2 at) => ExecuteEvents.Execute(target,
            new PointerEventData(EventSystem.current) { pressPosition = at, position = at }, ExecuteEvents.pointerClickHandler);

        [UnityTest]
        public IEnumerator ClickingACardAndThenAnEmptySlotPlaysIt()
        {
            var card = _controller.Hud.Hand.VisibleCards.First(c => c.Unit.Passive != PassiveType.BoardWipeSelfDamage);
            var input = Object.FindAnyObjectByType<BoardInput>();
            Click(card.gameObject, ScreenOf(card));
            Assert.IsTrue(card.IsSelected);
            Click(card.gameObject, ScreenOf(card));
            Assert.IsFalse(card.IsSelected, "a second click puts it back");

            Click(card.gameObject, ScreenOf(card));
            yield return null;
            Assert.AreEqual(Highlight.Available, _controller.Hud.Row(Me).Card(1).Highlight);
            Click(input.gameObject, ScreenOfCard(Me, 1));
            Assert.AreEqual(card.Id, _controller.Match.GetView(Me).Self.Board[1].Id);
        }

        [UnityTest]
        public IEnumerator SpellOverAnEnemyPreviewsTargetAndSplashAndPlaysItsSoundWithTheEvent()
        {
            // Wait until the rival has two neighbours, the first of them not a sniper's ward.
            int slot = -1;
            for (int turn = 0; turn < 12 && slot < 0; turn++)
            {
                _controller.Submit(m => m.EndTurn(Me));
                yield return null;
                yield return WaitForMyTurn();
                var board = _controller.Match.GetView(Me).Opponent.Board;
                for (int i = 0; i + 1 < board.Count && slot < 0; i++)
                    if (board[i] != null && board[i + 1] != null) slot = i;
            }
            Assert.GreaterOrEqual(slot, 0, "the rival never had two neighbours");

            var hand = _controller.Hud.Hand;
            hand.ShowSpells(true);
            var fireball = hand.VisibleCards.First(c => c.Spell.DefinitionId == "alev_topu");
            Click(fireball.gameObject, ScreenOf(fireball));
            _controller.Hover(ScreenOfArena(Rival, slot), null);
            yield return null;
            yield return null;
            Assert.AreEqual(Highlight.Target, _controller.Highlighter.Preview.Theirs[slot]);
            Assert.AreEqual(Highlight.Splash, _controller.Highlighter.Preview.Theirs[slot + 1]);
            Assert.AreEqual(Highlight.Splash, _controller.Hud.Row(Rival).Card(slot + 1).Highlight);

            // Fallback clip, so the card assets stay untouched.
            var clip = AudioClip.Create("cast", 4410, 1, 44100, false);
            typeof(AudioManager).GetField("defaultCast", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(_controller.Arena.Audio, clip);
            int castFrame = -1, soundFrame = -2;
            _controller.StepPlayed += e => { if (e is SpellCast) castFrame = Time.frameCount; };
            _controller.Arena.Audio.Played += c => { if (c == clip) soundFrame = Time.frameCount; };
            Click(Object.FindAnyObjectByType<BoardInput>().gameObject, ScreenOfArena(Rival, slot));
            yield return null;
            yield return WaitForMyTurn();
            Assert.AreEqual(castFrame, soundFrame);
            Assert.IsNull(_controller.Selected);
        }

        [UnityTest]
        public IEnumerator ToggleSwitchesBetweenUnitsAndSpells()
        {
            var hand = _controller.Hud.Hand;
            Assert.IsTrue(hand.VisibleCards.All(c => c.Spell == null));
            hand.ShowSpells(true);
            CollectionAssert.AreEquivalent(_controller.Match.GetView(Me).SpellHand.Select(s => s.Id), hand.VisibleCards.Select(c => c.Id));
            Assert.IsTrue(hand.VisibleCards.Any() && hand.VisibleCards.All(c => c.Spell != null));
            hand.ShowSpells(false);
            Assert.AreEqual(4, hand.VisibleCards.Count(c => c.Spell == null));
            yield break;
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator WholeMatchPlaysEveryEventInOrderAndTheScreenMatchesTheRules()
        {
            Time.timeScale = 60; // 5000 HP makes a long match.
            var published = new List<GameEvent>();
            var played = new List<GameEvent>();
            _controller.Match.Events.Subscribe(Me, published.Add);
            _controller.StepPlayed += e => { if (e != null) played.Add(e); };
            var bot = new SimpleBot(Me, new SeededRandom(3));

            for (int i = 0; i < 3000 && !_controller.Hud.ResultShown; i++)
            {
                AssertScreenMatchesRules();
                _controller.Submit(bot.Act);
                yield return null;
                yield return WaitForMyTurn();
            }

            Assert.IsTrue(_controller.Hud.ResultShown, "the match should finish");
            CollectionAssert.AreEqual(published, played);
            Debug.Log("Oynatılan olaylar: " + string.Join(", ",
                played.GroupBy(e => e.GetType().Name).Select(g => $"{g.Key} x{g.Count()}")));

            _controller.Hud.PlayAgainButton.onClick.Invoke();
            yield return null;
            yield return WaitForMyTurn();
            Assert.IsFalse(_controller.Hud.ResultShown);
            AssertScreenMatchesRules();
        }

        void AssertScreenMatchesRules()
        {
            var view = _controller.Match.GetView(Me);
            var hud = _controller.Hud;
            var units = view.Self.Board.Concat(view.Opponent.Board).Where(u => u != null).Select(u => u.Id);
            CollectionAssert.AreEquivalent(units, _controller.Arena.Figures.Keys);

            foreach (var player in new[] { view.Self, view.Opponent })
                for (int i = 0; i < player.Board.Count; i++)
                {
                    var unit = player.Board[i];
                    Assert.AreEqual(unit != null, hud.Row(player.Side).Card(i).gameObject.activeSelf);
                    if (unit == null) continue;
                    var slot = _controller.Arena.Slot(player.Side, i).transform.position;
                    var figure = _controller.Arena.Figures[unit.Id].transform.position;
                    Assert.Less(Vector3.Distance(slot, figure), 0.01f, "figure stands on its own slot");
                }

            CollectionAssert.AreEqual(view.Hand.Select(u => u.Id), hud.Hand.VisibleCards.Select(c => c.Id));
            Assert.AreEqual(view.Self.DrawQueueCount, hud.DrawQueue.Count);
            Assert.AreEqual(view.Opponent.HandCount, hud.OpponentHand.Count);
            Assert.AreEqual(view.Self.Graveyard.Count, hud.Graveyard.ShownCount);
        }
    }
}
