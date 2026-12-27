using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static PatatesJoe.EditorTools.BlenderImport;
using static PatatesJoe.EditorTools.MatchSceneBuilder;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// The valley behind the main menu, from BlenderSource/build_valley.py: meadow, stream, ruins, mountains and evening
    /// sky in one prefab. Nothing in it has a collider.
    /// </summary>
    public static class ValleyArt
    {
        const string Art = "Assets/Art/Valley/";

        /// <summary>Towards the sun. The mountains have this light painted in, see SUN in build_valley.py.</summary>
        public static readonly Vector3 Sun = new Vector3(0.80f, 0.44f, -0.42f);

        /// <summary>Models that a fighter can stand on.</summary>
        static readonly string[] Solid = { "valley_ground", "valley_ruins" };
        static readonly string[] CastShadows = { "valley_ruins", "valley_trees", "valley_bridge" };

        [MenuItem("Mashed!/10. Vadi Sahnesini Bağla", priority = 10)]
        public static void Connect()
        {
            AssetWriter.GetOrCreate(Art + "Materials/valley_water.mat", () => new Material(Shader.Find("PatatesJoe/ValleyWater")));
            AssetWriter.GetOrCreate(Art + "Materials/valley_grass.mat", () =>
            {
                var grass = new Material(Shader.Find("PatatesJoe/WindGrass"));
                grass.SetColor("_RootColor", new Color(0.25f, 0.37f, 0.12f));
                grass.SetColor("_TipColor", new Color(0.7f, 0.79f, 0.33f));
                return grass;
            });
            foreach (string texture in new[] { "valley_near", "valley_far", "sky", "ranges" }) Clamp(texture);
            CreateMaterials(Art);
            foreach (string model in Directory.GetFiles(Art + "Models", "*.fbx")) Model(Art, Path.GetFileNameWithoutExtension(model));
            _ = Valley;
            AssetDatabase.SaveAssets();
            Debug.Log("Mashed!: vadi hazır. Var olan prefaba dokunulmadı.");
        }

        public static GameObject Place() => (GameObject)PrefabUtility.InstantiatePrefab(Valley);

        /// <summary>Height of the meadow, or of the ruin standing there, below each of the points.</summary>
        public static float[] HeightsAt(GameObject valley, IEnumerable<Vector2> points)
        {
            var colliders = valley.GetComponentsInChildren<MeshFilter>().Where(f => Solid.Any(f.transform.IsPartOf))
                .Select(f => f.gameObject.AddComponent<MeshCollider>()).ToArray();
            Physics.SyncTransforms();
            var heights = points.Select(p => colliders.Max(c =>
                c.Raycast(new Ray(new Vector3(p.x, 30, p.y), Vector3.down), out var hit, 60) ? hit.point.y : float.MinValue)).ToArray();
            foreach (var collider in colliders) Object.DestroyImmediate(collider);
            return heights;
        }

        static bool IsPartOf(this Transform part, string model)
        {
            for (; part != null; part = part.parent)
                if (part.name == model) return true;
            return false;
        }

        static void Clamp(string texture)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath($"{Art}Textures/{texture}.png");
            if (importer.wrapMode == TextureWrapMode.Clamp) return;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.anisoLevel = 6;
            importer.SaveAndReimport();
        }

        static GameObject Valley => AssetWriter.GetOrCreatePrefab("Assets/Prefabs/Valley/Valley.prefab", () =>
        {
            var root = new GameObject("Valley");
            foreach (string model in Directory.GetFiles(Art + "Models", "*.fbx").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n))
            {
                var part = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>($"{Art}Models/{model}.fbx"), root.transform);
                part.name = model;
                part.transform.localRotation = Turned * part.transform.localRotation;
                foreach (var renderer in part.GetComponentsInChildren<Renderer>())
                {
                    renderer.shadowCastingMode = CastShadows.Contains(model) ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    renderer.receiveShadows = model != "valley_sky";
                }
            }

            // Smoke from the round door's chimney, and seeds that float through the evening light.
            var smoke = WorldArt.Layer(Point(root.transform, "Chimney Smoke", new Vector3(18.1f, 8.2f, 40.4f)), "Smoke",
                WorldArt.Puff, 5, 8, 0.1f, 0.3f, 0.9f, 1.7f, new Color(1, 0.94f, 0.85f, 0.4f), new Color(0.9f, 0.86f, 0.82f, 0.3f));
            WorldArt.Rate(smoke, 1.6f);
            WorldArt.Rise(smoke, 0.7f);
            WorldArt.Colors(smoke, WorldArt.Fade("FFF0DC", "D9D2CC"));
            var seeds = WorldArt.Layer(Point(root.transform, "Floating Seeds", new Vector3(3, 2.2f, 4)), "Seeds",
                WorldArt.Glow, 6, 11, 0.05f, 0.25f, 0.05f, 0.11f, new Color(1, 0.95f, 0.75f, 0.9f), new Color(1, 0.88f, 0.55f, 0.7f));
            WorldArt.Rate(seeds, 6);
            var shape = seeds.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(24, 3.5f, 16);
            foreach (var particles in new[] { smoke, seeds })
            {
                var main = particles.main;
                main.prewarm = true;
            }
            return root;
        });
    }
}
