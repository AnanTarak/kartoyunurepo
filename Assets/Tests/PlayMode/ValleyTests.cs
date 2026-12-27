using System.Collections;
using NUnit.Framework;
using PatatesJoe.Arena;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>The valley behind the main menu: scenery to look at and a battle that starts by itself.</summary>
    public sealed class ValleyTests
    {
        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MainMenu.unity", new LoadSceneParameters(LoadSceneMode.Single));
        }

        [TearDown]
        public void RestoreTime() => Time.timeScale = 1;

        [UnityTest]
        public IEnumerator TheValleyHasNoCollidersAndEveryMaterial()
        {
            yield return null;
            var valley = GameObject.Find("Valley");
            Assert.IsNotNull(valley);
            Assert.IsEmpty(valley.GetComponentsInChildren<Collider>(true));
            foreach (var renderer in valley.GetComponentsInChildren<Renderer>(true))
                foreach (var material in renderer.sharedMaterials)
                    Assert.IsNotNull(material, renderer.name);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator TheBattleFillsWithPotatoesOnTheGround()
        {
            var showcase = Object.FindAnyObjectByType<BattleShowcase>();
            Assert.IsNotNull(showcase);
            Time.timeScale = 4;
            yield return new WaitForSeconds(2);
            var figures = showcase.GetComponentsInChildren<PotatoFigure>();
            Assert.GreaterOrEqual(figures.Length, 6);
            foreach (var figure in figures) Assert.That(figure.Home.y, Is.InRange(-1f, 5f), figure.name);
        }
    }
}
