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

        public DeckStorage() : this(Path.Combine(Application.persistentDataPath, "deck.json")) { }

        /// <summary>Tests use their own file.</summary>
        public DeckStorage(string path) => _path = path;

        public bool Exists => File.Exists(_path);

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

            // Written next to the old file and then swapped, so a crash cannot leave half a deck.
            string fresh = _path + ".new";
            Directory.CreateDirectory(Path.GetDirectoryName(_path));
            File.WriteAllText(fresh, json);
            if (File.Exists(_path)) File.Replace(fresh, _path, null);
            else File.Move(fresh, _path);
            return true;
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
