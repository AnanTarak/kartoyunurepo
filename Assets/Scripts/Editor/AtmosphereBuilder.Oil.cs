using System.Collections.Generic;
using System.Linq;
using PatatesJoe.Arena;
using PatatesJoe.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using static PatatesJoe.EditorTools.MatchSceneBuilder;
using static PatatesJoe.EditorTools.WorldArt;

namespace PatatesJoe.EditorTools
{
    // Hot oil of Fritöz over one side.
    static partial class AtmosphereBuilder
    {
        const float OilHalfWidth = 8;

        /// <summary>
        /// Z and height of what the oil runs over: the arena, its edge, and the slope of the card stands. The player's side,
        /// then the rival's. Must match the rows in MatchSceneBuilder.
        /// </summary>
        static readonly Vector2[][] Grounds =
        {
            new[] { new Vector2(-12.3f, -0.33f), new Vector2(-11.7f, -0.05f), new Vector2(-9.05f, 2), new Vector2(-8.8f, 1.95f), new Vector2(-8.5f, 0.6f), new Vector2(-8.1f, 0.35f), new Vector2(-7.4f, 0.22f), new Vector2(-1.4f, 0.2f) },
            new[] { new Vector2(1.2f, 0.2f), new Vector2(7.4f, 0.22f), new Vector2(8.1f, 0.35f), new Vector2(8.6f, 0.2f), new Vector2(8.95f, 0.1f), new Vector2(12.1f, 1.95f), new Vector2(12.5f, 0.9f), new Vector2(12.9f, -0.1f) }
        };

        static bool AddOil(Scene scene, ArenaView arena)
        {
            bool changed = false;
            if (!SceneEdit.IsSet(arena, "oil"))
            {
                var oil = ((GameObject)PrefabUtility.InstantiatePrefab(OilPrefab(), arena.transform)).GetComponent<OilFlood>();
                AssetWriter.Set(oil, ("arenaCamera", Reference(arena, "arenaCamera")));
                AssetWriter.Set(arena, ("oil", oil));
                changed = true;
            }
            if (new SerializedObject(arena).FindProperty("playerCards").arraySize == 0)
            {
                var hud = SceneEdit.Find<MatchHud>(scene);
                AssetWriter.Set(arena, ("playerCards", Places("playerRow")), ("opponentCards", Places("opponentRow")));
                changed = true;

                Transform[] Places(string field)
                {
                    var row = (BoardRowView)Reference(hud, field);
                    return Enumerable.Range(0, row.SlotCount).Select(row.Slot).ToArray();
                }
            }
            return changed;
        }

        static GameObject OilPrefab() => AssetWriter.GetOrCreatePrefab(Prefabs + "OilFlood.prefab", () =>
        {
            var root = new GameObject("Oil Flood");
            var flood = root.AddComponent<OilFlood>();
            AssetWriter.Set(flood, ("sides.Array.size", 2));
            for (int side = 0; side < 2; side++)
            {
                var ground = Grounds[side];
                float near = ground[0].x, far = ground[ground.Length - 1].x, middle = (near + far) / 2, depth = far - near;
                var part = Point(root.transform, side == 0 ? "Player Side" : "Rival Side", Vector3.zero);

                var sheet = Point(part, "Oil", Vector3.zero).gameObject;
                sheet.AddComponent<MeshFilter>().sharedMesh = OilMesh(side);
                var renderer = sheet.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = OilMaterial(side, near, far);
                Quiet(renderer);

                var spray = Layer(part, "Spray", WorldArt.Drop, 0.35f, 0.75f, 2.2f, 5.2f, 0.12f, 0.34f, PotatoPrefabs.Hex("F2A01F"), PotatoPrefabs.Hex("FFE58A"));
                Along(spray, 70, new Vector3(0.9f, 0.3f, depth * 0.86f), new Vector3(0, 0.7f, middle), 1.3f);
                var smoke = Layer(part, "Smoke", SoftSmoke(), 1.1f, 2, 0.5f, 1.2f, 1.1f, 2.3f, new Color(0.95f, 0.84f, 0.68f, 0.3f), new Color(1, 0.93f, 0.8f, 0.42f));
                Along(smoke, 22, new Vector3(2.2f, 0.3f, depth * 0.8f), new Vector3(0, 0.9f, middle), -0.03f);
                Colors(smoke, Rising());
                var grown = smoke.sizeOverLifetime;
                grown.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 0.4f, 1, 1.3f));
                var turning = smoke.main;
                turning.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
                var bubbles = Layer(part, "Bubbles", Load<Material>(WorldArt.Art + "Materials/fx_bubble.mat"), 0.4f, 0.9f, 0.25f, 0.8f, 0.2f, 0.55f, PotatoPrefabs.Hex("FFC84A"), PotatoPrefabs.Hex("FFF0B0"));
                Along(bubbles, 46, new Vector3(OilHalfWidth * 2, 0.1f, depth * 0.8f), new Vector3(0, 0.75f, middle), 0);

                var glow = Point(part, "Glow", new Vector3(0, 2.6f, middle)).gameObject.AddComponent<Light>();
                glow.type = LightType.Point;
                glow.color = new Color(1, 0.62f, 0.2f);
                glow.range = 12;
                glow.shadows = LightShadows.None;

                string at = $"sides.Array.data[{side}].";
                AssetWriter.Set(flood, (at + "sheet", renderer), (at + "spray", spray), (at + "smoke", smoke), (at + "bubbles", bubbles), (at + "glow", glow));
                sheet.SetActive(false);
                foreach (var particles in new[] { spray, smoke, bubbles }) particles.gameObject.SetActive(false);
                glow.enabled = false;
            }
            return root;
        });

        static T Load<T>(string path) where T : Object => BlenderImport.Load<T>(path);

        static Material OilMaterial(int side, float near, float far) => AssetWriter.GetOrCreate($"{Art}Materials/hot_oil_{(side == 0 ? "player" : "rival")}.mat", () =>
        {
            var material = new Material(Shader.Find("PatatesJoe/Atmosphere/HotOil"));
            material.SetVector("_Area", new Vector4(-OilHalfWidth, OilHalfWidth, near, far));
            return material;
        });

        /// <summary>A soft puff, unlike the paper ones: see-through smoke may have no edge.</summary>
        static Material SoftSmoke() => Drawn("soft_smoke", 0, 1, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            float cloudy = 0.6f + 0.8f * (Mathf.PerlinNoise(x * 2.2f + 5, y * 2.2f + 9) - 0.2f);
            return Mathf.Pow(Mathf.Clamp01(1 - r), 1.3f) * cloudy;
        });

        static Gradient Rising()
        {
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.25f), new GradientAlphaKey(0, 1) });
            return gradient;
        }

        static void Along(ParticleSystem particles, float rate, Vector3 area, Vector3 place, float gravity)
        {
            var main = particles.main;
            main.playOnAwake = false;
            main.gravityModifier = gravity;
            main.maxParticles = 120;
            Rate(particles, rate);
            particles.transform.localPosition = place;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.rotation = new Vector3(-90, 0, 0); // Out of a box they fly along its Z: up.
            shape.scale = new Vector3(area.x, area.z, area.y);
        }

        /// <summary>A grid over one side that lies on what is there. The oil on top comes from the shader.</summary>
        static Mesh OilMesh(int side) => AssetWriter.GetOrCreate($"{Art}Models/oil_{(side == 0 ? "player" : "rival")}.asset", () =>
        {
            const int columns = 90, rows = 64;
            var ground = Grounds[side];
            float near = ground[0].x, far = ground[ground.Length - 1].x;
            var vertices = new List<Vector3>();
            for (int r = 0; r <= rows; r++)
            {
                float z = Mathf.Lerp(near, far, r / (float)rows);
                float height = 0;
                // Averaged, so that the oil bends over edges.
                for (int k = -2; k <= 2; k++) height += At(z + k * 0.12f) / 5;
                for (int c = 0; c <= columns; c++) vertices.Add(new Vector3(Mathf.Lerp(-OilHalfWidth, OilHalfWidth, c / (float)columns), height, z));
            }
            var triangles = new List<int>();
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    int a = r * (columns + 1) + c, b = a + columns + 1;
                    triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            var mesh = new Mesh { name = "oil", indexFormat = IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var bounds = mesh.bounds;
            bounds.Expand(2); // The shader lifts it.
            mesh.bounds = bounds;
            return mesh;

            float At(float z)
            {
                int i = 1;
                while (i < ground.Length - 1 && ground[i].x < z) i++;
                return Mathf.Lerp(ground[i - 1].y, ground[i].y, Mathf.InverseLerp(ground[i - 1].x, ground[i].x, z));
            }
        });
    }
}
