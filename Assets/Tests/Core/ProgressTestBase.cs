using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PatatesJoe.Core.Tests
{
    /// <summary>The real rule assets and a save file of its own for every test.</summary>
    public abstract class ProgressTestBase
    {
        readonly List<Object> _copies = new List<Object>();

        protected string Folder { get; private set; }
        protected string FilePath => Path.Combine(Folder, "collection.json");
        protected ProgressionRules Rules { get; private set; }

        protected SaveData Saved
        {
            get => JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
            set => File.WriteAllText(FilePath, JsonUtility.ToJson(value));
        }

        [SetUp]
        public void SetUpProgress()
        {
            Folder = Path.Combine(Path.GetTempPath(), "mashed_progress_" + Guid.NewGuid());
            Directory.CreateDirectory(Folder);
            Rules = AssetDatabase.LoadAssetAtPath<ProgressionRules>("Assets/Cards/_Ilerleme.asset");
            Assert.IsNotNull(Rules, "run the menu 'Mashed! > 12'");
        }

        [TearDown]
        public void TearDownProgress()
        {
            Directory.Delete(Folder, true);
            foreach (var copy in _copies) Object.DestroyImmediate(copy);
            _copies.Clear();
        }

        /// <summary>What a start of the game does: reads the file again.</summary>
        protected PlayerProgress Open(ProgressionRules rules = null, ulong seed = 1) =>
            new PlayerProgress(rules != null ? rules : Rules, FilePath, new SeededRandom(seed));

        protected T Copy<T>(T asset, Action<SerializedObject> change) where T : Object
        {
            var copy = Object.Instantiate(asset);
            _copies.Add(copy);
            var serialized = new SerializedObject(copy);
            change(serialized);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return copy;
        }

        /// <summary>The rules as the designer may change them. Part: collection, unlocks, pots or shop.</summary>
        protected ProgressionRules With(string part, Action<SerializedObject> change) => Copy(Rules, rules =>
            rules.FindProperty(part).objectReferenceValue = Copy(rules.FindProperty(part).objectReferenceValue, change));
    }
}
