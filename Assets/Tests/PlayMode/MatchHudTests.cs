using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
    /// <summary>
    /// Shield, poison and synergies on screen, in the real match scene with the real rules. The cards exist in memory
    /// only: no asset of the project takes part, so tuning a card cannot break these tests.
    /// </summary>
    public sealed class MatchHudTests
    {
        const PlayerSide Me = PlayerSide.One, Rival = PlayerSide.Two;

        readonly List<Object> _made = new List<Object>();
        MatchController _controller;
        ArenaOverlay _overlay;
        SynergyGroupSO _beasts, _armoured;

        MatchView View => _controller.Match.GetView(Me);

        [UnitySetUp]
        public IEnumerator StartMatch()
        {
            Time.timeScale = 15;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Match.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null; // The scene starts a match of its own first.
            _controller = Object.FindAnyObjectByType<MatchController>();
            _overlay = Object.FindAnyObjectByType<ArenaOverlay>();

            _beasts = Group("beasts", "Yaratıklar", "Gece acıkırlar.", (2, "", SynergyEffectType.BonusAttack, 50, SynergyScope.Members),
                (3, "Hepsi birden ulur.", SynergyEffectType.BonusAttack, 100, SynergyScope.AllAllies));
            _armoured = Group("armoured", "Zırhlılar", "", (1, "", SynergyEffectType.ShieldOnTurnStart, 30, SynergyScope.Members));
            var mine = Enumerable.Range(0, 8).Select(i => Unit("mine" + i, "Kurt " + i, 80, i < 6 ? _beasts : null));
            var theirs = Enumerable.Range(0, 8).Select(i => Unit("theirs" + i, "Zırh " + i, 0, _armoured));
            var spells = new[] { Spell("shield", SpellEffect.ShieldUnit, 100), Spell("poison", SpellEffect.PoisonArea, 20) };
            AssetWriterSet(_controller, ("playerDeck", Made(DeckData.Create(mine, spells))), ("opponentDeck", Made(DeckData.Create(theirs, new SpellCardData[0]))));
            _controller.StartMatch(5);
            yield return null;
            yield return WaitForMyTurn();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1;
            foreach (var made in _made) Object.DestroyImmediate(made);
            _made.Clear();
        }

        // ---- Cards in memory ----

        T Made<T>(T made) where T : Object
        {
            _made.Add(made);
            return made;
        }

        static void AssetWriterSet(Object target, params (string name, object value)[] fields)
        {
            var serialized = new SerializedObject(target);
            foreach (var (name, value) in fields)
            {
                var property = serialized.FindProperty(name);
                Assert.IsNotNull(property, name);
                if (value is string s) property.stringValue = s;
                else if (value is bool b) property.boolValue = b;
                else if (value is int i) property.intValue = i;
                else property.objectReferenceValue = (Object)value;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        PotatoCardData Unit(string id, string name, int attack, SynergyGroupSO group)
        {
            var card = Made(ScriptableObject.CreateInstance<PotatoCardData>());
            AssetWriterSet(card, ("id", id), ("displayName", name), ("maxHp", 5000), ("attack", attack));
            if (group == null) return card;
            AssetWriterSet(card, ("synergyGroups.Array.size", 1));
            AssetWriterSet(card, ("synergyGroups.Array.data[0]", group));
            return card;
        }

        SpellCardData Spell(string id, SpellEffect effect, int amount)
        {
            var card = Made(ScriptableObject.CreateInstance<SpellCardData>());
            AssetWriterSet(card, ("id", id), ("displayName", id), ("isProjectile", false), ("cooldownTurns", 9), ("amount", amount),
                ("effect", (int)effect), ("poisonDamage", 10), ("poisonTurns", 2));
            return card;
        }

        SynergyGroupSO Group(string id, string name, string description,
            params (int units, string text, SynergyEffectType type, int amount, SynergyScope scope)[] tiers)
        {
            var group = Made(ScriptableObject.CreateInstance<SynergyGroupSO>());
            AssetWriterSet(group, ("id", id), ("displayName", name), ("description", description), ("tiers.Array.size", tiers.Length));
            for (int i = 0; i < tiers.Length; i++)
            {
                string tier = $"tiers.Array.data[{i}].";
                AssetWriterSet(group, (tier + "requiredUnits", tiers[i].units), (tier + "description", tiers[i].text), (tier + "effects.Array.size", 1));
                AssetWriterSet(group, (tier + "effects.Array.data[0].type", (int)tiers[i].type), (tier + "effects.Array.data[0].amount", tiers[i].amount),
                    (tier + "effects.Array.data[0].scope", (int)tiers[i].scope));
            }
            return group;
        }

        // ---- Moves ----

        IEnumerator WaitForMyTurn()
        {
            float deadline = Time.realtimeSinceStartup + 30;
            while (!_controller.CanAct && !_controller.Hud.ResultShown)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "playback is stuck");
                yield return null;
            }
        }

        IEnumerator Do(Func<MatchStateMachine, CommandResult> command)
        {
            Assert.AreEqual(CommandResult.Ok, _controller.Submit(command));
            yield return null;
            yield return WaitForMyTurn();
        }

        IEnumerator Play(int slot, bool beast = true)
        {
            var card = View.Hand.First(u => int.Parse(u.DefinitionId.Substring(4)) < 6 == beast);
            yield return Do(m => m.PlayUnit(Me, card.Id, slot));
        }

        IEnumerator EndTurn() => Do(m => m.EndTurn(Me));

        IEnumerator Cast(string spell, int target) => Do(m => m.CastSpell(Me, View.SpellHand.First(s => s.DefinitionId == spell).Id, target));

        IEnumerator Hover(PlayerSide side, int slot)
        {
            _controller.Hover(_overlay.WorldToScreen(_controller.Arena.Slot(side, slot).transform.position + Vector3.up * 0.4f), null);
            yield return null;
            yield return null;
        }

        static void Point(Component at, ExecuteEvents.EventFunction<IPointerEnterHandler> enter) =>
            ExecuteEvents.Execute(at.gameObject, new PointerEventData(EventSystem.current), enter);

        // ---- Badges ----

        [UnityTest]
        public IEnumerator ShieldShowsOnTheBadgeOnlyWhileThereIsOne()
        {
            yield return Play(0);
            int id = View.Self.Board[0].Id;
            var badge = _overlay.Badge(id);
            Assert.AreEqual(("", "", "", false), (badge.ShieldText, badge.PoisonText, badge.BurnText, badge.BarShown));

            yield return Cast("shield", id);
            Assert.AreEqual(("100", true), (badge.ShieldText, badge.BarShown), "on top of full HP");
            Assert.AreEqual("5000", badge.GetComponentsInChildren<UnityEngine.UI.Text>().Single(t => t.name == "Hp").text);
        }

        [UnityTest]
        public IEnumerator PoisonCountsItsRoundsDownAndDisappears()
        {
            yield return EndTurn();
            var target = View.Opponent.Board.First(u => u != null);
            yield return Cast("poison", target.Id);
            var badge = _overlay.Badge(target.Id);
            var shown = new List<string> { badge.PoisonText };
            for (int i = 0; i < 2; i++)
            {
                yield return EndTurn();
                shown.Add(badge.PoisonText);
            }
            CollectionAssert.AreEqual(new[] { "2", "1", "" }, shown);
        }

        [UnityTest]
        public IEnumerator AttackForecastTellsWhatTheShieldTakes()
        {
            yield return Play(0);
            yield return EndTurn();
            yield return EndTurn(); // The rival's first unit gets its 30 at the start of the rival's second turn.
            int slot = View.Opponent.Board.ToList().FindIndex(u => u != null && u.Shield == 30);
            Assert.GreaterOrEqual(slot, 0);

            Assert.IsTrue(_controller.SelectAttacker(0));
            yield return Hover(Rival, slot);
            string forecast = _overlay.Badge(View.Opponent.Board[slot].Id).ForecastText;
            StringAssert.Contains(">-30<", forecast);
            StringAssert.Contains(">-50<", forecast, "80 attack, 30 of it into the shield");
        }

        [UnityTest]
        public IEnumerator SpellForecastTellsShieldAndPoison()
        {
            yield return Play(0);
            yield return EndTurn();
            _controller.Hud.Hand.ShowSpells(true);
            HandCard Card(string id) => _controller.Hud.Hand.VisibleCards.Single(c => c.Spell.DefinitionId == id);

            Assert.IsTrue(_controller.SelectCard(Card("shield")));
            yield return Hover(Me, 0);
            StringAssert.Contains(">+100<", _overlay.Badge(View.Self.Board[0].Id).ForecastText);

            Assert.IsTrue(_controller.SelectCard(Card("poison")));
            int slot = View.Opponent.Board.ToList().FindIndex(u => u != null);
            yield return Hover(Rival, slot);
            StringAssert.Contains(">-20<", _overlay.Badge(View.Opponent.Board[slot].Id).ForecastText);
        }

        [UnityTest]
        public IEnumerator SpellCardsShowTheIconOfWhatTheyDo()
        {
            _controller.Hud.Hand.ShowSpells(true);
            yield return null;
            string Icon(string id) => _controller.Hud.Hand.VisibleCards.Single(c => c.Spell.DefinitionId == id).Card.LeftIcon.name;
            Assert.AreEqual("shield", Icon("shield"));
            Assert.AreEqual("poison", Icon("poison"));
        }

        // ---- Synergies ----

        [UnityTest]
        public IEnumerator SynergyPanelFollowsTheBoard()
        {
            var panel = _controller.Hud.PlayerSynergies;
            Assert.IsEmpty(panel.Rows, "nothing on the board, nothing on the screen");

            yield return Play(0, beast: false);
            Assert.IsEmpty(panel.Rows, "a unit without a group adds no row");
            yield return EndTurn();
            yield return Play(1);
            var row = panel.Rows.Single();
            Assert.AreEqual(("1/2", false), (row.CountText, row.View.IsActive));
            yield return EndTurn();
            yield return Play(2);
            Assert.AreEqual(("2/3", true), (row.CountText, row.View.IsActive));

            var chip = _controller.Hud.OpponentSynergies.Rows.Single();
            Assert.AreEqual("armoured", chip.Group.Id);
            Assert.AreEqual(View.Opponent.Synergies[0].Count.ToString(), chip.CountText);
        }

        [UnityTest]
        public IEnumerator TooltipExplainsTheGroupWhileTheRowIsHoveredOrFocused()
        {
            yield return Play(0);
            yield return EndTurn();
            yield return Play(1);
            var row = _controller.Hud.PlayerSynergies.Rows.Single();
            var tooltip = Object.FindAnyObjectByType<SynergyTooltip>(FindObjectsInactive.Include);
            Assert.IsFalse(tooltip.IsShown);

            Point(row, ExecuteEvents.pointerEnterHandler);
            Assert.IsTrue(tooltip.IsShown);
            StringAssert.Contains("Gece acıkırlar.", tooltip.Text);
            StringAssert.Contains("► 2\nÜyeler: +50 saldırı", tooltip.Text, "reached, text made from the effect");
            StringAssert.Contains("\n3\nHepsi birden ulur.", tooltip.Text, "not reached, the designer's own words");
            string standing = _controller.Match.GetView(Me).Self.Board[0].DefinitionId.Replace("mine", "Kurt ");
            StringAssert.Contains($"<b>{standing}</b>", tooltip.Text);
            Assert.AreEqual(6, tooltip.Text.Split(new[] { "Kurt" }, StringSplitOptions.None).Length - 1, "every member of the decks");

            ExecuteEvents.Execute(row.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerExitHandler);
            Assert.IsFalse(tooltip.IsShown);
            EventSystem.current.SetSelectedGameObject(row.gameObject);
            Assert.IsTrue(tooltip.IsShown);
            EventSystem.current.SetSelectedGameObject(null);
            Assert.IsFalse(tooltip.IsShown);
        }

        [UnityTest]
        public IEnumerator OnlyTheRowsTakeThePointerFromTheBoard()
        {
            yield return Play(0);
            yield return null;
            var panel = _controller.Hud.PlayerSynergies;
            var corners = new Vector3[4];
            ((RectTransform)panel.Rows.Single().transform).GetWorldCorners(corners);
            Assert.AreEqual(panel.Rows.Single().gameObject, TopAt((corners[0] + corners[2]) / 2).GetComponentInParent<SynergyRow>()?.gameObject);
            ((RectTransform)panel.transform).GetWorldCorners(corners);
            Assert.AreEqual("Board Input", TopAt(Vector3.Lerp(corners[0], corners[2], 0.6f)).name, "the free part of the list");

            static GameObject TopAt(Vector2 screen)
            {
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = screen }, hits);
                return hits.First().gameObject;
            }
        }
    }
}
