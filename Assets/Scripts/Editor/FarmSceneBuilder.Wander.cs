using System.Collections.Generic;
using System.Linq;
using PatatesJoe.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static PatatesJoe.EditorTools.MatchSceneBuilder;
using Object = UnityEngine.Object;

namespace PatatesJoe.EditorTools
{
    // The player's potatoes that stroll through the field, and the map of the ground they need.
    static partial class FarmSceneBuilder
    {
        const string GroundPath = ArtFolder + "farm_ground_map.asset";
        const float Cell = 0.2f;

        /// <summary>For a field from before them. Running it again changes nothing.</summary>
        [MenuItem("Mashed!/26. Tarlaya Gezinen Patatesleri Ekle", priority = 26)]
        internal static void AddWanderers()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            SceneEdit.InScene(ScenePath, AddWanderersTo);
            AssetDatabase.SaveAssets();
        }

        static bool AddWanderersTo(Scene scene)
        {
            var root = SceneEdit.Find<FarmWalker>(scene).transform.parent;
            if (root.GetComponentInChildren<FarmWanderers>(true) != null) return false;
            var wanderers = Point(root, "Wandering Potatoes", Vector3.zero).gameObject.AddComponent<FarmWanderers>();
            AssetWriter.Set(wanderers, ("progression", ProgressionAssets.Rules()), ("ground", AssetWriter.GetOrCreate(GroundPath, () => Survey(root))));
            EditorSceneManager.MarkSceneDirty(scene);
            return true;
        }

        /// <summary>
        /// Height of the earth and free places, cell by cell. Delete the asset and the object in the scene to have the field
        /// measured again after a change of the scenery.
        /// </summary>
        static FarmGround Survey(Transform root)
        {
            // A step away from the fence.
            var area = Rect.MinMaxRect(Yard.xMin + 0.45f, Yard.yMin + 0.45f, Yard.xMax - 0.45f, Yard.yMax - 0.45f);
            int width = Mathf.FloorToInt(area.width / Cell), depth = Mathf.FloorToInt(area.height / Cell);
            var scenery = root.Find("Scenery");
            var added = new List<MeshCollider>();
            List<MeshCollider> Solid(string model) => scenery.Find(model).GetComponentsInChildren<MeshFilter>().Select(f =>
            {
                var collider = f.gameObject.AddComponent<MeshCollider>();
                added.Add(collider);
                return collider;
            }).ToList();
            var ground = Solid("farm_ground")[0];
            var plants = new HashSet<Collider>(Solid("farm_plants"));
            var things = new HashSet<Collider>(Solid("farm_yard").Concat(Solid("farm_trees")));
            foreach (var wall in root.Find("Walls").GetComponentsInChildren<Collider>())
                if (wall.name != "Floor") things.Add(wall);
            Physics.SyncTransforms();

            var heights = new float[width * depth];
            var free = new bool[width * depth];
            var near = new Collider[32];
            for (int k = 0; k < heights.Length; k++)
            {
                float x = area.xMin + (k % width + 0.5f) * Cell, z = area.yMin + (k / width + 0.5f) * Cell;
                if (!ground.Raycast(new Ray(new Vector3(x, 10, z), Vector3.down), out var hit, 20)) continue;
                heights[k] = hit.point.y;
                // The stems of the plants count, not the leaves: those one brushes aside.
                free[k] = !Touches(things, hit.point + Vector3.up * 0.42f, 0.34f) && !Touches(plants, hit.point + Vector3.up * 0.16f, 0.13f);
            }
            foreach (var collider in added) Object.DestroyImmediate(collider);

            var map = ScriptableObject.CreateInstance<FarmGround>();
            map.Write(area, Cell, width, depth, heights, Largest(free, width));
            Debug.Log($"Mashed!: tarlanın yürünebilir kısmı %{100 * free.Count(f => f) / free.Length}.");
            return map;

            bool Touches(HashSet<Collider> what, Vector3 at, float radius)
            {
                int count = Physics.OverlapSphereNonAlloc(at, radius, near, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                    if (what.Contains(near[i])) return true;
                return false;
            }
        }

        /// <summary>Only the largest place that hangs together, so that nobody is locked in between two plants.</summary>
        static bool[] Largest(bool[] free, int width)
        {
            var part = new int[free.Length];
            var sizes = new List<int> { 0 };
            var open = new Stack<int>();
            for (int start = 0; start < free.Length; start++)
            {
                if (!free[start] || part[start] != 0) continue;
                int id = sizes.Count, size = 0;
                open.Push(start);
                part[start] = id;
                while (open.Count > 0)
                {
                    int at = open.Pop();
                    size++;
                    if (at % width > 0) Visit(at - 1);
                    if (at % width < width - 1) Visit(at + 1);
                    if (at >= width) Visit(at - width);
                    if (at < free.Length - width) Visit(at + width);
                }
                sizes.Add(size);

                void Visit(int next)
                {
                    if (!free[next] || part[next] != 0) return;
                    part[next] = id;
                    open.Push(next);
                }
            }
            int largest = sizes.IndexOf(sizes.Max());
            return part.Select(p => p == largest && p != 0).ToArray();
        }
    }
}
