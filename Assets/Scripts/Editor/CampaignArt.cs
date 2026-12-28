using System;
using System.IO;
using System.Linq;
using PatatesJoe.Arena;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static PatatesJoe.EditorTools.BlenderImport;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// Materials and prefab of the campaign map from BlenderSource/build_campaign.py. The prefab and every material are made
    /// once: what you change on them stays. Delete the prefab to have it laid out anew.
    /// </summary>
    static class CampaignArt
    {
        public const string Prefab = "Assets/Prefabs/Campaign/CampaignMap.prefab";
        const string Art = "Assets/Art/Campaign/";

        /// <summary>Written by the Blender script: x, y, z of every point, one after the other.</summary>
        [Serializable] sealed class Layout { public float[] stops; public Way[] paths; }
        [Serializable] sealed class Way { public float[] points; }

        internal static void Connect()
        {
            if (!File.Exists(Art + "layout.json"))
            {
                Debug.Log($"Mashed!: {Art} yok, harita atlandı.");
                return;
            }
            Textures();
            Materials();
            foreach (string model in Models())
            {
                ((ModelImporter)AssetImporter.GetAtPath($"{Art}Models/{model}.fbx")).importTangents = ModelImporterTangents.None;
                Model(Art, model);
            }
            AssetWriter.GetOrCreatePrefab(Prefab, Build);
        }

        static string[] Models() => Directory.GetFiles(Art + "Models", "*.fbx").Select(Path.GetFileNameWithoutExtension).OrderBy(m => m).ToArray();

        static void Textures()
        {
            foreach (string file in Directory.GetFiles(Art + "Textures", "*.png"))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(file.Replace('\\', '/'));
                bool clouds = Path.GetFileNameWithoutExtension(file) == "clouds";
                var wrap = clouds ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                if (importer.wrapMode == wrap && importer.sRGBTexture != clouds && importer.anisoLevel == 6) continue;
                importer.wrapMode = wrap;
                importer.sRGBTexture = !clouds;
                importer.anisoLevel = 6;
                importer.SaveAndReimport();
            }
        }

        static void Materials()
        {
            Own("water", "PatatesJoe/ValleyWater", m =>
            {
                m.SetColor("_DeepColor", new Color(0.13f, 0.4f, 0.5f));
                m.SetColor("_ShallowColor", new Color(0.28f, 0.6f, 0.63f));
                m.SetColor("_GlintColor", new Color(0.5f, 0.78f, 0.76f));
            });
            Own("grass", "PatatesJoe/WindGrass", m =>
            {
                m.SetColor("_RootColor", new Color(0.24f, 0.42f, 0.14f));
                m.SetColor("_TipColor", new Color(0.7f, 0.82f, 0.34f));
                m.SetFloat("_WindStrength", 0.06f);
            });
            Own("fog", "Mashed/CampaignFog", m => m.SetTexture("_CloudMap", Load<Texture2D>(Art + "Textures/clouds.png")));

            var painted = new[] { "leaf", "wood", "stone", "paint" };
            var fresh = painted.Concat(Enumerable.Range(1, 5).Select(k => $"ground_{k}"))
                .Where(m => AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(m)) == null).ToArray();
            CreateMaterials(Art, stylized: true);
            foreach (string name in fresh)
            {
                var material = Load<Material>(MaterialPath(name));
                bool ground = name.StartsWith("ground");
                material.SetFloat("_VertexPaint", ground ? 0 : 1);
                material.SetFloat("_Gloss", 0);
                material.SetFloat("_Edge", 0); // Alpha holds the crevices; edges are painted.
                material.SetFloat("_Rim", ground ? 0 : 0.35f);
                material.SetFloat("_BrushNormal", ground ? 0.25f : 0.4f);
                material.SetFloat("_BrushTone", ground ? 0.1f : 0.3f);
                material.SetFloat("_BrushScale", 0.45f);
                material.SetFloat("_Turning", 0.45f);
                EditorUtility.SetDirty(material);
            }
        }

        static string MaterialPath(string name) => $"{Art}Materials/{name}.mat";

        static void Own(string name, string shader, Action<Material> set) => AssetWriter.GetOrCreate(MaterialPath(name), () =>
        {
            var material = new Material(Shader.Find(shader));
            set(material);
            return material;
        });

        static GameObject Build()
        {
            var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(Art + "layout.json"));
            var root = new GameObject("CampaignMap");
            var scenery = Child("Scenery", root.transform, Vector3.zero);
            foreach (string model in Models())
            {
                var part = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>($"{Art}Models/{model}.fbx"), scenery);
                part.transform.localRotation = MatchSceneBuilder.Turned * part.transform.localRotation;
                bool moves = model.Contains("water") || model.Contains("grass") || model.Contains("fog");
                foreach (var renderer in part.GetComponentsInChildren<Renderer>())
                {
                    renderer.shadowCastingMode = moves ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, moves ? 0 : StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                }
            }

            var stopRoot = Child("Stops", root.transform, Vector3.zero);
            var stops = Points(layout.stops).Select((p, i) => Child($"Stop {i + 1}", stopRoot, p)).ToArray();
            var pathRoot = Child("Paths", root.transform, Vector3.zero);
            var paths = layout.paths.Select((way, i) =>
            {
                var path = Child($"Path {i + 1}-{i + 2}", pathRoot, Vector3.zero);
                foreach (var point in Points(way.points)) Child("Point", path, point);
                return path;
            }).ToArray();
            AssetWriter.Set(root.AddComponent<CampaignMap>(), ("stops", stops), ("paths", paths));
            return root;
        }

        static Vector3[] Points(float[] numbers) =>
            Enumerable.Range(0, numbers.Length / 3).Select(i => new Vector3(numbers[i * 3], numbers[i * 3 + 1], numbers[i * 3 + 2])).ToArray();

        static Transform Child(string name, Transform parent, Vector3 position)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = position;
            return child;
        }
    }
}
