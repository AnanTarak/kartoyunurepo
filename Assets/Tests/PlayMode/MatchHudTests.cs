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
            AssetWriterSet(_controller, ("playerDeck", Made(DeckData.Create(mine, spells))));
            _controller.FixedRival = Made(DeckData.Create(theirs, new SpellCardData[0]));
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

        // ---- Somebody speaks ----

        [UnityTest]
        public IEnumerator AClickOnARemarkPlaysNoCard()
        {
            Time.timeScale = 1;
            DialogueSettings.Prefix = "test.dialogue."; // Not the reading speed of whoever runs the tests.
            DialogueSettings.Speed = TextSpeed.Normal;
            var keys = new NarrativeKeys();
            var speaker = AssetDatabase.LoadAssetAtPath<DialogueSpeaker>("Assets/Cards/Diyalog/Konusmacilar/rakip.asset");
            var line = Made(DialogueScript.Of(new DialogueLine("dialogue.farm.after_2", speaker)));
            try
            {
                var card = Object.FindAnyObjectByType<HandView>().VisibleCards.First();
                var at = RectTransformUtility.WorldToScreenPoint(card.GetComponentInParent<Canvas>().rootCanvas.worldCamera, card.Card.Rect.TransformPoint(card.Card.Rect.rect.center));
                var run = DialogueBox.Get().Play(line, null, 0, pausesWithGame: true);
                yield return null;
                yield return null;
                for (int i = 0; i < 2; i++) yield return keys.Click(at);
                yield return NarrativeKeys.Until(() => run.Done, "the clicks did not reach the box", 3);
                for (int i = 0; i < 3; i++) yield return null;
                Assert.IsFalse(card.IsSelected, "not this card as well");
                yield return keys.Click(at);
                Assert.IsTrue(card.IsSelected, "without the box the same click takes the card");
            }
            finally
            {
                keys.Dispose();
                DialogueSettings.Forget();
                DialogueSettings.Prefix = "dialogue.";
            }
        }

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
        public IEnumerator AttackForecastOfABombTellsItsSplashToo()
        {
            var bombs = Enumerable.Range(0, 8).Select(i => Unit("bomb" + i, "Bomba " + i, 80, null)).ToArray();
            foreach (var card in bombs) AssetWriterSet(card, ("passive.type", (int)PassiveType.ExplodeAlliesOnDeath));
            AssetWriterSet(_controller, ("playerDeck", Made(DeckData.Create(bombs, new SpellCardData[0]))));
            _controller.StartMatch(5);
            yield return null;
            yield return WaitForMyTurn();
            var card0 = View.Hand[0];
            yield return Do(m => m.PlayUnit(Me, card0.Id, 0));
            int Pair() => Array.FindIndex(new[] { 0, 1, 2 }, i => View.Opponent.Board[i] != null && View.Opponent.Board[i + 1] != null);
            for (int turn = 0; turn < 5 && Pair() < 0; turn++) yield return EndTurn();
            int slot = Pair();
            Assert.GreaterOrEqual(slot, 0);

            Assert.IsTrue(_controller.SelectAttacker(0));
            yield return Hover(Rival, slot);
            string Sum(int at)
            {
                var numbers = Regex.Matches(_overlay.Badge(View.Opponent.Board[at].Id).ForecastText, ">-([0-9]+)<").Cast<Match>();
                return numbers.Sum(n => int.Parse(n.Groups[1].Value)).ToString();
            }
            string Taken(int at, int damage) => View.Opponent.Board[at].Taken(damage).ToString();
            Assert.AreEqual((Taken(slot, 80), Taken(slot + 1, 32)), (Sum(slot), Sum(slot + 1)), "shield and HP together, 40 percent for the neighbour, half for a new unit");
            Assert.IsTrue(View.Opponent.Board.Any(u => u != null && u.Protection > 0 && _overlay.Badge(u.Id).ProtectionText.Contains("50")));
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

        // ---- HP above the maximum, price of the fryer, other printed numbers ----

        /// <summary>A match with only this kind of unit in the player's deck.</summary>
        IEnumerator StartWith(PotatoCardData[] units)
        {
            AssetWriterSet(_controller, ("playerDeck", Made(DeckData.Create(units, new[] { Spell("shield", SpellEffect.ShieldUnit, 100) }))));
            _controller.StartMatch(5);
            yield return null;
            yield return WaitForMyTurn();
        }

        static UnityEngine.UI.Text Label(Component root, string name) => root.GetComponentsInChildren<UnityEngine.UI.Text>().Single(t => t.name == name);

        [UnityTest]
        public IEnumerator HpAboveTheMaximumShowAsTheyAre()
        {
            var vampires = Enumerable.Range(0, 8).Select(i => Unit("vampire" + i, "Vampir " + i, 1000, null)).ToArray();
            foreach (var card in vampires) AssetWriterSet(card, ("passive.type", (int)PassiveType.Lifesteal));
            yield return StartWith(vampires);
            var first = View.Hand[0];
            yield return Do(m => m.PlayUnit(Me, first.Id, 0));
            yield return Do(m => m.AttackUnit(Me, first.Id, View.Opponent.Board.First(u => u != null).Id));
            // The only one there is new, so half of the 1000 lands, and 35 percent of that comes back.
            Assert.AreEqual((5175, 5000), (View.Self.Board[0].Hp, View.Self.Board[0].MaxHp));
            var badge = _overlay.Badge(first.Id);
            Assert.AreEqual("5175", Label(badge, "Hp").text);
            Assert.AreEqual("5175", _controller.Hud.Row(Me).Card(0).View.HpText);

            yield return Cast("shield", first.Id);
            Assert.IsTrue(badge.BarShown);
            var bar = new SerializedObject(badge);
            foreach (string part in new[] { "hpPart", "shieldPart" })
            {
                var rect = (RectTransform)bar.FindProperty(part).objectReferenceValue;
                Assert.IsTrue(rect.anchorMin.x >= 0 && rect.anchorMin.x < rect.anchorMax.x && rect.anchorMax.x <= 1, part);
            }

            var plaque = _controller.Hud.PlayerPlaque;
            plaque.Render(700, 500);
            Assert.AreEqual("700", plaque.HpText);
            Assert.AreEqual(1, ((RectTransform)new SerializedObject(plaque).FindProperty("bar").objectReferenceValue).anchorMax.x);
        }

        [UnityTest]
        public IEnumerator TheOwnPlayerLightsUpUnderTheFryer()
        {
            var fryers = Enumerable.Range(0, 8).Select(i => Unit("fryer" + i, "Fritöz " + i, 1, null)).ToArray();
            foreach (var card in fryers)
            {
                AssetWriterSet(card, ("passive.type", (int)PassiveType.BoardWipeSelfDamage));
                var serialized = new SerializedObject(card);
                serialized.FindProperty("passive.selfDamageShare").floatValue = 0.35f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            yield return StartWith(fryers);
            int hp = View.Self.PlayerHp;
            Assert.IsTrue(_controller.SelectCard(_controller.Hud.Hand.VisibleCards.First()));
            yield return Hover(Me, 1);
            Assert.AreEqual((hp * 35 / 100, Arena.Highlight.Splash), (_controller.Highlighter.Preview.MyPlayerCost, _controller.Highlighter.Preview.MyPlayer));
            var card0 = View.Hand[0];
            yield return Do(m => m.PlayUnit(Me, card0.Id, 1));
            Assert.LessOrEqual(View.Self.PlayerHp, hp - hp * 35 / 100);
        }

        [UnityTest]
        public IEnumerator OtherPrintedNumbersShowByThemselves()
        {
            yield return Play(0);
            var unit = View.Self.Board[0];
            var inHand = View.Hand[0];
            Assert.IsTrue(_controller.Match.ReplaceDefinition(unit.Id, new UnitDefinition(unit.DefinitionId, Rarity.Common, 9000, 321, elite: 2)));
            Assert.IsTrue(_controller.Match.ReplaceDefinition(inHand.Id, new UnitDefinition(inHand.DefinitionId, Rarity.Common, 7000, 123, elite: 1)));
            yield return null;
            yield return null;
            yield return null;
            Assert.AreEqual((View.Self.Board[0].Hp.ToString(), "321"), (Label(_overlay.Badge(unit.Id), "Hp").text, _controller.Hud.Row(Me).Card(0).View.AttackText));
            var card = _controller.Hud.Hand.VisibleCards.Single(c => c.Id == inHand.Id).Card;
            Assert.AreEqual(("123", "7000"), (card.AttackText, card.HpText));
            Assert.IsTrue(_controller.CanAct);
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

        // ---- Right click ----

        CardInspectPopup Inspect => _controller.Hud.Inspect;
        GameObject Board => Object.FindAnyObjectByType<BoardInput>().gameObject;

        static void Click(GameObject target, Vector2 at, PointerEventData.InputButton button) => ExecuteEvents.Execute(target,
            new PointerEventData(EventSystem.current) { pressPosition = at, position = at, button = button }, ExecuteEvents.pointerClickHandler);

        static void RightClick(GameObject target, Vector2 at) => Click(target, at, PointerEventData.InputButton.Right);

        Vector2 At(PlayerSide side, int slot) => _overlay.WorldToScreen(_controller.Arena.Slot(side, slot).transform.position + Vector3.up * 0.4f);

        int RivalSlot => View.Opponent.Board.ToList().FindIndex(u => u != null);

        [UnityTest]
        public IEnumerator RightClickShowsACardAndLeavesTheGameAlone()
        {
            var card = _controller.Hud.Hand.VisibleCards.First();
            RightClick(card.gameObject, Vector2.zero);
            Assert.IsTrue(Inspect.IsOpen);
            Assert.AreEqual(card.Unit.DefinitionId, Inspect.Page.Card.Id);
            Assert.IsNull(_controller.Selected, "looking is not selecting");
            Assert.AreEqual(1, Mathf.Sign(Time.timeScale), "the match goes on");

            // The left button still plays cards while the page is open.
            Click(card.gameObject, Vector2.zero, PointerEventData.InputButton.Left);
            Assert.IsTrue(card.IsSelected);
            RightClick(Board, At(Rival, 0)); // Nothing there yet.
            Assert.IsFalse(Inspect.IsOpen, "a right click on nothing closes it");
            Assert.IsTrue(card.IsSelected, "and keeps the selection");
            RightClick(Board, At(Me, 1));
            Assert.IsNull(View.Self.Board[1], "the right button never plays");
            Click(Board, At(Me, 1), PointerEventData.InputButton.Left);
            yield return null;
            yield return WaitForMyTurn();
            Assert.AreEqual(card.Id, View.Self.Board[1].Id);

            var drag = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Right, pointerDrag = Board, pressPosition = At(Me, 1) };
            ExecuteEvents.Execute(Board, drag, ExecuteEvents.beginDragHandler);
            Assert.IsNull(drag.pointerDrag, "no attack with the right button");
        }

        [UnityTest]
        public IEnumerator TheOpenPageFollowsShieldAndPoison()
        {
            yield return Play(0);
            RightClick(Board, At(Me, 0));
            StringAssert.Contains("Senin sahanda", Inspect.Page.StateText);
            StringAssert.DoesNotContain("Kalkan", Inspect.Page.StateText);
            Assert.AreEqual("beasts", Inspect.Page.Tags.Single().Group.Id);
            yield return Cast("shield", View.Self.Board[0].Id);
            StringAssert.Contains("Kalkan: 100", Inspect.Page.StateText);

            yield return EndTurn();
            int slot = RivalSlot;
            RightClick(Board, At(Rival, slot));
            Assert.AreEqual(View.Opponent.Board[slot].DefinitionId, Inspect.Page.Card.Id);
            StringAssert.Contains("Rakibin sahasında", Inspect.Page.StateText);
            yield return Cast("poison", View.Opponent.Board[slot].Id);
            StringAssert.Contains("Zehir: 2 tur daha, her tur 10 hasar", Inspect.Page.StateText);
            StringAssert.Contains((View.Opponent.Board[slot].Hp).ToString(), Inspect.Page.Text);

            // The bonus of a synergy shows as a buff.
            yield return Play(1);
            int buffed = View.Self.Board.ToList().FindIndex(u => u != null && u.Attack > 80);
            Assert.GreaterOrEqual(buffed, 0);
            RightClick(Board, At(Me, buffed));
            StringAssert.Contains("Saldırı +50 (kartta 80)", Inspect.Page.StateText);
        }

        [UnityTest]
        public IEnumerator SpellsCanBeInspectedToo()
        {
            _controller.Hud.Hand.ShowSpells(true);
            yield return null;
            var card = _controller.Hud.Hand.VisibleCards.Single(c => c.Spell.DefinitionId == "poison");
            RightClick(card.gameObject, Vector2.zero);
            StringAssert.Contains("iki komşusuna 20 hasar", Inspect.Page.Text);
            StringAssert.Contains("Elinde", Inspect.Page.StateText);
            Assert.IsEmpty(Inspect.Page.Tags);
        }

        [UnityTest]
        public IEnumerator EscapeClosesThePageBeforeItOpensTheMenu()
        {
            var pause = Object.FindAnyObjectByType<PauseMenu>();
            RightClick(_controller.Hud.Hand.VisibleCards.First().gameObject, Vector2.zero);
            pause.Escape();
            Assert.IsFalse(Inspect.IsOpen || pause.IsOpen);
            pause.Escape();
            Assert.IsTrue(pause.IsOpen);
            pause.Close();

            RightClick(_controller.Hud.Hand.VisibleCards.First().gameObject, Vector2.zero);
            Inspect.CloseButton.onClick.Invoke();
            Assert.IsFalse(Inspect.IsOpen);
            yield break;
        }

        [UnityTest]
        public IEnumerator ThePageCoversNoOtherControl()
        {
            yield return Play(0);
            RightClick(Board, At(Me, 0));
            yield return null;
            var hud = _controller.Hud;
            var page = Area(Inspect.CloseButton.transform.parent.parent);
            foreach (var other in new Component[] { hud.EndTurnButton, hud.PlayerSynergies, hud.OpponentSynergies, hud.PlayerPlaque, hud.OpponentPlaque,
                         hud.transform.Find("Menu"), hud.transform.Find("Unit Spell Toggle"), hud.transform.Find("Banner") })
                Assert.IsFalse(page.Overlaps(Area(other.transform)), other.name);
            for (int i = 0; i < 4; i++) Assert.IsFalse(page.Contains(At(Me, i)) || page.Contains(At(Rival, i)), "arena slot " + i);

            static Rect Area(Transform part)
            {
                var corners = new Vector3[4];
                ((RectTransform)part).GetWorldCorners(corners);
                return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            }
        }
    }
}
