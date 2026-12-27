using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// Creates assets only when missing, so rerunning a generator never undoes manual edits.
    /// Delete an asset to have it generated again.
    /// </summary>
    static class AssetWriter
    {
        public static T GetOrCreate<T>(string path, Func<T> create) where T : Object
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;

            EnsureFolder(path);
            var asset = create();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        /// <summary>The built object only serves as the template and is destroyed afterwards.</summary>
        public static GameObject GetOrCreatePrefab(string path, Func<GameObject> build)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            EnsureFolder(path);
            var template = build();
            var prefab = PrefabUtility.SaveAsPrefabAsset(template, path);
            Object.DestroyImmediate(template);
            return prefab;
        }

        public static Texture2D GetOrCreatePng(string path, Func<Texture2D> draw, Action<TextureImporter> configure)
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) == null)
            {
                EnsureFolder(path);
                var texture = draw();
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                configure(importer);
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        public static void EnsureFolder(string assetPath)
        {
            string folder = Path.GetDirectoryName(assetPath).Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(folder)) return;
            EnsureFolder(folder);
            AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), Path.GetFileName(folder));
        }

        /// <summary>Sets serialized fields by name, private ones included. Throws on a wrong name.</summary>
        public static void Set(Object target, params (string name, object value)[] fields)
        {
            var serialized = new SerializedObject(target);
            foreach (var (name, value) in fields)
            {
                var property = serialized.FindProperty(name)
                    ?? throw new ArgumentException($"{target.GetType().Name} has no serialized field '{name}'.");
                Assign(property, value);
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Assign(SerializedProperty property, object value)
        {
            switch (value)
            {
                case null: property.objectReferenceValue = null; break;
                case Object o: property.objectReferenceValue = o; break;
                case string s: property.stringValue = s; break;
                case bool b: property.boolValue = b; break;
                case Enum e: property.intValue = Convert.ToInt32(e); break;
                case int i: property.intValue = i; break;
                case float f: property.floatValue = f; break;
                case Array array:
                    property.arraySize = array.Length;
                    for (int i = 0; i < array.Length; i++) Assign(property.GetArrayElementAtIndex(i), array.GetValue(i));
                    break;
                default: throw new ArgumentException($"Unsupported value type {value.GetType().Name}.");
            }
        }
    }
}
