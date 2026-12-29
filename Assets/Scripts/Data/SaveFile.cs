using System.IO;
using UnityEngine;

namespace PatatesJoe.Data
{
    public static class SaveFile
    {
        /// <summary>Set by the play mode tests, so that no test ever writes to the player's own files. Null: the real place.</summary>
        internal static string TestFolder { get; set; }

        internal static string Root => TestFolder ?? Application.persistentDataPath;

        internal const string SlotsFolder = "saves";

        internal static string FolderOf(int slot) => Path.Combine(Root, SlotsFolder, "slot" + (slot + 1));

        /// <summary>In the folder of the loaded slot. Without one it is the single save from before the slots.</summary>
        internal static string PathOf(string file) => Path.Combine(SaveSlots.Active is int slot ? FolderOf(slot) : Root, file);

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
