using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

        /// <summary>Patates Joe. The field gives him to the player before the first pot.</summary>
        protected PotatoCardData Joe => Rules.Collection.Units.Single(u => u.IsStoryCard);

        /// <summary>A unit with as many copies as its upgrades use up.</summary>
        protected CardCopies Full(PotatoCardData unit) => new CardCopies { id = unit.Id, extra = Rules.Economy.CopiesToTop(0) };

        /// <summary>Units and copies the player ever got, those that upgrades used up included.</summary>
        protected static int Pieces(PlayerProgress progress) => progress.Rules.Collection.Units.Where(u => u != null && progress.Unlocks.IsUnlocked(u))
            .Sum(u => 1 + progress.ExtraCopies(u) + progress.Rules.Economy.CopiesToTop(0) - progress.Rules.Economy.CopiesToTop(progress.EliteOf(u)));

        protected T Copy<T>(T asset, Action<SerializedObject> change) where T : Object
        {
            var copy = Object.Instantiate(asset);
            _copies.Add(copy);
            var serialized = new SerializedObject(copy);
            change(serialized);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return copy;
        }

        /// <summary>The rules as the designer may change them. Part: collection, unlocks, pots, shop or economy.</summary>
        protected ProgressionRules With(string part, Action<SerializedObject> change) => Copy(Rules, rules =>
            rules.FindProperty(part).objectReferenceValue = Copy(rules.FindProperty(part).objectReferenceValue, change));
    }
}
