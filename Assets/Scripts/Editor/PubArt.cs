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

        // Must match build_pub.py.
        const float Floor = -7;

        static readonly (string id, PubMood mood, float armRest)[] Guests =
        {
            ("npc_dwarf", PubMood.Drink, 52), ("npc_greybeard", PubMood.Talk, 52), ("npc_halfling", PubMood.Laugh, 60), ("npc_ranger", PubMood.Drink, 42),
            ("npc_elf", PubMood.Talk, 42), ("npc_farmer", PubMood.Nap, 46), ("npc_barkeep", PubMood.Wipe, 40), ("npc_server", PubMood.Idle, 0)
        };

        /// <summary>Model, X, Z and turn as in LAYOUT of build_pub.py.</summary>
        static readonly (string id, float x, float z, float turn)[] Furniture =
        {
            ("pub_floor", 0, 0, 0), ("pub_walls", 0, 0, 0), ("pub_beams", 0, 0, 0),
            ("pub_fireplace", -10, 38.5f, 0), ("pub_barrels", -27.5f, 38, 0), ("pub_bar", 27, 31, 0),
            ("pub_table", -27, 23, 0), ("pub_table", 2, 28.5f, 40), ("pub_table", 28, 20.5f, 80)
        };

        static readonly (string id, float x, float z, float turn)[] Seats =
        {
            ("npc_dwarf", -32, 25.5f, 60), ("npc_halfling", -27.5f, 28.4f, 5), ("npc_farmer", -21.6f, 24.5f, -72),
            ("npc_ranger", 1.5f, 34, 5), ("npc_greybeard", 7.4f, 29.6f, -80),
            ("npc_elf", 23.4f, 23.4f, 55), ("npc_dwarf", 33, 22, -72), ("npc_barkeep", 28, 34, 0)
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
        /// room back: Unity Toon Shader then paints the whole table in the fog colour.
        /// </summary>
        public static void Place(bool withService)
        {
            PrefabUtility.InstantiatePrefab(Room);
            if (withService) PrefabUtility.InstantiatePrefab(Service);
        }

        static GameObject Piece(string id, Transform parent, float x, float y, float z, float turn = 0)
        {
            var piece = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>($"{Art}Models/{id}.fbx"), parent);
            piece.transform.localPosition = new Vector3(x, y, z);
            piece.transform.localRotation = Quaternion.Euler(0, -turn, 0) * Turned * piece.transform.localRotation;
            return piece;
        }

        // ---- Guests ----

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
                mug.localScale = Vector3.one * 0.72f;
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

        static GameObject Room => AssetWriter.GetOrCreatePrefab(Prefabs + "Pub.prefab", () =>
        {
            var root = new GameObject("Pub");
            root.transform.position = Vector3.up * Floor;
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
            foreach (float x in new[] { -21f, 1, 13 })
            {
                Piece("pub_torch", room, x, 9, 41);
                Fire(lights, "Torch Fire", new Vector3(x, 10.4f, 39.7f), 0.7f, 16, 42);
            }
            Fire(lights, "Hearth Fire", new Vector3(-10, 1.6f, 38.6f), 2.2f, 26, 170);
            Glow(lights, "Bar Light", new Vector3(27, 13, 29), 24, 110);
            Glow(lights, "Left Table Light", new Vector3(-27, 11, 22), 17, 50);
            Glow(lights, "Right Table Light", new Vector3(28, 11, 19.5f), 17, 50);
            Finish(root, castShadows: false);
            return root;
        });

        static void Glow(Transform parent, string name, Vector3 position, float range, float intensity)
        {
            var light = Point(parent, name, position).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1, 0.62f, 0.28f);
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            light.gameObject.AddComponent<FireFlicker>();
        }

        static void Fire(Transform parent, string name, Vector3 position, float size, float range, float intensity)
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

        /// <summary>Server, places on the table and the way there, in world coordinates of the match scene.</summary>
        static GameObject Service => AssetWriter.GetOrCreatePrefab(Prefabs + "PubAmbience.prefab", () =>
        {
            var root = new GameObject("Pub Ambience");
            var server = (GameObject)PrefabUtility.InstantiatePrefab(Guest("npc_server"), root.transform);
            server.transform.localPosition = new Vector3(13, Floor, 30);
            server.transform.localRotation = Quaternion.Euler(0, 140, 0);

            var controller = root.AddComponent<PubAmbienceController>();
            AssetWriter.Set(controller, ("server", server.GetComponent<PubNpc>()), ("pintPrefab", Pint));
            var serialized = new SerializedObject(controller);
            var spots = serialized.FindProperty("spots");
            // Beside the arena, clear of cards, piles and candles.
            var places = new[] { new Vector2(13.5f, 3.6f), new Vector2(-13.5f, 3.2f), new Vector2(13.4f, 8.2f), new Vector2(-13.4f, 8) };
            spots.arraySize = places.Length;
            for (int i = 0; i < places.Length; i++)
            {
                float side = Mathf.Sign(places[i].x);
                var place = Point(root.transform, "Pint Place " + i, new Vector3(places[i].x, -0.35f, places[i].y));
                place.localRotation = Quaternion.Euler(0, side * 25, 0);
                var way = Point(root.transform, "Way " + i, Vector3.zero);
                var points = side > 0
                    ? new[] { new Vector3(17.5f, Floor, 20), new Vector3(18.6f, Floor, places[i].y) }
                    : new[] { new Vector3(10, Floor, 22), new Vector3(-15, Floor, 20.5f), new Vector3(-18.6f, Floor, places[i].y) };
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
