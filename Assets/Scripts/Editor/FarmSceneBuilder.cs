using System.Linq;
using PatatesJoe.Audio;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static PatatesJoe.EditorTools.MatchSceneBuilder;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// B: farm, dialogue, name. Adds what is missing; running it again changes nothing. Here is the field itself: scenery from
    /// BlenderSource/build_farm.py, the walls around it, the player and Joe. X to the right, Z the way the player looks at
    /// first. Models and materials are in FarmSceneBuilder.Art.cs, screens in .Ui.cs, what is said in .Dialogue.cs.
    /// </summary>
    static partial class FarmSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Farm.unity";
        const int IgnoreRaycast = 2;

        // The same numbers as in build_farm.py.
        static readonly Rect Yard = Rect.MinMaxRect(-9.5f, -10, 8.5f, 10);
        static readonly Vector3 HouseAt = new Vector3(-9.6f, 0, 6.2f), Start = new Vector3(1, 0, -8), JoeAt = new Vector3(2.6f, 0, 2.4f), ScarecrowAt = new Vector3(5.75f, 0, 5.6f);
        const float HouseTurn = 0.85f, HouseScale = 2.05f, RowWidth = 1.15f;

        /// <summary>Furrows (number of the furrow, Z) and the grass beside the way.</summary>
        static readonly (int furrow, float z)[] InTheField = { (-1, -2.6f), (0, -3.2f), (0, 0.6f), (1, -1.4f), (1, 6.4f), (2, -3), (3, -0.6f), (3, 3.4f), (4, -2.2f), (5, 1.2f), (-2, 5.4f), (-1, 7.4f) };
        static readonly Vector2[] BesideTheWay = { new Vector2(-0.6f, -5.7f), new Vector2(-6.6f, -2.2f), new Vector2(3.6f, -7.2f) };

        internal static void Install()
        {
            Art();
            Dialogues();
            _ = BoxPrefab;
            _ = PotatoPrefab;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) Build();
            SceneEdit.InScene(ScenePath, AddWanderersTo);
        }

        static void Build()
        {
            var before = EditorSceneManager.GetSceneManagerSetup();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Farm").transform;
            var scenery = BuildScenery(root);
            BuildLight(root);
            BuildWalls(root);
            var walker = BuildWalker(root);
            var joe = BuildJoe(root, scenery);
            var potatoes = BuildPotatoes(root, scenery);
            var door = Point(root, "Door", ByHouse(0, 1.42f * HouseScale));
            BuildUi(walker, joe, potatoes, door);
            ProjectSetup.AddMusic(MusicTrack.Menu);
            AssetWriter.EnsureFolder(ScenePath);
            EditorSceneManager.SaveScene(scene, ScenePath);
            if (before.Any(s => s.path != "")) EditorSceneManager.RestoreSceneManagerSetup(before.Where(s => s.path != "").ToArray());
            Debug.Log($"Mashed!: {ScenePath} hazır.");
        }

        /// <summary>A place along the front of the house, and out of it, in metres.</summary>
        static Vector3 ByHouse(float along, float away)
        {
            float c = Mathf.Cos(HouseTurn), s = Mathf.Sin(HouseTurn);
            return HouseAt + new Vector3(c * along + s * away, 0, s * along - c * away);
        }

        static Transform BuildScenery(Transform root)
        {
            var scenery = Point(root, "Scenery", Vector3.zero);
            foreach (string model in Models.Where(m => m != Potato))
            {
                var part = (GameObject)PrefabUtility.InstantiatePrefab(BlenderImport.Load<GameObject>($"{ArtFolder}Models/{model}.fbx"), scenery);
                part.name = model;
                part.transform.localRotation = Turned * part.transform.localRotation;
                bool shadow = model == "farm_trees" || model == "farm_yard" || model == "farm_plants";
                foreach (var renderer in part.GetComponentsInChildren<Renderer>())
                {
                    renderer.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    renderer.receiveShadows = model != "farm_sky";
                    if (model != "farm_grass") GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, StaticEditorFlags.BatchingStatic);
                }
            }
            // Smoke from the chimney, and seeds in the low sun.
            var smoke = WorldArt.Layer(Point(scenery, "Chimney Smoke", ByHouse(0.85f * HouseScale, -0.35f * HouseScale) + Vector3.up * 7.05f), "Smoke",
                WorldArt.Puff, 5, 8, 0.1f, 0.3f, 0.5f, 1.1f, new Color(1, 0.96f, 0.9f, 0.4f), new Color(0.92f, 0.9f, 0.88f, 0.3f));
            WorldArt.Rate(smoke, 1.6f);
            WorldArt.Rise(smoke, 0.6f);
            WorldArt.Colors(smoke, WorldArt.Fade("FFF4E4", "DDD8D2"));
            var seeds = WorldArt.Layer(Point(scenery, "Floating Seeds", new Vector3(0, 1.6f, 0)), "Seeds",
                WorldArt.Glow, 6, 11, 0.05f, 0.22f, 0.02f, 0.045f, new Color(1, 0.95f, 0.75f, 0.9f), new Color(1, 0.88f, 0.55f, 0.7f));
            WorldArt.Rate(seeds, 7);
            var shape = seeds.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(18, 2.6f, 20);
            foreach (var particles in new[] { smoke, seeds })
            {
                var main = particles.main;
                main.prewarm = true;
            }
            foreach (var part in scenery.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = IgnoreRaycast;
            return scenery;
        }

        static void BuildLight(Transform root)
        {
            // From behind the right shoulder, like the painted light on the mountains, but higher: the trees there are tall.
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(root, false);
            sun.type = LightType.Directional;
            sun.color = new Color(1, 0.92f, 0.76f);
            sun.intensity = 1.75f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.86f;
            sun.transform.rotation = Quaternion.LookRotation(-new Vector3(0.55f, 0.74f, -0.42f));
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.6f, 0.6f, 0.65f);
            RenderSettings.fog = false; // The haze is painted.
        }

        // ---- What holds the player ----

        static void BuildWalls(Transform root)
        {
            var walls = Point(root, "Walls", Vector3.zero);
            Block("Floor", new Vector3(Yard.center.x, -0.5f, Yard.center.y), new Vector3(60, 1, 60));
            const float thick = 0.3f, fence = 1.2f, high = 8;
            // The fence stands on the line. Behind it an invisible wall, for nobody shall get over it in any way.
            foreach (var (name, x, z, along) in new[] { ("Left", Yard.xMin, Yard.center.y, false), ("Right", Yard.xMax, Yard.center.y, false), ("Front", Yard.center.x, Yard.yMax, true), ("Back", Yard.center.x, Yard.yMin, true) })
            {
                float length = (along ? Yard.width : Yard.height) + 4;
                var size = along ? new Vector3(length, 1, thick) : new Vector3(thick, 1, length);
                var outside = along ? new Vector3(0, 0, Mathf.Sign(z - Yard.center.y)) : new Vector3(Mathf.Sign(x - Yard.center.x), 0, 0);
                Block("Fence " + name, new Vector3(x, fence / 2, z), Vector3.Scale(size, new Vector3(1, fence, 1)));
                Block("Wall " + name, new Vector3(x, high / 2, z) + outside * 0.5f, Vector3.Scale(size, new Vector3(1, high, 1)) + new Vector3(Mathf.Abs(outside.x), 0, Mathf.Abs(outside.z)));
            }
            var turn = Quaternion.Euler(0, -HouseTurn * Mathf.Rad2Deg, 0);
            Block("House", HouseAt + Vector3.up * 3, new Vector3(3.05f, 0, 2.3f) * HouseScale + Vector3.up * 6, turn);
            Block("Pots", ByHouse(2, 2.62f) + Vector3.up * 0.5f, new Vector3(2.5f, 1, 0.5f), turn);
            Block("Barrels", ByHouse(-1.95f, 2.72f) + Vector3.up * 0.5f, new Vector3(1.8f, 1, 0.8f), turn);
            Block("Scarecrow", ScarecrowAt + Vector3.up, new Vector3(0.6f, 2, 0.6f));

            void Block(string name, Vector3 at, Vector3 size, Quaternion rotation = default)
            {
                var block = Point(walls, name, at);
                if (rotation != default) block.localRotation = rotation;
                block.gameObject.AddComponent<BoxCollider>().size = size;
            }
        }

        static FarmWalker BuildWalker(Transform root)
        {
            var body = Point(root, "Player", Start + Vector3.up * 0.05f);
            body.rotation = Quaternion.Euler(0, -5, 0);
            var controller = body.gameObject.AddComponent<CharacterController>();
            (controller.height, controller.radius, controller.center) = (1.5f, 0.3f, Vector3.up * 0.8f);
            (controller.stepOffset, controller.slopeLimit, controller.minMoveDistance) = (0.2f, 40, 0);
            // Eyes of somebody who saves pocket money for pots.
            var eye = Point(body, "Eye", Vector3.up * 1.42f);
            var camera = eye.gameObject.AddComponent<Camera>();
            eye.gameObject.AddComponent<AudioListener>();
            eye.tag = "MainCamera";
            camera.fieldOfView = 62;
            camera.nearClipPlane = 0.06f;
            camera.farClipPlane = 600;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.91f, 0.79f, 0.6f);
            var walker = body.gameObject.AddComponent<FarmWalker>();
            AssetWriter.Set(walker, ("eye", eye));
            foreach (var part in body.GetComponentsInChildren<Transform>()) part.gameObject.layer = IgnoreRaycast;
            return walker;
        }

        // ---- Potatoes ----

        static FarmJoe BuildJoe(Transform root, Transform scenery)
        {
            var place = Point(root, "Patates Joe", JoeAt + Vector3.up * HeightsAt(scenery, new Vector2(JoeAt.x, JoeAt.z))[0]);
            place.rotation = Quaternion.LookRotation(new Vector3(Start.x - JoeAt.x, 0, Start.z - JoeAt.z));
            var model = (GameObject)PrefabUtility.InstantiatePrefab(BlenderImport.Load<GameObject>("Assets/Prefabs/Potatoes/patates_joe.prefab"), place);
            model.transform.localScale *= 0.68f;
            var body = place.gameObject.AddComponent<CapsuleCollider>();
            (body.radius, body.height, body.center) = (0.36f, 1.2f, Vector3.up * 0.6f);
            foreach (var part in place.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = IgnoreRaycast;
            var joe = place.gameObject.AddComponent<FarmJoe>();
            AssetWriter.Set(joe, ("model", model.transform));
            return joe;
        }

        static FarmPotato[] BuildPotatoes(Transform root, Transform scenery)
        {
            var group = Point(root, "Potatoes", Vector3.zero);
            var places = InTheField.Select(p => new Vector2((p.furrow + 0.5f) * RowWidth, p.z)).Concat(BesideTheWay).ToArray();
            var heights = HeightsAt(scenery, places);
            return places.Select((place, i) =>
            {
                var potato = (GameObject)PrefabUtility.InstantiatePrefab(PotatoPrefab, group);
                potato.name = "Potato " + (i + 1);
                potato.transform.localPosition = new Vector3(place.x, heights[i] - 0.01f, place.y);
                potato.transform.localRotation = Quaternion.Euler(0, i * 67, 0);
                potato.transform.localScale = Vector3.one * (0.95f + i % 4 * 0.09f);
                return potato.GetComponent<FarmPotato>();
            }).ToArray();
        }

        /// <summary>Of the modelled earth, which nobody walks on: the floor below the feet is level.</summary>
        static float[] HeightsAt(Transform scenery, params Vector2[] points)
        {
            var ground = scenery.Find("farm_ground").GetComponentInChildren<MeshFilter>().gameObject.AddComponent<MeshCollider>();
            Physics.SyncTransforms();
            var heights = points.Select(p => ground.Raycast(new Ray(new Vector3(p.x, 10, p.y), Vector3.down), out var hit, 20) ? hit.point.y : 0).ToArray();
            Object.DestroyImmediate(ground);
            return heights;
        }
    }
}
