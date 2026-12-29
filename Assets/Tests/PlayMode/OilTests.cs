using System.Collections;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Arena;
using PatatesJoe.Core;
using PatatesJoe.Core.Events;
using PatatesJoe.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>Hot oil takes units and cards of one side with it, from left to right, and leaves nothing behind.</summary>
    public sealed class OilTests : ArenaShowTest
    {
        const int Source = 1;

        /// <summary>The place of the card on the table, player's row first.</summary>
        static Transform[] Places(PlayerSide side)
        {
            var row = Object.FindObjectsByType<BoardRowView>().Single(r => r.Slot(0).position.z < 0 == (side == One));
            return Enumerable.Range(0, row.SlotCount).Select(row.Slot).ToArray();
        }

        /// <summary>Fritöz on one side, a full row on the other: units 10 to 13.</summary>
        IEnumerator Row(PlayerSide wiped)
        {
            yield return LoadQuiet();
            Time.timeScale = 4;
            yield return Play(new UnitSummoned(wiped.Opponent(), Source, "fritoz", 0));
            for (int i = 0; i < 4; i++) yield return Play(new UnitSummoned(wiped, 10 + i, "viking", i));
            yield return Play((GameEvent)null);
            Time.timeScale = 1;
        }

        [UnityTest]
        public IEnumerator TakesTheWipedSideFromLeftToRight([Values(One, Two)] PlayerSide wiped)
        {
            yield return Row(wiped);
            var places = Places(wiped);
            var own = Places(wiped.Opponent());
            float start = Time.time;
            bool done = false;
            int seen = 0;
            Controller.StartCoroutine(Wipe());
            while (!done)
            {
                int sunk = Enumerable.Range(0, 4).Count(i => Arena.Figures[10 + i].IsSunk);
                Assert.GreaterOrEqual(sunk, seen, "nobody comes back");
                for (int i = 0; i < 4; i++)
                {
                    Assert.AreEqual(i < sunk, Arena.Figures[10 + i].IsSunk, "left ones first");
                    Assert.AreEqual(i < sunk, places[i].localScale.x < 0.01f, "its card goes along");
                }
                seen = sunk;
                yield return null;
            }
            Assert.AreEqual(4, Enumerable.Range(0, 4).Count(i => Arena.Figures[10 + i].IsSunk));
            Assert.That(Time.time - start, Is.InRange(1f, 2.5f), "a short show");
            Assert.IsFalse(Arena.Figures[Source].IsSunk);
            Assert.IsTrue(own.All(p => p.localScale.x > 0.1f));

            // The deaths that follow have nothing left to show.
            start = Time.time;
            for (int i = 0; i < 4; i++)
            {
                yield return Play(new UnitDied(10 + i, wiped, i, wiped, DamageKind.BoardWipe));
                Assert.IsFalse(Arena.Figures.ContainsKey(10 + i));
                Assert.Greater(places[i].localScale.x, 0.1f, "free for the next card");
            }
            yield return Play((GameEvent)null);
            Assert.Less(Time.time - start, 0.8f, "the match goes on");
            Assert.IsFalse(Arena.Oil.IsClear, "while the oil still dries");
            Assert.AreEqual(1, Object.FindObjectsByType<PotatoFigure>(FindObjectsInactive.Include).Length, "only Fritöz is left");

            Time.timeScale = 5;
            yield return WaitUntil(() => Arena.Oil.IsClear, "the oil to go");
            Assert.IsEmpty(Arena.Oil.GetComponentsInChildren<Renderer>().Where(r => r.enabled).Select(r => r.name));

            IEnumerator Wipe()
            {
                yield return Play(new BoardWiped(Source, wiped));
                done = true;
            }
        }

        [UnityTest]
        public IEnumerator WhoStillLivesComesOutAgain()
        {
            yield return Row(Two);
            Time.timeScale = 4;
            yield return Play(new BoardWiped(Source, Two), null);
            for (int i = 0; i < 4; i++)
            {
                Assert.IsFalse(Arena.Figures[10 + i].IsSunk);
                Assert.Greater(Arena.Figures[10 + i].transform.localScale.x, 0.5f);
            }
            Assert.IsTrue(Places(Two).All(p => p.localScale.x > 0.1f));
        }

        [UnityTest]
        public IEnumerator SkippingHurriesTheFront()
        {
            yield return Row(Two);
            float start = Time.time;
            var show = Controller.StartCoroutine(Play(new BoardWiped(Source, Two)));
            yield return new WaitForSeconds(0.2f);
            Arena.Skip();
            yield return show;
            Assert.Less(Time.time - start, 1);
        }

        [UnityTest]
        public IEnumerator ANewMatchInTheMiddleOfItIsClean()
        {
            yield return Row(One);
            Arena.StartCoroutine(Arena.Play(new BoardWiped(Source, One)));
            yield return new WaitForSeconds(1);
            Assert.IsTrue(Places(One)[0].localScale.x < 0.01f);
            NewMatch();
            yield return null;
            Assert.IsTrue(Arena.Oil.IsClear);
            Assert.IsTrue(Places(One).All(p => p.localScale.x > 0.1f));
            yield return Play(new UnitSummoned(One, 20, "viking", 0), null);
            Assert.IsFalse(Arena.Figures[20].IsSunk);
        }

        [UnityTest]
        public IEnumerator AWizardUnderTheOilTakesItsStormAlong()
        {
            yield return LoadQuiet();
            Time.timeScale = 5;
            yield return Play(new UnitSummoned(One, Source, "fritoz", 0), new UnitSummoned(Two, 10, "buyucu", 1),
                new UnitDied(10, Two, 1, Two, DamageKind.Attack), new UnitRevived(Two, 10, 1, 1), new BoardWiped(Source, Two));
            Assert.IsFalse(Arena.Storm.IsOn);
            yield return Play(new UnitDied(10, Two, 1, Two, DamageKind.BoardWipe), null);
            yield return WaitUntil(() => Arena.Storm.IsClear, "a clear sky");
        }
    }
}
