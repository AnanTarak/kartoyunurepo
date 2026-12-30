using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PatatesJoe.Arena;
using PatatesJoe.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PatatesJoe.PlayMode.Tests
{
    /// <summary>The painterly shader of potatoes and arena, and the arena's night, which must stay in the arena.</summary>
    public sealed class StylizedTests
    {
        const string Stylized = "Mashed/Stylized";
        const string Materials = "Assets/Art/Potatoes/Materials/";

        [SetUp, TearDown]
        public void Day()
        {
            Shader.SetGlobalFloat(ArenaNight.Amount, 0);
            Time.timeScale = 1;
        }

        [Test]
        public void TheShadersCompile()
        {
            foreach (string name in new[] { Stylized, "PatatesJoe/WindGrass", "Mashed/CampaignFog" })
            {
                var shader = Shader.Find(name);
                Assert.IsNotNull(shader, name);
                Assert.IsTrue(shader.isSupported, name);
                Assert.IsFalse(ShaderUtil.ShaderHasError(shader), name);
            }
        }

        [Test]
        public void AMaterialKeepsItsValuesOnTheWayToToonAndBack()
        {
            var original = AssetDatabase.LoadAssetAtPath<Material>(Materials + "skin_joe.mat");
            Assert.AreEqual(Stylized, original.shader.name);
            var copy = new Material(original);
            copy.shader = Shader.Find("Toon/Toon");
            AssertSame(original, copy);
            Assert.AreEqual(original.mainTexture, copy.GetTexture("_MainTex"));
            copy.shader = Shader.Find(Stylized);
            AssertSame(original, copy);
            Assert.AreEqual(original.GetFloat("_Turning"), copy.GetFloat("_Turning"));
            Assert.AreEqual(original.GetTexture("_BrushMap"), copy.GetTexture("_BrushMap"));
            Object.DestroyImmediate(copy);

            static void AssertSame(Material expected, Material actual)
            {
                foreach (string color in new[] { "_BaseColor", "_1st_ShadeColor", "_2nd_ShadeColor", "_Emissive_Color" })
                    Assert.AreEqual(expected.GetColor(color), actual.GetColor(color), color);
                Assert.AreEqual(expected.GetFloat("_BaseColor_Step"), actual.GetFloat("_BaseColor_Step"));
                Assert.IsFalse(actual.GetShaderPassEnabled("SRPDefaultUnlit"), "The ink line is in the mesh.");
            }
        }

        [Test]
        public void EveryPotatoFollowsTheNight()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:PotatoCardData", new[] { "Assets/Cards/Units" }))
            {
                var skin = AssetDatabase.LoadAssetAtPath<PotatoCardData>(AssetDatabase.GUIDToAssetPath(guid)).Skin;
                foreach (var material in skin.accessories.Select(a => a.prefab).Append(skin.baseRig)
                    .SelectMany(p => p.GetComponentsInChildren<Renderer>(true)).SelectMany(r => r.sharedMaterials).Append(skin.bodyMaterial).Where(Opaque))
                    Assert.AreEqual(Stylized, material.shader.name, material.name);
            }

            static bool Opaque(Material material) => material != null && material.renderQueue < 2900;
        }

        [Test]
        public void WhatFliesInTheArenaFollowsTheNight()
        {
            var models = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Art/World/Models" }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.Contains("/shot_") || AssetDatabase.LoadAssetAtPath<SpellCardData>($"Assets/Cards/Spells/{System.IO.Path.GetFileNameWithoutExtension(p)}.asset") != null).ToArray();
            Assert.Greater(models.Length, 12);
            foreach (string path in models)
                foreach (var material in AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials))
                    Assert.AreNotEqual("Toon/Toon", material.shader.name, $"{path}: {material.name}");
        }

        [Test]
        public void PubTableAndCardsKeepTheirOwnShader()
        {
            var folders = new[] { "Assets/Prefabs/Pub", "Assets/Prefabs/Cards", "Assets/Prefabs/UI", "Assets/Prefabs/Valley", "Assets/Prefabs/Pot" };
            var paths = AssetDatabase.FindAssets("t:Prefab", folders).Select(AssetDatabase.GUIDToAssetPath)
                .Concat(new[] { "tavern_table", "table_props", "card", "card_rest", "deck_tray", "graveyard" }.Select(m => $"Assets/Art/World/Models/{m}.fbx"));
            var materials = AssetDatabase.GetDependencies(paths.ToArray(), true).Where(p => p.EndsWith(".mat")).Select(AssetDatabase.LoadAssetAtPath<Material>).ToArray();
            Assert.Greater(materials.Length, 80);
            foreach (var material in materials) Assert.AreNotEqual(Stylized, material.shader.name, material.name);
        }

        [Test]
        public void TheCampaignMapKeepsToItsLayout()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Campaign/CampaignMap.prefab");
            var map = prefab.GetComponent<CampaignMap>();
            Assert.AreEqual(20, map.Stops.Count);
            Assert.AreEqual(19, map.Paths.Count);
            for (int i = 0; i < 20; i++)
            {
                var stop = map.Stops[i].position;
                Assert.That(stop.z, Is.EqualTo(6 + 9 * i).Within(1.5f));
                Assert.That(stop.x, Is.EqualTo(7 * Mathf.Sin(i * 0.9f)).Within(1.5f));
                Assert.That(stop.y, Is.InRange(0, 6));
            }
            for (int i = 0; i < 19; i++)
            {
                var points = map.Paths[i].Cast<Transform>().Select(t => t.position).ToArray();
                Assert.That(points.Length, Is.InRange(8, 14));
                Assert.Less(Vector3.Distance(map.Stops[i].position, points[0]), 2.5f, $"way {i + 1}");
                Assert.Less(Vector3.Distance(map.Stops[i + 1].position, points[^1]), 2.5f, $"way {i + 1}");
                for (int k = 1; k < points.Length; k++) Assert.Less(Vector3.Distance(points[k - 1], points[k]), 1.6f, $"way {i + 1}");
            }
            Assert.Less(prefab.GetComponentsInChildren<MeshFilter>().SelectMany(f => Enumerable.Range(0, f.sharedMesh.subMeshCount).Select(k => (long)f.sharedMesh.GetIndexCount(k) / 3)).Sum(), 400000);
        }

        /// <summary>The ways lie on the ground or on a bridge, as seen from above: what the dashes need.</summary>
        [Test]
        public void TheWaysLieOnWhatOneSees()
        {
            var map = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Campaign/CampaignMap.prefab"));
            foreach (var filter in map.GetComponentsInChildren<MeshFilter>())
                if (!filter.name.Contains("grass") && !filter.name.Contains("fog")) filter.gameObject.AddComponent<MeshCollider>();
            Physics.SyncTransforms();
            foreach (var point in map.GetComponent<CampaignMap>().Paths.SelectMany(p => p.Cast<Transform>()))
            {
                Assert.IsTrue(Physics.SphereCast(point.position + Vector3.up * 1.2f, 0.1f, Vector3.down, out var hit, 3), $"{point.parent.name} {point.position}");
                Assert.That(hit.point.y, Is.EqualTo(point.position.y).Within(0.12f), $"{point.parent.name} {point.position}");
            }
            Object.DestroyImmediate(map);
        }

        [UnityTest]
        public IEnumerator NightChangesTheArenaAndNothingElse()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Match.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            Time.timeScale = 0;
            yield return null;
            var camera = Camera.main;
            Shader.SetGlobalVector(ArenaNight.Tint, new Vector4(0.3f, 0.38f, 0.72f, 1));
            Shader.SetGlobalVector(ArenaNight.Moon, Vector3.up);
            Shader.SetGlobalVector(ArenaNight.MoonColor, new Vector4(0.4f, 0.5f, 0.8f, 1));
            var arena = new HashSet<string> { "grass_arena", "slot_stone", "grass_blades", "Bottle Spin" }; // The bottle is only out before a match.
            var island = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                .Where(r => r.enabled && r.GetComponentsInParent<Transform>().Any(t => arena.Contains(t.name))).ToArray();
            Assert.Greater(island.Length, 9);

            // Two pictures of the same moment differ in a few pixels at edges; the night has to be told from that.
            const int still = 60;
            Picture(camera);
            var day = Picture(camera);
            Assert.Less(Difference(day, Picture(camera)), still, "The picture itself must hold still.");
            Shader.SetGlobalFloat(ArenaNight.Amount, 1);
            Assert.Greater(Difference(day, Picture(camera)), 2000, "The arena turns dark.");

            foreach (var part in island) part.enabled = false;
            var pubAtNight = Picture(camera);
            Shader.SetGlobalFloat(ArenaNight.Amount, 0);
            Assert.Less(Difference(pubAtNight, Picture(camera)), still, "The pub does not notice.");
        }

        static Color32[] Picture(Camera camera)
        {
            const int width = 480, height = 270;
            var target = RenderTexture.GetTemporary(width, height, 24);
            var before = camera.targetTexture;
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = before;
            RenderTexture.active = target;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(target);
            var pixels = texture.GetPixels32();
            Object.DestroyImmediate(texture);
            return pixels;
        }

        /// <summary>Pixels that differ by more than rounding.</summary>
        static int Difference(Color32[] a, Color32[] b) =>
            a.Where((c, i) => Mathf.Abs(c.r - b[i].r) + Mathf.Abs(c.g - b[i].g) + Mathf.Abs(c.b - b[i].b) > 6).Count();
    }
}
