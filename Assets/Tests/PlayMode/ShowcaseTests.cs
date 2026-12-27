using System.Collections;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Arena;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>The fight behind the main menu, on its own: two against two in an empty scene.</summary>
    public sealed class ShowcaseTests
    {
        static readonly string[] Cards = { "buyucu", "keskin_nisanci", "viking", "sovalye" };

        GameObject _root;
        BattleShowcase _showcase;

        [SetUp]
        public void Build()
        {
            _root = new GameObject("Showcase");
            _root.SetActive(false); // It starts as soon as it is active.
            var effects = new GameObject("Effects").AddComponent<ArenaEffects>();
            effects.transform.SetParent(_root.transform);
            Set(effects, "unitVfx", AssetDatabase.LoadAssetAtPath<UnitVfxLibrary>("Assets/Cards/UnitVfx/_Kutuphane.asset"));

            _showcase = new GameObject("Battle").AddComponent<BattleShowcase>();
            _showcase.transform.SetParent(_root.transform);
            Set(_showcase, "effects", effects);
            var serialized = new SerializedObject(_showcase);
            var fighters = serialized.FindProperty("fighters");
            fighters.arraySize = Cards.Length;
            for (int i = 0; i < Cards.Length; i++)
            {
                var stand = new GameObject("Stand " + i).transform;
                stand.SetParent(_root.transform);
                stand.position = new Vector3(i % 2 == 0 ? -2 : 2, 0, i);
                var fighter = fighters.GetArrayElementAtIndex(i);
                fighter.FindPropertyRelative("card").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<PotatoCardData>($"Assets/Cards/Units/{Cards[i]}.asset");
                fighter.FindPropertyRelative("stand").objectReferenceValue = stand;
                fighter.FindPropertyRelative("team").intValue = i % 2;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            _root.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1;
            Object.Destroy(_root);
        }

        static void Set(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        PotatoFigure[] Figures => _showcase.GetComponentsInChildren<PotatoFigure>();

        /// <summary>Runs with only the vfx library: every other prefab is missing, and nothing may break.</summary>
        [UnityTest]
        public IEnumerator FightersFallAndComeBackForever()
        {
            const float speed = 10;
            Time.timeScale = speed;
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(Cards.Length, Figures.Length);

            bool moved = false;
            int falls = 0, returns = 0, before = Cards.Length;
            for (float end = Time.time + 240; Time.time < end && returns < 2;)
            {
                moved |= Figures.Any(f => Vector3.Distance(f.transform.position, f.Home) > 0.1f);
                int now = Figures.Length;
                if (now < before) falls++;
                if (now > before) returns++;
                before = now;
                Assert.AreEqual(speed, Time.timeScale, "no hit-stop in the menu");
                yield return null;
            }
            Assert.IsTrue(moved, "nobody attacked");
            Assert.GreaterOrEqual(falls, 2);
            Assert.AreEqual(2, returns, "the fallen come back");
        }

        [UnityTest]
        public IEnumerator DisablingClearsTheFieldAndEnablingStartsOver()
        {
            Time.timeScale = 10;
            yield return new WaitForSeconds(6);
            _showcase.enabled = false;
            yield return null;
            Assert.IsEmpty(Figures);
            Assert.AreEqual(0, _root.GetComponentInChildren<ArenaEffects>().transform.childCount);
            yield return new WaitForSeconds(6);
            Assert.IsEmpty(Figures, "nothing goes on while it is off");

            _showcase.enabled = true;
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(Cards.Length, Figures.Length);
        }
    }
}
