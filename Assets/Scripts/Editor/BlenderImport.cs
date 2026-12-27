using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// Import settings for everything the scripts in BlenderSource write: toon materials from materials.json and FBX
    /// files with scale 1, no rig and materials remapped by name.
    /// </summary>
    static class BlenderImport
    {
        [Serializable] sealed class MaterialList { public Entry[] materials; }

        [Serializable] sealed class Entry
        {
            public string name;
            public float[] color;
            public string texture;
            public bool unlit;
            public float glow;
            /// <summary>Soft light instead of toon bands.</summary>
            public bool lit;
        }

        /// <summary>Materials that exist and do not use the URP default shaders keep their manual edits.</summary>
        public static void CreateMaterials(string art)
        {
            var list = JsonUtility.FromJson<MaterialList>(File.ReadAllText(art + "materials.json"));
            foreach (var entry in list.materials)
            {
                string path = $"{art}Materials/{entry.name}.mat";
                var color = new Color(entry.color[0], entry.color[1], entry.color[2]);
                var texture = entry.texture == "" ? null : Load<Texture2D>($"{art}Textures/{entry.texture}.png");
                if (entry.lit)
                {
                    AssetWriter.GetOrCreate(path, () => Lit(color, texture, entry.glow));
                    continue;
                }
                var material = AssetWriter.GetOrCreate(path, () => new Material(Shader.Find("Universal Render Pipeline/Unlit")));
                if (!material.shader.name.StartsWith("Universal Render Pipeline/")) continue;

                if (entry.unlit) ToonMaterials.ApplyInk(material, color);
                else ToonMaterials.Apply(material, color, texture, entry.glow);
                EditorUtility.SetDirty(material);
            }
        }

        static Material Lit(Color color, Texture2D texture, float glow)
        {
            // Things that are only lit are a shade darker than in Blender: a dim room behind a bright table.
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = glow > 0 ? color : color * new Color(0.82f, 0.8f, 0.8f), mainTexture = texture };
            material.SetFloat("_Smoothness", 0.08f);
            if (glow <= 0) return material;
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            material.SetColor("_EmissionColor", color * glow);
            return material;
        }

        public static GameObject Model(string art, string id)
        {
            string path = $"{art}Models/{id}.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.globalScale = 1;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = importer.importCameras = importer.importLights = false;
            foreach (var embedded in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name),
                    Load<Material>($"{art}Materials/{embedded.name}.mat"));
            importer.SaveAndReimport();
            return Load<GameObject>(path);
        }

        public static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null ? asset : throw new FileNotFoundException($"{typeof(T).Name} missing: {path}");
        }
    }
}
