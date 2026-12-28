using System.Linq;
using PatatesJoe.Arena;
using PatatesJoe.Audio;
using PatatesJoe.Data;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using static PatatesJoe.EditorTools.UiFactory;

namespace PatatesJoe.EditorTools
{
    /// <summary>Builds a playable match scene: tavern table, grassy arena, 3D cards and the UI around them.</summary>
    public static partial class MatchSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Match.unity";
        const string Prefabs = "Assets/Prefabs/UI/";
        const int Slots = 4;
        const float SlotSpacing = 3.3f;

        static readonly Vector2 CardSize = new Vector2(150, 210);
        /// <summary>One card pixel in world units: a card on the table is 1.5 x 2.1.</summary>
        const float CardUnit = 0.01f;

        // Must match build_world.py.
        const float TableTop = -0.35f;
        const float RestTilt = 30, RestHeight = 0.75f;
        const float PlayerSlotZ = -5, OpponentSlotZ = 4.6f;

        /// <summary>Potatoes, their pedestals and effects. The arena is long, so everything on it is larger.</summary>
        const float UnitScale = 1.45f;
        // Cards on the table. The far row is larger, so that both rows can be read.
        const float PlayerRowZ = -10.3f, OpponentRowZ = 10.5f, PlayerCardScale = 1.45f, OpponentCardScale = 1.75f;

        /// <summary>Blender scenery is laid out like the scene but exported facing the other way.</summary>
        internal static readonly Quaternion Turned = Quaternion.Euler(0, 180, 0);

        [MenuItem("Mashed!/2. Maç Sahnesini Kur", priority = 2)]
        public static void Build()
        {
            if (!Application.isBatchMode)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
                    !EditorUtility.DisplayDialog("Maç sahnesi zaten var",
                        ScenePath + " baştan kurulacak. Sahnede elle yaptığın değişiklikler silinir.", "Baştan kur", "Vazgeç"))
                    return;
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            }

            SampleCardGenerator.Generate();
            WorldArt.Connect();
            PubArt.Connect();
            var kept = MatchSettings.ReadFrom(ScenePath);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var arenaCamera = BuildCameraAndLight();
            var arena = BuildArena(arenaCamera);
            var controller = BuildUi(arena, arenaCamera.GetComponent<Camera>());
            kept.ApplyTo(controller);
            PubArt.Place();
            ProjectSetup.AddMusic(MusicTrack.Match);

            AssetWriter.EnsureFolder(ScenePath);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"Mashed!: {ScenePath} hazır. Play'e basabilirsin.");
        }

        // ---- 3D ----

        static ArenaCamera BuildCameraAndLight()
        {
            var cameraObject = new GameObject("Arena Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            // The eyes of someone standing at the table: close, not high. Moving back means narrowing designFov below.
            cameraObject.transform.position = new Vector3(0, 15.4f, -30.8f);
            cameraObject.transform.rotation = Quaternion.Euler(27.5f, 0, 0);
            var camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.09f, 0.06f, 0.05f);
            camera.farClipPlane = 200;

            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1, 0.94f, 0.83f);
            light.intensity = 1.5f;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(55, -35, 0);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.52f, 0.5f, 0.47f);
            var arenaCamera = cameraObject.AddComponent<ArenaCamera>();
            AssetWriter.Set(arenaCamera, ("designFov", 44f));
            return arenaCamera;
        }

        static ArenaView BuildArena(ArenaCamera arenaCamera)
        {
            var root = new GameObject("Arena").transform;
            BuildScenery(root);

            var player = BuildSlots(root, "Player Slots", PlayerSlotZ);
            var opponent = BuildSlots(root, "Opponent Slots", OpponentSlotZ);
            var playerNexus = Point(root, "Player Nexus", new Vector3(0, 0.9f, -9));
            var opponentNexus = Point(root, "Opponent Nexus", new Vector3(0, 0.9f, 9));

            var effects = BuildEffects(root);
            var audio = Point(root, "Audio Manager", Vector3.zero).gameObject.AddComponent<AudioManager>();
            var hitStop = effects.gameObject.AddComponent<HitStop>();

            var arena = root.gameObject.AddComponent<ArenaView>();
            AssetWriter.Set(arena,
                ("playerSlots", player), ("opponentSlots", opponent),
                ("playerNexus", playerNexus), ("opponentNexus", opponentNexus),
                ("arenaCamera", arenaCamera), ("effects", effects), ("defaultRig", PotatoPrefabs.BaseRig),
                ("audioManager", audio), ("hitStop", hitStop), ("unitScale", UnitScale));
            return arena;
        }

        /// <summary>Blows, spells and status effects, also for the battle behind the main menu.</summary>
        internal static ArenaEffects BuildEffects(Transform parent)
        {
            var effects = Point(parent, "Effects", Vector3.zero).gameObject.AddComponent<ArenaEffects>();
            AssetWriter.Set(effects,
                ("burstPrefab", BurstPrefab()), ("flamesPrefab", FlamesPrefab()),
                ("defaultProjectile", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Projectiles/alev_topu.prefab")),
                ("lineMaterial", PlaceholderArt.VertexColor), ("defaultVfx", WorldArt.DefaultVfx), ("trailMaterial", WorldArt.Trail), ("unitVfx", UnitVfxArt.Library),
                ("shieldBubble", AssetDatabase.LoadAssetAtPath<GameObject>(WorldArt.Effects + "ShieldBubble.prefab")),
                ("poisonCloud", AssetDatabase.LoadAssetAtPath<GameObject>(WorldArt.Effects + "PoisonCloud.prefab")),
                ("highlightMask", WorldArt.Plain("highlight_mask", "PatatesJoe/HighlightMask")),
                ("highlightOutline", WorldArt.Plain("highlight_outline", "PatatesJoe/HighlightOutline")));
            return effects;
        }

        internal static Transform Point(Transform parent, string name, Vector3 position)
        {
            var point = new GameObject(name).transform;
            point.SetParent(parent, false);
            point.localPosition = position;
            return point;
        }

        static void BuildScenery(Transform root)
        {
            var decor = Point(root, "Scenery", Vector3.zero);
            Scenery("tavern_table", Vector3.zero);
            Scenery("table_props", new Vector3(0, TableTop, 0));
            Scenery("grass_arena", Vector3.zero);
            // Not static: batching would move the vertices the wind shader bends.
            var grass = Scenery("grass_blades", Vector3.zero, isStatic: false);
            grass.GetComponentInChildren<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            GameObject Scenery(string model, Vector3 position, bool isStatic = true)
            {
                var part = WorldModel(model, decor, position);
                foreach (var renderer in part.GetComponentsInChildren<Renderer>()) renderer.gameObject.isStatic = isStatic;
                return part;
            }
        }

        internal static GameObject WorldModel(string model, Transform parent, Vector3 position)
        {
            var part = (GameObject)PrefabUtility.InstantiatePrefab(BlenderImport.Load<GameObject>($"{WorldArt.Art}Models/{model}.fbx"), parent);
            part.transform.localPosition = position;
            part.transform.localRotation = Turned * part.transform.localRotation;
            return part;
        }

        /// <summary>Left to right on screen, so index +-1 is the neighbour the rules mean.</summary>
        static ArenaSlot[] BuildSlots(Transform root, string name, float z)
        {
            var row = Point(root, name, Vector3.zero);
            var markerMaterial = WorldArt.Plain("ground_marker", "PatatesJoe/GroundMarker");
            return Enumerable.Range(0, Slots).Select(i =>
            {
                var slot = Point(row, "Slot " + i, new Vector3(SlotX(i), 0.14f, z));
                slot.localScale = Vector3.one * UnitScale;
                WorldModel("slot_stone", slot, Vector3.zero);
                var marker = PlaceholderArt.Shape(slot, PrimitiveType.Quad, new Vector3(0, -0.06f, 0), Vector3.one * 2.16f, markerMaterial, new Vector3(90, 0, 0));
                marker.name = "Marker";
                var renderer = marker.GetComponent<Renderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.enabled = false;

                var component = slot.gameObject.AddComponent<ArenaSlot>();
                AssetWriter.Set(component, ("marker", renderer));
                return component;
            }).ToArray();
        }

        static float SlotX(int i) => (i - (Slots - 1) / 2f) * SlotSpacing;

        static ParticleSystem BurstPrefab() => Particles("Burst", particles =>
        {
            var main = particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.17f);
            main.gravityModifier = 0.6f;
            var emission = particles.emission;
            emission.enabled = false; // Emitted from code.
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.2f;
        });

        static GameObject FlamesPrefab() => Particles("Flames", particles =>
        {
            particles.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            var main = particles.main;
            main.startLifetime = 0.6f;
            main.startSpeed = 1.6f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.24f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1, 0.75f, 0.15f), new Color(1, 0.3f, 0.05f));
            var emission = particles.emission;
            emission.rateOverTime = 26;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.45f;
        }).gameObject;

        static ParticleSystem Particles(string name, System.Action<ParticleSystem> configure) =>
            AssetWriter.GetOrCreatePrefab($"Assets/Prefabs/Effects/{name}.prefab", () =>
            {
                var particles = new GameObject(name).AddComponent<ParticleSystem>();
                configure(particles);
                var size = particles.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0));
                var renderer = particles.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
                renderer.sharedMaterial = PlaceholderArt.VertexColor;
                return particles.gameObject;
            }).GetComponent<ParticleSystem>();

        // ---- 3D cards on the table ----

        static TableCard TableCardPrefab(CardView cardPrefab) => AssetWriter.GetOrCreatePrefab("Assets/Prefabs/Cards/TableCard.prefab", () =>
        {
            var root = new GameObject("TableCard").transform;
            var body = Point(root, "Body", Vector3.zero);
            WorldModel("card", body, Vector3.zero).name = "Mesh";
            var rim = WorldModel("card_rim", body, new Vector3(0, -0.014f, 0));
            rim.name = "Rim";
            var rimRenderer = rim.GetComponentInChildren<Renderer>();
            rimRenderer.shadowCastingMode = ShadowCastingMode.Off;
            rimRenderer.enabled = false;

            // The printed side: the same card the hand shows, on a canvas just above the paper.
            var print = Rect(body, "Print", Center, Vector2.zero, CardSize);
            var canvas = print.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            print.gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3;
            print.localScale = Vector3.one * CardUnit;
            print.localPosition = new Vector3(0, 0.021f, 0);
            print.localRotation = Quaternion.Euler(90, 0, 0);
            var view = (CardView)PrefabUtility.InstantiatePrefab(cardPrefab, print);
            Stretch(view.Rect);

            AssetWriter.Set(root.gameObject.AddComponent<TableCard>(), ("view", view), ("body", body), ("rim", rimRenderer));
            return root.gameObject;
        }).GetComponent<TableCard>();

        static BoardRowView BuildRow(Transform table, string name, TableCard cardPrefab, float z, float scale)
        {
            var row = Point(table, name, Vector3.zero);
            var slots = new Transform[Slots];
            var cards = new TableCard[Slots];
            var marks = new Renderer[Slots];
            for (int i = 0; i < Slots; i++)
            {
                var rest = Point(row, "Slot " + i, new Vector3(SlotX(i), TableTop, z));
                rest.localScale = Vector3.one * scale;
                WorldModel("card_rest", rest, Vector3.zero);
                slots[i] = Point(rest, "Card Place", new Vector3(0, RestHeight, 0));
                slots[i].localRotation = Quaternion.Euler(-RestTilt, 0, 0);

                var mark = WorldModel("card_rim", slots[i], new Vector3(0, -0.02f, 0));
                mark.name = "Empty Mark";
                marks[i] = mark.GetComponentInChildren<Renderer>();
                marks[i].shadowCastingMode = ShadowCastingMode.Off;
                marks[i].enabled = false;

                cards[i] = (TableCard)PrefabUtility.InstantiatePrefab(cardPrefab, slots[i]);
                cards[i].gameObject.SetActive(false);
            }
            var view = row.gameObject.AddComponent<BoardRowView>();
            AssetWriter.Set(view, ("slots", slots), ("cards", cards), ("emptyMarks", marks));
            return view;
        }

        /// <summary>A card with its back up. It has no printed side at all, so there is nothing to peek at.</summary>
        static GameObject CardBack(Transform parent, Vector3 position, Quaternion rotation)
        {
            var holder = Point(parent, "Card Back", position);
            holder.localRotation = rotation;
            WorldModel("card", holder, Vector3.zero).transform.localRotation = Quaternion.Euler(0, 0, 180) * Turned;
            return holder.gameObject;
        }

        static CardPileView BuildDrawQueue(Transform table)
        {
            var root = Point(table, "Draw Queue", new Vector3(-10.9f, TableTop, -2.4f));
            root.localScale = Vector3.one * PlayerCardScale;
            WorldModel("deck_tray", root, Vector3.zero);
            var random = new System.Random(3);
            float Jitter(float range) => (float)(random.NextDouble() * 2 - 1) * range;
            var backs = Enumerable.Range(0, 13).Select(i => CardBack(root,
                new Vector3(Jitter(0.025f), 0.1f + i * 0.045f, Jitter(0.03f)), Quaternion.Euler(0, Jitter(2.5f), 0))).ToArray();
            var pile = root.gameObject.AddComponent<CardPileView>();
            AssetWriter.Set(pile, ("backs", backs));
            return pile;
        }

        /// <summary>The opponent holds its cards up: only the backs face the player.</summary>
        static CardPileView BuildOpponentHand(Transform table)
        {
            const int count = 4;
            var root = Point(table, "Opponent Hand", new Vector3(0, 1.1f, 13.6f));
            root.localScale = Vector3.one * 1.6f;
            var backs = Enumerable.Range(0, count).Select(i =>
            {
                float offset = i - (count - 1) / 2f;
                return CardBack(root, new Vector3(offset * 1.12f, -offset * offset * 0.06f, i * 0.05f), Quaternion.Euler(-62, 0, 0) * Quaternion.Euler(0, offset * 6, 0));
            }).ToArray();
            var pile = root.gameObject.AddComponent<CardPileView>();
            AssetWriter.Set(pile, ("backs", backs));
            return pile;
        }

        static GraveyardView BuildGraveyard(Transform table, TableCard cardPrefab)
        {
            var root = Point(table, "Graveyard", new Vector3(10.9f, TableTop, -2.4f));
            root.localScale = Vector3.one * PlayerCardScale;
            WorldModel("graveyard", root, Vector3.zero);
            var pile = Point(root, "Pile", new Vector3(0, 0.12f, -0.1f));
            var view = root.gameObject.AddComponent<GraveyardView>();
            AssetWriter.Set(view, ("cardPrefab", cardPrefab), ("pile", pile));
            return view;
        }

        /// <summary>Values set by hand on the old scene's Match Controller. A rebuild carries them over.</summary>
        sealed class MatchSettings
        {
            static readonly string[] Numbers = { "nexusHp", "seed", "slotPause", "opponentThinkTime" };
            static readonly string[] References = { "playerDeck", "rivalRules", "progression" };

            readonly System.Collections.Generic.List<(string name, object value)> _fields = new System.Collections.Generic.List<(string, object)>();
            readonly System.Collections.Generic.List<(string name, string path)> _assets = new System.Collections.Generic.List<(string, string)>();

            public static MatchSettings ReadFrom(string scenePath)
            {
                var settings = new MatchSettings();
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null) return settings;
                var open = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(scenePath);
                bool opened = !open.isLoaded;
                var scene = opened ? EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive) : open;
                var controller = scene.GetRootGameObjects().Select(o => o.GetComponentInChildren<MatchController>()).FirstOrDefault(c => c != null);
                if (controller != null)
                {
                    var serialized = new SerializedObject(controller);
                    foreach (string name in Numbers)
                    {
                        var property = serialized.FindProperty(name);
                        settings._fields.Add((name, property.propertyType == SerializedPropertyType.Integer ? (object)property.intValue : property.floatValue));
                    }
                    foreach (string name in References)
                    {
                        var asset = serialized.FindProperty(name).objectReferenceValue;
                        // The path, because switching scenes unloads the asset.
                        if (asset != null) settings._assets.Add((name, AssetDatabase.GetAssetPath(asset)));
                    }
                }
                if (opened) EditorSceneManager.CloseScene(scene, true);
                return settings;
            }

            public void ApplyTo(MatchController controller)
            {
                AssetWriter.Set(controller, _fields.ToArray());
                AssetWriter.Set(controller, _assets.Select(a => (a.name, (object)BlenderImport.Load<Object>(a.path))).ToArray());
            }
        }
    }
}
