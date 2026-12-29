using System.IO;
using System.Linq;
using PatatesJoe.Pub;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static PatatesJoe.EditorTools.BlenderImport;
using static PatatesJoe.EditorTools.MatchSceneBuilder;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// The pub around the table, from BlenderSource/build_pub.py: guests with joints, the furnished room, and the service
    /// that brings the pint. Nothing here has a collider and everything is on the layer "Ignore Raycast".
    /// </summary>
    public static class PubArt
    {
        const string Art = "Assets/Art/Pub/";
        const string Prefabs = "Assets/Prefabs/Pub/";
        const int IgnoreRaycast = 2;

        // Everything below is in pub units, as in build_pub.py: a grown-up is 10.5 tall, a table 5.4 high. The scale makes
        // the pub fit the game table: guests' table tops are level with ours, and the camera looks down on a guest as a
        // person standing at the table would. The origin is the floor under the middle of the game table.
        public const float Scale = 1.8f;
        const float TableHeight = 5.4f, GameTableTop = -0.35f;
        const float WallZ = 26.7f, RoomDepth = 42;

        internal static Vector3 Origin => Vector3.up * (GameTableTop - TableHeight * Scale);

        static readonly (string id, PubMood mood, float armRest)[] Guests =
        {
            ("npc_dwarf", PubMood.Drink, 52), ("npc_greybeard", PubMood.Talk, 52), ("npc_halfling", PubMood.Laugh, 60), ("npc_ranger", PubMood.Drink, 42),
            ("npc_elf", PubMood.Talk, 42), ("npc_farmer", PubMood.Nap, 46), ("npc_barkeep", PubMood.Wipe, 40), ("npc_server", PubMood.Idle, 0)
        };

        /// <summary>Model, X, Z and turn. Same as LAYOUT in build_pub.py.</summary>
        static readonly (string id, float x, float z, float turn)[] Furniture =
        {
            ("pub_floor", 0, WallZ - RoomDepth, 0), ("pub_walls", 0, WallZ - RoomDepth, 0), ("pub_beams", 0, WallZ - RoomDepth, 0),
            ("pub_fireplace", -11, 23.2f, 0), ("pub_barrels", -27, 22.7f, 0), ("pub_bar", 25, 17.8f, 0),
            ("pub_table", -15.6f, 12.2f, 0), ("pub_table", 1.1f, 17.8f, 40), ("pub_table", 15.8f, 11.1f, 80)
        };

        static readonly (string id, float x, float z, float turn)[] Seats =
        {
            ("npc_dwarf", -20.6f, 14.7f, 60), ("npc_halfling", -16.1f, 17.6f, 5), ("npc_farmer", -10.2f, 13.7f, -72),
            ("npc_ranger", -2.2f, 22.4f, 34), ("npc_greybeard", 6.5f, 18.9f, -80),
            ("npc_elf", 11.2f, 13.6f, 55), ("npc_dwarf", 20.8f, 12.6f, -72), ("npc_barkeep", 17.5f, 20.8f, 0)
        };

        [MenuItem("Mashed!/5. Pub Ortamını Bağla", priority = 5)]
        public static void Connect()
        {
            CreateMaterials(Art);
            foreach (string model in Directory.GetFiles(Art + "Models", "*.fbx")) Model(Art, Path.GetFileNameWithoutExtension(model));
            _ = Room;
            _ = Service;
            AssetDatabase.SaveAssets();
            Debug.Log("Mashed!: pub hazır. Var olan prefablara dokunulmadı.");
        }

        /// <summary>
        /// Puts the pub into the open scene. The service is the server with the pint. Do not turn on scene fog to push the
        /// room back: Unity Toon Shader then paints the whole table in the fog colour. PubHaze does it instead.
        /// </summary>
        public static void Place()
        {
            PrefabUtility.InstantiatePrefab(Room).name = "Pub";
            PrefabUtility.InstantiatePrefab(Service).name = "PubAmbience";
        }

        static GameObject Piece(string id, Transform parent, float x, float y, float z, float turn = 0)
        {
            var piece = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>($"{Art}Models/{id}.fbx"), parent);
            piece.transform.localPosition = new Vector3(x, y, z);
            piece.transform.localRotation = Quaternion.Euler(0, -turn, 0) * Turned * piece.transform.localRotation;
            return piece;
        }

        // ---- Guests ----

        /// <summary>The pint model is made for the front of the picture. In a hand it is this large.</summary>
        const float MugSize = 0.72f;

        static GameObject Pint => AssetWriter.GetOrCreatePrefab(Prefabs + "Pint.prefab", () =>
        {
            var root = new GameObject("Pint");
            Piece("pub_pint", root.transform, 0, 0, 0);
            Finish(root, castShadows: true);
            return root;
        });

        static GameObject Guest(string id) => AssetWriter.GetOrCreatePrefab($"{Prefabs}{id}.prefab", () =>
        {
            var (_, mood, armRest) = Guests.First(g => g.id == id);
            var root = new GameObject(id);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>($"{Art}Models/{id}.fbx"));
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            // The model is a flat list of parts. Hang them into each other, joint by joint.
            var parts = model.GetComponentsInChildren<Transform>().Where(t => t != model.transform)
                .ToDictionary(t => t.name.Substring(id.Length + 1));
            foreach (var (part, parent) in new[]
            {
                ("base", null), ("leg_l", null), ("leg_r", null), ("body", null), ("head", "body"),
                ("arm_l", "body"), ("arm_r", "body"), ("fore_l", "arm_l"), ("fore_r", "arm_r")
            })
                if (parts.TryGetValue(part, out var joint))
                    joint.SetParent(parent == null ? root.transform : parts[parent], true);
            Object.DestroyImmediate(model);

            // Upright and in front of the fist while the lower arm points forwards.
            bool serves = id == "npc_server";
            var hand = new GameObject("Hand").transform;
            hand.SetParent(parts["fore_r"], false);
            var upright = Quaternion.Euler(serves ? 115 : armRest + 62, 0, 0);
            float reach = parts["fore_r"].GetComponent<Renderer>().bounds.size.y * 0.78f;
            hand.localRotation = upright;
            hand.localPosition = Vector3.down * reach + upright * new Vector3(serves ? 0 : 0.1f, serves ? -0.75f : -0.55f, 0.55f);
            if (mood == PubMood.Drink)
            {
                var mug = ((GameObject)PrefabUtility.InstantiatePrefab(Pint, hand)).transform;
                mug.localScale = Vector3.one * MugSize;
            }

            AssetWriter.Set(root.AddComponent<PubNpc>(),
                ("body", parts["body"]), ("head", parts["head"]), ("armL", parts["arm_l"]), ("armR", parts["arm_r"]),
                ("foreL", parts["fore_l"]), ("foreR", parts["fore_r"]), ("legL", Part("leg_l")), ("legR", Part("leg_r")),
                ("hand", hand), ("mood", mood), ("armRest", armRest));
            Finish(root, castShadows: serves);
            return root;

            Transform Part(string name) => parts.TryGetValue(name, out var part) ? part : null;
        });

        static GameObject Seat(string id, Transform parent, float x, float z, float turn)
        {
            var guest = (GameObject)PrefabUtility.InstantiatePrefab(Guest(id), parent);
            guest.transform.localPosition = new Vector3(x, 0, z);
            guest.transform.localRotation = Quaternion.Euler(0, 180 - turn, 0);
            return guest;
        }

        // ---- Room ----

        static GameObject Room => AssetWriter.GetOrCreatePrefab(Prefabs + "PubRoom.prefab", () =>
        {
            var root = new GameObject("PubRoom");
            root.transform.position = Origin;
            root.transform.localScale = Vector3.one * Scale;
            var room = Point(root.transform, "Room", Vector3.zero);
            foreach (var (id, x, z, turn) in Furniture) Piece(id, room, x, 0, z, turn);
            var guests = Point(root.transform, "Guests", Vector3.zero);
            for (int i = 0; i < Seats.Length; i++)
            {
                var (id, x, z, turn) = Seats[i];
                if (id != "npc_barkeep") Piece("pub_stool", room, x, 0, z);
                AssetWriter.Set(Seat(id, guests, x, z, turn).GetComponent<PubNpc>(), ("phase", i * 2.7f), ("speed", 0.85f + i % 4 * 0.1f));
            }

            var lights = Point(root.transform, "Lights", Vector3.zero);
            foreach (float x in new[] { 1f, 13 })
            {
                Piece("pub_torch", room, x, 6.2f, WallZ - 1);
                Fire(lights, "Torch Fire", new Vector3(x, 7.6f, WallZ - 2.3f), 0.7f, 16, 42);
            }
            Fire(lights, "Hearth Fire", new Vector3(-11, 1.6f, 23.3f), 2.2f, 26, 170);
            Glow(lights, "Bar Light", new Vector3(23, 13, 16), 24, 110);
            Glow(lights, "Left Table Light", new Vector3(-15.6f, 11, 11), 17, 50);
            Glow(lights, "Right Table Light", new Vector3(15.8f, 11, 10), 17, 50);
            Finish(root, castShadows: false);
            return root;
        });

        internal static Light Glow(Transform parent, string name, Vector3 position, float range, float intensity)
        {
            var light = Point(parent, name, position).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1, 0.62f, 0.28f);
            // Lights ignore the scale of the pub.
            light.range = range * Scale;
            light.intensity = intensity * Scale * Scale;
            light.shadows = LightShadows.None;
            light.gameObject.AddComponent<FireFlicker>();
            return light;
        }

        internal static void Fire(Transform parent, string name, Vector3 position, float size, float range, float intensity)
        {
            Glow(parent, name, position + Vector3.back * 2, range, intensity);
            var flames = WorldArt.Layer(Point(parent, name + " Flames", position), "Flames", WorldArt.Flame, 0.5f, 0.9f, 0.1f, 0.4f, size * 0.7f, size * 1.4f, Color.white, Color.white);
            WorldArt.Rate(flames, 12);
            WorldArt.Rise(flames, 1.6f * size);
            WorldArt.Colors(flames, WorldArt.Fade("FFF0A0", "FF9A1F", "C9300A"));
            var shape = flames.shape;
            shape.radius = size * 0.5f;
        }

        // ---- The pint ----

        /// <summary>
        /// Server, places on the table and the way there. She stays behind the far edge of the table and leans over it.
        /// Pace and sounds set on the pub's first version of this prefab are carried over.
        /// </summary>
        static GameObject Service => AssetWriter.GetOrCreatePrefab(Prefabs + "PubService.prefab", () =>
        {
            var root = new GameObject("PubService");
            root.transform.position = Origin;
            root.transform.localScale = Vector3.one * Scale;
            var server = (GameObject)PrefabUtility.InstantiatePrefab(Guest("npc_server"), root.transform);
            server.transform.localPosition = new Vector3(9.5f, 0, 20.5f);
            server.transform.localRotation = Quaternion.Euler(0, 140, 0);
            var waiter = server.GetComponent<PubNpc>();
            waiter.Hand.localScale = Vector3.one * MugSize;

            var controller = root.AddComponent<PubAmbienceController>();
            var first = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "PubAmbience.prefab");
            if (first != null) EditorUtility.CopySerialized(first.GetComponent<PubAmbienceController>(), controller);
            AssetWriter.Set(controller, ("server", waiter), ("pintPrefab", Pint));
            var serialized = new SerializedObject(controller);
            var spots = serialized.FindProperty("spots");
            // The far corners of the table, clear of cards, piles and candles.
            var places = new[] { new Vector2(7.4f, 6.7f), new Vector2(-7.4f, 6.6f), new Vector2(5.5f, 6.9f), new Vector2(-5.6f, 7) };
            const float standZ = 10.9f;
            spots.arraySize = places.Length;
            for (int i = 0; i < places.Length; i++)
            {
                float x = places[i].x;
                var place = Point(root.transform, "Pint Place " + i, new Vector3(x, TableHeight, places[i].y));
                place.localRotation = Quaternion.Euler(0, Mathf.Sign(x) * 25, 0);
                place.localScale = Vector3.one * MugSize;
                var way = Point(root.transform, "Way " + i, Vector3.zero);
                var points = x > 0
                    ? new[] { new Vector3(8.2f, 0, 13.4f), new Vector3(x, 0, standZ) }
                    : new[] { new Vector3(8.2f, 0, 13.4f), new Vector3(5, 0, 11.4f), new Vector3(x, 0, standZ) };
                var spot = spots.GetArrayElementAtIndex(i);
                spot.FindPropertyRelative("place").objectReferenceValue = place;
                var route = spot.FindPropertyRelative("route");
                route.arraySize = points.Length;
                for (int k = 0; k < points.Length; k++) route.GetArrayElementAtIndex(k).objectReferenceValue = Point(way, "Point " + k, points[k]);
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Finish(root, castShadows: true);
            return root;
        });

        static void Finish(GameObject root, bool castShadows)
        {
            foreach (var part in root.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = IgnoreRaycast;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }
    }
}
