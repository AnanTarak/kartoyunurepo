using System.Collections;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Arena;
using PatatesJoe.Pub;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>The pub is lit by flames, and scenes under the open sky know nothing about it. The map: CampaignLightTests.</summary>
    public sealed class AtmosphereTests : ArenaShowTest
    {
        static Light[] Lights => Object.FindObjectsByType<Light>(FindObjectsInactive.Include);

        [UnityTest]
        public IEnumerator NoSunShinesIntoThePub()
        {
            yield return LoadQuiet();
            Assert.IsEmpty(Lights.Where(l => l.type == LightType.Directional).Select(l => l.name));
            Assert.Less(RenderSettings.ambientLight.maxColorComponent, 0.4f);
            Assert.IsFalse(RenderSettings.fog, "Unity Toon Shader paints the table in the fog colour.");
            Assert.IsNotNull(Object.FindAnyObjectByType<PubHaze>());
            Assert.GreaterOrEqual(Object.FindObjectsByType<FireFlicker>().Length, 8, "candles, torches and fire");
        }

        [UnityTest]
        public IEnumerator OneLampHasAllTheShadowsAndLightsTheStylizedShaders()
        {
            yield return LoadQuiet();
            var shadowed = Lights.Where(l => l.shadows != LightShadows.None).ToArray();
            Assert.AreEqual(1, shadowed.Length);
            Assert.IsNotNull(shadowed[0].GetComponent<ArenaKeyLight>());
            Vector4 told = Shader.GetGlobalVector(ArenaKeyLight.Position);
            Assert.Less(Vector3.Distance(told, shadowed[0].transform.position), 0.01f);
            Assert.AreEqual(1, told.w);
        }

        [UnityTest]
        public IEnumerator OtherScenesKeepTheirSun([Values("Assets/Scenes/MainMenu.unity", "Assets/Scenes/Farm.unity")] string scene)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scene) == null) Assert.Ignore("No such scene.");
            yield return LoadQuiet();
            yield return Open(scene);
            yield return null;
            Assert.AreEqual(0, Shader.GetGlobalVector(ArenaKeyLight.Position).w);
            Assert.IsNotEmpty(Lights.Where(l => l.type == LightType.Directional).Select(l => l.name));
            Assert.IsNull(Object.FindAnyObjectByType<PubHaze>());
        }

        [Test]
        public void ShadersOfTheAtmosphereCompile()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets/Art/Atmosphere", "Assets/Art/Stylized" }))
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsFalse(ShaderUtil.ShaderHasError(shader), shader.name);
            }
        }
    }
}
