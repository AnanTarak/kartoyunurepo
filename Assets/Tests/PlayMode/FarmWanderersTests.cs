using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>The player's own potatoes in the field: who comes, and that they keep out of everybody's way.</summary>
    public sealed class FarmWanderersTests
    {
        FarmWanderers _company;
        FarmController _farm;

        static ProgressionRules Rules => AssetDatabase.LoadAssetAtPath<ProgressionRules>("Assets/Cards/_Ilerleme.asset");
        static List<string> Units(int count) => Rules.Collection.Units.Where(u => !u.IsStoryCard).Take(count).Select(u => u.Id).ToList();
        static string Joe => Rules.Collection.Units.Single(u => u.IsStoryCard).Id;
        static SaveData Owning(int count) => new SaveData { starterPotsOpened = 8, starterDone = true, unlocked = Units(count).Append(Joe).ToList() };

        [TearDown]
        public void TearDown()
        {
            TestProfile.Use(new SaveData { unlockEverything = true });
            SaveSlots.Reset();
        }

        IEnumerator Enter()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Farm.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return Find();
        }

        IEnumerator Find()
        {
            _farm = Object.FindAnyObjectByType<FarmController>();
            _company = Object.FindAnyObjectByType<FarmWanderers>(FindObjectsInactive.Include);
            Assert.IsNotNull(_company);
            float deadline = Time.realtimeSinceStartup + 20;
            while (!_company.IsReady)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "they never come");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator NobodyDisturbsTheFirstMeeting()
        {
            TestProfile.UseSlot(Owning(12), new RunInfo());
            yield return Enter();
            Assert.IsTrue(_farm.IsIntro);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.AreEqual(0, _company.All.Count);
            Assert.AreEqual(0, _company.transform.childCount);
        }

        [UnityTest]
        public IEnumerator OnlyOwnedPotatoesComeAndJoeIsNotDoubled()
        {
            TestProfile.UseSlot(Owning(5));
            yield return Enter();
            CollectionAssert.AreEquivalent(Units(5), _company.All.Select(w => w.Card.Id));
            foreach (var one in _company.All)
            {
                Assert.IsNotEmpty(one.Renderers);
                Assert.IsFalse(one.Root.GetComponentsInChildren<Collider>().Any(c => c.enabled), "they never stand in the way");
            }
        }

        [UnityTest]
        public IEnumerator NeverMoreThanTheFieldHolds()
        {
            TestProfile.UseSlot(new SaveData { unlockEverything = true });
            yield return Enter();
            Assert.Greater(Rules.Collection.Units.Count, _company.Most);
            Assert.AreEqual(_company.Most, _company.All.Count);
            Assert.AreEqual(_company.Most, _company.All.Select(w => w.Card).Distinct().Count(), "each once");
            var first = _company.All.Select(w => w.Card.Id).OrderBy(id => id).ToArray();
            bool other = false;
            for (int visit = 0; visit < 5 && !other; visit++)
            {
                yield return Enter();
                other = !_company.All.Select(w => w.Card.Id).OrderBy(id => id).SequenceEqual(first);
            }
            Assert.IsTrue(other, "not always the same ones");
        }

        [UnityTest]
        public IEnumerator AnEmptyCollectionIsAnEmptyField()
        {
            foreach (var save in new[] { new SaveData(), Owning(0) })
            {
                TestProfile.UseSlot(save);
                yield return Enter();
                Assert.AreEqual(0, _company.All.Count);
                for (int i = 0; i < 5; i++) yield return null;
                _company.Step(1);
            }
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator TheyStrollForAnHourAndKeepOutOfEverythingsWay()
        {
            TestProfile.UseSlot(new SaveData { unlockEverything = true });
            yield return Enter();
            yield return new WaitUntil(() => _farm.IsFree);
            _company.enabled = false;
            _farm.Walker.enabled = false;
            var ground = _company.Ground;
            Vector2 joe = Flat(_farm.Joe.transform.position), door = Flat(_farm.Door.position);
            var walked = new float[_company.All.Count];
            var hopped = new bool[_company.All.Count];
            var route = new[] { new Vector2(1, -8), new Vector2(-3, 3), new Vector2(1.5f, 0), new Vector2(6, 8), new Vector2(-7, -6), new Vector2(3, -6) };
            const float step = 0.05f;
            for (int i = 0; i < 72000; i++)
            {
                // The player walks from place to place and stays a while.
                float way = i * step / 30;
                var at = Vector2.Lerp(route[(int)way % route.Length], route[((int)way + 1) % route.Length], Mathf.Clamp01((way % 1) * 3));
                _farm.Walker.transform.position = new Vector3(at.x, 0.05f, at.y);
                var before = _company.All.Select(w => w.At).ToArray();
                _company.Step(step);
                for (int k = 0; k < before.Length; k++)
                {
                    var one = _company.All[k];
                    walked[k] += Vector2.Distance(before[k], one.At);
                    float up = one.Root.position.y - ground.HeightAt(one.At);
                    hopped[k] |= up > 0.1f;
                    if (up < -0.001f || up > 0.4f) Assert.Fail($"{one.Card.Id} is {up} above the earth");
                    if (!ground.IsFree(one.At) || !ground.Area.Contains(one.At)) Assert.Fail($"{one.Card.Id} stands in something at {one.At}");
                    if (Vector2.Distance(one.At, joe) < 1.95f) Assert.Fail($"{one.Card.Id} crowds Joe");
                    if (Vector2.Distance(one.At, door) < 1.45f) Assert.Fail($"{one.Card.Id} blocks the door");
                    foreach (var potato in _farm.Potatoes)
                        if (Vector2.Distance(one.At, Flat(potato.transform.position)) < 0.45f) Assert.Fail($"{one.Card.Id} stands on {potato.name}");
                    for (int other = 0; other < k; other++)
                        if (Vector2.Distance(one.At, _company.All[other].At) < _company.Apart - 0.01f) Assert.Fail($"{one.Card.Id} walks into {_company.All[other].Card.Id}");
                }
                if (i % 6000 == 0) yield return null;
            }
            for (int k = 0; k < walked.Length; k++)
            {
                Assert.Greater(walked[k], 100, _company.All[k].Card.Id + " hardly moves");
                Assert.IsTrue(hopped[k], _company.All[k].Card.Id + " never hops");
            }
        }

        [UnityTest]
        public IEnumerator WhoeverIsMetTurnsToThePlayerAndMakesRoom()
        {
            TestProfile.UseSlot(Owning(3));
            yield return Enter();
            yield return new WaitUntil(() => _farm.IsFree);
            _company.enabled = false;
            _farm.Walker.enabled = false;
            _farm.Walker.transform.position = new Vector3(-30, 0, -30);
            _company.Step(0.05f);
            var one = _company.All[0];
            var side = new Vector2(2, 0);
            _farm.Walker.transform.position = new Vector3(one.At.x + side.x, 0, one.At.y);
            float highest = 0;
            for (int i = 0; i < 26; i++)
            {
                _company.Step(0.05f);
                highest = Mathf.Max(highest, one.Root.position.y - _company.Ground.HeightAt(one.At));
            }
            Assert.Greater(highest, 0.08f, "it hops");
            Assert.Less(Vector3.Angle(one.Root.forward, new Vector3(side.x, 0, side.y)), 25, "and looks at the player");

            // He walks right up to it, again and again. In a corner it may stay, for he can walk through it.
            int asides = 0;
            for (int visit = 0; visit < 40; visit++)
            {
                _farm.Walker.transform.position = new Vector3(one.At.x + 0.4f, 0, one.At.y);
                for (int i = 0; i < 100; i++) _company.Step(0.05f);
                if (Vector2.Distance(one.At, Flat(_farm.Walker.transform.position)) > 0.75f) asides++;
            }
            Assert.GreaterOrEqual(asides, 34, "of 40");
        }

        [UnityTest]
        public IEnumerator AStepCostsNoMemory()
        {
            TestProfile.UseSlot(new SaveData { unlockEverything = true });
            yield return Enter();
            _company.enabled = false;
            for (int i = 0; i < 200; i++) _company.Step(0.05f);
            Assert.That(() => { for (int i = 0; i < 400; i++) _company.Step(0.05f); }, Is.Not.AllocatingGCMemory());
        }

        [UnityTest]
        public IEnumerator TheButtonInTheHubLeadsToThem()
        {
            TestProfile.UseSlot(Owning(8));
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Hub.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var field = Object.FindAnyObjectByType<HubController>().FieldButton;
            Assert.IsTrue(field.gameObject.activeInHierarchy && field.interactable);
            field.onClick.Invoke();
            float deadline = Time.realtimeSinceStartup + 20;
            while (SceneManager.GetActiveScene().name != GameFlow.FarmScene)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "the field never opened");
                yield return null;
            }
            yield return Find();
            Assert.AreEqual(8, _company.All.Count);
        }

        static Vector2 Flat(Vector3 at) => new Vector2(at.x, at.z);
    }
}
