using System;
using System.IO;
using System.Linq;
using PatatesJoe.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static PatatesJoe.EditorTools.BlenderImport;

namespace PatatesJoe.EditorTools
{
    // Materials and import settings for what build_farm.py has written. Every material is made once: what you change stays.
    static partial class FarmSceneBuilder
    {
        const string ArtFolder = "Assets/Art/Farm/", Potato = "farm_potato";

        static string[] Models => Directory.GetFiles(ArtFolder + "Models", "*.fbx").Select(Path.GetFileNameWithoutExtension).OrderBy(m => m).ToArray();

        static void Art()
        {
            foreach (string texture in new[] { "farm_ground", "farm_sky", "farm_ranges" })
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath($"{ArtFolder}Textures/{texture}.png");
                if (importer.wrapMode == TextureWrapMode.Clamp) continue;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.anisoLevel = 8;
                importer.SaveAndReimport();
            }

            AssetWriter.GetOrCreate(MaterialPath("grass"), () =>
            {
                // The colours of the grass on the map, a little deeper: here one stands in it.
                var grass = new Material(Shader.Find("PatatesJoe/WindGrass"));
                grass.SetColor("_RootColor", new Color(0.2f, 0.37f, 0.12f));
                grass.SetColor("_TipColor", new Color(0.62f, 0.76f, 0.3f));
                grass.SetFloat("_WindStrength", 0.055f);
                return grass;
            });
            var painted = new[] { "leaf", "wood", "stone", "paint", "land", "farm_ground" };
            var fresh = painted.Where(m => AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(m)) == null).ToArray();
            CreateMaterials(ArtFolder, stylized: true);
            foreach (string name in fresh)
            {
                // As on the campaign map, see CampaignArt.
                var material = Load<Material>(MaterialPath(name));
                bool ground = name == "farm_ground" || name == "land";
                material.SetFloat("_VertexPaint", name == "farm_ground" ? 0 : 1);
                material.SetFloat("_Gloss", 0);
                material.SetFloat("_Edge", 0);
                material.SetFloat("_Rim", ground ? 0 : 0.3f);
                material.SetFloat("_BrushNormal", name == "land" ? 0 : ground ? 0.28f : 0.35f);
                material.SetFloat("_BrushTone", name == "land" ? 0 : ground ? 0.16f : 0.28f);
                material.SetFloat("_BrushScale", ground ? 0.8f : 0.7f);
                material.SetFloat("_Turning", ground ? 0.3f : 0.4f);
                EditorUtility.SetDirty(material);
            }

            foreach (string model in Models)
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath($"{ArtFolder}Models/{model}.fbx");
                if (importer.GetExternalObjectMap().Count > 0) continue; // Done before.
                importer.importTangents = ModelImporterTangents.None;
                Model(ArtFolder, model);
            }
        }

        static string MaterialPath(string name) => $"{ArtFolder}Materials/{name}.mat";

        static GameObject PotatoPrefab => AssetWriter.GetOrCreatePrefab("Assets/Prefabs/Farm/FarmPotato.prefab", () =>
        {
            var root = new GameObject("FarmPotato") { layer = IgnoreRaycast };
            var model = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>($"{ArtFolder}Models/{Potato}.fbx"), root.transform);
            model.transform.localRotation = MatchSceneBuilder.Turned * model.transform.localRotation;
            foreach (var part in model.GetComponentsInChildren<Transform>()) part.gameObject.layer = IgnoreRaycast;
            root.AddComponent<FarmPotato>();
            return root;
        });
    }
}
