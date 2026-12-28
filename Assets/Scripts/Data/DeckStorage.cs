using System;
using System.IO;
using System.Linq;
using PatatesJoe.Core;
using UnityEngine;

namespace PatatesJoe.Data
{
    /// <summary>
    /// The player's own deck on disk, as card ids. A deck that breaks <see cref="DeckRules"/> is neither written nor
    /// returned. Card assets are never changed.
    /// </summary>
    public sealed class DeckStorage
    {
        const int Version = 1;

        [Serializable]
        sealed class SavedDeck
        {
            public int version;
            public string[] units;
            public string[] spells;
        }

        readonly string _path;

        public DeckStorage() : this(SaveFile.PathOf("deck.json")) { }

        /// <summary>Tests use their own file.</summary>
        public DeckStorage(string path) => _path = path;

        public bool Exists => File.Exists(_path);

        /// <summary>
        /// Copies the deck file to deck.onceki.json, once. A deck from before the collection is worth keeping: the player may
        /// not own its cards any more, and saving a new deck replaces the file.
        /// </summary>
        public void KeepCopy()
        {
            string copy = Path.ChangeExtension(_path, ".onceki.json");
            if (Exists && !File.Exists(copy)) File.Copy(_path, copy);
        }

        /// <summary>Puts the deck away under the same name, with a number if there is one already. The player then has none.</summary>
        public void SetAside() => SaveFile.SetAside(_path, "onceki");

        /// <summary>False when the deck breaks the rules: the file on disk stays as it was.</summary>
        public bool Save(DeckData deck)
        {
            if (!deck.Check().IsValid) return false;
            string json = JsonUtility.ToJson(new SavedDeck
            {
                version = Version,
                units = deck.Units.Select(u => u.Id).ToArray(),
                spells = deck.Spells.Select(s => s.Id).ToArray()
            }, true);
            SaveFile.Write(_path, json);
            return true;
        }

        /// <summary>
        /// The deck to play with: the saved one, or the ready deck when there is none or it holds cards the player does not
        /// own. It may break the rules, so check it before a match.
        /// </summary>
        public DeckData Current(PlayerProgress progress, out bool isOwn)
        {
            var saved = Load(progress.Rules.Collection);
            isOwn = saved != null && saved.Units.Cast<CardData>().Concat(saved.Spells).All(progress.Unlocks.IsUnlocked);
            return isOwn ? saved : DeckData.Ready(progress.Rules.Collection, progress.Unlocks);
        }

        /// <summary>
        /// The saved deck, or null when there is none or it cannot be read. Cards that no longer exist are left out, so
        /// check the result before a match.
        /// </summary>
        public DeckData Load(CardCollection collection)
        {
            if (!Exists) return null;
            try
            {
                var saved = JsonUtility.FromJson<SavedDeck>(File.ReadAllText(_path));
                if (saved?.units == null || saved.spells == null) return null;
                return DeckData.Create(saved.units.Select(collection.Unit).Where(u => u != null),
                    saved.spells.Select(collection.Spell).Where(s => s != null));
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"The saved deck could not be read ({e.Message}).");
                return null;
            }
        }
    }
}
