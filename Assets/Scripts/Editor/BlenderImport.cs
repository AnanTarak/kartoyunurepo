using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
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
            /// <summary>Between 0 and 1 is glass. Missing, 0 and 1 are solid.</summary>
            public float alpha;

            public bool IsGlass => alpha > 0 && alpha < 1;
        }

        /// <summary>
        /// Materials that exist and do not use the URP default shaders keep their manual edits. stylized is for potatoes and
        /// the campaign map; pub, table, valley and pot are drawn with Unity Toon Shader.
        /// </summary>
        public static void CreateMaterials(string art, bool stylized = false)
        {
            var list = JsonUtility.FromJson<MaterialList>(File.ReadAllText(art + "materials.json"));
            foreach (var entry in list.materials)
            {
                string path = $"{art}Materials/{entry.name}.mat";
                var color = new Color(entry.color[0], entry.color[1], entry.color[2]);
                var texture = entry.texture == "" ? null : Load<Texture2D>($"{art}Textures/{entry.texture}.png");
                if (entry.IsGlass)
                {
                    AssetWriter.GetOrCreate(path, () => Glass(color, texture, entry));
                    continue;
                }
                if (entry.unlit && texture != null) // A painted backdrop.
                {
                    AssetWriter.GetOrCreate(path, () => new Material(Shader.Find("Universal Render Pipeline/Unlit")) { mainTexture = texture });
                    continue;
                }
                if (entry.lit)
                {
                    AssetWriter.GetOrCreate(path, () => Lit(color, texture, entry.glow));
                    continue;
                }
                var material = AssetWriter.GetOrCreate(path, () => new Material(Shader.Find("Universal Render Pipeline/Unlit")));
                if (!material.shader.name.StartsWith("Universal Render Pipeline/")) continue;

                if (entry.unlit) ToonMaterials.ApplyInk(material, color);
                else ToonMaterials.Apply(material, color, texture, entry.glow);
                if (stylized) StylizedMaterials.Move(material);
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

        /// <summary>See-through and drawn after everything solid. Lit glass keeps its highlights at full strength.</summary>
        static Material Glass(Color color, Texture2D texture, Entry entry)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/" + (entry.unlit ? "Unlit" : "Lit"))) { mainTexture = texture };
            material.color = new Color(color.r, color.g, color.b, entry.alpha);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetFloat("_Surface", 1);
            material.SetFloat("_ZWrite", 0);
            material.SetFloat("_SrcBlend", (float)(entry.unlit ? BlendMode.SrcAlpha : BlendMode.One));
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetShaderPassEnabled("ShadowCaster", false);
            if (entry.unlit) return material;
            material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            material.SetFloat("_Smoothness", 0.85f);
            return material;
        }

        /// <summary>prefix: takes the material {prefix}{name} where there is one.</summary>
        public static GameObject Model(string art, string id, string prefix = "")
        {
            string path = $"{art}Models/{id}.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.globalScale = 1;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = importer.importCameras = importer.importLights = false;
            // The ones already mapped as well: their material may have been deleted and made anew.
            var names = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Select(m => m.name)
                .Concat(importer.GetExternalObjectMap().Keys.Where(k => k.type == typeof(Material)).Select(k => k.name)).Distinct().ToArray();
            foreach (string name in names)
            {
                var own = AssetDatabase.LoadAssetAtPath<Material>($"{art}Materials/{prefix}{name}.mat");
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), own != null ? own : Load<Material>($"{art}Materials/{name}.mat"));
            }
            importer.SaveAndReimport();
            return Load<GameObject>(path);
        }

        /// <summary>Round shading instead of facets: angles up to this many degrees become soft.</summary>
        public static void SmoothNormals(ModelImporter importer, float angle)
        {
            importer.importNormals = ModelImporterNormals.Calculate;
            importer.normalCalculationMode = ModelImporterNormalCalculationMode.AreaAndAngleWeighted;
            importer.normalSmoothingSource = ModelImporterNormalSmoothingSource.FromAngle;
            importer.normalSmoothingAngle = angle;
        }

        public static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null ? asset : throw new FileNotFoundException($"{typeof(T).Name} missing: {path}");
        }
    }
}
