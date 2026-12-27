using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace PatatesJoe.Data
{
    /// <summary>
    /// The cards the player owns. Kept in a file of its own: neither the deck file nor a card asset is ever touched.
    /// </summary>
    public sealed class UnlockState
    {
        const int Version = 1;

        [Serializable]
        sealed class SavedCollection
        {
            public int version = Version;
            /// <summary>Set to true by hand to see every card while testing.</summary>
            public bool unlockEverything;
            public List<string> unlocked = new List<string>();
        }

        readonly UnlockRules _rules;
        readonly string _path;
        readonly SavedCollection _saved;
        bool _changed;

        public UnlockState(UnlockRules rules) : this(rules, Path.Combine(Application.persistentDataPath, "collection.json")) { }

        /// <summary>Tests use their own file. Without rules nothing is locked.</summary>
        public UnlockState(UnlockRules rules, string path)
        {
            _rules = rules;
            _path = path;
            _saved = Read(path);
        }

        public bool IsUnlocked(CardData card) => _rules == null || _rules.UnlockEverything || _saved.unlockEverything
            || !_rules.LockedAtStart.Contains(card) || _saved.unlocked.Contains(card.Id);

        /// <summary>Opens cards for this session. <see cref="Save"/> makes it last.</summary>
        public void Unlock(IEnumerable<CardData> cards)
        {
            foreach (var card in cards)
            {
                if (IsUnlocked(card)) continue;
                _saved.unlocked.Add(card.Id);
                _changed = true;
            }
        }

        /// <summary>Writes the file only when there is something new.</summary>
        public void Save()
        {
            if (!_changed) return;
            SaveFile.Write(_path, JsonUtility.ToJson(_saved, true));
            _changed = false;
        }

        static SavedCollection Read(string path)
        {
            if (!File.Exists(path)) return new SavedCollection();
            try
            {
                var saved = JsonUtility.FromJson<SavedCollection>(File.ReadAllText(path)) ?? new SavedCollection();
                saved.unlocked = saved.unlocked ?? new List<string>();
                return saved;
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"The card collection could not be read ({e.Message}).");
                return new SavedCollection();
            }
        }
    }
}
