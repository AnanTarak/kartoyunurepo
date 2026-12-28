using System;
using System.IO;
using System.Linq;
using PatatesJoe.Arena;
using PatatesJoe.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static PatatesJoe.EditorTools.BlenderImport;
using static PatatesJoe.EditorTools.MatchSceneBuilder;
using static PatatesJoe.EditorTools.WorldArt;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// The pot from BlenderSource/build_pot.py: import settings, materials, the pot prefab with its shards, the effects of
    /// breaking it, and <see cref="HatchStyle"/> with one tier per rarity. Things that exist are not overwritten.
    /// </summary>
    static class PotArt
    {
        const string Art = "Assets/Art/Pot/";
        const string Prefabs = "Assets/Prefabs/Pot/";
        const int IgnoreRaycast = 2;

        /// <summary>Height of the stump, as in build_pot.py.</summary>
        public const float StumpTop = 0.8f;

        /// <summary>The badge colours of the cards (CardView.RarityColor). HatchStageTests compares them.</summary>
        static readonly Color[] RarityColors =
        {
            new Color(0.3f, 0.27f, 0.24f), new Color(0.13f, 0.4f, 0.7f), new Color(0.5f, 0.2f, 0.65f), new Color(0.8f, 0.45f, 0.02f)
        };

        [MenuItem("Mashed!/13. Saksı Sahnesini Bağla", priority = 13)]
        public static void Connect()
        {
            Picture("runes");
            _ = Ink("pot_crack");
            CreateMaterials(Art);
            foreach (string model in Directory.GetFiles(Art + "Models", "*.fbx")) Model(Art, Path.GetFileNameWithoutExtension(model));
            _ = Pot;
            _ = Style;
            AssetDatabase.SaveAssets();
            Debug.Log("Mashed!: saksı modelleri, efektleri ve nadirlik ayarları hazır. Var olanlara dokunulmadı.");
        }

        // ---- Materials ----

        /// <summary>Plain colour that PotView and HatchLights set, see PotGlow.shader.</summary>
        public static Material Ink(string name) =>
            AssetWriter.GetOrCreate($"{Art}Materials/{name}.mat", () => new Material(Shader.Find("PatatesJoe/PotGlow")));

        /// <summary>The same with one of the fx pictures of build_pot.py. Without a picture of its own it uses the soft glow of the spells.</summary>
        public static Material Picture(string name) =>
            AssetWriter.GetOrCreate($"{Art}Materials/pot_{name}.mat", () => new Material(Shader.Find("PatatesJoe/PotGlow")) { mainTexture = Texture(name) });

        static Texture Texture(string name)
        {
            string path = $"{Art}Textures/fx_{name}.png";
            if (!File.Exists(path)) return WorldArt.Glow.mainTexture;
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            return Load<Texture2D>(path);
        }

        static Material Chip => AssetWriter.GetOrCreate(Art + "Materials/fx_chip.mat", () =>
            new Material(Shader.Find("PatatesJoe/SpellParticle")) { mainTexture = Texture("chip") });

        static Material Spark => Load<Material>(WorldArt.Art + "Materials/fx_spark.mat");

        // ---- The pot ----

        public static GameObject Piece(string id, Transform parent, Vector3 position)
        {
            var piece = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>($"{Art}Models/{id}.fbx"), parent);
            piece.transform.localPosition = position;
            piece.transform.localRotation = Turned * piece.transform.localRotation;
            return piece;
        }

        /// <summary>A quad with one of the painted lights. Seen from both sides.</summary>
        public static Renderer Quad(string name, Transform parent, Vector3 position, Vector2 size, Material material)
        {
            var quad = Point(parent, name, position);
            quad.localScale = new Vector3(size.x, size.y, 1);
            quad.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var renderer = quad.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        /// <summary>Without its clock, which the scene brings.</summary>
        public static GameObject Pot => AssetWriter.GetOrCreatePrefab(Prefabs + "Pot.prefab", () =>
        {
            var root = new GameObject("Pot").transform;
            var body = Point(root, "Body", Vector3.zero);
            var model = Piece("pot", body, Vector3.zero).transform;
            model.name = "Model";
            var parts = model.Cast<Transform>().ToDictionary(t => t.name);
            var heap = Piece("pot_heap", root, Vector3.zero);

            // Light through the cracks: from the middle of the side one looks at, all around.
            var beams = Enumerable.Range(0, 9).Select(i =>
            {
                float turn = i * 137.5f, reach = 0.16f + 0.05f * (i % 4);
                var foot = Point(body, "Beam " + i, new Vector3(-Mathf.Sin(turn * Mathf.Deg2Rad) * reach, 0.75f + Mathf.Cos(turn * Mathf.Deg2Rad) * reach, -0.78f));
                foot.localRotation = Quaternion.Euler(0, 0, turn);
                var beam = Quad("Light", foot, new Vector3(0, 0.5f, 0), Vector2.one, Picture("beam"));
                return (foot, beam);
            }).ToArray();

            // Earth, leaves and chips that were in the pot. They lie around afterwards, like the shards.
            var random = new Random(4);
            float Between(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            var bits = Load<GameObject>(Art + "Models/pot_bits.fbx").transform;
            var inside = Point(body, "Inside", Vector3.zero);
            var loose = Enumerable.Range(0, 26).Select(i =>
            {
                string kind = i < 14 ? "clod_" + i % 3 : i < 20 ? "leaf_" + i % 2 : "chip_" + i % 3;
                float turn = Between(0, 360) * Mathf.Deg2Rad, away = Between(0.1f, 0.45f);
                return Copy(bits.Find(kind), inside, new Vector3(Mathf.Sin(turn) * away, Between(0.6f, 1.45f), Mathf.Cos(turn) * away), Between(0.7f, 1.5f));
            }).Append(Copy(parts["pot_sprout"], inside, parts["pot_sprout"].localPosition, 1)).ToArray();

            var shards = root.gameObject.AddComponent<ShardBurst>();
            AssetWriter.Set(shards, ("standHeight", StumpTop),
                ("pieces", parts.Where(p => p.Key.StartsWith("shard_")).OrderBy(p => p.Key).Select(p => p.Value).Concat(loose).ToArray()));
            AssetWriter.Set(root.gameObject.AddComponent<PotView>(),
                ("body", body), ("whole", new[] { parts["pot_body"].gameObject, parts["pot_soil"].gameObject }), ("sprout", parts["pot_sprout"]),
                ("cracks", Enumerable.Range(1, 3).Select(i => parts["crack_" + i].GetComponent<Renderer>()).ToArray()),
                ("letters", parts["pot_runes"].GetComponent<Renderer>()), ("beams", beams.Select(b => b.beam).ToArray()),
                ("shards", shards), ("heap", heap));

            foreach (var part in root.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = IgnoreRaycast;
            foreach (string flat in new[] { "crack_1", "crack_2", "crack_3", "pot_runes" }) parts[flat].GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            foreach (var hidden in parts.Where(p => p.Key.StartsWith("shard_") || p.Key.StartsWith("crack_") || p.Key == "pot_runes")) hidden.Value.gameObject.SetActive(hidden.Key == "pot_runes");
            foreach (var hidden in loose) hidden.gameObject.SetActive(false);
            return root.gameObject;
        });

        /// <summary>The same mesh once more, on its own.</summary>
        static Transform Copy(Transform source, Transform parent, Vector3 position, float scale)
        {
            var copy = Point(parent, source.name, position);
            copy.localRotation = source.localRotation;
            copy.localScale = source.localScale * scale;
            copy.gameObject.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            copy.gameObject.AddComponent<MeshRenderer>().sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
            return copy;
        }

        // ---- Effects ----

        static Color Hex(string rgb) => PotatoPrefabs.Hex(rgb);

        static GameObject Effect(string name, Action<Transform> build) => AssetWriter.GetOrCreatePrefab($"{Prefabs}{name}.prefab", () =>
        {
            var root = new GameObject(name);
            build(root.transform);
            foreach (var part in root.GetComponentsInChildren<Transform>()) part.gameObject.layer = IgnoreRaycast;
            return root;
        });

        static ParticleSystem Puffs(Transform root, int count, float speed, float size, float radius)
        {
            var dust = Layer(root, "Dust", Puff, 0.5f, 1, speed * 0.5f, speed, size * 0.55f, size, new Color(0.72f, 0.6f, 0.46f, 0.6f), new Color(0.5f, 0.39f, 0.29f, 0.5f));
            Once(dust, count, -0.06f);
            WorldArt.Spin(dust);
            var shape = dust.shape;
            shape.radius = radius;
            var drag = dust.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.dampen = 0.1f;
            drag.limit = 0.3f;
            dust.GetComponent<ParticleSystemRenderer>().sortingFudge = 5; // Behind everything that flies.
            return dust;
        }

        static ParticleSystem Crumbs(Transform root, string name, Material shape, int count, float speed, float size, string dark, string light)
        {
            var crumbs = Layer(root, name, shape, 0.5f, 1, speed * 0.45f, speed, size * 0.45f, size, Hex(dark), Hex(light));
            Once(crumbs, count, 1.5f);
            WorldArt.Spin(crumbs);
            return crumbs;
        }

        /// <summary>Everything to one side and up, a little towards the camera.</summary>
        static void Sideways(ParticleSystem particles, float angle)
        {
            particles.transform.localRotation = Quaternion.LookRotation(new Vector3(1, 0.8f, -0.3f));
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = 0.12f;
        }

        static GameObject Land => Effect("PotLand", root =>
        {
            var dust = Puffs(root, 18, 3.4f, 0.55f, 0.45f);
            var shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.rotation = new Vector3(-90, 0, 0);
            shape.radiusThickness = 0.1f;
            Crumbs(root, "Earth", Grain, 14, 3.2f, 0.09f, "573820", "95683F");
        });

        static GameObject Tap => Effect("PotTap", root =>
        {
            var pop = Layer(root, "Pop", Star, 0.13f, 0.13f, 0, 0, 0.75f, 0.75f, Hex("FFE9C0"), Hex("FFF6E0"));
            Once(pop, 1, 0);
            Sideways(Crumbs(root, "Chips", Chip, 11, 5.2f, 0.2f, "C4693F", "E9A47C"), 34);
            Sideways(Crumbs(root, "Earth", Grain, 13, 4.4f, 0.1f, "573820", "95683F"), 42);
            Sideways(Puffs(root, 6, 1.6f, 0.38f, 0.1f), 50);
        });

        static GameObject Break => Effect("PotBreak", root =>
        {
            Puffs(root, 20, 3.2f, 0.85f, 0.4f);
            Crumbs(root, "Chips", Chip, 26, 7.5f, 0.22f, "B25631", "E9A47C");
            Crumbs(root, "Earth", Grain, 46, 6.5f, 0.14f, "573820", "95683F");
            var leaves = Crumbs(root, "Leaves", Leaf, 12, 4.6f, 0.26f, "5E9A35", "95C24B");
            var main = leaves.main;
            main.gravityModifier = 0.35f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1, 1.9f);
            var noise = leaves.noise;
            noise.enabled = true;
            noise.strength = 0.8f;
        });

        static GameObject Step => Effect("PotStep", root =>
        {
            var dust = Puffs(root, 10, 2.2f, 0.4f, 0.35f);
            var shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.rotation = new Vector3(-90, 0, 0);
            Crumbs(root, "Earth", Grain, 10, 2.8f, 0.09f, "573820", "95683F");
        });

        static readonly string[] Letters = { "S", "N", "CN", "E" };

        /// <summary>Flash, rings, streaks and stars. Rarity 0 to 3 decides how many and how far.</summary>
        static GameObject Burst(int rarity, Color light) => Effect("PotBurst_" + Letters[rarity], root =>
        {
            Color pale = Color.Lerp(light, Color.white, 0.6f);
            Once(Layer(root, "Flash", WorldArt.Glow, 0.2f, 0.26f + 0.1f * rarity, 0, 0, 3.4f + 1.6f * rarity, 3.8f + 1.8f * rarity, pale, light), 1, 0);
            for (int i = 0; i < rarity; i++) Wave(root, "Ring " + i, 3.6f + 2.2f * i + rarity, i * 0.09f, pale, light);
            var streaks = Layer(root, "Streaks", Spark, 0.3f, 0.45f + 0.15f * rarity, 3 + rarity, 6 + 2.6f * rarity, 0.12f, 0.24f + 0.05f * rarity, light, pale);
            Once(streaks, new[] { 12, 26, 46, 84 }[rarity], 0.25f);
            Streak(streaks, 0.09f);
            if (rarity == 0) return;
            var stars = Layer(root, "Stars", Star, 0.7f, 1.1f + 0.35f * rarity, 1.2f, 3 + 1.2f * rarity, 0.12f, 0.26f + 0.05f * rarity, light, pale);
            Once(stars, new[] { 0, 12, 26, 48 }[rarity], 0.22f);
            WorldArt.Spin(stars);
            Slow(stars);
        });

        /// <summary>The second blow of the two rarest: a flat wave over the table and a fountain.</summary>
        static GameObject SecondBurst(int rarity, Color light) => Effect("PotWave_" + Letters[rarity], root =>
        {
            Color pale = Color.Lerp(light, Color.white, 0.6f);
            Once(Layer(root, "Flash", WorldArt.Glow, 0.3f, 0.4f, 0, 0, 5, 5.5f, pale, light), 1, 0);
            Wave(root, "Ring", 7, 0, pale, light);
            Wave(root, "Floor", 11, 0.05f, pale, light).GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            var fountain = Layer(root, "Fountain", Star, 0.9f, 1.7f, 4, 8.5f, 0.14f, 0.36f, light, pale);
            Once(fountain, rarity == 3 ? 60 : 36, 1.1f);
            WorldArt.Spin(fountain);
            var shape = fountain.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.rotation = new Vector3(-90, 0, 0);
            shape.angle = 34;
        });

        /// <summary>Slow sparks that rise around the potato; for the rarest a golden rain instead.</summary>
        static GameObject Afterglow(int rarity, Color light) => Effect("PotAfterglow_" + Letters[rarity], root =>
        {
            Color pale = Color.Lerp(light, Color.white, 0.6f);
            var motes = Layer(root, "Motes", Star, 1.4f, 2.6f, 0.1f, 0.4f, 0.07f, 0.17f, light, pale);
            Rate(motes, 5 + 7 * rarity);
            Rise(motes, 0.55f);
            WorldArt.Spin(motes);
            Box(motes, new Vector3(0, 0.6f, 0.3f), new Vector3(3, 1, 1.6f));
            if (rarity < 3) return;
            var rain = Layer(root, "Rain", Star, 2.2f, 3.4f, 0, 0.3f, 0.1f, 0.26f, Hex("FFC83A"), Hex("FFF3B0"));
            Rate(rain, 42);
            Rise(rain, -1.9f);
            WorldArt.Spin(rain);
            Box(rain, new Vector3(0.6f, 5.2f, 1.2f), new Vector3(8.5f, 0.6f, 4));
            var noise = rain.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            var flakes = Layer(root, "Flakes", Grain, 2.2f, 3.4f, 0, 0.3f, 0.07f, 0.13f, Hex("E3A92A"), Hex("FFE27A"));
            Rate(flakes, 34);
            Rise(flakes, -2.3f);
            WorldArt.Spin(flakes);
            Box(flakes, new Vector3(0.6f, 5.2f, 1.2f), new Vector3(8.5f, 0.6f, 4));
        });

        static ParticleSystem Wave(Transform root, string name, float size, float delay, Color from, Color to)
        {
            var wave = Layer(root, name, Ring, 0.42f, 0.42f, 0, 0, size, size, from, to);
            Once(wave, 1, 0);
            var main = wave.main;
            main.startDelay = delay;
            var shape = wave.shape;
            shape.enabled = false;
            var growing = wave.sizeOverLifetime;
            growing.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 0.15f, 0, 3.5f), new Keyframe(1, 1, 0, 0)));
            Colors(wave, Fade("FFFFFF", "FFFFFF"));
            return wave;
        }

        /// <summary>Drawn out along its way.</summary>
        static void Streak(ParticleSystem particles, float length)
        {
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = length;
            renderer.lengthScale = 1;
        }

        static void Slow(ParticleSystem particles)
        {
            var drag = particles.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.dampen = 0.08f;
            drag.limit = 0.6f;
        }

        static void Box(ParticleSystem particles, Vector3 middle, Vector3 size)
        {
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = middle;
            shape.scale = size;
        }

        // ---- The style ----

        /// <summary>Until the page may show: 0.9, 1.5, 2.6 and 4.2 seconds.</summary>
        public static HatchStyle Style => AssetWriter.GetOrCreate(Prefabs + "HatchStyle.asset", () =>
        {
            var style = ScriptableObject.CreateInstance<HatchStyle>();
            AssetWriter.Set(style, ("landEffect", Land), ("tapEffect", Tap), ("breakEffect", Break), ("stepEffect", Step));
            foreach (Rarity rarity in Enum.GetValues(typeof(Rarity)))
            {
                int i = (int)rarity;
                var tier = style.Of(rarity);
                tier.color = RarityColors[i];
                tier.burst = Burst(i, tier.Light);
                if (i > 0) tier.afterglow = Afterglow(i, tier.Light);
                if (i > 1) tier.secondBurst = SecondBurst(i, tier.Light);
            }

            var common = style.Of(Rarity.Common); // A short pop.
            (common.hitStop, common.shake, common.shardSpeed, common.flash) = (0.03f, 0.1f, 4, 0.3f);
            (common.pause, common.leap, common.height, common.settle) = (0.05f, 0.44f, 0.7f, 0.38f);
            (common.darkness, common.glow, common.rays) = (0.12f, 0.3f, 0.1f);

            var rare = style.Of(Rarity.Rare); // The letters light up first.
            (rare.charge, rare.tremble, rare.pushIn, rare.darkness) = (0.42f, 0.02f, 0.5f, 0.45f);
            (rare.hitStop, rare.slowMotion, rare.slowSeconds, rare.shake, rare.shardSpeed, rare.flash) = (0.07f, 0.6f, 0.2f, 0.17f, 5, 0.5f);
            (rare.pause, rare.leap, rare.height, rare.settle) = (0.08f, 0.52f, 0.85f, 0.41f);
            (rare.glow, rare.rays) = (0.5f, 0.35f);

            var veryRare = style.Of(Rarity.VeryRare); // Slow motion and a second wave.
            (veryRare.charge, veryRare.tremble, veryRare.pushIn, veryRare.darkness) = (0.95f, 0.035f, 1, 0.7f);
            (veryRare.hitStop, veryRare.slowMotion, veryRare.slowSeconds, veryRare.shake, veryRare.shardSpeed, veryRare.flash) = (0.12f, 0.3f, 0.4f, 0.26f, 6.2f, 0.75f);
            (veryRare.pause, veryRare.leap, veryRare.height, veryRare.hover, veryRare.turns, veryRare.settle) = (0.18f, 0.85f, 1, 0.15f, 2, 0.5f);
            (veryRare.secondWave, veryRare.glow, veryRare.rays, veryRare.column) = (0.36f, 0.7f, 0.6f, 0.25f);

            var legendary = style.Of(Rarity.Legendary); // Night, a held breath, white, and then gold.
            (legendary.charge, legendary.heldBreath, legendary.tremble, legendary.pushIn, legendary.darkness) = (1.3f, 0.45f, 0.055f, 1.5f, 0.92f);
            (legendary.hitStop, legendary.slowMotion, legendary.slowSeconds, legendary.shake, legendary.shardSpeed, legendary.flash) = (0.24f, 0.16f, 0.75f, 0.4f, 8, 1);
            (legendary.pause, legendary.leap, legendary.height, legendary.hover, legendary.turns, legendary.settle) = (0.36f, 1.2f, 1.15f, 0.25f, 3, 0.65f);
            (legendary.secondWave, legendary.glow, legendary.rays, legendary.column) = (0.62f, 0.95f, 0.9f, 1);
            return style;
        });
    }
}
