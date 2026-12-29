using System.Collections;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Arena;
using PatatesJoe.Core;
using PatatesJoe.Core.Events;
using UnityEngine;
using UnityEngine.TestTools;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>A revived wizard brings a storm, which goes with it: never twice, never left behind.</summary>
    public sealed class StormTests : ArenaShowTest
    {
        ArenaStorm Storm => Arena.Storm;
        static int Rings => Object.FindObjectsByType<CrystalRing>(FindObjectsInactive.Include).Length;

        IEnumerator Wizard(int unit, PlayerSide side, int slot)
        {
            yield return Play(new UnitSummoned(side, unit, "buyucu", slot), new UnitDied(unit, side, slot, side, DamageKind.Attack), new UnitRevived(side, unit, slot, 1));
        }

        [UnityTest]
        public IEnumerator BeginsWithTheRevivalAndEndsWithTheDeath()
        {
            yield return LoadQuiet();
            Time.timeScale = 5;
            Assert.IsTrue(Storm.IsClear);
            yield return Play(new UnitSummoned(One, 1, "buyucu", 1), null);
            Assert.IsFalse(Storm.IsOn, "a wizard alone brings none");
            yield return Play(new UnitDied(1, One, 1, One, DamageKind.Attack), new UnitRevived(One, 1, 1, 1), null);
            Assert.IsTrue(Storm.Holds(1));
            Assert.AreEqual(1, Rings);
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(1, Storm.Clouds, 0.01f);
            Assert.IsNotEmpty(Storm.GetComponentsInChildren<ParticleSystem>().Where(p => p.name == "Rain" && p.isEmitting), "it rains");

            yield return Play(new UnitDied(1, One, 1, One, DamageKind.Attack), null);
            Assert.IsFalse(Storm.IsOn);
            yield return WaitUntil(() => Storm.IsClear && Rings == 0, "a clear sky");
            Assert.IsEmpty(Storm.GetComponentsInChildren<Light>().Where(l => l.intensity > 0).Select(l => l.name));
        }

        [UnityTest]
        public IEnumerator OtherRevivalsBringNone()
        {
            yield return LoadQuiet();
            Time.timeScale = 5;
            yield return Play(new UnitSummoned(One, 1, "viking", 1), new UnitDied(1, One, 1, One, DamageKind.Attack), new UnitRevived(One, 1, 1, 1), null);
            Assert.IsFalse(Storm.IsOn);
            Assert.IsTrue(Storm.IsClear);
        }

        [UnityTest]
        public IEnumerator TwoWizardsShareOneSkyAndARevivalInARowDoublesNothing()
        {
            yield return LoadQuiet();
            Time.timeScale = 5;
            yield return Wizard(1, One, 0);
            yield return Wizard(2, Two, 3);
            Assert.AreEqual(2, Storm.Sources);
            yield return Play(new UnitDied(1, One, 0, One, DamageKind.Attack), new UnitRevived(One, 1, 0, 2), null);
            Assert.AreEqual(2, Storm.Sources);
            yield return WaitUntil(() => Rings == 2, "the old crystals to go");
            Assert.AreEqual(1, Object.FindObjectsByType<ArenaStorm>(FindObjectsInactive.Include).Length);

            yield return Play(new UnitDied(2, Two, 3, Two, DamageKind.Attack), null);
            yield return new WaitForSeconds(3);
            Assert.IsTrue(Storm.IsOn, "the other one is still there");
            Assert.AreEqual(1, Storm.Clouds, 0.01f);
            Assert.AreEqual(1, Rings);
        }

        [UnityTest]
        public IEnumerator FollowsAWizardThatChangesSides()
        {
            yield return LoadQuiet();
            Time.timeScale = 5;
            yield return Wizard(1, Two, 1);
            yield return Play(new UnitSummoned(One, 2, "viking", 0), new UnitMindControlled(1, 2, One, 2), null);
            Assert.IsTrue(Storm.Holds(1));
            yield return WaitUntil(() => Rings == 1, "the old crystals to go");
            var ring = Object.FindAnyObjectByType<CrystalRing>();
            Assert.Less(Vector3.Distance(ring.transform.position, Arena.Slot(One, 2).transform.position), 0.5f);
        }

        [UnityTest]
        public IEnumerator NothingIsLeftAfterResetOrTheEndOfTheMatch()
        {
            yield return LoadQuiet();
            Time.timeScale = 5;
            yield return Wizard(1, One, 1);
            NewMatch();
            yield return null;
            Assert.IsTrue(Storm.IsClear);
            Assert.AreEqual(0, Rings);
            Assert.IsEmpty(Object.FindObjectsByType<LightningBolt>().Where(b => b.IsOn));

            yield return Wizard(1, One, 1);
            yield return Play(new MatchEnded(One), null);
            yield return WaitUntil(() => Storm.IsClear && Rings == 0, "a clear sky");
        }

        [UnityTest]
        public IEnumerator LivesTogetherWithTheMoon()
        {
            yield return LoadQuiet();
            Time.timeScale = 5;
            yield return Wizard(1, One, 1);
            yield return Play(new UnitSummoned(One, 2, "kurt_adam", 2), new WorldStateChanged(WorldStateKind.FullMoon, true, 2, One, WorldStateEnd.None, WorldStateKind.FullMoon), null);
            Assert.IsTrue(Arena.Night.IsNight);
            Assert.IsTrue(Storm.IsOn);
            yield return Play(new UnitDied(1, One, 1, One, DamageKind.Attack), null);
            yield return WaitUntil(() => Storm.IsClear, "a clear sky");
            Assert.IsTrue(Arena.Night.IsNight, "the moon stays");
        }
    }
}
