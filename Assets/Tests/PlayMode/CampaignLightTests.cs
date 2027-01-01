using System.Collections;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Arena;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>The map lies in the pub: flames instead of a sun, dim, and still bright enough everywhere along the way.</summary>
    public sealed class CampaignLightTests
    {
        CampaignController _map;

        static Light[] Lights => Object.FindObjectsByType<Light>(FindObjectsInactive.Include);

        [TearDown]
        public void TearDown() => TestProfile.Use(new SaveData { unlockEverything = true });

        IEnumerator OpenMap()
        {
            TestProfile.Use(new SaveData { unlockEverything = true, chaptersWon = 9 });
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Campaign.unity", new LoadSceneParameters(LoadSceneMode.Single));
            _map = Object.FindAnyObjectByType<CampaignController>();
            yield return null;
        }

        [UnityTest]
        public IEnumerator NoSunShinesOnTheMap()
        {
            yield return OpenMap();
            Assert.IsEmpty(Lights.Where(l => l.type == LightType.Directional).Select(l => l.name));
            Assert.Less(RenderSettings.ambientLight.maxColorComponent, 0.4f);
            Assert.IsFalse(RenderSettings.fog, "Unity Toon Shader paints whole objects in the fog colour.");
            var shadowed = Lights.Where(l => l.shadows != LightShadows.None).ToArray();
            Assert.AreEqual(1, shadowed.Length, "one lamp has the whole shadow map");
            Assert.IsNotNull(shadowed[0].GetComponent<ArenaKeyLight>());
            Assert.AreEqual(1, Shader.GetGlobalVector(ArenaKeyLight.Position).w);

            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MainMenu.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            Assert.AreEqual(0, Shader.GetGlobalVector(ArenaKeyLight.Position).w, "the next scene has its own light");
        }

        [UnityTest]
        public IEnumerator FlamesBurnOnlyAroundThePictureAndTheLampComesAlong()
        {
            yield return OpenMap();
            var lamp = Lights.Single(l => l.shadows != LightShadows.None).transform;
            float ahead = lamp.position.z - _map.View.Focus;
            for (float focus = _map.View.Min; focus <= _map.View.Max; focus += 10)
            {
                _map.View.Jump(focus);
                yield return null;
                Assert.AreEqual(ahead, lamp.position.z - _map.View.Focus, 0.01f);
                var burning = Lights.Where(l => l.type == LightType.Point && l.enabled).ToArray();
                Assert.That(burning.Length, Is.InRange(4, 12), $"at {focus}");
                Assert.LessOrEqual(burning.Count(l => l.name.StartsWith("Candle")), 8, "the haze has room for eight halos");
                // What could be seen burns.
                foreach (var dark in Lights.Where(l => l.type == LightType.Point && !l.enabled))
                    Assert.Greater(Mathf.Abs(dark.transform.position.z - focus), 40, dark.name);
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheWholeWayIsDimButReadable()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("Nothing is drawn here.");
            yield return OpenMap();
            var camera = _map.View.View;
            for (int step = 0; step <= 12; step++)
            {
                _map.View.Jump(Mathf.Lerp(_map.View.Min, _map.View.Max, step / 12f));
                for (int i = 0; i < 2; i++) yield return null;
                var picture = Picture(camera);
                string where = $"at {_map.View.Focus:0}";
                Assert.That(picture.Average(Brightness), Is.InRange(0.12f, 0.45f), where);
                Assert.Less(picture.Count(c => c.r > 250 && c.g > 250 && c.b > 240) / (float)picture.Length, 0.004f, "burnt out " + where);

                // The ground around every stop in the picture, and the way between them, never sinks into the dark.
                foreach (var stop in _map.Stops)
                {
                    var at = ((RectTransform)stop.transform).anchorMin;
                    if (at.x < 0.05f || at.x > 0.95f || at.y < 0.05f || at.y > 0.95f) continue;
                    Assert.Greater(Around(picture, at), 0.13f, $"stop {stop.Index + 1} {where}");
                }
            }
        }

        const int Width = 480, Height = 270;

        static float Brightness(Color32 c) => (c.r * 0.3f + c.g * 0.59f + c.b * 0.11f) / 255;

        static float Around(Color32[] picture, Vector2 at)
        {
            float sum = 0;
            int count = 0;
            for (int y = -16; y <= 16; y++)
                for (int x = -16; x <= 16; x++)
                {
                    int px = (int)(at.x * Width) + x, py = (int)(at.y * Height) + y;
                    if (px < 0 || py < 0 || px >= Width || py >= Height) continue;
                    sum += Brightness(picture[py * Width + px]);
                    count++;
                }
            return sum / count;
        }

        static Color32[] Picture(Camera camera)
        {
            var target = RenderTexture.GetTemporary(Width, Height, 24);
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = null;
            RenderTexture.active = target;
            var texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(target);
            var pixels = texture.GetPixels32();
            Object.DestroyImmediate(texture);
            return pixels;
        }
    }
}
