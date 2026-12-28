using System;
using PatatesJoe.Arena;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static PatatesJoe.EditorTools.WorldArt;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// Entrances of upgraded units, dodge and splash: effect prefabs and the <see cref="BattleStyle"/> that puts them together.
    /// Pictures come from build_night.py.
    /// </summary>
    static class BattleArt
    {
        const string Prefabs = "Assets/Prefabs/Battle/";
        const string Night = BattleBuilder.Art + "Night/";

        internal static BattleStyle Style() => AssetWriter.GetOrCreate("Assets/Cards/_SahneEfektleri.asset", () =>
        {
            var style = ScriptableObject.CreateInstance<BattleStyle>();
            AssetWriter.Set(style, ("entrances.Array.size", 4), ("splash", SplashFire()));
            // The first stays as every unit has always come in.
            AssetWriter.Set(style, ("entrances.Array.data[0].dropHeight", 4f), ("entrances.Array.data[0].dropSeconds", 0.3f), ("entrances.Array.data[0].squash", 0.3f));
            Entrance(1, 5, 0.27f, 0.4f, LandDust(), 0.09f, 0.02f, null);
            Entrance(2, 6, 0.25f, 0.45f, LandSilver(), 0.16f, 0.05f, Ring("GroundRingSilver", "C9DCF2", 0.5f, null));
            Entrance(3, 9, 0.24f, 0.55f, LandGold(), 0.3f, 0.1f, Ring("GroundRingGold", "FFC94A", 0.75f, "FFE9A0"));
            AssetWriter.Set(style, ("entrances.Array.data[3].herald", Shaft()), ("entrances.Array.data[3].heraldSeconds", 0.45f));
            return style;

            void Entrance(int i, float height, float seconds, float squash, GameObject landing, float shake, float hitStop, GameObject ring)
            {
                string at = $"entrances.Array.data[{i}].";
                AssetWriter.Set(style, (at + "dropHeight", height), (at + "dropSeconds", seconds), (at + "squash", squash), (at + "landing", landing),
                    (at + "shake", shake), (at + "hitStop", hitStop), (at + "ring", ring));
            }
        });

        // ---- Materials with a picture of build_night.py ----

        internal static Texture2D Picture(string name, TextureWrapMode wrap = TextureWrapMode.Clamp, bool color = true)
        {
            string path = Night + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.wrapMode != wrap || !importer.alphaIsTransparency || importer.sRGBTexture != color)
            {
                importer.wrapMode = wrap;
                importer.alphaIsTransparency = true;
                importer.sRGBTexture = color;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return BlenderImport.Load<Texture2D>(path);
        }

        internal static Material Lit(string name, string picture, string tint, float boost, float core = 1.01f, int queue = 3010) =>
            AssetWriter.GetOrCreate($"{BattleBuilder.Art}Materials/{name}.mat", () =>
            {
                var material = new Material(Shader.Find("PatatesJoe/Battle/Light")) { mainTexture = Picture(picture), renderQueue = queue };
                material.SetColor("_Tint", PotatoPrefabs.Hex(tint));
                material.SetFloat("_Boost", boost);
                material.SetFloat("_Core", core);
                return material;
            });

        static GameObject Prefab(string name, Action<Transform> build) => AssetWriter.GetOrCreatePrefab($"{Prefabs}{name}.prefab", () =>
        {
            var root = new GameObject(name);
            build(root.transform);
            return root;
        });

        // ---- Entrances ----

        static GameObject LandDust() => Prefab("LandDust", root =>
        {
            Around(root, "Dust", Puff, 20, 1.6f, 3.4f, 0.32f, 0.66f, "D9C39A", "A98E63", -0.04f);
            Around(root, "Grass", Leaf, 12, 1.5f, 3.2f, 0.1f, 0.2f, "8DB548", "4F7F2C", 0.9f, 35);
        });

        static GameObject LandSilver() => Prefab("LandSilver", root =>
        {
            Flash(root, "DCEBFF", 2.6f);
            Wave(root, "Ring", 4.4f, 0.5f, 0, "F2F8FF", "7FA8E0");
            Wave(root, "Second Ring", 3, 0.45f, 0.12f, "FFFFFF", "9FC4F2");
            Around(root, "Dust", Puff, 18, 1.8f, 3.8f, 0.3f, 0.62f, "D9D2C2", "9C9484", -0.04f);
            Around(root, "Sparks", Star, 22, 2, 4.6f, 0.12f, 0.27f, "FFFFFF", "9FC4F2", 0.9f, 55);
        });

        static GameObject LandGold() => Prefab("LandGold", root =>
        {
            Flash(root, "FFE08A", 4.4f);
            Wave(root, "Shockwave", 8.5f, 0.6f, 0, "FFF6CF", "FF9E1F");
            Wave(root, "Second Wave", 5.6f, 0.55f, 0.1f, "FFFFFF", "FFC23A");
            Around(root, "Dust", Puff, 26, 2.6f, 5.6f, 0.4f, 0.85f, "E6CE9A", "A58550", -0.05f);
            Around(root, "Grass", Leaf, 26, 3, 6.4f, 0.12f, 0.26f, "A6CE58", "4F7F2C", 0.8f, 24); // The wave tears it up on its way.
            Around(root, "Sparks", Star, 40, 2.6f, 6.6f, 0.13f, 0.34f, "FFF3B0", "FFA51F", 1, 62);
            var embers = Around(root, "Motes", Glow, 22, 0.4f, 1.3f, 0.14f, 0.3f, "FFE9A0", "FFB52E", -0.16f, 70);
            var main = embers.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
        });

        /// <summary>Light that falls on the slot before a unit of the highest level comes down in it.</summary>
        static GameObject Shaft() => Prefab("HeraldShaft", root =>
        {
            var material = AssetWriter.GetOrCreate(BattleBuilder.Art + "Materials/shaft.mat", () =>
            {
                var made = new Material(Shader.Find("PatatesJoe/SpellParticle")) { mainTexture = Picture("shaft") };
                made.SetFloat("_Additive", 1);
                made.SetFloat("_Boost", 1.5f);
                return made;
            });
            var beam = Still(Layer(root, "Shaft", material, 1.15f, 1.15f, 0, 0, 1, 1, Color.white, Color.white));
            Once(beam, 1, 0);
            var main = beam.main;
            main.startSize3D = true;
            main.startSizeX = 3.1f;
            main.startSizeY = 9.5f;
            main.startSizeZ = 1;
            var size = beam.sizeOverLifetime;
            size.separateAxes = true;
            size.x = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 0.1f), new Keyframe(0.22f, 1), new Keyframe(0.6f, 0.9f), new Keyframe(1, 0)));
            size.y = size.z = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Constant(0, 1, 1));
            Colors(beam, Fade("FFF6D0", "FFD15A", "FFB52E"));
            var renderer = beam.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.VerticalBillboard;
            renderer.pivot = new Vector3(0, 0.5f, 0);

            Wave(root, "Call", 2.8f, 0.5f, 0, "FFF3B0", "FFB52E", closing: true);
            var motes = Layer(root, "Motes", Star, 0.4f, 0.75f, 0, 0, 0.1f, 0.22f, PotatoPrefabs.Hex("FFF3B0"), PotatoPrefabs.Hex("FFB52E"));
            Once(motes, 16, 0.9f);
            Spin(motes);
            var shape = motes.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = Vector3.up * 2.6f;
            shape.scale = new Vector3(1.3f, 2.6f, 1.3f);
        });

        /// <summary>Thrown outwards along the ground, or up by some degrees.</summary>
        static ParticleSystem Around(Transform root, string name, Material shape, int count, float slow, float fast, float small, float large,
            string light, string dark, float gravity, float up = 6)
        {
            var bits = Layer(root, name, shape, 0.4f, 0.85f, slow, fast, small, large, PotatoPrefabs.Hex(dark), PotatoPrefabs.Hex(light));
            Once(bits, count, gravity);
            Spin(bits);
            var from = bits.shape;
            from.shapeType = ParticleSystemShapeType.Cone;
            from.rotation = new Vector3(-90, 0, 0);
            from.angle = 90 - up;
            from.radius = 0.45f;
            from.radiusThickness = 0.3f;
            var drag = bits.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.dampen = 0.09f;
            drag.limit = 0.6f;
            return bits;
        }

        static void Flash(Transform root, string color, float size)
        {
            var tint = PotatoPrefabs.Hex(color);
            var flash = Still(Layer(root, "Flash", Glow, 0.2f, 0.24f, 0, 0, size, size, tint, tint));
            flash.transform.localPosition = Vector3.up * 0.3f;
            Once(flash, 1, 0);
        }

        /// <summary>A ring that opens over the ground. Closing: it draws in instead.</summary>
        static void Wave(Transform root, string name, float size, float seconds, float delay, string light, string color, bool closing = false)
        {
            var wave = Still(Layer(root, name, WorldArt.Ring, seconds, seconds, 0, 0, size, size, Color.white, Color.white));
            wave.transform.localPosition = Vector3.up * 0.06f;
            Once(wave, 1, 0);
            var main = wave.main;
            main.startDelay = delay;
            var growing = wave.sizeOverLifetime;
            growing.size = new ParticleSystem.MinMaxCurve(1, closing
                ? new AnimationCurve(new Keyframe(0, 1), new Keyframe(1, 0.2f))
                : new AnimationCurve(new Keyframe(0, 0.12f, 0, 3.4f), new Keyframe(1, 1, 0, 0)));
            Colors(wave, Fade(light, color));
            wave.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        }

        /// <summary>Born exactly at its place.</summary>
        static ParticleSystem Still(ParticleSystem particles)
        {
            var shape = particles.shape;
            shape.enabled = false;
            return particles;
        }

        /// <summary>Around the feet of a unit that has come this far. Quiet: it is there all match long.</summary>
        static GameObject Ring(string name, string color, float alpha, string motes) => Prefab(name, root =>
        {
            var material = Lit(name, "ground_ring", color, 1.2f * alpha);
            var ring = PlaceholderArt.Shape(root, PrimitiveType.Quad, Vector3.zero, Vector3.one * 1.72f, material, new Vector3(90, 0, 0));
            ring.name = "Ring";
            ring.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            root.gameObject.AddComponent<GroundRing>();
            if (motes == null) return;
            var tint = PotatoPrefabs.Hex(motes);
            var sparks = Layer(root, "Motes", Star, 1.2f, 2, 0, 0, 0.05f, 0.1f, tint, tint);
            Rate(sparks, 2.2f);
            Rise(sparks, 0.35f);
            var shape = sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.rotation = new Vector3(-90, 0, 0);
            shape.radius = 0.7f;
            shape.radiusThickness = 0.1f;
        });

        // ---- The bomb's attack ----

        static SpellVfx SplashFire() => AssetWriter.GetOrCreate("Assets/Cards/SpellVfx/sicrayan_ates.asset", () =>
        {
            var vfx = ScriptableObject.CreateInstance<SpellVfx>();
            AssetWriter.Set(vfx, ("flightTime", 0.3f), ("arcHeight", 2.2f), ("trailWidth", 0.5f), ("trailTime", 0.3f), ("castModel", Spark()),
                ("impactEffect", ImpactPrefab("SplashFire", "FF8A2A", "FFE27A", Flame, 0.72f)), ("shake", 0.07f), ("hitStop", 0.02f));
            var serialized = new SerializedObject(vfx);
            serialized.FindProperty("trailColor").gradientValue = Fade("FFF2A0", "FF8A1F", "D22A0A");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return vfx;
        });

        static GameObject Spark() => Prefab("SplashSpark", root =>
        {
            var fire = Layer(root, "Flames", Flame, 0.2f, 0.36f, 0.1f, 0.5f, 0.5f, 0.85f, Color.white, Color.white);
            Rate(fire, 90);
            Colors(fire, Fade("FFF6B0", "FF9A1F", "D8260A"));
            var glow = Still(Layer(root, "Glow", Glow, 0.1f, 0.14f, 0, 0, 1.6f, 1.9f, new Color(1, 0.6f, 0.2f), new Color(1, 0.75f, 0.35f)));
            Rate(glow, 26);
            var main = glow.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.prewarm = true; // The flight is short.
        });

        // ---- Full moon ----

        /// <summary>Cold rings that roll over the grass from the howling wolf.</summary>
        internal static GameObject HowlWave() => Prefab("HowlWave", root =>
        {
            root.localScale = Vector3.one * 1.45f;
            for (int i = 0; i < 3; i++) Wave(root, "Wave " + i, 7 + 2.4f * i, 0.75f, 0.16f * i, "FFFFFF", "6F9BF0");
            Around(root, "Leaves", Leaf, 22, 3, 6, 0.12f, 0.25f, "7F9CC4", "2E4A78", 0.7f, 26);
        });
    }
}
