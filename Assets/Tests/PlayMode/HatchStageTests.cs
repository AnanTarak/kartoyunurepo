using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Arena;
using PatatesJoe.Core;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>Breaks pots in the real pot scene. The stage is driven here; its UI has tests of its own.</summary>
    public sealed class HatchStageTests
    {
        const float LongestReveal = 60;

        HatchStage _stage;
        HatchClock _clock;
        readonly List<(PotMoment moment, Rarity rarity)> _moments = new List<(PotMoment, Rarity)>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1;
            SceneManager.sceneLoaded += TakeOver;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Hatch.unity", new LoadSceneParameters(LoadSceneMode.Single));
            SceneManager.sceneLoaded -= TakeOver;
            _stage = Object.FindAnyObjectByType<HatchStage>();
            _clock = _stage.GetComponent<HatchClock>();
            _moments.Clear();
            _stage.Moment += (moment, rarity) => _moments.Add((moment, rarity));
        }

        [TearDown]
        public void TearDown() => Time.timeScale = 1;

        /// <summary>Switches the pages off before their first Start: here the tests alone call for pots.</summary>
        static void TakeOver(Scene scene, LoadSceneMode mode)
        {
            foreach (var page in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (page.GetType().Namespace == typeof(CardView).Namespace) page.enabled = false;
        }

        static PotatoCardData[] AllUnits() => AssetDatabase.FindAssets("t:PotatoCardData")
            .Select(guid => AssetDatabase.LoadAssetAtPath<PotatoCardData>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();

        static PotatoCardData Any(Rarity rarity) => AllUnits().First(c => c.Rarity == rarity);

        IEnumerator Landed()
        {
            _stage.NewPot();
            float deadline = Time.realtimeSinceStartup + 20;
            while (!_stage.CanTap)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "the pot never landed");
                yield return null;
            }
        }

        /// <summary>Returns when the pot is ready to break.</summary>
        IEnumerator Tapped()
        {
            yield return Landed();
            while (!_stage.Tap()) yield return null;
        }

        IEnumerator Revealed(PotatoCardData card)
        {
            bool done = false;
            _stage.StartCoroutine(Run());
            float deadline = Time.realtimeSinceStartup + LongestReveal;
            while (!done)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, card.Id + ": the reveal never ended");
                yield return null;
            }

            IEnumerator Run()
            {
                yield return _stage.Reveal(card);
                done = true;
            }
        }

        IEnumerator Wait(float seconds)
        {
            for (float t = 0; t < seconds; t += _clock.Delta) yield return null;
        }

        [UnityTest]
        public IEnumerator ThreeOrFourTapsBreakAPot()
        {
            Time.timeScale = 6;
            for (int i = 0; i < 12; i++)
            {
                yield return Landed();
                Assert.AreEqual(0, _stage.Damage);
                int taps = 0;
                float before = 0;
                bool last;
                do
                {
                    last = _stage.Tap();
                    taps++;
                    Assert.Greater(_stage.Damage, before);
                    Assert.AreEqual(!last, _stage.CanTap);
                    before = _stage.Damage;
                } while (!last);
                Assert.AreEqual(1, _stage.Damage);
                Assert.That(taps, Is.InRange(3, 4));
                Assert.IsFalse(_stage.Tap(), "a pot that is about to break takes no more taps");
            }
        }

        [UnityTest]
        public IEnumerator TapsWhileItFallsDoNothing()
        {
            Assert.IsFalse(_stage.Tap(), "there is no pot yet");
            _stage.NewPot();
            int taps = 0;
            while (!_stage.CanTap)
            {
                Assert.IsFalse(_stage.Tap());
                Assert.AreEqual(0, _stage.Damage);
                taps++;
                yield return null;
            }
            Assert.Greater(taps, 0);
            CollectionAssert.AreEqual(new[] { PotMoment.Landed }, _moments.Select(m => m.moment));
        }

        [UnityTest]
        public IEnumerator EveryBlowShowsTheNextCrack()
        {
            yield return Landed();
            var cracks = _stage.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("crack_")).OrderBy(r => r.name).ToList();
            Assert.AreEqual(3, cracks.Count);
            int before = -1;
            while (true)
            {
                bool last = _stage.Tap();
                yield return null;
                yield return null;
                int shown = cracks.IndexOf(cracks.Single(c => c.gameObject.activeInHierarchy && c.enabled));
                Assert.That(shown - before, Is.InRange(last ? 0 : 1, 1), "one stage further with every blow");
                before = shown;
                if (last) break;
            }
            Assert.AreEqual(2, before);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator RarerTakesLonger()
        {
            float before = 0;
            foreach (Rarity rarity in new[] { Rarity.Common, Rarity.Rare, Rarity.VeryRare, Rarity.Legendary })
            {
                yield return Tapped();
                float seconds = 0;
                bool done = false;
                _stage.StartCoroutine(Run());
                while (!done)
                {
                    yield return null;
                    seconds += _clock.Delta;
                    Assert.Less(seconds, 10, rarity + " takes too long");
                }
                Assert.Greater(seconds, before + 0.3f, rarity.ToString());
                Assert.AreEqual(_stage.Style.Of(rarity).Length, seconds, 0.6f, rarity.ToString());
                Assert.AreEqual(1, Time.timeScale, 1e-4f, rarity + " left the time scale changed");
                before = seconds;

                IEnumerator Run()
                {
                    yield return _stage.Reveal(Any(rarity));
                    done = true;
                }
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator MomentsComeInOrder()
        {
            Time.timeScale = 4;
            foreach (Rarity rarity in new[] { Rarity.Common, Rarity.Rare, Rarity.VeryRare, Rarity.Legendary })
            {
                yield return Landed();
                int taps = 1;
                while (!_stage.Tap()) taps++;
                yield return Revealed(Any(rarity));

                var expected = new List<(PotMoment, Rarity)> { (PotMoment.Landed, Rarity.Common) };
                expected.AddRange(Enumerable.Repeat((PotMoment.Tapped, Rarity.Common), taps));
                if (rarity > Rarity.Common) expected.Add((PotMoment.Charging, rarity));
                expected.Add((PotMoment.Shattered, rarity));
                expected.Add((PotMoment.Revealed, rarity));
                CollectionAssert.AreEqual(expected, _moments);
                _moments.Clear();
            }
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator EveryPotatoCanComeOut()
        {
            Time.timeScale = 15;
            var units = AllUnits();
            Assert.AreEqual(24, units.Length);
            foreach (var card in units)
            {
                yield return Tapped();
                yield return Revealed(card);
                Assert.IsNotNull(_stage.Hero, card.Id);
                Assert.AreEqual(card.DisplayName, _stage.Hero.name);
                Assert.IsTrue(_stage.Hero.GetComponentsInChildren<Renderer>().Any(r => r.isVisible || r.enabled), card.Id);
                Assert.AreEqual(15, Time.timeScale, 1e-3f, card.Id);
            }
            yield return Landed();
            yield return null;
            Assert.AreEqual(0, Object.FindObjectsByType<HatchHero>(FindObjectsSortMode.None).Length, "the last potato has left");
        }

        [UnityTest]
        public IEnumerator LeavingInTheMiddleGivesTheTimeScaleBack()
        {
            yield return Tapped();
            _stage.StartCoroutine(_stage.Reveal(Any(Rarity.Legendary)));
            yield return Slowed();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MainMenu.unity", new LoadSceneParameters(LoadSceneMode.Single));
            Assert.AreEqual(1, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator SwitchingTheStageOffGivesTheTimeScaleBack()
        {
            yield return Tapped();
            _stage.StartCoroutine(_stage.Reveal(Any(Rarity.Legendary)));
            yield return Slowed();
            _stage.gameObject.SetActive(false);
            Assert.AreEqual(1, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator AnAbandonedRevealGivesTheTimeScaleBack()
        {
            yield return Tapped();
            var reveal = _stage.StartCoroutine(_stage.Reveal(Any(Rarity.Legendary)));
            yield return Slowed();
            _stage.StopCoroutine(reveal);
            yield return Wait(1.5f);
            Assert.AreEqual(1, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator ARevealEndsWhileTheGameIsPaused()
        {
            yield return Tapped();
            Time.timeScale = 0;
            yield return Revealed(Any(Rarity.VeryRare));
            Assert.AreEqual(0, Time.timeScale, "the pause belongs to somebody else");
        }

        [UnityTest]
        public IEnumerator ANewPotEndsTheRevealBeforeIt()
        {
            yield return Tapped();
            _stage.StartCoroutine(_stage.Reveal(Any(Rarity.Legendary)));
            yield return Slowed();
            _moments.Clear();
            yield return Landed();
            Assert.AreEqual(1, Time.timeScale);
            yield return Wait(5);
            CollectionAssert.AreEqual(new[] { (PotMoment.Landed, Rarity.Common) }, _moments);
            Assert.IsTrue(_stage.CanTap);
            Assert.IsNull(_stage.Hero);
        }

        IEnumerator Slowed()
        {
            float deadline = Time.realtimeSinceStartup + 20;
            while (Time.timeScale > 0.5f)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "no hit-stop");
                yield return null;
            }
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator EveryPotatoLeavesRoomForItsPage([Values(1600, 1200, 2100)] int width)
        {
            Time.timeScale = 15;
            var camera = Camera.main;
            var target = new RenderTexture(width, 900, 24);
            camera.targetTexture = target;
            foreach (var card in AllUnits())
            {
                yield return Tapped();
                yield return Revealed(card);
                yield return Wait(2); // Until the camera has settled.
                var middle = camera.WorldToViewportPoint(_stage.Hero.transform.position + Vector3.up * 0.9f);
                Assert.That(middle.x, Is.InRange(0.29f, 0.36f), card.Id);
                Assert.That(middle.y, Is.InRange(0.25f, 0.65f), card.Id);
                foreach (var part in _stage.Hero.GetComponentsInChildren<Renderer>())
                {
                    if (part is ParticleSystemRenderer) continue;
                    var box = part.bounds;
                    string what = card.Id + ", " + part.name;
                    Assert.Less(camera.WorldToViewportPoint(new Vector3(box.max.x, box.center.y, box.center.z)).x, 0.55f, what + " reaches under the page");
                    Assert.Greater(camera.WorldToViewportPoint(new Vector3(box.min.x, box.center.y, box.center.z)).x, 0, what + " is cut off");
                    Assert.Less(camera.WorldToViewportPoint(new Vector3(box.center.x, box.max.y, box.center.z)).y, 1, what + " is cut off");
                }
            }
            camera.targetTexture = null;
            Object.Destroy(target);
        }

        [UnityTest]
        public IEnumerator ThePotIsWhereItSaysItIs()
        {
            var camera = Camera.main;
            Vector2 middle = camera.WorldToScreenPoint(new Vector3(0, 1.5f, 0));
            Assert.IsFalse(_stage.IsPotAt(middle), "no pot yet");
            yield return Landed();
            yield return Wait(0.6f);
            Assert.IsTrue(_stage.IsPotAt(middle));
            Assert.AreEqual(0.5f, middle.x / camera.pixelWidth, 0.02f, "in the middle of the picture");
            Assert.IsFalse(_stage.IsPotAt(new Vector2(0.1f, 0.5f) * new Vector2(camera.pixelWidth, camera.pixelHeight)));
            Assert.IsFalse(_stage.IsPotAt(new Vector2(0.5f, 0.98f) * new Vector2(camera.pixelWidth, camera.pixelHeight)));
            while (!_stage.Tap()) yield return null;
            yield return Revealed(Any(Rarity.Common));
            Assert.IsFalse(_stage.IsPotAt(middle), "it is broken");
        }

        [Test]
        public void RarityColoursAreThoseOfTheCards()
        {
            foreach (Rarity rarity in System.Enum.GetValues(typeof(Rarity)))
                Assert.AreEqual(CardView.RarityColor(rarity), _stage.Style.Of(rarity).color, rarity.ToString());
        }
    }
}
