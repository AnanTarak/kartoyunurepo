using System.Collections.Generic;
using PatatesJoe.Arena;
using PatatesJoe.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using static PatatesJoe.EditorTools.UiFactory;

namespace PatatesJoe.EditorTools
{
    // The bottle before the match, the full moon, and their signs on the screen.
    static partial class BattleBuilder
    {
        const string Prefabs = "Assets/Prefabs/Battle/";
        /// <summary>Half size of the grass, and of the dome that stands over it during the moon's show.</summary>
        static readonly Vector2 Grass = new Vector2(7.2f, 8.25f), Dome = new Vector2(8.8f, 9);

        /// <summary>Match scene. False when nothing was missing.</summary>
        internal static bool AddTo(MatchController controller)
        {
            var arena = (ArenaView)Reference(controller, "arena");
            var hud = (MatchHud)Reference(controller, "hud");
            bool changed = false;
            Fill(arena, "style", () => BattleArt.Style());
            Fill(arena, "night", () => AddNight(arena));
            Fill(controller, "bottle", () => AddBottle(arena));
            Fill(controller, "myMoon", () => MoonSign(hud, "playerPlaque", mine: true));
            Fill(controller, "rivalMoon", () => MoonSign(hud, "opponentPlaque", mine: false));
            return changed;

            void Fill(Object target, string field, System.Func<Object> make)
            {
                if (SceneEdit.IsSet(target, field)) return;
                AssetWriter.Set(target, (field, make()));
                changed = true;
            }
        }

        static Object Reference(Object target, string field) => new SerializedObject(target).FindProperty(field).objectReferenceValue;

        // ---- Bottle ----

        static GameObject BottlePrefab() => AssetWriter.GetOrCreatePrefab(Prefabs + "BottleStage.prefab", () =>
        {
            Glass("bottle_glass", "3F7A3A", "0B2A17", "9FD65C");
            Glass("bottle_lip", "5E9A4E", "143A20", "BFE07A");
            BlenderImport.CreateMaterials(Art, stylized: true); // The arena's light, which levels off.
            var stage = new GameObject("Stage").transform;
            Model("barrel_lid", stage);
            var bottle = MatchSceneBuilder.Point(stage, "Bottle", Vector3.zero);
            Model("bottle", bottle);
            return stage.gameObject;

            static void Model(string id, Transform parent)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(BlenderImport.Model(Art, id), parent);
                model.transform.localPosition = Vector3.zero;
            }

            static void Glass(string name, string color, string deep, string through) => AssetWriter.GetOrCreate($"{Art}Materials/{name}.mat", () =>
            {
                var material = new Material(Shader.Find("PatatesJoe/Battle/BottleGlass"));
                material.SetColor("_Color", PotatoPrefabs.Hex(color));
                material.SetColor("_Deep", PotatoPrefabs.Hex(deep));
                material.SetColor("_Through", PotatoPrefabs.Hex(through));
                return material;
            });
        });

        static BottleSpin AddBottle(ArenaView arena)
        {
            var root = MatchSceneBuilder.Point(arena.transform, "Bottle Spin", new Vector3(0, 0.55f, -0.2f));
            var stage = ((GameObject)PrefabUtility.InstantiatePrefab(BottlePrefab(), root)).transform;

            // On a canvas of its own, below the pause menu: the match UI is faded out meanwhile.
            var plate = Image(ScreenCanvas("Bottle Result", order: 5), "First Move", Center, new Vector2(0, 330), new Vector2(760, 120), UiArt.Plate, Coal);
            Stretch(Image(plate.transform, "Line", Center, Vector2.zero, Vector2.zero, UiArt.Plate, Rust).rectTransform, 4);
            Stretch(Image(plate.transform, "Fill", Center, Vector2.zero, Vector2.zero, UiArt.Plate, Night).rectTransform, 8);
            var label = Display(plate.transform, "Label", Center, Vector2.zero, new Vector2(700, 90), "", 60, Cream);
            var group = plate.gameObject.AddComponent<CanvasGroup>();
            group.interactable = group.blocksRaycasts = false;
            group.alpha = 0;

            var spin = root.gameObject.AddComponent<BottleSpin>();
            AssetWriter.Set(spin, ("arenaCamera", Reference(arena, "arenaCamera")), ("audioManager", Reference(arena, "audioManager")),
                ("stage", stage), ("bottle", stage.Find("Bottle")), ("sign", group), ("label", label));
            stage.gameObject.SetActive(false);
            return spin;
        }

        // ---- Full moon ----

        static MoonStyle Moon() => AssetWriter.GetOrCreate("Assets/Cards/_Dolunay.asset", () =>
        {
            var style = ScriptableObject.CreateInstance<MoonStyle>();
            AssetWriter.Set(style, ("shockwave", BattleArt.HowlWave()));
            return style;
        });

        static ArenaNight AddNight(ArenaView arena)
        {
            var night = ((GameObject)PrefabUtility.InstantiatePrefab(NightPrefab(), arena.transform)).GetComponent<ArenaNight>();
            AssetWriter.Set(night, ("arenaCamera", Reference(arena, "arenaCamera")), ("effects", Reference(arena, "effects")),
                ("audioManager", Reference(arena, "audioManager")), ("hitStop", Reference(arena, "hitStop")));
            return night;
        }

        static GameObject NightPrefab() => AssetWriter.GetOrCreatePrefab(Prefabs + "ArenaNight.prefab", () =>
        {
            var root = new GameObject("Arena Night");
            var parts = MatchSceneBuilder.Point(root.transform, "Parts", Vector3.zero);
            var mesh = DomeMesh();
            var sky = Part("Sky", mesh, Painted("night_sky", 3001));
            var hills = Part("Hills", mesh, Painted("night_hills", 3003));
            hills.transform.localScale = new Vector3(0.985f, 1, 0.985f);

            var ground = Part("Mist, Ground", Quad, Mist("mist_ground", 0.55f, 1, 0.075f));
            var low = Part("Mist, Low", Quad, Mist("mist_low", 0.5f, 0, 0.06f));
            var high = Part("Mist, High", Quad, Mist("mist_high", 0.3f, 0, 0.1f));
            Lay(ground, 0.32f, Dome * 2.5f);
            Lay(low, 0.62f, Dome * 2);
            Lay(high, 1.15f, Dome * 2);

            // The disc of the moon covers the stars, its halo only adds light.
            var moon = Part("Moon", Quad, BattleArt.Lit("moon", "moon", "F2F5FF", 0.86f, core: 0.99f, queue: 3002));
            var beam = Part("Beam", Quad, BattleArt.Lit("moonbeam", "shaft", "A9C8FF", 0.6f, queue: 3015));
            var pivot = MatchSceneBuilder.Point(parts, "Beam Foot", Vector3.zero);
            beam.transform.SetParent(pivot, false);
            beam.transform.localPosition = new Vector3(0, 5.2f, 1.1f); // Behind the wolf: it stands in the light, not in haze.
            beam.transform.localScale = new Vector3(5, 11, 1);
            var glints = new Renderer[2];
            for (int i = 0; i < 2; i++)
            {
                glints[i] = Part("Glint " + i, Quad, BattleArt.Lit("eye_glint", "glint", "FFE48A", 1.8f, queue: 3040));
                glints[i].transform.localScale = Vector3.one * 1.3f;
            }

            var night = root.AddComponent<ArenaNight>();
            AssetWriter.Set(night, ("style", Moon()), ("parts", parts.gameObject), ("dome", new Object[] { sky, hills }),
                ("mist", new Object[] { ground, low, high }), ("moon", moon), ("beam", beam), ("beamFoot", pivot), ("glints", glints), ("fireflies", Fireflies(parts)));
            parts.gameObject.SetActive(false);
            return root;

            Renderer Part(string name, Mesh shape, Material material)
            {
                var part = PlaceholderArt.Shape(parts, shape, Vector3.zero, Vector3.one, material);
                part.name = name;
                var renderer = part.GetComponent<Renderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                return renderer;
            }

            static void Lay(Renderer part, float height, Vector2 size)
            {
                part.transform.localPosition = Vector3.up * height;
                part.transform.localRotation = Quaternion.Euler(90, 0, 0);
                part.transform.localScale = new Vector3(size.x, size.y, 1);
            }
        });

        static Mesh Quad => Resources.GetBuiltinResource<Mesh>("Quad.fbx");

        static Material Painted(string picture, int queue) => AssetWriter.GetOrCreate($"{Art}Materials/{picture}.mat", () =>
            new Material(Shader.Find("PatatesJoe/Battle/NightDome")) { mainTexture = BattleArt.Picture(picture, TextureWrapMode.Repeat), renderQueue = queue });

        static Material Mist(string name, float density, float wall, float tiling) => AssetWriter.GetOrCreate($"{Art}Materials/{name}.mat", () =>
        {
            var material = new Material(Shader.Find("PatatesJoe/Battle/GroundMist")) { mainTexture = BattleArt.Picture("mist", TextureWrapMode.Repeat, color: false) };
            material.SetFloat("_Density", density);
            material.SetFloat("_Wall", wall);
            material.SetFloat("_Tiling", tiling);
            material.SetVector("_Half", Grass);
            return material;
        });

        static ParticleSystem Fireflies(Transform parent)
        {
            var flies = WorldArt.Layer(parent, "Fireflies", WorldArt.Glow, 3, 5.5f, 0.05f, 0.25f, 0.16f, 0.3f, PotatoPrefabs.Hex("D8FF7A"), PotatoPrefabs.Hex("FFE27A"));
            WorldArt.Rate(flies, 6.5f);
            flies.transform.localPosition = Vector3.up * 1.3f;
            var main = flies.main;
            main.playOnAwake = false;
            var shape = flies.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(Grass.x * 1.9f, 1.7f, Grass.y * 1.9f);
            var noise = flies.noise;
            noise.enabled = true;
            noise.strength = 0.5f;
            noise.frequency = 0.4f;
            // They blink.
            var size = flies.sizeOverLifetime;
            size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.15f, 1), new Keyframe(0.35f, 0.25f), new Keyframe(0.55f, 1), new Keyframe(0.75f, 0.3f), new Keyframe(0.87f, 0.9f), new Keyframe(1, 0)));
            return flies;
        }

        /// <summary>
        /// A rounded rectangle with straight walls that close far above. U runs twice around, 0.5 is straight ahead; V is the
        /// way along the wall.
        /// </summary>
        static Mesh DomeMesh() => AssetWriter.GetOrCreate(Art + "Models/night_dome.asset", () =>
        {
            const int around = 96, wall = 4, roof = 10;
            const float straight = 6, top = 5, painted = 12, corner = 0.44f;
            var ring = new Vector2[around + 1];
            var way = new float[around + 1];
            for (int i = 0; i <= around; i++)
            {
                float a = 2 * Mathf.PI * i / around;
                ring[i] = new Vector2(Mathf.Sign(Mathf.Sin(a)) * Mathf.Pow(Mathf.Abs(Mathf.Sin(a)), corner) * Dome.x, Mathf.Sign(Mathf.Cos(a)) * Mathf.Pow(Mathf.Abs(Mathf.Cos(a)), corner) * Dome.y);
                if (i > 0) way[i] = way[i - 1] + Vector2.Distance(ring[i], ring[i - 1]);
            }
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            for (int row = 0; row <= wall + roof; row++)
            {
                float a = Mathf.Max(0, row - wall) * Mathf.PI / 2 / roof;
                float height = row <= wall ? straight * row / wall : straight + top * Mathf.Sin(a);
                float length = row <= wall ? height : straight + a * (top + Dome.x) / 2;
                for (int i = 0; i <= around; i++)
                {
                    var edge = ring[i] * Mathf.Cos(a);
                    vertices.Add(new Vector3(edge.x, height, edge.y));
                    uv.Add(new Vector2(0.5f + 2 * way[i] / way[around], length / painted));
                }
            }
            for (int row = 0; row < wall + roof; row++)
                for (int i = 0; i < around; i++)
                {
                    int a = row * (around + 1) + i, b = a + around + 1;
                    triangles.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b }); // Clockwise, seen from outside.
                }
            var mesh = new Mesh { name = "night_dome" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        });

        /// <summary>Right of the plaque: the moon, its name, and under the pointer what it means.</summary>
        static MoonSign MoonSign(MatchHud hud, string plaqueField, bool mine)
        {
            var plaque = ((PlayerPlaque)Reference(hud, plaqueField)).Rect;
            var corner = new Vector2(0, mine ? 0 : 1);
            var root = Image(hud.transform, mine ? "Player Moon" : "Opponent Moon", corner, Vector2.zero, new Vector2(150, 60), UiArt.Plate, new Color(0.07f, 0.1f, 0.22f, 0.94f), raycast: true);
            root.rectTransform.pivot = new Vector2(0, 0.5f);
            root.rectTransform.anchoredPosition = plaque.anchoredPosition + new Vector2(plaque.rect.width + 14, (mine ? 1 : -1) * plaque.rect.height / 2);
            root.transform.SetSiblingIndex(plaque.GetSiblingIndex() + 1);
            Image(root.transform, "Moon", new Vector2(0, 0.5f), new Vector2(31, 0), new Vector2(46, 46), Picture("Frames/moon"), Color.white);
            Display(root.transform, "Label", new Vector2(0, 0.5f), new Vector2(98, 0), new Vector2(86, 34), "Dolunay", 21, new Color(0.84f, 0.92f, 1), TextAnchor.MiddleLeft);

            var tip = Image(root.transform, "Tip", new Vector2(0, mine ? 1 : 0), new Vector2(0, mine ? 10 : -10), new Vector2(400, 116), UiArt.Plate, Coal);
            tip.rectTransform.pivot = new Vector2(0, mine ? 0 : 1);
            var above = tip.gameObject.AddComponent<Canvas>(); // The hand is drawn later, and lies close by.
            above.overrideSorting = true;
            above.sortingOrder = 1;
            Stretch(Image(tip.transform, "Line", Center, Vector2.zero, Vector2.zero, UiArt.Plate, new Color(0.45f, 0.6f, 0.95f)).rectTransform, 4);
            Stretch(Image(tip.transform, "Fill", Center, Vector2.zero, Vector2.zero, UiArt.Plate, new Color(Night.r, Night.g, Night.b, 1)).rectTransform, 7);
            var text = Label(tip.transform, "Text", Center, Vector2.zero, Vector2.zero, "", 21, Cream, TextAnchor.MiddleLeft);
            Stretch(text.rectTransform, 18);
            text.fontStyle = FontStyle.Normal;

            var sign = root.gameObject.AddComponent<MoonSign>();
            AssetWriter.Set(sign, ("tip", tip.gameObject), ("tipLabel", text));
            tip.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
            return sign;
        }
    }
}
