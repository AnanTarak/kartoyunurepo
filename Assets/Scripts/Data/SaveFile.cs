using System.IO;
using UnityEngine;

namespace PatatesJoe.Data
{
    public static class SaveFile
    {
        /// <summary>Set by the play mode tests, so that no test ever writes to the player's own files. Null: the real place.</summary>
        internal static string TestFolder { get; set; }

        internal static string PathOf(string file) => Path.Combine(TestFolder ?? Application.persistentDataPath, file);

        /// <summary>Written next to the old file and then swapped, so a crash cannot leave half a file.</summary>
        internal static void Write(string path, string text)
        {
            string fresh = path + ".new";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(fresh, text);
            if (File.Exists(path)) File.Replace(fresh, path, null);
            else File.Move(fresh, path);
        }

        /// <summary>
        /// Renames a file, collection.json to collection.bozuk.json, so that the next <see cref="Write"/> does not destroy
        /// what may still be saved by hand. An older one that was kept is never replaced.
        /// </summary>
        internal static void SetAside(string path, string mark = "bozuk")
        {
            if (!File.Exists(path)) return;
            string kept = Path.ChangeExtension(path, $".{mark}.json");
            for (int i = 2; File.Exists(kept); i++) kept = Path.ChangeExtension(path, $".{mark}{i}.json");
            File.Move(path, kept);
        }
    }
}
