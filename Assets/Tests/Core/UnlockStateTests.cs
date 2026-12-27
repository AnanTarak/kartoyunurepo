using System.IO;
using NUnit.Framework;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace PatatesJoe.Core.Tests
{
    /// <summary>Which cards are open, and that the answer lives in a file of its own.</summary>
    public sealed class UnlockStateTests
    {
        string _path;
        CardCollection _collection;
        UnlockRules _rules;
        CardData _locked, _open;

        [SetUp]
        public void SetUp()
        {
            _path = Path.Combine(Path.GetTempPath(), "mashed_unlock_" + System.Guid.NewGuid() + ".json");
            _collection = AssetDatabase.LoadAssetAtPath<CardCollection>("Assets/Cards/_Koleksiyon.asset");
            _locked = _collection.Units[0];
            _open = _collection.Units[1];
            _rules = ScriptableObject.CreateInstance<UnlockRules>();
            var serialized = new SerializedObject(_rules);
            serialized.FindProperty("lockedAtStart").arraySize = 1;
            serialized.FindProperty("lockedAtStart").GetArrayElementAtIndex(0).objectReferenceValue = _locked;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            File.Delete(_path);
            Object.DestroyImmediate(_rules);
        }

        UnlockState Load() => new UnlockState(_rules, _path);

        [Test]
        public void OnlyListedCardsStartLockedAndLookingWritesNothing()
        {
            var state = Load();
            Assert.IsFalse(state.IsUnlocked(_locked));
            Assert.IsTrue(state.IsUnlocked(_open));
            state.Unlock(new[] { _open }); // Open already.
            state.Save();
            Assert.IsFalse(File.Exists(_path));
        }

        [Test]
        public void AnUnlockedCardStaysOpenOnceSaved()
        {
            var state = Load();
            state.Unlock(new[] { _locked });
            Assert.IsTrue(state.IsUnlocked(_locked));
            Assert.IsFalse(Load().IsUnlocked(_locked), "not saved yet");
            state.Save();
            Assert.IsTrue(Load().IsUnlocked(_locked));
        }

        [Test]
        public void EverythingOpensThroughTheInspectorOrTheSaveFile()
        {
            File.WriteAllText(_path, "{ \"unlockEverything\": true }");
            Assert.IsTrue(Load().IsUnlocked(_locked));
            File.Delete(_path);
            Assert.IsFalse(Load().IsUnlocked(_locked));

            var serialized = new SerializedObject(_rules);
            serialized.FindProperty("unlockEverything").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.IsTrue(Load().IsUnlocked(_locked));
        }

        [Test]
        public void ABrokenFileCountsAsEmpty()
        {
            File.WriteAllText(_path, "{ not json");
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("could not be read"));
            Assert.IsFalse(Load().IsUnlocked(_locked));
        }
    }
}
