using System.Collections.Generic;
using PatatesJoe.Arena;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using static PatatesJoe.EditorTools.MatchSceneBuilder;
using static PatatesJoe.EditorTools.WorldArt;

namespace PatatesJoe.EditorTools
{
    // Clouds, rain, lightning and crystals of a revived wizard.
    static partial class AtmosphereBuilder
    {
        static bool AddStorm(Scene scene, ArenaView arena)
        {
            if (SceneEdit.IsSet(arena, "storm")) return false;
            var storm = ((GameObject)PrefabUtility.InstantiatePrefab(StormPrefab(), arena.transform)).GetComponent<ArenaStorm>();
            AssetWriter.Set(storm, ("arenaCamera", Reference(arena, "arenaCamera")), ("effects", Reference(arena, "effects")),
                ("hitStop", Reference(arena, "hitStop")), ("night", Reference(arena, "night")), ("keyLight", SceneEdit.Find<ArenaKeyLight>(scene)));
            AssetWriter.Set(arena, ("storm", storm));
            return true;
        }

        static GameObject StormPrefab() => AssetWriter.GetOrCreatePrefab(Prefabs + "ArenaStorm.prefab", () =>
        {
            var root = new GameObject("Arena Storm");
            var sky = Point(root.transform, "Sky", Vector3.zero);

            var clouds = Point(sky, "Clouds", Vector3.zero).gameObject;
            clouds.AddComponent<MeshFilter>().sharedMesh = CloudMesh();
            var cloudRenderer = clouds.AddComponent<MeshRenderer>();
            cloudRenderer.sharedMaterial = AssetWriter.GetOrCreate(Art + "Materials/storm_cloud.mat", () =>
                new Material(Shader.Find("PatatesJoe/Atmosphere/StormCloud")) { mainTexture = CloudPicture() });
            Quiet(cloudRenderer);

            var flash = Point(sky, "Flash", Vector3.up * 6).gameObject.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = new Color(0.8f, 0.74f, 1);
            flash.range = 34;
            flash.intensity = 0;
            flash.shadows = LightShadows.None;

            var bolts = new Object[3];
            for (int i = 0; i < bolts.Length; i++) bolts[i] = Bolt(sky, i);

            var storm = root.AddComponent<ArenaStorm>();
            AssetWriter.Set(storm, ("sky", sky.gameObject), ("clouds", cloudRenderer), ("rain", Rain(sky)), ("splashes", Splashes(sky)),
                ("flash", flash), ("bolts", bolts), ("crystals", CrystalPrefab().GetComponent<CrystalRing>()), ("strikeEffect", StrikePrefab()));
            sky.gameObject.SetActive(false);
            return root;
        });

        // ---- Clouds ----

        /// <summary>
        /// One quad per cloud. They hang high over the far half of the arena, where the camera sees them in front of the pub
        /// and above the rival's cards. Farthest first.
        /// </summary>
        static Mesh CloudMesh() => AssetWriter.GetOrCreate(Art + "Models/storm_clouds.asset", () =>
        {
            var clouds = new List<(Vector3 at, Vector2 size)>();
            for (int row = 0; row < 3; row++)
            {
                int count = 6 - row;
                for (int i = 0; i < count; i++)
                {
                    float side = (i - (count - 1) / 2f) / ((count - 1) / 2f);
                    float wobble = Mathf.Sin(i * 5.1f + row * 2.7f);
                    clouds.Add((new Vector3(side * (8.6f - row * 1.1f) + wobble * 0.5f, 9.2f - row * 0.12f + wobble * 0.3f - Mathf.Abs(side) * 0.35f, 9.5f - row * 2.6f),
                        new Vector2(6.4f + wobble * 0.7f, 3.3f + 0.4f * Mathf.Cos(i * 3.3f + row))));
                }
            }
            var vertices = new List<Vector3>();
            var corners = new List<Vector2>();
            var middles = new List<Vector3>();
            var looks = new List<Color>();
            var triangles = new List<int>();
            for (int i = 0; i < clouds.Count; i++)
            {
                int first = vertices.Count;
                foreach (var corner in new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) })
                {
                    vertices.Add(clouds[i].at);
                    middles.Add(clouds[i].at);
                    corners.Add(corner);
                    looks.Add(new Color(clouds[i].size.x / 10, clouds[i].size.y / 10, Mathf.Repeat(i * 0.618f + 0.13f, 1), 1));
                }
                triangles.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
            }
            var mesh = new Mesh { name = "storm_clouds" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, corners);
            mesh.SetUVs(1, middles);
            mesh.SetColors(looks);
            mesh.SetTriangles(triangles, 0);
            mesh.bounds = new Bounds(new Vector3(0, 8, 6), new Vector3(32, 10, 20));
            return mesh;
        });

        /// <summary>Four clouds of round puffs: slope in red and green, depth in blue, shape in alpha.</summary>
        static Texture2D CloudPicture() => AssetWriter.GetOrCreatePng(Art + "Textures/storm_cloud.png", () =>
        {
            const int cell = 256, size = cell * 2;
            const float wide = 1.94f;
            var height = new float[size * size];
            var random = new System.Random(11);
            float Range(float a, float b) => a + (b - a) * (float)random.NextDouble();
            for (int c = 0; c < 4; c++)
            {
                int ox = c % 2 * cell, oy = c / 2 * cell;
                for (int puff = 0; puff < 30; puff++)
                {
                    // Round heaps on a flat base, highest in the middle. The quad is twice as wide as high.
                    float x = Range(-0.78f, 0.78f), r = Range(0.2f, 0.46f) * (1 - 0.6f * Mathf.Abs(x));
                    float y = Mathf.Lerp(-0.42f, 0.5f * (1 - x * x * 1.5f), Mathf.Pow(Range(0, 1), 1.3f));
                    for (int py = 0; py < cell; py++)
                        for (int px = 0; px < cell; px++)
                        {
                            float dx = ((px + 0.5f) / cell * 2 - 1 - x) * wide, dy = (py + 0.5f) / cell * 2 - 1 - y;
                            float rest = r * r - dx * dx - dy * dy;
                            if (rest <= 0) continue;
                            int k = (oy + py) * size + ox + px;
                            height[k] = Mathf.Max(height[k], Mathf.Sqrt(rest) + 0.08f * Mathf.Sin(puff * 2.4f));
                        }
                }
            }
            for (int pass = 0; pass < 26; pass++) height = Blur(height, size);
            float At(int x, int y) => height[Mathf.Clamp(y, 0, size - 1) * size + Mathf.Clamp(x, 0, size - 1)];
            return PlaceholderArt.Draw(size, (x, y) =>
            {
                float sx = (At(x - 2, y) - At(x + 2, y)) * 32 / wide, sy = (At(x, y - 2) - At(x, y + 2)) * 32;
                float length = Mathf.Sqrt(1 + sx * sx + sy * sy);
                sx /= length;
                sy /= length;
                float wisps = (Mathf.PerlinNoise(x * 0.06f, y * 0.06f) - 0.5f) * 0.16f + (Mathf.PerlinNoise(x * 0.17f + 40, y * 0.17f) - 0.5f) * 0.07f;
                return new Color(Mathf.Clamp01(0.5f + sx * 0.5f), Mathf.Clamp01(0.5f + sy * 0.5f), Mathf.Clamp01(At(x, y) * 2.2f),
                    Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.03f, 0.16f, At(x, y) + wisps * Mathf.Clamp01(At(x, y) * 5))));
            });
        }, importer =>
        {
            importer.sRGBTexture = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = false;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        });

        static float[] Blur(float[] from, int size)
        {
            var to = new float[from.Length];
            for (int y = 1; y < size - 1; y++)
                for (int x = 1; x < size - 1; x++)
                {
                    int k = y * size + x;
                    to[k] = (from[k] * 4 + (from[k - 1] + from[k + 1] + from[k - size] + from[k + size]) * 2
                        + from[k - size - 1] + from[k - size + 1] + from[k + size - 1] + from[k + size + 1]) / 16;
                }
            return to;
        }

        // ---- Rain ----

        /// <summary>Thin and see-through: it tells the weather and hides nothing.</summary>
        static ParticleSystem Rain(Transform parent)
        {
            var drops = Layer(parent, "Rain", Streak(), 0.42f, 0.5f, 0, 0, 0.05f, 0.075f, new Color(0.7f, 0.78f, 1, 0.3f), new Color(0.86f, 0.88f, 1, 0.42f));
            Weather(drops, 170, new Vector3(14.4f, 0.4f, 15.5f), 8.3f);
            var velocity = drops.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = -2.6f;
            velocity.y = -17.5f;
            velocity.z = 0;
            var size = drops.sizeOverLifetime;
            size.enabled = false;
            var renderer = drops.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.055f;
            renderer.lengthScale = 2;
            return drops;
        }

        static ParticleSystem Splashes(Transform parent)
        {
            var rings = Layer(parent, "Splashes", WorldArt.Ring, 0.28f, 0.4f, 0, 0, 0.22f, 0.42f, new Color(0.75f, 0.82f, 1, 0.32f), new Color(0.9f, 0.92f, 1, 0.45f));
            Weather(rings, 34, new Vector3(13.6f, 0.02f, 15.2f), 0.24f);
            var size = rings.sizeOverLifetime;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 0.15f, 1, 1));
            Colors(rings, Fading());
            rings.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            return rings;
        }

        static void Weather(ParticleSystem particles, float rate, Vector3 area, float height)
        {
            var main = particles.main;
            main.playOnAwake = false;
            main.maxParticles = 160;
            Rate(particles, rate);
            particles.transform.localPosition = new Vector3(0, height, 0);
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = area;
        }

        static Gradient Fading()
        {
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0, 1) });
            return gradient;
        }

        /// <summary>A stroke that is soft across and at both ends.</summary>
        static Material Streak() => Drawn("streak", 0.5f, 1, (x, y) => Mathf.Pow(Mathf.Clamp01(1 - x * x), 2) * Mathf.Clamp01((1 - Mathf.Abs(y)) * 2.5f));

        /// <summary>Particle material with a picture of its own. strength: opacity for -1..1.</summary>
        static Material Drawn(string name, float additive, float boost, System.Func<float, float, float> strength)
        {
            const int size = 64;
            var picture = AssetWriter.GetOrCreatePng($"{Art}Textures/{name}.png", () => PlaceholderArt.Draw(size, (px, py) =>
                new Color(1, 1, 1, Mathf.Clamp01(strength((px + 0.5f) / size * 2 - 1, (py + 0.5f) / size * 2 - 1)))), importer =>
            {
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
            });
            return AssetWriter.GetOrCreate($"{Art}Materials/{name}.mat", () =>
            {
                var material = new Material(Shader.Find("PatatesJoe/SpellParticle")) { mainTexture = picture };
                material.SetFloat("_Additive", additive);
                material.SetFloat("_Boost", boost);
                return material;
            });
        }

        // ---- Lightning ----

        static LightningBolt Bolt(Transform parent, int index)
        {
            var root = Point(parent, "Bolt " + index, Vector3.zero);
            // Along a line U runs lengthwise.
            var halo = Drawn("bolt_halo", 1, 1.1f, (x, y) => Mathf.Pow(Mathf.Clamp01(1 - Mathf.Abs(y)), 2.4f) * 0.8f);
            var core = Drawn("bolt_core", 0.85f, 3, (x, y) => Mathf.Clamp01((1 - Mathf.Abs(y)) * 2.2f));
            const int lines = 4;
            var halos = new Object[lines];
            var cores = new Object[lines];
            for (int i = 0; i < lines; i++)
            {
                halos[i] = Line("Halo " + i, halo, new Color(0.62f, 0.4f, 1), 0);
                cores[i] = Line("Core " + i, core, new Color(0.95f, 0.9f, 1), 1);
            }
            var bolt = root.gameObject.AddComponent<LightningBolt>();
            AssetWriter.Set(bolt, ("halos", halos), ("cores", cores));
            return bolt;

            LineRenderer Line(string name, Material material, Color color, int order)
            {
                var line = Point(root, name, Vector3.zero).gameObject.AddComponent<LineRenderer>();
                line.sharedMaterial = material;
                line.startColor = line.endColor = color;
                line.useWorldSpace = true;
                line.numCornerVertices = 2;
                line.numCapVertices = 1;
                line.sortingOrder = order;
                line.widthCurve = new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(0.3f, 1), new Keyframe(1, 0.55f));
                Quiet(line);
                line.enabled = false;
                return line;
            }
        }

        /// <summary>Where the bolt hits: a flash, two rings over the grass, sparks and violet motes that rise.</summary>
        static GameObject StrikePrefab() => AssetWriter.GetOrCreatePrefab(Prefabs + "StormStrike.prefab", () =>
        {
            var root = new GameObject("StormStrike").transform;
            var white = PotatoPrefabs.Hex("F4ECFF");
            var flash = Still(Layer(root, "Flash", WorldArt.Glow, 0.2f, 0.26f, 0, 0, 5, 5, white, white));
            flash.transform.localPosition = Vector3.up * 0.7f;
            Once(flash, 1, 0);
            for (int i = 0; i < 2; i++)
            {
                var wave = Still(Layer(root, "Ring " + i, WorldArt.Ring, 0.5f, 0.5f, 0, 0, 7.5f - 3 * i, 7.5f - 3 * i, Color.white, Color.white));
                wave.transform.localPosition = Vector3.up * 0.1f;
                Once(wave, 1, 0);
                var main = wave.main;
                main.startDelay = 0.09f * i;
                var size = wave.sizeOverLifetime;
                size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 0.1f, 0, 3.4f), new Keyframe(1, 1, 0, 0)));
                Colors(wave, Fade("FFFFFF", "C79BFF", "6A35D8"));
                wave.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            }
            var sparks = Layer(root, "Sparks", WorldArt.Star, 0.35f, 0.8f, 3, 8, 0.14f, 0.34f, PotatoPrefabs.Hex("FFFFFF"), PotatoPrefabs.Hex("C58CFF"));
            Once(sparks, 30, 1.6f);
            Up(sparks, 62, 0.4f);
            Spin(sparks);
            var motes = Layer(root, "Motes", WorldArt.Glow, 0.8f, 1.7f, 0.5f, 1.8f, 0.2f, 0.42f, PotatoPrefabs.Hex("FF9BE8"), PotatoPrefabs.Hex("9A6BFF"));
            Once(motes, 18, -0.2f);
            Up(motes, 40, 0.9f);
            var smoke = Layer(root, "Smoke", WorldArt.Puff, 0.6f, 1.2f, 0.4f, 1.3f, 0.5f, 1.1f, new Color(0.32f, 0.26f, 0.42f, 0.55f), new Color(0.5f, 0.42f, 0.62f, 0.45f));
            Once(smoke, 9, -0.06f);
            Up(smoke, 55, 0.5f);
            Colors(smoke, Fading());
            return root.gameObject;
        });

        static ParticleSystem Still(ParticleSystem particles)
        {
            var shape = particles.shape;
            shape.enabled = false;
            return particles;
        }

        static void Up(ParticleSystem particles, float angle, float radius)
        {
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.rotation = new Vector3(-90, 0, 0);
            shape.angle = angle;
            shape.radius = radius;
        }

        // ---- Crystals ----

        /// <summary>
        /// Around a slot: tall ones behind the unit as the player sees it, low ones in front, nothing over its face or on the
        /// neighbours' slots, which are 3.3 away. Angle clockwise from behind, distance, height, width, model.
        /// </summary>
        static readonly (float angle, float away, float height, float width, int model)[] Crystals =
        {
            (-14, 1.55f, 2.05f, 1.05f, 0), (34, 1.5f, 1.55f, 0.95f, 1), (-58, 1.5f, 1.5f, 0.95f, 2), (76, 1.55f, 1.05f, 0.85f, 0),
            (-100, 1.55f, 0.95f, 0.85f, 1), (118, 1.6f, 0.6f, 0.7f, 2), (-142, 1.65f, 0.5f, 0.66f, 0), (12, 1.85f, 1.1f, 0.7f, 2), (-36, 1.9f, 0.95f, 0.7f, 1)
        };

        static GameObject CrystalPrefab() => AssetWriter.GetOrCreatePrefab(Prefabs + "CrystalRing.prefab", () =>
        {
            var root = new GameObject("CrystalRing").transform;
            var material = AssetWriter.GetOrCreate(Art + "Materials/storm_crystal.mat", () => new Material(Shader.Find("PatatesJoe/Atmosphere/StormCrystal")));
            var violet = AssetWriter.GetOrCreate(Art + "Materials/storm_crystal_violet.mat", () =>
            {
                var made = new Material(Shader.Find("PatatesJoe/Atmosphere/StormCrystal"));
                made.SetColor("_Root", PotatoPrefabs.Hex("2A1270"));
                made.SetColor("_Tip", PotatoPrefabs.Hex("A86BFF"));
                made.SetColor("_Rim", PotatoPrefabs.Hex("E3C8FF"));
                return made;
            });
            var parts = new Object[Crystals.Length];
            for (int i = 0; i < Crystals.Length; i++)
            {
                var (angle, away, height, width, model) = Crystals[i];
                var turn = Quaternion.Euler(0, angle, 0);
                var part = Point(root, "Crystal " + i, turn * Vector3.forward * away + Vector3.down * 0.2f);
                part.localRotation = Quaternion.AngleAxis(12 + 9 * Mathf.Abs(Mathf.Sin(i * 2.3f)), turn * Vector3.right) * Quaternion.Euler(0, i * 47, 0);
                part.localScale = new Vector3(width, height, width);
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = CrystalMesh(model);
                var renderer = part.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = i % 3 == 1 ? violet : material;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                parts[i] = part;
            }

            var glow = Point(root, "Glow", new Vector3(0, 1.1f, 0.6f)).gameObject.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(0.86f, 0.4f, 1);
            glow.range = 5.5f;
            glow.intensity = 3.2f;
            glow.shadows = LightShadows.None;

            var soil = Layer(root, "Soil", WorldArt.Grain, 0.4f, 0.8f, 1.6f, 3.8f, 0.1f, 0.26f, PotatoPrefabs.Hex("5A3E28"), PotatoPrefabs.Hex("8D6A45"));
            Once(soil, 34, 1.5f);
            Around(soil, 18);
            var shards = Layer(root, "Shards", WorldArt.Grain, 0.4f, 0.85f, 0.8f, 2.6f, 0.1f, 0.28f, PotatoPrefabs.Hex("FF8FE0"), PotatoPrefabs.Hex("9B62FF"));
            Once(shards, 34, 0.5f);
            Around(shards, 12);
            foreach (var particles in new[] { soil, shards })
            {
                Spin(particles);
                var main = particles.main;
                main.playOnAwake = false;
            }

            AssetWriter.Set(root.gameObject.AddComponent<CrystalRing>(), ("crystals", parts), ("glow", glow), ("soil", soil), ("shards", shards));
            return root.gameObject;
        });

        static void Around(ParticleSystem particles, float angle)
        {
            Up(particles, angle, 1.6f);
            var shape = particles.shape;
            shape.radiusThickness = 0.15f;
        }

        /// <summary>One unit high, six-sided, thicker in the middle, the tip off its axis, with a few small ones at its foot.</summary>
        static Mesh CrystalMesh(int model) => AssetWriter.GetOrCreate($"{Art}Models/storm_crystal_{model}.asset", () =>
        {
            var random = new System.Random(31 + model);
            float Range(float a, float b) => a + (b - a) * (float)random.NextDouble();
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            Spike(Vector3.zero, Vector3.up, 0.27f, 1);
            for (int i = 0; i < 2 + model % 2; i++)
            {
                float a = Range(0, 6.28f);
                var outwards = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Spike(outwards * 0.24f, (Vector3.up + outwards * Range(0.25f, 0.5f)).normalized, Range(0.1f, 0.15f), Range(0.35f, 0.58f));
            }
            var mesh = new Mesh { name = "storm_crystal_" + model };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            var triangles = new int[vertices.Count];
            for (int i = 0; i < triangles.Length; i++) triangles[i] = i;
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); // No shared corners: flat facets.
            mesh.RecalculateBounds();
            return mesh;

            void Spike(Vector3 foot, Vector3 up, float radius, float height)
            {
                const int sides = 6;
                var turn = Quaternion.FromToRotation(Vector3.up, up);
                var low = new Vector3[sides];
                var high = new Vector3[sides];
                float lean = Range(0, 6.28f);
                for (int i = 0; i < sides; i++)
                {
                    float a = (i + Range(-0.18f, 0.18f)) * Mathf.PI * 2 / sides;
                    var around = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    low[i] = foot + turn * (around * radius * 0.72f);
                    high[i] = foot + turn * (around * radius + Vector3.up * (height * (0.66f + 0.07f * Mathf.Cos(a - lean))));
                }
                var tip = foot + turn * (Vector3.up * height + new Vector3(Mathf.Cos(lean), 0, Mathf.Sin(lean)) * radius * 0.35f);
                for (int i = 0; i < sides; i++)
                {
                    int next = (i + 1) % sides;
                    float tone = Range(0, 1);
                    Face(tone, low[i], high[i], high[next]);
                    Face(tone, low[i], high[next], low[next]);
                    Face(Range(0, 1), high[i], tip, high[next]);
                }
            }

            void Face(float tone, params Vector3[] corners)
            {
                foreach (var corner in corners)
                {
                    vertices.Add(corner);
                    colors.Add(new Color(Mathf.Clamp01(corner.y), tone, 0, 1));
                }
            }
        });
    }
}
