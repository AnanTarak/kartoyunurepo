using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using PatatesJoe.Data;
using UnityEditor;
using UnityEngine;

namespace PatatesJoe.EditorTools
{
    /// <summary>
    /// Holds the text tables against everything that asks for a text: Loc.T("...") in code, LocText in scenes and prefabs, and
    /// keys that sit in assets.
    /// </summary>
    public static class LocCheck
    {
        const string Tables = "Assets/Resources/" + Loc.Folder;
        static readonly string[] Languages = { Loc.DefaultLanguage, Loc.FallbackLanguage };

        /// <summary>
        /// Beginnings of keys that no literal in the code shows. Loc.T("slot." + x) and Loc.T($"slot.{x}") are found without it.
        /// </summary>
        static readonly string[] ComposedKeys = { };

        /// <summary>Components that write the text of their field "key" into a label. A missing key in one of them is an error.</summary>
        static readonly string[] KeyLabels = { "LocText", "LocKeyLabel", "KeyText" };

        /// <summary>Fields of the card assets, which the builders set by names that look like keys.</summary>
        static readonly string[] FieldPaths = { "passive." };
        const string Builders = "Assets/Scripts/Editor/";

        [MenuItem("Mashed!/18. Metin Tablosunu Denetle", priority = 18)]
        static void Menu() => Report();

        /// <summary>For -executeMethod: Unity ends with an error code if the tables have errors.</summary>
        public static void Batch()
        {
            if (Report().Errors.Count > 0) throw new InvalidOperationException("The text tables have errors, see above.");
        }

        static LocTable.Result Report()
        {
            var result = Run();
            foreach (string error in result.Errors) Debug.LogError("Metin tablosu: " + error);
            foreach (string warning in result.Warnings) Debug.LogWarning("Metin tablosu: " + warning);
            Debug.Log($"Mashed!: Metin tablosunda {result.Keys} anahtar, {result.Errors.Count} hata, {result.Warnings.Count} uyarı.");
            return result;
        }

        public static LocTable.Result Run() => LocTable.Check(Files(Tables), FindUsage(), Languages);

        /// <summary>Only what has to be repaired, one per line. LocTests asks for it by name, tests do not see this assembly.</summary>
        public static string[] Errors() => Run().Errors.ToArray();

        /// <summary>
        /// Joins all part_*.csv, and strings.csv if there is one, into strings.csv and then removes the parts. Throws and changes
        /// nothing if two files disagree. For -executeMethod.
        /// </summary>
        public static void MergeParts() => MergeParts(Tables);

        internal static void MergeParts(string folder)
        {
            string path = folder + "/strings.csv";
            var files = Files(folder);
            string joined = LocTable.Merge(files);
            if (LocTable.Merge(files.Append(("joined", joined))) != joined) throw new InvalidOperationException("The joined table differs from its parts.");
            File.WriteAllText(path, joined);
            // Read back from the disk before anything is removed.
            if (File.ReadAllText(path) != joined) throw new IOException("Could not write " + path);
            AssetDatabase.ImportAsset(path);
            foreach (string part in Directory.GetFiles(folder, "part_*.csv")) AssetDatabase.DeleteAsset(part.Replace('\\', '/'));
            Debug.Log($"Mashed!: {LocTable.Rows(joined).Count - 1} metin {path} tablosunda.");
        }

        static (string name, string csv)[] Files(string folder) => !Directory.Exists(folder) ? new (string, string)[0]
            : Directory.GetFiles(folder, "*.csv").OrderBy(p => p, StringComparer.Ordinal).Select(p => (Path.GetFileName(p), File.ReadAllText(p))).ToArray();

        // ---- Who asks for what ----

        static readonly Regex Literal = new Regex(@"(\$?)""((?:[^""\\\r\n]|\\.)*)""(\s*\+)?");
        static readonly Regex Call = new Regex(@"\bLoc\s*\.\s*T\s*\(\s*(\$?)""((?:[^""\\\r\n]|\\.)*)""\s*([,)+])");
        static readonly Regex Scalar = new Regex(@"^[ \t-]*(?:(?!propertyPath)\w+: )?['""]?([\w-]+(?:\.[\w-]+)+)['""]?[ \t]*$", RegexOptions.Multiline);
        static readonly Regex KeyField = new Regex(@"^  key: ['""]?([^'""\r\n]+)", RegexOptions.Multiline);

        static LocTable.Usage FindUsage()
        {
            var usage = new LocTable.Usage();
            usage.Prefixes.UnionWith(ComposedKeys);
            foreach (string path in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories)) ReadCode(path, File.ReadAllText(path), usage);

            var labels = KeyLabels.SelectMany(name => AssetDatabase.FindAssets(name + " t:MonoScript")
                .Where(guid => Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid)) == name)).ToArray();
            // Sprites, meshes and terrain hold no keys; the folders with art would only cost time.
            foreach (string path in AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith("Assets/") && !p.StartsWith("Assets/Art/")
                && (p.EndsWith(".unity") || p.EndsWith(".prefab") || p.EndsWith(".asset"))))
                ReadAsset(path, File.ReadAllText(path), labels, usage);
            return usage;
        }

        internal static void ReadCode(string path, string code, LocTable.Usage usage)
        {
            code = Regex.Replace(code, @"^\s*//.*$", "", RegexOptions.Multiline);
            foreach (Match match in Literal.Matches(code))
            {
                string text = match.Groups[2].Value;
                int hole = match.Groups[1].Length > 0 ? text.IndexOf('{') : -1;
                if (hole >= 0) text = text.Substring(0, hole);
                if (path.Replace('\\', '/').StartsWith(Builders) && FieldPaths.Any(text.StartsWith)) continue;
                // "slot." + name or $"slot.{name}", wherever the two are put together.
                if (Regex.IsMatch(text, hole >= 0 || match.Groups[3].Success ? @"^[\w-]+\.[\w.-]*$" : @"^[\w-]+(\.[\w-]+)*\.$")) usage.Prefixes.Add(text);
                else if (hole < 0) usage.Mentions.TryAdd(text, path);
            }
            foreach (Match match in Call.Matches(code))
            {
                string key = match.Groups[2].Value;
                if (match.Groups[3].Value == "+") usage.Prefixes.Add(key);
                else if (match.Groups[1].Length == 0 || !key.Contains("{")) usage.Keys.TryAdd(key, path);
            }
        }

        internal static void ReadAsset(string path, string yaml, string[] labels, LocTable.Usage usage)
        {
            // Binary files, and the many effects that are only particles, hold no text.
            if (!yaml.StartsWith("%YAML") || !yaml.Contains("\nMonoBehaviour:")) return;
            foreach (Match match in Scalar.Matches(yaml)) usage.Mentions.TryAdd(match.Groups[1].Value, path);
            if (!labels.Any(yaml.Contains)) return;
            foreach (string part in yaml.Split(new[] { "\n--- " }, StringSplitOptions.None).Where(p => labels.Any(l => p.Contains("guid: " + l))))
            {
                var key = KeyField.Match(part);
                if (key.Success) usage.Keys.TryAdd(key.Groups[1].Value.Trim(), path);
            }
        }

        /// <summary>A table that was edited is read again at once, also in play mode.</summary>
        sealed class Reloader : AssetPostprocessor
        {
            static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
            {
                if (imported.Concat(deleted).Concat(moved).Concat(movedFrom).Any(p => p.StartsWith(Tables + "/"))) Loc.Reload();
            }
        }
    }
}
