using System.IO;

namespace PatatesJoe.Data
{
    static class SaveFile
    {
        /// <summary>Written next to the old file and then swapped, so a crash cannot leave half a file.</summary>
        public static void Write(string path, string text)
        {
            string fresh = path + ".new";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(fresh, text);
            if (File.Exists(path)) File.Replace(fresh, path, null);
            else File.Move(fresh, path);
        }
    }
}
