using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>The developer's sandbox: free decks and levels, both sides by hand, and not a byte of any save changes.</summary>
    public sealed class SandboxTests
    {
        SandboxController _setup;
        MatchController _match;

        static ProgressionRules Rules => AssetDatabase.LoadAssetAtPath<ProgressionRules>("Assets/Cards/_Ilerleme.asset");
        static PotatoCardData Joe => Rules.Collection.Units.Single(u => u.IsStoryCard);

        static bool Plain(PotatoCardData unit) => unit.ToDefinition().Passive.Type == PassiveType.None;

        [SetUp]
        public void SetUp()
        {
            // A run is loaded, another one lies beside it, and the single save from before the slots is still there.
            var save = new SaveData { starterPotsOpened = 7, starterDone = true, medals = 50, unlocked = Rules.Collection.Units.Take(9).Select(u => u.Id).ToList() };
            TestProfile.UseSlot(save);
            TestProfile.Put(2, new SaveData(), new RunInfo { playerName = "Üçüncü" });
            new DeckStorage().Save(DeckData.Create(Rules.Collection.Units.Take(8), new SpellCardData[0]));
            File.WriteAllText(Path.Combine(SaveFile.Root, "collection.json"), JsonUtility.ToJson(save));
            File.WriteAllText(Path.Combine(SaveFile.Root, "deck.json"), "{}");
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1;
            MatchNarrative.Reset();
            TestProfile.Use(new SaveData { unlockEverything = true });
        }

        static Dictionary<string, string> Bytes() => Directory.GetFiles(SaveFile.Root, "*", SearchOption.AllDirectories)
            .ToDictionary(f => f + " " + File.GetLastWriteTimeUtc(f).Ticks, f => Convert.ToBase64String(File.ReadAllBytes(f)));

        static IEnumerator WaitFor<T>() where T : Object
        {
            yield return null;
            float deadline = Time.realtimeSinceStartup + 20;
            while (Object.FindAnyObjectByType<T>() == null)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, typeof(T).Name + " never appeared");
                yield return null;
            }
            yield return null;
        }

        IEnumerator OpenSetup()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MainMenu.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.PlayButton.onClick.Invoke();
            Assert.IsTrue(menu.Slots.gameObject.activeSelf);
            Assert.IsTrue(menu.SandboxButton.isActiveAndEnabled);
            menu.SandboxButton.onClick.Invoke();
            yield return FindSetup();
        }

        IEnumerator FindSetup()
        {
            yield return WaitFor<SandboxController>();
            _setup = Object.FindAnyObjectByType<SandboxController>();
        }

        IEnumerator StartMatch()
        {
            Time.timeScale = 15;
            _setup.StartButton.onClick.Invoke();
            yield return WaitFor<MatchController>();
            Time.timeScale = 15;
            _match = Object.FindAnyObjectByType<MatchController>();
            yield return WaitForATurn();
        }

        IEnumerator WaitForATurn()
        {
            float deadline = Time.realtimeSinceStartup + 30;
            while (!_match.CanAct && !_match.SandboxPanel.ResultShown)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "playback is stuck");
                yield return null;
            }
        }

        void Choose(PlayerSide side, params CardData[] cards)
        {
            _setup.ShowSide(side);
            _setup.ClearButton.onClick.Invoke();
            foreach (var card in cards) _setup.Cards.Single(c => c.Card == card).Button.onClick.Invoke();
        }

        IEnumerator Do(Func<MatchStateMachine, CommandResult> command)
        {
            Assert.AreEqual(CommandResult.Ok, _match.Submit(command));
            yield return null;
            yield return WaitForATurn();
        }

        [UnityTest]
        public IEnumerator EveryCardIsOpenAndBothSidesChooseFreely()
        {
            yield return OpenSetup();
            CollectionAssert.AreEquivalent(Rules.Collection.InOrder(), _setup.Cards.Select(c => c.Card));
            Assert.IsTrue(_setup.StartButton.interactable, "it can start at once");

            Choose(PlayerSide.One);
            Assert.IsFalse(_setup.StartButton.interactable, "a side without a unit");
            Choose(PlayerSide.One, Joe, Rules.Collection.Spells.Last());
            Choose(PlayerSide.Two, Joe, Rules.Collection.Units.First(u => u != Joe));
            Assert.AreEqual((1, 1, 2, 0), (_setup.Match.UnitCount(PlayerSide.One), _setup.Match.SpellCount(PlayerSide.One),
                _setup.Match.UnitCount(PlayerSide.Two), _setup.Match.SpellCount(PlayerSide.Two)));

            var item = _setup.Cards.Single(c => c.Card == Joe);
            for (int i = 0; i < 5; i++) item.MoreButton.onClick.Invoke();
            Assert.AreEqual((0, Rules.Economy.MaxElite), (_setup.Match.EliteOf(PlayerSide.One, Joe), _setup.Match.EliteOf(PlayerSide.Two, Joe)), "each side has its own");
            for (int i = 0; i < 5; i++) item.LessButton.onClick.Invoke();
            Assert.AreEqual(0, _setup.Match.EliteOf(PlayerSide.Two, Joe));
            _setup.AllMoreButton.onClick.Invoke();
            Assert.IsTrue(Rules.Collection.Units.All(u => _setup.Match.EliteOf(PlayerSide.Two, u) == 1 && _setup.Match.EliteOf(PlayerSide.One, u) == 0));
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator BothSidesArePlayedByHandAndTheirHandIsOpen()
        {
            yield return OpenSetup();
            var units = Rules.Collection.Units.Where(u => u != Joe && Plain(u)).ToArray();
            Assert.GreaterOrEqual(units.Length, 2, "units without a passive");
            var spell = Rules.Collection.Spells.First(s => s.ToDefinition().Target == SpellTarget.EnemyUnit);
            Choose(PlayerSide.One, units[0], spell);
            Choose(PlayerSide.Two, units[1], spell);
            _setup.Cards.Single(c => c.Card == units[1]).MoreButton.onClick.Invoke();
            var cues = 0;
            MatchNarrative.Cue += _ => cues++;
            yield return StartMatch();

            Assert.AreEqual((PlayerSide.One, Loc.T("sandbox.turnOne")), (_match.Acting, _match.SandboxPanel.TurnText));
            var hand = _match.Hud.Hand.VisibleCards.Where(c => c.Unit != null).ToArray();
            CollectionAssert.AreEqual(new[] { units[0].Id }, hand.Select(c => c.Unit.DefinitionId));
            yield return Do(m => m.PlayUnit(PlayerSide.One, hand[0].Id, 1));
            if (_match.Acting == PlayerSide.One) yield return Do(m => m.EndTurn(PlayerSide.One));

            Assert.AreEqual((PlayerSide.Two, true, Loc.T("sandbox.turnTwo")), (_match.Acting, _match.CanAct, _match.SandboxPanel.TurnText), "no bot takes the turn");
            for (int i = 0; i < 90; i++) yield return null;
            Assert.IsTrue(_match.CanAct && _match.Acting == PlayerSide.Two, "and none does later");
            hand = _match.Hud.Hand.VisibleCards.Where(c => c.Unit != null).ToArray();
            CollectionAssert.AreEqual(new[] { units[1].Id }, hand.Select(c => c.Unit.DefinitionId));
            Assert.AreEqual(1, hand[0].Unit.Elite, "at the level of this side");
            yield return Do(m => m.PlayUnit(PlayerSide.Two, hand[0].Id, 3));
            while (_match.Acting != PlayerSide.Two || _match.Match.GetView(PlayerSide.Two).Self.Board[3]?.CanAttack != true) yield return Do(m => m.EndTurn(m.ActiveSide));

            // The far side attacks and casts by the same clicks as the near one.
            int before = _match.Match.GetView(PlayerSide.One).Self.Board[1].Hp;
            Assert.IsTrue(_match.SelectAttacker(3));
            Click(_match, PlayerSide.One, 1);
            yield return null;
            yield return WaitForATurn();
            var target = _match.Match.GetView(PlayerSide.One).Self.Board[1];
            Assert.IsTrue(target == null || target.Hp < before, "the hit landed");
            Assert.AreEqual(0, cues, "nobody talks in the sandbox");
        }

        /// <summary>A real click on a figure or slot of the board.</summary>
        static void Click(MatchController match, PlayerSide side, int slot)
        {
            var overlay = Object.FindAnyObjectByType<ArenaOverlay>();
            match.ClickBoard(overlay.WorldToScreen(match.Arena.Slot(side, slot).transform.position + Vector3.up * 0.4f), null);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator LevelsChangeDuringTheMatch()
        {
            yield return OpenSetup();
            var unit = Rules.Collection.Units.First(u => u != Joe && Plain(u));
            Choose(PlayerSide.One, unit);
            Choose(PlayerSide.Two, unit);
            yield return StartMatch();
            var panel = _match.SandboxPanel;
            panel.ToggleButton.onClick.Invoke();
            Assert.IsTrue(panel.DrawerOpen);
            Assert.AreEqual(2, panel.Rows.Count(), "one card in each hand");

            var row = panel.Rows.Last();
            row.MoreButton.onClick.Invoke();
            yield return null;
            yield return WaitForATurn();
            var changed = _match.Match.GetView(PlayerSide.Two).Hand.Single();
            Assert.AreEqual((1, Mathf.RoundToInt(unit.Attack * Rules.Economy.StatMultiplier(1))), (changed.Elite, changed.Attack));
            Assert.AreEqual(0, _match.Match.GetView(PlayerSide.One).Hand.Single().Elite, "the other side keeps its level");

            yield return Do(m => m.PlayUnit(PlayerSide.One, m.GetView(PlayerSide.One).Hand[0].Id, 0));
            panel.Rows.First().MoreButton.onClick.Invoke();
            yield return null;
            yield return WaitForATurn();
            Assert.AreEqual(1, _match.Match.GetView(PlayerSide.One).Self.Board[0].Elite, "on the board too");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator NoSaveChangesByAByteAndNothingIsPaid()
        {
            var before = Bytes();
            Assert.GreaterOrEqual(before.Count, 6);
            yield return OpenSetup();
            var units = Rules.Collection.Units.OrderByDescending(u => u.Attack).Take(8).Cast<CardData>().ToArray();
            Choose(PlayerSide.One, units);
            Choose(PlayerSide.Two, units);
            _setup.AllMoreButton.onClick.Invoke();
            yield return StartMatch();
            Assert.AreNotEqual(SaveSlots.Run, null);
            _match.FixedPlayerHp = 1;
            for (int round = 0; round < 2; round++)
            {
                _match.SandboxPanel.AgainButton.onClick.Invoke();
                yield return null;
                yield return WaitForATurn();
                var bots = new[] { new SimpleBot(PlayerSide.One, new SeededRandom(1)), new SimpleBot(PlayerSide.Two, new SeededRandom(2)) };
                float deadline = Time.realtimeSinceStartup + 100;
                while (!_match.SandboxPanel.ResultShown)
                {
                    Assert.Less(Time.realtimeSinceStartup, deadline, "playback is stuck");
                    if (_match.CanAct) _match.Submit(bots[(int)_match.Acting].Act);
                    yield return null;
                }
                Assert.IsFalse(_match.Hud.ResultShown, "no reward is shown");
                Assert.AreEqual(Loc.T(_match.Match.Winner == PlayerSide.One ? "sandbox.wonOne" : "sandbox.wonTwo"), _match.SandboxPanel.ResultText);
            }
            CollectionAssert.AreEquivalent(before, Bytes(), "during the match");

            _match.SandboxPanel.SetupButton.onClick.Invoke();
            yield return FindSetup();
            Assert.AreEqual(8, _setup.Match.UnitCount(PlayerSide.One), "the decks are still chosen");
            GameFlow.OpenMenu();
            yield return WaitFor<MainMenu>();
            Assert.IsNull(GameFlow.Sandbox);
            CollectionAssert.AreEquivalent(before, Bytes(), "and after it");
            Assert.AreEqual((0, 50, 0), (SaveSlots.Active.Value, GameFlow.Progress(Rules).Medals, GameFlow.Progress(Rules).Xp), "the run is the same as before");
            CollectionAssert.AreEqual(Rules.Collection.Units.Take(8), new DeckStorage().Load(Rules.Collection).Units);
        }

        [UnityTest]
        public IEnumerator PausingLeadsBackToTheSetup()
        {
            yield return OpenSetup();
            yield return StartMatch();
            Time.timeScale = 1; // The pause goes back to the speed before it, and that is not the one of the test.
            var pause = Object.FindAnyObjectByType<PauseMenu>();
            pause.Open();
            pause.GetComponentsInChildren<UnityEngine.UI.Button>().Single(b => b.name == "Leave").onClick.Invoke();
            yield return FindSetup();
            Assert.AreEqual(1, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator ANormalMatchKeepsTheRivalsHandHidden()
        {
            yield return OpenSetup();
            GameFlow.OpenMenu();
            yield return WaitFor<MainMenu>();
            MatchController.FixedFirst = PlayerSide.Two;
            try
            {
                Time.timeScale = 15;
                Assert.IsTrue(GameFlow.StartMatch(DeckData.Create(Rules.Collection.Units.Take(8), new SpellCardData[0])));
                yield return WaitFor<MatchController>();
                _match = Object.FindAnyObjectByType<MatchController>();
                Assert.IsNull(_match.SandboxPanel);
                float deadline = Time.realtimeSinceStartup + 30;
                while (!_match.CanAct && !_match.Hud.ResultShown)
                {
                    Assert.Less(Time.realtimeSinceStartup, deadline, "the rival plays its own turn");
                    Assert.AreEqual(PlayerSide.One, _match.Acting);
                    var mine = _match.Match.GetView(PlayerSide.One).Hand.Select(u => u.Id).ToArray();
                    Assert.IsTrue(_match.Hud.Hand.VisibleCards.Where(c => c.Unit != null).All(c => mine.Contains(c.Id)), "only my own cards");
                    yield return null;
                }
            }
            finally
            {
                MatchController.FixedFirst = null;
            }
        }
    }
}
