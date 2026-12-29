using System.Collections;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Core;
using PatatesJoe.Core.Events;
using PatatesJoe.Pub;
using PatatesJoe.UI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>The pub lives its own life and never gets in the way of the match.</summary>
    public sealed class PubTests
    {
        /// <summary>The game table's top and its edge on the guests' side, as in build_world.py.</summary>
        const float TableTop = -0.35f, TableBack = 15.6f;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            GameFlow.Reset();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Match.unity", new LoadSceneParameters(LoadSceneMode.Single));
        }

        [TearDown]
        public void RestoreTime() => Time.timeScale = 1;

        [UnityTest]
        public IEnumerator NothingInThePubCanCatchThePointer()
        {
            yield return null;
            var parts = new[] { "Pub", "PubAmbience" }.Select(GameObject.Find).ToArray();
            foreach (var root in parts)
            {
                Assert.IsNotNull(root);
                Assert.IsEmpty(root.GetComponentsInChildren<Collider>(true));
                Assert.IsEmpty(root.GetComponentsInChildren<Canvas>(true));
                Assert.IsTrue(root.GetComponentsInChildren<Transform>(true).All(t => t.gameObject.layer == LayerMask.NameToLayer("Ignore Raycast")));
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ThePintComesAndGoesWhileTheMatchIsPlayed()
        {
            var controller = Object.FindAnyObjectByType<MatchController>();
            var pub = Object.FindAnyObjectByType<PubAmbienceController>();
            var server = pub.GetComponentInChildren<PubNpc>().transform;
            int served = 0, taken = 0, turnsDuringVisits = 0, seed = 1;
            Transform place = null;
            pub.PintServed += spot => { served++; place = spot; };
            pub.PintTaken += _ => taken++;
            // Of either side. A visit can still fall between two turns, so wait for the next one, in another match if need be.
            controller.StepPlayed += e => { if (e is TurnStarted && pub.Visiting) turnsDuringVisits++; };

            Time.timeScale = 20;
            float deadline = Time.realtimeSinceStartup + 60;
            while (taken == 0 || turnsDuringVisits == 0)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, $"served {served}, taken {taken}, turns during visits {turnsDuringVisits}");
                if (controller.Hud.ResultShown) controller.StartMatch(seed++);
                Assert.Greater(server.position.z, TableBack, "she never walks through the table");
                if (controller.CanAct) controller.Submit(m => m.EndTurn(PlayerSide.One));
                if (served == 1 && place != null)
                {
                    Assert.AreEqual(1, pub.PintsOnTable);
                    Assert.AreEqual(1, place.childCount, "the pint stands on its place");
                    Assert.AreEqual(TableTop, place.position.y, 0.02f, "and the place is on the table");
                    Assert.Less(place.position.z, TableBack);
                    place = null;
                }
                yield return null;
            }
            Assert.Greater(served, 0);
            Assert.Greater(turnsDuringVisits, 0, "turns go on during a visit");
        }

        [UnityTest]
        public IEnumerator SwitchingTheServiceOffPutsTheServerBack()
        {
            var pub = Object.FindAnyObjectByType<PubAmbienceController>();
            var server = pub.GetComponentInChildren<PubNpc>();
            var home = server.transform.position;
            Time.timeScale = 20;
            float deadline = Time.realtimeSinceStartup + 20;
            while ((server.transform.position - home).magnitude < 3)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "the server never left");
                yield return null;
            }
            pub.enabled = false;
            yield return null;
            Assert.AreEqual(home, server.transform.position);
            Assert.AreEqual(0, server.Hand.childCount);
            Assert.IsFalse(pub.Visiting);
        }
    }
}
