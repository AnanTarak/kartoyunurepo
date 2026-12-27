using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Arena;
using PatatesJoe.Core;
using PatatesJoe.Core.Events;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>
    /// Shield, poison and synergies in the arena of the real Match scene. Cards, groups and effect prefabs are made in
    /// memory, so the test depends neither on the balancing nor on finished art.
    /// </summary>
    public sealed class ArenaStatusTests
    {
        const PlayerSide One = PlayerSide.One, Two = PlayerSide.Two;

        readonly List<Object> _made = new List<Object>();
        readonly List<(string text, Color color)> _popups = new List<(string, Color)>();
        ArenaView _arena;
        DeckData _deck;

        [UnitySetUp]
        public IEnumerator Prepare()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Scenes/Match.unity", new LoadSceneParameters(LoadSceneMode.Single));
            var controller = Object.FindAnyObjectByType<MatchController>();
            yield return null;
            controller.StopAllCoroutines(); // This test plays the events itself.
            _arena = controller.Arena;
            _arena.PopupRequested += (_, text, color) => _popups.Add((text, color));

            var effects = Object.FindAnyObjectByType<ArenaEffects>();
            Set(effects, ("shieldBubble", Made(GameObject.CreatePrimitive(PrimitiveType.Sphere))),
                ("poisonCloud", Made(new GameObject("Fumes"))));

            var group = Made(ScriptableObject.CreateInstance<SynergyGroupSO>());
            Set(group, ("id", "guards"), ("tiers.Array.size", 1), ("tiers.Array.data[0].requiredUnits", 2),
                ("tiers.Array.data[0].effects.Array.size", 2),
                ("tiers.Array.data[0].effects.Array.data[0].type", (int)SynergyEffectType.ShieldOnTurnStart),
                ("tiers.Array.data[0].effects.Array.data[0].amount", 30),
                ("tiers.Array.data[0].effects.Array.data[1].type", (int)SynergyEffectType.BonusMaxHp),
                ("tiers.Array.data[0].effects.Array.data[1].amount", 40));

            var members = new[] { "viking", "sovalye", "korsan", "ciftci", "boksor", "patates_joe" };
            var units = members.Concat(new[] { "sevimli", "canli_bomba" }).Select(id =>
            {
                var card = Made(Object.Instantiate(AssetDatabase.LoadAssetAtPath<PotatoCardData>($"Assets/Cards/Units/{id}.asset")));
                Set(card, ("synergyGroups.Array.size", members.Contains(id) ? 1 : 0));
                if (card.SynergyGroups.Count > 0) Set(card, ("synergyGroups.Array.data[0]", group));
                return card;
            }).ToArray();

            var drop = Made(ScriptableObject.CreateInstance<SpellVfx>());
            Set(drop, ("castStyle", (int)CastStyle.DropFromAbove), ("castModel", Made(new GameObject("Bottle"))),
                ("areaEffect", Made(new GameObject("Puddle"))));
            var poison = Made(ScriptableObject.CreateInstance<SpellCardData>());
            Set(poison, ("id", "poison"), ("isProjectile", false), ("effect", (int)SpellEffect.PoisonArea), ("amount", 20),
                ("poisonDamage", 30), ("poisonTurns", 2), ("vfx", drop));
            var shield = Made(ScriptableObject.CreateInstance<SpellCardData>());
            Set(shield, ("id", "shield"), ("isProjectile", false), ("effect", (int)SpellEffect.ShieldUnit), ("amount", 60));

            _deck = Made(DeckData.Create(units, new[] { poison, shield }));
            _popups.Clear();
            _arena.ResetArena(new CardCatalog(_deck));
            yield return null;
        }

        [TearDown]
        public void CleanUp()
        {
            Time.timeScale = 1;
            foreach (var made in _made) Object.Destroy(made);
            _made.Clear();
        }

        T Made<T>(T thing) where T : Object
        {
            _made.Add(thing);
            return thing;
        }

        static void Set(Object target, params (string path, object value)[] fields)
        {
            var serialized = new SerializedObject(target);
            foreach (var (path, value) in fields)
            {
                var property = serialized.FindProperty(path);
                Assert.IsNotNull(property, path);
                if (value is Object reference) property.objectReferenceValue = reference;
                else if (value is string text) property.stringValue = text;
                else if (value is bool flag) property.boolValue = flag;
                else property.intValue = (int)value;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        IEnumerator Play(params GameEvent[] events)
        {
            foreach (var e in events) yield return _arena.Play(e);
        }

        [UnityTest]
        public IEnumerator ShieldAndHpLossAreShownApart()
        {
            Time.timeScale = 10;
            yield return Play(new UnitSummoned(One, 1, "viking", 1), new UnitShielded(1, 60, 60));
            var figure = _arena.Figures[1];
            Assert.IsTrue(figure.IsShielded);
            Assert.AreEqual("+60 Kalkan", _popups.Single().text);
            var blue = _popups.Single().color;

            _popups.Clear();
            yield return Play(new UnitDamaged(1, 20, 150, DamageKind.Attack, 20, 40));
            Assert.IsTrue(figure.IsShielded);
            Assert.AreEqual(("-20", blue), _popups.Single());

            _popups.Clear();
            yield return Play(new UnitDamaged(1, 55, 135, DamageKind.Attack, 40, 0));
            Assert.IsFalse(figure.IsShielded, "it broke");
            CollectionAssert.AreEqual(new[] { "-40", "-15" }, _popups.Select(p => p.text));
            Assert.AreEqual(blue, _popups[0].color);
            Assert.AreNotEqual(blue, _popups[1].color);
        }

        [UnityTest]
        public IEnumerator PoisonDropsOntoTheTargetAndItsNeighbours()
        {
            Time.timeScale = 4;
            yield return Play(new UnitSummoned(Two, 1, "viking", 0), new UnitSummoned(Two, 2, "korsan", 1));
            var target = _arena.Slot(Two, 1).transform.position;
            var places = new HashSet<Vector3>();
            var bottle = new List<Vector3>();
            var cast = _arena.StartCoroutine(Play(new SpellCast(One, 9, "poison", 2)));
            for (float end = Time.time + 2; Time.time < end;)
            {
                foreach (Transform thing in Object.FindAnyObjectByType<ArenaEffects>().transform)
                {
                    if (thing.name.StartsWith("Bottle")) bottle.Add(thing.position);
                    if (thing.name.StartsWith("Puddle")) places.Add(thing.position);
                }
                yield return null;
            }
            yield return cast;
            Assert.IsNotEmpty(bottle);
            Assert.IsTrue(bottle.Skip(1).All(p => Mathf.Abs(p.x - target.x) < 0.01f && Mathf.Abs(p.z - target.z) < 0.01f), "straight down");
            Assert.Less(bottle.Last().y, bottle.Max(p => p.y) - 1);
            CollectionAssert.AreEquivalent(Enumerable.Range(0, 3).Select(i => _arena.Slot(Two, i).transform.position), places);

            _popups.Clear();
            yield return Play(new UnitDamaged(2, 20, 80, DamageKind.Poison), new UnitPoisoned(2, 30, 2), new UnitDamaged(1, 20, 80, DamageKind.Attack));
            Assert.IsTrue(_arena.Figures[2].IsPoisoned);
            Assert.AreNotEqual(_popups[0].color, _popups[1].color, "poison has its own colour");
        }

        /// <summary>Two bots play through the arena the way the match controller does it.</summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator BubblesAndFumesFollowTheRulesThroughAWholeMatch()
        {
            Time.timeScale = 60;
            var steps = new Queue<(GameEvent e, MatchView view)>();
            var match = new MatchStateMachine(new MatchConfig(2000, boardSlots: _arena.SlotCount), _deck.ToPlayerDeck(), _deck.ToPlayerDeck(), 4);
            match.Events.Subscribe(One, e => steps.Enqueue((e, match.GetView(One))));
            var bots = new[] { new SimpleBot(One, new SeededRandom(1)), new SimpleBot(Two, new SeededRandom(2)) };
            var played = new HashSet<System.Type>();
            int shielded = 0, poisoned = 0;

            match.Start();
            for (int i = 0; i < 400 && match.Winner == null; i++)
            {
                Assert.AreEqual(CommandResult.Ok, bots[(int)match.ActiveSide].Act(match));
                steps.Enqueue((null, match.GetView(One)));
                while (steps.Count > 0)
                {
                    var (e, view) = steps.Dequeue();
                    if (e != null) played.Add(e.GetType());
                    yield return _arena.Play(e);
                    _arena.Refresh(view);
                    foreach (var unit in view.Self.Board.Concat(view.Opponent.Board).Where(u => u != null))
                    {
                        // The event that puts it there, or takes it away, may still be waiting.
                        if (!_arena.Figures.TryGetValue(unit.Id, out var figure)) continue;
                        Assert.AreEqual(unit.Shield > 0, figure.IsShielded);
                        Assert.AreEqual(unit.PoisonTurns > 0, figure.IsPoisoned);
                        if (figure.IsShielded) shielded++;
                        if (figure.IsPoisoned) poisoned++;
                    }
                }
            }
            Assert.IsNotNull(match.Winner, "the match should finish");
            Assert.Greater(shielded, 0);
            Assert.Greater(poisoned, 0);
            CollectionAssert.IsSubsetOf(new[] { typeof(UnitShielded), typeof(UnitPoisoned), typeof(SynergyChanged) }, played);
        }
    }
}
