using System;
using System.IO;
using System.Linq;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static PatatesJoe.EditorTools.BlenderImport;
using Object = UnityEngine.Object;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// Table, arena, 3D cards and spells from BlenderSource/build_world.py, plus the spell effects.
    /// On card assets it only fills fields that are still empty. Numbers, texts and set references are never touched.
    /// </summary>
    public static class WorldArt
    {
        public const string Art = "Assets/Art/World/";
        internal const string Effects = "Assets/Prefabs/Effects/";
        const string Vfx = "Assets/Cards/SpellVfx/";

        [MenuItem("Mashed!/4. Dünya ve Efektleri Bağla", priority = 4)]
        public static void Connect()
        {
            CreateMaterials();
            foreach (string model in Directory.GetFiles(Art + "Models", "*.fbx")) Model(Art, Path.GetFileNameWithoutExtension(model));
            ReplaceOrb("ketcap_roketi", Vector3.zero);
            ReplaceOrb("tuz_firtinasi", new Vector3(-30, 180, 0));
            PhotographSpells();
            int filled = FillEmptyCardFields() + UnitVfxArt.FillEmptyCardFields();
            AssetDatabase.SaveAssets();
            Debug.Log($"Mashed!: dünya ve efektler hazır. Boş olan {filled} kart alanı dolduruldu, dolu alanlara dokunulmadı.");
        }

        static void CreateMaterials()
        {
            AssetWriter.GetOrCreate(Art + "Materials/grass_blades.mat", () => new Material(Shader.Find("PatatesJoe/WindGrass")));
            AssetWriter.GetOrCreate(Art + "Materials/rim.mat", () => new Material(Shader.Find("PatatesJoe/FlatColor")));
            BlenderImport.CreateMaterials(Art);
            var ground = (TextureImporter)AssetImporter.GetAtPath(Art + "Textures/arena_ground.png");
            if (ground.wrapMode == TextureWrapMode.Clamp) return;
            ground.wrapMode = TextureWrapMode.Clamp;
            ground.anisoLevel = 4;
            ground.SaveAndReimport();
        }

        public static Material Plain(string name, string shader) =>
            AssetWriter.GetOrCreate($"{Art}Materials/{name}.mat", () => new Material(Shader.Find(shader)));

        // ---- Card assets ----

        /// <summary>Returns how many fields were filled.</summary>
        public static int FillEmptyCardFields()
        {
            int filled = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:SpellCardData"))
            {
                var card = Load<SpellCardData>(AssetDatabase.GUIDToAssetPath(guid));
                var vfx = VfxFor(card.Id);
                if (vfx != null) Fill(card, "vfx", p => p.objectReferenceValue == null, p => p.objectReferenceValue = vfx);
            }
            var joe = AssetDatabase.LoadAssetAtPath<PotatoCardData>("Assets/Cards/Units/patates_joe.asset");
            if (joe != null) Fill(joe, "flavorQuote", p => p.stringValue == "", p => p.stringValue = "I'm the real Shady.");
            return filled;

            void Fill(Object card, string field, Func<SerializedProperty, bool> isEmpty, Action<SerializedProperty> set)
            {
                var serialized = new SerializedObject(card);
                var property = serialized.FindProperty(field);
                if (!isEmpty(property)) return;
                set(property);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(card);
                filled++;
            }
        }

        /// <summary>
        /// Puts the Blender model into the projectile prefab that held a coloured orb. The prefab file and its root stay,
        /// so cards that refer to it keep working.
        /// </summary>
        static void ReplaceOrb(string id, Vector3 rotation)
        {
            string path = $"Assets/Prefabs/Projectiles/{id}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return;
            var root = PrefabUtility.LoadPrefabContents(path);
            if (root.transform.Find(id) == null && root.transform.Cast<Transform>().All(c => c.name == "Sphere" || c.name == "Cube"))
            {
                while (root.transform.childCount > 0) Object.DestroyImmediate(root.transform.GetChild(0).gameObject);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>($"{Art}Models/{id}.fbx"), root.transform);
                model.name = id;
                model.transform.localRotation = Quaternion.Euler(rotation) * model.transform.localRotation;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            PrefabUtility.UnloadPrefabContents(root);
        }

        /// <summary>New picture in the same generated file, for cards that still show their placeholder orb.</summary>
        static void PhotographSpells()
        {
            // Otherwise the first picture is taken while its shader still compiles, and comes out black.
            bool async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            Object.DestroyImmediate(PotatoPrefabs.Photograph(() => Object.Instantiate(Load<GameObject>(Art + "Models/ketcap_roketi.fbx")), 64, clear: true));
            foreach (var (id, lift, turn) in new[]
            {
                ("ketcap_roketi", 0.75f, new Vector3(-35, -55, 0)), ("tuz_firtinasi", 0.75f, Vector3.zero),
                ("sifali_kompost", 0.18f, Vector3.zero), ("toprak_ana", 0.2f, Vector3.zero), ("gubre_takviyesi", 0.25f, Vector3.zero)
            })
            {
                string path = $"Assets/Art/Placeholder/Portraits/{id}.png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null || importer.userData == "world") continue;
                var picture = PotatoPrefabs.Photograph(() =>
                {
                    var root = new GameObject("Portrait");
                    var model = Object.Instantiate(Load<GameObject>($"{Art}Models/{id}.fbx"), root.transform);
                    model.transform.localRotation = Quaternion.Euler(turn) * model.transform.localRotation;
                    model.transform.localPosition = Vector3.up * lift;
                    return root;
                }, 512, clear: true);
                File.WriteAllBytes(path, picture.EncodeToPNG());
                Object.DestroyImmediate(picture);
                importer.alphaIsTransparency = true;
                importer.userData = "world";
                importer.SaveAndReimport();
            }
            ShaderUtil.allowAsyncCompilation = async;
        }

        // ---- Spell effects ----

        public static SpellVfx DefaultVfx => VfxAsset("varsayilan", new Look
        {
            Trail = Fade("FFFFFF", "BBBBBB"), Impact = () => ImpactPrefab("ImpactDefault", "FFFFFF", "FFD27A", Star)
        });

        static SpellVfx VfxFor(string id)
        {
            GameObject Cast() => Load<GameObject>($"{Art}Models/{id}.fbx");
            switch (id)
            {
                case "alev_topu":
                    return VfxAsset(id, new Look
                    {
                        FlightTime = 1.35f, Arc = 2.7f, Trail = Fade("FFF2A0", "FF8A1F", "D22A0A"), Width = 0.95f, TrailTime = 0.5f,
                        Flight = FirePrefab, Impact = () => ImpactPrefab("ImpactFire", "FF9A2A", "FFE27A", Flame, 1.9f, smoke: true),
                        Shake = 0.26f, HitStop = 0.11f
                    });
                case "ketcap_roketi":
                    return VfxAsset(id, new Look
                    {
                        FlightTime = 1.05f, Arc = 1.9f, Align = true, Spin = 420, Trail = Fade("FF6A4A", "D6312B", "8E1717"), Width = 0.34f,
                        Flight = () => StreamPrefab("KetchupStream", "D6312B", Drop, 0.13f, 1.3f),
                        Impact = () => ImpactPrefab("ImpactKetchup", "D6312B", "FF7A5C", Drop, 1.2f, gravity: 1.8f), Shake = 0.14f, HitStop = 0.07f
                    });
                case "tuz_firtinasi":
                    return VfxAsset(id, new Look
                    {
                        FlightTime = 1.3f, Arc = 2.2f, Spin = 700, Trail = Fade("FFFFFF", "CFEFF8", "9CCBE0"), Width = 0.6f, TrailTime = 0.55f,
                        Flight = () => StreamPrefab("SaltStream", "FFFFFF", Grain, 0.1f, 0.5f),
                        Impact = () => ImpactPrefab("ImpactSalt", "FFFFFF", "BFE8F5", Grain, 1.8f, gravity: 1), Shake = 0.16f, HitStop = 0.06f
                    });
                case "sifali_kompost":
                    return VfxAsset(id, new Look { Cast = Cast, Impact = () => ImpactPrefab("ImpactHeal", "7BE05A", "D8FFB0", Plus, 0.9f, gravity: -0.5f), Shake = 0, HitStop = 0 });
                case "toprak_ana":
                    return VfxAsset(id, new Look { Cast = Cast, Impact = () => ImpactPrefab("ImpactEarth", "8BC34A", "F2A0B4", Leaf, 1.6f, gravity: -0.15f), Shake = 0.08f, HitStop = 0.03f });
                case "gubre_takviyesi":
                    return VfxAsset(id, new Look { Cast = Cast, Impact = () => ImpactPrefab("ImpactBuff", "FFC83A", "FFF0A0", Star, 1.1f, gravity: -0.6f), Shake = 0.05f, HitStop = 0.03f });
                default: return null; // Your own spells: assign a SpellVfx in the Inspector.
            }
        }

        sealed class Look
        {
            public float FlightTime = 1.15f, Arc = 2.4f, Spin, Width = 0.35f, TrailTime = 0.4f, Shake = 0.14f, HitStop = 0.07f;
            public bool Align;
            public Gradient Trail = Fade("FFFFFF", "FFFFFF");
            public Func<GameObject> Flight, Cast, Impact;
        }

        static SpellVfx VfxAsset(string id, Look look) => AssetWriter.GetOrCreate($"{Vfx}{id}.asset", () =>
        {
            var vfx = ScriptableObject.CreateInstance<SpellVfx>();
            AssetWriter.Set(vfx, ("flightTime", look.FlightTime), ("arcHeight", look.Arc), ("alignToPath", look.Align),
                ("spin", look.Spin), ("trailWidth", look.Width), ("trailTime", look.TrailTime), ("flightEffect", look.Flight?.Invoke()),
                ("castModel", look.Cast?.Invoke()), ("impactEffect", look.Impact?.Invoke()), ("shake", look.Shake), ("hitStop", look.HitStop));
            var serialized = new SerializedObject(vfx);
            serialized.FindProperty("trailColor").gradientValue = look.Trail;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return vfx;
        });

        internal static Gradient Fade(params string[] colors)
        {
            var gradient = new Gradient();
            gradient.SetKeys(colors.Select((c, i) => new GradientColorKey(PotatoPrefabs.Hex(c), i / (colors.Length - 1f))).ToArray(),
                new[] { new GradientAlphaKey(0.95f, 0), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0, 1) });
            return gradient;
        }

        // Particle shapes, drawn like stickers: hard edges, light core. -1..1, negative inside.
        internal static Material Flame => Shape("flame", 0.55f, (x, y) =>
        {
            float width = 0.62f * Mathf.Sqrt(Mathf.Clamp01((y + 0.9f) * 1.6f)) * Mathf.Pow(Mathf.Clamp01((0.95f - y) / 1.75f), 0.8f);
            return Mathf.Max(Mathf.Abs(x + 0.12f * Mathf.Sin(y * 4)) - width, Mathf.Abs(y) - 0.93f);
        });
        internal static Material Puff => Shape("puff", 0, (x, y) =>
            Mathf.Min(Circle(x + 0.3f, y + 0.15f, 0.5f), Mathf.Min(Circle(x - 0.35f, y + 0.1f, 0.45f), Circle(x, y - 0.3f, 0.52f))));
        internal static Material Drop => Shape("drop", 0, (x, y) =>
            Mathf.Min(Circle(x, y + 0.3f, 0.58f), Mathf.Max(Mathf.Abs(x) - 0.5f * Mathf.Clamp01((0.95f - y) / 1.2f), Mathf.Abs(y - 0.3f) - 0.65f)));
        internal static Material Grain => Shape("grain", 0.2f, (x, y) => Mathf.Max(Mathf.Abs(x * 0.9f + y * 0.35f), Mathf.Abs(y * 0.9f - x * 0.35f)) - 0.68f);
        internal static Material Star => Shape("star", 0.6f, (x, y) =>
        {
            float angle = Mathf.Atan2(x, y), r = Mathf.Sqrt(x * x + y * y);
            return r - Mathf.Lerp(0.38f, 0.95f, Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 2)), 5));
        });
        internal static Material Leaf => Shape("leaf_shape", 0, (x, y) => Mathf.Abs(x) - 0.5f * Mathf.Sin(Mathf.Clamp01((y + 0.95f) / 1.9f) * Mathf.PI));
        internal static Material Plus => Shape("plus", 0.3f, (x, y) => Mathf.Min(
            Mathf.Max(Mathf.Abs(x) - 0.27f, Mathf.Abs(y) - 0.85f), Mathf.Max(Mathf.Abs(y) - 0.27f, Mathf.Abs(x) - 0.85f)));
        internal static Material Ring => Shape("shockwave", 0.7f, (x, y) => Mathf.Abs(Mathf.Sqrt(x * x + y * y) - 0.82f) - 0.11f);
        internal static Material Glow => Shape("glow", 1, null);
        public static Material Trail => Shape("trail", 0.35f, (x, y) => Mathf.Abs(y) - 0.92f);

        internal static float Circle(float x, float y, float radius) => Mathf.Sqrt(x * x + y * y) - radius;

        /// <summary>Without a distance function the shape is a soft round glow.</summary>
        internal static Material Shape(string name, float additive, Func<float, float, float> distance)
        {
            const int size = 128;
            var texture = AssetWriter.GetOrCreatePng($"{Art}Textures/fx_{name}.png", () => PlaceholderArt.Draw(size, (px, py) =>
            {
                float x = (px + 0.5f) / size * 2 - 1, y = (py + 0.5f) / size * 2 - 1;
                if (distance == null)
                {
                    float r = Mathf.Clamp01(1 - Mathf.Sqrt(x * x + y * y));
                    return new Color(1, 1, 1, r * r);
                }
                float d = distance(x, y);
                float shade = d > -0.13f ? 0.8f : 1; // Darker edge, as if cut out of paper.
                return new Color(shade, shade, shade, Mathf.Clamp01(0.5f - d * size / 4));
            }), importer =>
            {
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
            });
            return AssetWriter.GetOrCreate($"{Art}Materials/fx_{name}.mat", () =>
            {
                var material = new Material(Shader.Find("PatatesJoe/SpellParticle")) { mainTexture = texture };
                material.SetFloat("_Additive", additive);
                return material;
            });
        }

        internal static ParticleSystem Layer(Transform parent, string name, Material material, float lifeMin, float lifeMax,
            float speedMin, float speedMax, float sizeMin, float sizeMax, Color from, Color to)
        {
            var particles = new GameObject(name).AddComponent<ParticleSystem>();
            particles.transform.SetParent(parent, false);
            var main = particles.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(from, to);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.2f;
            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 0.55f), new Keyframe(0.2f, 1), new Keyframe(1, 0)));
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return particles;
        }

        internal static void Colors(ParticleSystem particles, Gradient gradient)
        {
            var color = particles.colorOverLifetime;
            color.enabled = true;
            color.color = gradient;
        }

        internal static void Spin(ParticleSystem particles)
        {
            var main = particles.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var rotation = particles.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-4, 4);
        }

        internal static void Once(ParticleSystem particles, int count, float gravity)
        {
            var main = particles.main;
            main.loop = false;
            main.gravityModifier = gravity;
            var emission = particles.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });
        }

        /// <summary>The burning potato: licking flames around it, embers and smoke left behind, and a warm glow.</summary>
        static GameObject FirePrefab() => AssetWriter.GetOrCreatePrefab(Effects + "FireStream.prefab", () =>
        {
            var root = new GameObject("FireStream");
            var hot = Fade("FFF6B0", "FF9A1F", "D8260A");

            var glow = Layer(root.transform, "Glow", Glow, 0.25f, 0.35f, 0, 0, 2.6f, 3.2f, new Color(1, 0.5f, 0.12f, 0.5f), new Color(1, 0.62f, 0.2f, 0.5f));
            Rate(glow, 14);
            var glowMain = glow.main;
            glowMain.simulationSpace = ParticleSystemSimulationSpace.Local;

            // Two layers: a big one flying behind, and one that clings to the body.
            var tail = Layer(root.transform, "Flames", Flame, 0.35f, 0.65f, 0.1f, 0.7f, 0.55f, 1.05f, Color.white, Color.white);
            Rate(tail, 85);
            Colors(tail, hot);
            Tilt(tail);
            Rise(tail, 1.4f);
            var body = Layer(root.transform, "Body Flames", Flame, 0.22f, 0.4f, 0.4f, 1.1f, 0.45f, 0.8f, Color.white, Color.white);
            Rate(body, 50);
            Colors(body, hot);
            Tilt(body);
            var bodyShape = body.shape;
            bodyShape.radius = 0.42f;
            var bodyMain = body.main;
            bodyMain.simulationSpace = ParticleSystemSimulationSpace.Local;

            var embers = Layer(root.transform, "Embers", Star, 0.6f, 1.2f, 0.5f, 2, 0.06f, 0.16f, new Color(1, 0.85f, 0.3f), new Color(1, 0.4f, 0.1f));
            Rate(embers, 45);
            Spin(embers);
            var noise = embers.noise;
            noise.enabled = true;
            noise.strength = 0.9f;

            var smoke = Layer(root.transform, "Smoke", Puff, 0.7f, 1.1f, 0.1f, 0.5f, 0.35f, 0.65f, new Color(0.25f, 0.2f, 0.18f, 0.45f), new Color(0.4f, 0.33f, 0.3f, 0.35f));
            Rate(smoke, 14);
            Spin(smoke);
            Rise(smoke, 0.9f);
            smoke.GetComponent<ParticleSystemRenderer>().sortingFudge = 5; // Behind the flames.
            return root;

            static void Tilt(ParticleSystem particles)
            {
                var main = particles.main;
                main.startRotation = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
            }
        });

        internal static void Rate(ParticleSystem particles, float perSecond)
        {
            var emission = particles.emission;
            emission.rateOverTime = perSecond;
        }

        internal static void Rise(ParticleSystem particles, float speed)
        {
            var velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = velocity.z = new ParticleSystem.MinMaxCurve(0);
            velocity.y = new ParticleSystem.MinMaxCurve(speed);
        }

        internal static GameObject StreamPrefab(string name, string color, Material material, float size, float gravity) =>
            AssetWriter.GetOrCreatePrefab($"{Effects}{name}.prefab", () =>
            {
                var root = new GameObject(name);
                var tint = PotatoPrefabs.Hex(color);
                var bits = Layer(root.transform, "Bits", material, 0.45f, 0.8f, 0.3f, 1.3f, size, size * 2.1f, tint, Color.Lerp(tint, Color.white, 0.3f));
                Rate(bits, 70);
                Spin(bits);
                var main = bits.main;
                main.gravityModifier = gravity;
                return root;
            });

        /// <summary>Flash, shockwave, a burst of shapes and optional smoke.</summary>
        internal static GameObject ImpactPrefab(string name, string color, string light, Material bits, float scale = 1, float gravity = 0.4f, bool smoke = false) =>
            AssetWriter.GetOrCreatePrefab($"{Effects}{name}.prefab", () =>
            {
                var root = new GameObject(name);
                Color main = PotatoPrefabs.Hex(color), bright = PotatoPrefabs.Hex(light);

                var flash = Layer(root.transform, "Flash", Glow, 0.18f, 0.24f, 0, 0, 2.6f * scale, 3 * scale, bright, bright);
                Once(flash, 1, 0);

                var wave = Layer(root.transform, "Shockwave", Ring, 0.35f, 0.35f, 0, 0, 2.4f * scale, 2.4f * scale, bright, bright);
                Once(wave, 1, 0);
                var growing = wave.sizeOverLifetime;
                growing.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 0.15f, 0, 4), new Keyframe(1, 1, 0, 0)));
                Colors(wave, Fade(light, color));
                wave.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;

                var burst = Layer(root.transform, "Bits", bits, 0.4f, 0.85f, 2.2f * scale, 5 * scale, 0.14f * scale, 0.34f * scale, main, bright);
                Once(burst, Mathf.RoundToInt(22 + 10 * scale), gravity);
                Spin(burst);
                var drag = burst.limitVelocityOverLifetime;
                drag.enabled = true;
                drag.dampen = 0.12f;
                drag.limit = 0.8f;

                if (smoke)
                {
                    var puffs = Layer(root.transform, "Smoke", Puff, 0.7f, 1.2f, 0.6f, 2, 0.6f, 1.2f, new Color(0.22f, 0.18f, 0.16f, 0.6f), new Color(0.42f, 0.35f, 0.31f, 0.5f));
                    Once(puffs, 14, -0.12f);
                    Spin(puffs);
                    puffs.GetComponent<ParticleSystemRenderer>().sortingFudge = 5;
                }
                return root;
            });
    }
}
