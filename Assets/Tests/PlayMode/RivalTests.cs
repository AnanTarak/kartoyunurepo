using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PatatesJoe.Core;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>A new rival deck for every match, and the medals at its end, in the real match scene.</summary>
    public sealed class RivalTests
    {
        const PlayerSide Me = PlayerSide.One;

        MatchController _controller;
        ProgressionRules _rules;

        int Medals => GameFlow.Progress(_rules).Medals;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1;
            TestProfile.Use(new SaveData { unlockEverything = true });
        }

        IEnumerator Open(SaveData save)
        {
            TestProfile.Use(save);
            Time.timeScale = 15;
            _rules = AssetDatabase.LoadAssetAtPath<ProgressionRules>("Assets/Cards/_Ilerleme.asset");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Match.unity", new LoadSceneParameters(LoadSceneMode.Single));
            _controller = Object.FindAnyObjectByType<MatchController>();
            yield return WaitForMyTurn();
        }

        IEnumerator WaitForMyTurn()
        {
            float deadline = Time.realtimeSinceStartup + 30;
            while (!_controller.CanAct && !_controller.Hud.ResultShown)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "playback is stuck");
                yield return null;
            }
        }

        /// <summary>From the next match on a single hit on the player decides it.</summary>
        void ShortMatches()
        {
            _controller.FixedPlayerHp = 1;
        }

        IEnumerator PlayAgain()
        {
            _controller.Hud.PlayAgainButton.onClick.Invoke();
            yield return null;
            yield return WaitForMyTurn();
        }

        IEnumerator PlayToTheEnd()
        {
            var bot = new SimpleBot(Me, new SeededRandom(3));
            while (!_controller.Hud.ResultShown)
            {
                _controller.Submit(bot.Act);
                yield return null;
                yield return WaitForMyTurn();
            }
        }

        static string Text(DeckData deck) => string.Join(" ", deck.Units.Cast<CardData>().Concat(deck.Spells).Select(c => c.Id).OrderBy(id => id));

        static DeckData[] RivalsInMemory => Resources.FindObjectsOfTypeAll<DeckData>().Where(d => d.name == "Rival's deck").ToArray();

        // ---- Decks ----

        [UnityTest]
        public IEnumerator EveryMatchBringsAnotherDeckAlsoWithPlayAgain()
        {
            yield return Open(new SaveData { unlockEverything = true });
            var decks = new List<string>();
            for (int i = 0; i < 6; i++)
            {
                var deck = _controller.RivalDeck;
                Assert.IsTrue(deck.Check().IsValid);
                decks.Add(Text(deck));
                yield return PlayAgain();
                Assert.IsTrue(deck == null, "the old deck is gone");
                Assert.AreEqual(1, RivalsInMemory.Length, "nothing piles up");
            }
            CollectionAssert.AllItemsAreUnique(decks);
        }

        [UnityTest]
        public IEnumerator ASeedRepeatsTheRivalAndTheMatch()
        {
            yield return Open(new SaveData { unlockEverything = true });
            var decks = new List<string>();
            var hands = new List<string>();
            foreach (int seed in new[] { 7, 8, 7 })
            {
                _controller.StartMatch(seed);
                decks.Add(Text(_controller.RivalDeck));
                hands.Add(string.Join(" ", _controller.Match.GetView(Me).Hand.Select(u => u.DefinitionId)));
            }
            Assert.AreEqual(decks[0], decks[2]);
            Assert.AreEqual(hands[0], hands[2]);
            Assert.AreNotEqual(decks[0], decks[1]);
        }

        [UnityTest]
        public IEnumerator TheRivalsCardsCanBeReadEvenWhenThePlayerOwnsNone()
        {
            yield return Open(new SaveData());
            var hud = _controller.Hud;
            for (int turn = 0; turn < 4; turn++)
            {
                _controller.Submit(m => m.EndTurn(Me));
                yield return null;
                yield return WaitForMyTurn();
            }
            var units = _controller.Match.GetView(Me).Opponent.Board.Where(u => u != null).ToArray();
            Assert.IsNotEmpty(units);
            foreach (var unit in units)
            {
                var card = _controller.RivalDeck.Units.Single(u => u.Id == unit.DefinitionId);
                Assert.IsFalse(GameFlow.Progress(_rules).Unlocks.IsUnlocked(card));
                hud.Inspect.ShowUnit(unit.Id);
                Assert.AreSame(card, hud.Inspect.Page.Card);
                Assert.IsFalse(hud.Inspect.Page.IsLocked);
                StringAssert.Contains(card.DisplayName, hud.Inspect.Page.Text);
            }
            // Every group on the rival's side has its row, as far as the panel is long.
            var groups = units.SelectMany(u => _controller.RivalDeck.Units.Single(c => c.Id == u.DefinitionId).SynergyGroups).Select(g => g.Id).Distinct();
            CollectionAssert.IsSubsetOf(hud.OpponentSynergies.Rows.Select(r => r.Group.Id), groups);
        }

        [UnityTest]
        public IEnumerator TheSynergyTooltipDoesNotGiveTheRivalsDeckAway()
        {
            yield return Open(new SaveData { unlockEverything = true });
            var collection = _rules.Collection;
            DeckData mine = DeckData.Create(collection.Units.Take(8), collection.Spells.Take(2)), theirs = DeckData.Create(collection.Units.Skip(8).Take(8), collection.Spells.Take(2));
            var serialized = new SerializedObject(_controller);
            serialized.FindProperty("playerDeck").objectReferenceValue = mine;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            _controller.FixedRival = theirs;
            _controller.StartMatch(5);
            yield return null;
            yield return WaitForMyTurn();

            var tooltip = Object.FindAnyObjectByType<SynergyTooltip>(FindObjectsInactive.Include);
            var inNoDeck = collection.Units.Skip(16).Select(u => u.DisplayName).ToArray();
            int rows = 0, others = 0;
            for (int turn = 0; turn < 4; turn++)
            {
                var view = _controller.Match.GetView(Me);
                int slot = view.Self.Board.ToList().IndexOf(null);
                _controller.Submit(m => slot >= 0 && view.Hand.Count > 0 ? m.PlayUnit(Me, view.Hand[0].Id, slot) : m.EndTurn(Me));
                yield return null;
                yield return WaitForMyTurn();
                foreach (var panel in new[] { _controller.Hud.PlayerSynergies, _controller.Hud.OpponentSynergies })
                    foreach (var row in panel.Rows.ToArray())
                    {
                        ExecuteEvents.Execute(row.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
                        string members = Regex.Replace(tooltip.Text.Split('\n').Last(), "^Üyeler: |<.*?>", "");
                        var names = members.Split(new[] { ", " }, StringSplitOptions.None);
                        CollectionAssert.AreEquivalent(collection.Members(row.Group).Select(u => u.DisplayName), names, row.Group.Id);
                        rows++;
                        others += names.Count(inNoDeck.Contains);
                        ExecuteEvents.Execute(row.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerExitHandler);
                    }
            }
            Assert.Greater(rows, 0);
            Assert.Greater(others, 0, "cards of neither deck are listed too");
            Object.Destroy(mine);
            Object.Destroy(theirs);
        }

        // ---- Medals ----

        [UnityTest, Timeout(300000)]
        public IEnumerator AFinishedMatchPaysOnceAndShowsIt()
        {
            // One XP short of a new level, so that the first match brings its reward as well.
            var economy = AssetDatabase.LoadAssetAtPath<ProgressionRules>("Assets/Cards/_Ilerleme.asset").Economy;
            yield return Open(new SaveData { unlockEverything = true, medals = 120, xp = economy.XpToNext(1) - 1 });
            ShortMatches();
            var outcomes = new HashSet<bool>();
            for (int i = 0; i < 30 && outcomes.Count < 2; i++)
            {
                int before = Medals;
                int forLevelsIfLost = MedalsForLevels(false), forLevelsIfWon = MedalsForLevels(true);
                yield return PlayAgain();
                Assert.AreEqual(before, Medals, "nothing for starting");
                yield return PlayToTheEnd();

                bool won = _controller.Match.Winner == Me;
                outcomes.Add(won);
                int earned = _rules.Shop.MedalsFor(won);
                int after = before + earned + (won ? forLevelsIfWon : forLevelsIfLost);
                Assert.AreEqual($"+{earned} madalya / Toplam: {TurkishText.Number(after)}", _controller.Hud.MedalText);
                _controller.Submit(m => m.EndTurn(Me));
                yield return new WaitForSeconds(5);
                Assert.AreEqual(after, Medals, "once");
                Assert.AreEqual(Medals, new PlayerProgress(_rules).Medals, "on disk");
            }
            Assert.Greater(GameFlow.Progress(_rules).Level, 1, "a new level was among them");
            Assert.AreEqual(2, outcomes.Count, "a win and a loss in 30 short matches");
        }

        /// <summary>What the next match brings for new levels, on top of its own reward.</summary>
        int MedalsForLevels(bool won)
        {
            var progress = GameFlow.Progress(_rules);
            int level = progress.Level, xp = progress.Xp + _rules.Economy.XpFor(won), medals = 0;
            for (; level < _rules.Economy.MaxLevel && xp >= _rules.Economy.XpToNext(level); level++)
            {
                xp -= _rules.Economy.XpToNext(level);
                medals += _rules.Economy.MedalsForLevel(level);
            }
            return medals;
        }

        [UnityTest]
        public IEnumerator LeavingEarlyPaysNothing()
        {
            yield return Open(new SaveData { unlockEverything = true, medals = 120 });
            _controller.Submit(m => m.PlayUnit(Me, _controller.Match.GetView(Me).Hand[0].Id, 0));
            yield return null;
            yield return WaitForMyTurn();
            var pause = Object.FindAnyObjectByType<PauseMenu>();
            pause.Open();
            pause.GetComponentsInChildren<UnityEngine.UI.Button>().Single(b => b.name == "Leave").onClick.Invoke();
            yield return null;
            yield return null;
            Assert.IsNotNull(Object.FindAnyObjectByType<MainMenu>());
            Assert.AreEqual(120, Medals);
            Assert.IsEmpty(RivalsInMemory, "the deck leaves with the scene");
        }
    }
}
