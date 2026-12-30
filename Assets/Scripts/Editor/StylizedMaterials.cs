using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static PatatesJoe.EditorTools.BlenderImport;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// Moves the materials of the potatoes, the arena island, the bottle and what flies over it to the shader "Mashed/Stylized", never those of pub, table
    /// and cards. Each material is moved once and labelled, so that what you change afterwards stays.
    /// </summary>
    static class StylizedMaterials
    {
        public const string ShaderName = "Mashed/Stylized";
        const string Art = "Assets/Art/Stylized/";
        /// <summary>Asset labels: moved once, and put back by menu 18.</summary>
        const string Moved = "MashedStylized", PutBack = "MashedToon";

        static readonly string[] Island = { "grass_arena", "slot_stone" };
        const string ArenaPrefix = "arena_";
        static readonly string[] Folders = { "Assets/Art/Potatoes/Materials", "Assets/Art/Placeholder/Materials", WorldArt.Art + "Materials", BattleBuilder.Art + "Materials" };

        /// <summary>
        /// Models that are only seen in the arena: the island, projectiles and spells. What they share with the table they get
        /// as copies of their own.
        /// </summary>
        internal static bool InArena(string model) =>
            Island.Contains(model) || model.StartsWith("shot_") || model == "kalkan_balonu" || File.Exists($"Assets/Cards/Spells/{model}.asset");

        /// <summary>The model with its materials, of which the arena's own come first.</summary>
        internal static GameObject WorldModel(string model) => Model(WorldArt.Art, model, InArena(model) ? ArenaPrefix : "");

        /// <summary>What must never follow the arena's light and night, even if somebody uses one of its materials there.</summary>
        static readonly string[] Outside = { "Assets/Prefabs/Pub", "Assets/Prefabs/Cards", "Assets/Prefabs/UI", "Assets/Prefabs/Valley", "Assets/Prefabs/Pot" };

        [MenuItem("Mashed!/17. Stilize Shader'ı Uygula", priority = 17)]
        static void ApplyFromMenu()
        {
            Apply();
            foreach (var material in Labelled(PutBack).Where(ToonMaterials.IsToon))
            {
                material.shader = Stylized;
                Mark(material, Moved);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Mashed!: patatesler ve arena stilize shader ile çiziliyor.");
        }

        [MenuItem("Mashed!/18. Eski Toon Shader'a Dön", priority = 18)]
        public static void BackToToon()
        {
            foreach (var material in Labelled(Moved).Where(IsStylized))
            {
                ToonMaterials.PutBack(material);
                Mark(material, PutBack);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Mashed!: patatesler ve arena yeniden Unity Toon Shader ile çiziliyor. Geri almak için: Mashed! > 17.");
        }

        /// <summary>Moves what has never been moved. Running it again changes nothing.</summary>
        public static void Apply()
        {
            foreach (string model in WorldModels().Where(InArena)) OwnMaterials(model);
            var outside = new HashSet<string>(AssetDatabase.GetDependencies(AssetDatabase.FindAssets("t:Prefab", Outside)
                .Select(AssetDatabase.GUIDToAssetPath).Concat(TableModels().Select(ModelPath)).ToArray(), true));
            var arena = new HashSet<string>(AssetDatabase.GetDependencies(WorldModels().Where(InArena).Select(ModelPath).ToArray(), true));
            foreach (var material in Materials())
            {
                string path = AssetDatabase.GetAssetPath(material);
                bool inScope = !path.StartsWith(WorldArt.Art) || arena.Contains(path);
                if (inScope && !outside.Contains(path) && ToonMaterials.IsToon(material) && !AssetDatabase.GetLabels(material).Any(l => l == Moved || l == PutBack))
                    Move(material);
            }
        }

        public static bool IsStylized(Material material) => material.shader.name == ShaderName;

        /// <summary>From Unity Toon Shader to ours: the colours stay, the new values are set once.</summary>
        internal static void Move(Material material)
        {
            material.shader = Stylized;
            material.SetTexture("_BrushMap", Brush);
            foreach (var (property, value) in Surface(material.name)) material.SetFloat(property, value);
            if (material.name.StartsWith(ArenaPrefix)) material.SetColor("_ShadowTint", new Color(0.8f, 0.92f, 1));
            if (Pale.Contains(material.name))
            {
                material.SetColor("_LightTint", new Color(0.77f, 0.76f, 0.74f));
                material.SetFloat("_Gloss", 0);
                material.SetFloat("_Rim", 0.1f);
            }
            Mark(material, Moved);
        }

        static Shader Stylized => Shader.Find(ShaderName);

        static void Mark(Material material, string label)
        {
            EditorUtility.SetDirty(material);
            if (!AssetDatabase.Contains(material)) return;
            AssetDatabase.SetLabels(material, AssetDatabase.GetLabels(material).Where(l => l != Moved && l != PutBack).Append(label).ToArray());
        }

        static IEnumerable<Material> Materials() =>
            AssetDatabase.FindAssets("t:Material", Folders).Select(guid => Load<Material>(AssetDatabase.GUIDToAssetPath(guid)));

        static Material[] Labelled(string label) => Materials().Where(m => AssetDatabase.GetLabels(m).Contains(label)).ToArray();

        // ---- The arena's own materials ----

        static string ModelPath(string model) => $"{WorldArt.Art}Models/{model}.fbx";

        static IEnumerable<string> WorldModels() => Directory.GetFiles(WorldArt.Art + "Models", "*.fbx").Select(Path.GetFileNameWithoutExtension);
        static IEnumerable<string> TableModels() => WorldModels().Where(m => !InArena(m));

        /// <summary>Copies what the model shares with the table or anything else, with the values it has now, and links the copies.</summary>
        static void OwnMaterials(string model)
        {
            var shared = new HashSet<string>(AssetDatabase.GetDependencies(TableModels().Select(ModelPath).ToArray(), true));
            var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath(model));
            foreach (var part in importer.GetExternalObjectMap().Where(p => p.Key.type == typeof(Material) && p.Value != null))
            {
                string source = AssetDatabase.GetAssetPath(part.Value);
                if (shared.Contains(source))
                    AssetWriter.GetOrCreate($"{WorldArt.Art}Materials/{ArenaPrefix}{part.Key.name}.mat", () => new Material((Material)part.Value));
            }
            bool round = !Island.Contains(model) || importer.importNormals == ModelImporterNormals.Calculate;
            bool linked = round && importer.GetExternalObjectMap().Values.All(m => !shared.Contains(AssetDatabase.GetAssetPath(m)));
            if (linked) return;
            if (!round) SmoothNormals(importer, 62);
            WorldModel(model);
        }

        // ---- Values ----

        static readonly string[] Metal =
        {
            "steel", "iron", "sword", "knife", "edge", "brass", "silver", "rivet", "bolt", "gun", "armor", "chain", "helm", "lance", "button", "guard"
        };
        static readonly string[] Wet = { "eye", "lens", "nose", "lip", "tooth", "crystal", "spark" };
        /// <summary>Paper and light paint right under the match lamp: with all of its light they would bloom.</summary>
        static readonly string[] Pale = { "bottle_label", "burnt" };
        static readonly string[] Soft = { "hair", "fur", "beard", "cloth", "denim", "linen", "cape", "bandana", "hat", "vest", "ruffle", "ribbon", "leopard", "camo", "suit" };

        /// <summary>Highlight, strokes and edges by what the thing is made of, which its name tells.</summary>
        static (string, float)[] Surface(string name)
        {
            bool Is(string[] words) => words.Any(w => name.Contains(w));
            if (name == ArenaPrefix + "ground")
                return Look(gloss: 0, size: 0.5f, strokes: 0.55f, tone: 0.3f, scale: 0.4f, rim: 0, edge: 0, turning: 0.5f);
            if (name.StartsWith(ArenaPrefix + "stone")) return Look(gloss: 0.06f, size: 0.6f, strokes: 0.45f, tone: 0.4f, scale: 0.55f, rim: 0.35f, edge: 0.7f, turning: 0.3f);
            if (name.StartsWith("skin_")) return Look(gloss: 0.15f, size: 0.65f, strokes: 0.25f, tone: 0.2f, scale: 0.7f, rim: 0.65f, edge: 0.25f, turning: 0.5f);
            if (Is(Metal)) return Look(gloss: 0.55f, size: 0.4f, strokes: 0.14f, tone: 0.16f, scale: 1.2f, rim: 0.5f, edge: 0.75f, turning: 0.05f);
            if (Is(Wet)) return Look(gloss: 0.5f, size: 0.2f, strokes: 0, tone: 0, scale: 1, rim: 0.15f, edge: 0, turning: 0.1f);
            if (Is(Soft)) return Look(gloss: 0, size: 0.5f, strokes: 0.4f, tone: 0.35f, scale: 1.1f, rim: 0.45f, edge: 0.35f, turning: 0.25f);
            if (name.StartsWith(ArenaPrefix)) return Look(gloss: 0, size: 0.5f, strokes: 0.45f, tone: 0.35f, scale: 0.8f, rim: 0.3f, edge: 0.45f, turning: 0.4f);
            return Look(gloss: 0.08f, size: 0.5f, strokes: 0.25f, tone: 0.2f, scale: 1, rim: 0.4f, edge: 0.4f, turning: 0.3f);
        }

        static (string, float)[] Look(float gloss, float size, float strokes, float tone, float scale, float rim, float edge, float turning) => new[]
        {
            ("_Gloss", gloss), ("_GlossSize", size), ("_BrushNormal", strokes), ("_BrushTone", tone), ("_BrushScale", scale),
            ("_Rim", rim), ("_Edge", edge), ("_Turning", turning)
        };

        // ---- Brush strokes ----

        /// <summary>Tiling dabs of a flat brush: slope in red and green, height in blue.</summary>
        internal static Texture2D Brush => AssetWriter.GetOrCreatePng(Art + "brush.png", DrawBrush, importer =>
        {
            importer.sRGBTexture = false;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.anisoLevel = 4;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        });

        static Texture2D DrawBrush()
        {
            const int size = 512;
            var height = new float[size * size];
            var random = new System.Random(7);
            float Range(float a, float b) => a + (b - a) * (float)random.NextDouble();
            for (int dab = 0; dab < 900; dab++)
            {
                float length = Range(34, 74), width = Range(9, 19), level = Range(0.15f, 0.85f), angle = 0.7f + Range(-0.55f, 0.55f), bend = Range(-0.006f, 0.006f);
                int cx = random.Next(size), cy = random.Next(size), reach = Mathf.CeilToInt(length + width);
                float c = Mathf.Cos(angle), s = Mathf.Sin(angle), bristle = Range(0, 100);
                for (int dy = -reach; dy <= reach; dy++)
                    for (int dx = -reach; dx <= reach; dx++)
                    {
                        float along = dx * c + dy * s, across = -dx * s + dy * c + bend * along * along;
                        float inside = 1 - Mathf.Max(Mathf.Abs(across) / width, Mathf.Abs(along) / length);
                        if (inside <= 0) continue;
                        float hairs = Mathf.PerlinNoise(across * 0.55f + bristle, along * 0.03f + bristle) - 0.5f;
                        float cover = Mathf.Clamp01(inside * 6 + hairs * 1.6f * Mathf.Clamp01(Mathf.Abs(along) / length * 1.5f));
                        // Paint piles up at the sides of a dab.
                        float paint = level + hairs * 0.3f + 0.12f * Mathf.Pow(Mathf.Clamp01(Mathf.Abs(across) / width), 3);
                        int k = (cy + dy + size * 4) % size * size + (cx + dx + size * 4) % size;
                        height[k] = Mathf.Lerp(height[k], paint, cover * 0.9f);
                    }
            }
            for (int pass = 0; pass < 2; pass++) height = Softened(height, size);
            float At(int x, int y) => height[(y + size) % size * size + (x + size) % size];
            return PlaceholderArt.Draw(size, (x, y) =>
            {
                float dx = At(x - 1, y) - At(x + 1, y) + 0.5f * (At(x - 2, y) - At(x + 2, y));
                float dy = At(x, y - 1) - At(x, y + 1) + 0.5f * (At(x, y - 2) - At(x, y + 2));
                return new Color(0.5f + dx * 1.3f, 0.5f + dy * 1.3f, Mathf.Clamp01(At(x, y)), 1);
            });
        }

        static float[] Softened(float[] height, int size) => height.Select((_, k) =>
        {
            float sum = 0;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    sum += height[(k / size + dy + size) % size * size + (k % size + dx + size) % size];
            return sum / 9;
        }).ToArray();
    }

    /// <summary>
    /// Paints worn edges and crevices into the vertex colours of potatoes and arena while they are imported: red is 1 minus
    /// the crevice, green 1 minus the edge. White, which a mesh without colours has, is neither.
    /// </summary>
    sealed class EdgePainter : AssetPostprocessor
    {
        public override uint GetVersion() => 2;

        void OnPostprocessModel(GameObject model)
        {
            string name = Path.GetFileNameWithoutExtension(assetPath);
            if (!assetPath.StartsWith("Assets/Art/Potatoes/") && !(assetPath.StartsWith(WorldArt.Art) && StylizedMaterials.InArena(name))) return;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true)) Paint(filter.sharedMesh);
        }

        static void Paint(Mesh mesh)
        {
            var points = mesh.vertices;
            var triangles = mesh.triangles;
            // Vertices split by normals or UVs are one point of the shape.
            var ids = new Dictionary<Vector3Int, int>();
            var id = points.Select(p =>
            {
                var key = Vector3Int.RoundToInt(p * 5000);
                if (!ids.TryGetValue(key, out int i)) ids[key] = i = ids.Count;
                return i;
            }).ToArray();
            var normals = new Vector3[ids.Count];
            var bend = new float[ids.Count];
            var count = new int[ids.Count];
            for (int t = 0; t < triangles.Length; t += 3)
            {
                Vector3 a = points[triangles[t]], b = points[triangles[t + 1]], c = points[triangles[t + 2]];
                var normal = Vector3.Cross(b - a, c - a).normalized;
                for (int k = 0; k < 3; k++)
                    normals[id[triangles[t + k]]] += normal * Vector3.Angle(points[triangles[t + (k + 1) % 3]] - points[triangles[t + k]], points[triangles[t + (k + 2) % 3]] - points[triangles[t + k]]);
            }
            for (int i = 0; i < normals.Length; i++) normals[i].Normalize();
            for (int t = 0; t < triangles.Length; t++)
            {
                int from = triangles[t], to = triangles[t % 3 == 2 ? t - 2 : t + 1];
                var way = (points[to] - points[from]).normalized;
                bend[id[from]] -= Vector3.Dot(normals[id[from]], way);
                bend[id[to]] += Vector3.Dot(normals[id[to]], way);
                count[id[from]]++;
                count[id[to]]++;
            }
            mesh.colors32 = id.Select(i =>
            {
                float b = count[i] > 0 ? bend[i] / count[i] : 0;
                byte Rest(float x) => (byte)Mathf.RoundToInt(255 * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.1f, 0.5f, x))));
                return new Color32(Rest(-b), Rest(b), 255, 255);
            }).ToArray();
        }
    }
}
