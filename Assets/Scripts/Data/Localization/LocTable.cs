using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace PatatesJoe.Data
{
    /// <summary>Reads, writes, joins and checks the CSV files behind Loc. Knows nothing of the project's folders.</summary>
    public static class LocTable
    {
        public const string KeyColumn = "key";

        /// <summary>
        /// RFC 4180: a field in quotes may hold commas, line breaks and doubled quotes. Empty lines are left out. A quote in the
        /// middle of a plain field is a letter like any other.
        /// </summary>
        public static List<List<string>> Rows(string csv) => Rows(csv, out _);

        /// <summary>open: a quote was never closed, so the last field swallowed the rest of the file.</summary>
        public static List<List<string>> Rows(string csv, out bool open)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var field = new StringBuilder();
            bool quoted = false, wasQuoted = false;
            csv = (csv ?? "").TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n');
            for (int i = 0; i < csv.Length; i++)
            {
                char c = csv[i];
                if (quoted)
                {
                    if (c != '"') field.Append(c);
                    else if (i + 1 < csv.Length && csv[i + 1] == '"') field.Append(csv[++i]);
                    else quoted = false;
                }
                else if (c == '"' && field.Length == 0 && !wasQuoted) quoted = wasQuoted = true;
                else if (c == ',') EndField();
                else if (c == '\n') EndRow();
                else field.Append(c);
            }
            open = quoted;
            if (field.Length > 0 || row.Count > 0 || wasQuoted) EndRow();
            return rows;

            void EndField()
            {
                row.Add(field.ToString());
                field.Clear();
                wasQuoted = false;
            }

            void EndRow()
            {
                bool empty = row.Count == 0 && field.Length == 0 && !wasQuoted;
                EndField();
                if (!empty) rows.Add(row);
                row = new List<string>();
            }
        }

        /// <summary>The CSV that Rows reads back as the same rows.</summary>
        public static string Write(IEnumerable<IEnumerable<string>> rows)
        {
            var csv = new StringBuilder();
            foreach (var row in rows)
                csv.Append(string.Join(",", row.Select(Quote))).Append('\n');
            return csv.ToString();

            // Spaces at the ends are quoted as well, or the next spreadsheet drops them.
            string Quote(string field) => field.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0 && field == field.Trim()
                ? field : "\"" + field.Replace("\"", "\"\"") + "\"";
        }

        // ---- One table out of several ----

        /// <summary>
        /// All rows in one table, sorted by key. The same row twice is one row. Throws and names every reason if anything would get
        /// lost: two texts for one key and language, a field without a column, a quote that is never closed.
        /// </summary>
        public static string Merge(IEnumerable<(string name, string csv)> files)
        {
            var problems = new List<string>();
            var languages = new List<string>();
            var texts = new SortedDictionary<string, Dictionary<string, (string text, string file)>>(StringComparer.Ordinal);
            foreach (var (name, csv) in files)
            {
                var rows = Rows(csv, out bool open);
                if (open) problems.Add($"{name}: a quote is never closed.");
                if (rows.Count == 0) continue;
                var header = rows[0].Select(h => h.Trim()).ToList();
                if (header[0] != KeyColumn || header.Distinct().Count() != header.Count)
                {
                    problems.Add($"{name}: the first line has to be {KeyColumn} and then every language once.");
                    continue;
                }
                foreach (string language in header.Skip(1).Where(l => !languages.Contains(l))) languages.Add(language);
                foreach (var row in rows.Skip(1))
                {
                    string key = row[0].Trim();
                    if (key.Length == 0)
                    {
                        if (row.Any(f => f.Trim().Length > 0)) problems.Add($"{name}: a text without a key: {string.Join(",", row)}");
                        continue;
                    }
                    if (row.Skip(header.Count).Any(f => f.Length > 0)) problems.Add($"{name}: '{key}' has more fields than there are columns. A text with a comma needs quotes.");
                    if (!texts.TryGetValue(key, out var known)) texts[key] = known = new Dictionary<string, (string, string)>();
                    for (int c = 1; c < header.Count && c < row.Count; c++)
                    {
                        if (row[c].Length == 0) continue;
                        if (!known.TryGetValue(header[c], out var other)) known[header[c]] = (row[c], name);
                        else if (other.text != row[c]) problems.Add($"'{key}' ({header[c]}) is \"{other.text}\" in {other.file} and \"{row[c]}\" in {name}.");
                    }
                }
            }
            if (problems.Count > 0) throw new InvalidOperationException("The text tables cannot be joined:\n" + string.Join("\n", problems));

            var all = new List<IEnumerable<string>> { languages.Prepend(KeyColumn) };
            all.AddRange(texts.Select(t => languages.Select(l => t.Value.TryGetValue(l, out var found) ? found.text : "").Prepend(t.Key)));
            return Write(all);
        }

        // ---- Check ----

        /// <summary>What code, scenes and assets ask for.</summary>
        public sealed class Usage
        {
            /// <summary>Key and where it is used. It has to be in the table.</summary>
            public readonly Dictionary<string, string> Keys = new Dictionary<string, string>();
            /// <summary>
            /// Strings that are perhaps keys, and where they are. One that begins like the keys of a table ("hub.") but is in none
            /// is a mistake; any other is no business of ours.
            /// </summary>
            public readonly Dictionary<string, string> Mentions = new Dictionary<string, string>();
            /// <summary>Beginnings of keys that are put together while the game runs.</summary>
            public readonly HashSet<string> Prefixes = new HashSet<string>();
        }

        public sealed class Result
        {
            public readonly List<string> Errors = new List<string>(), Warnings = new List<string>();
            public int Keys;
        }

        public static Result Check(IEnumerable<(string name, string csv)> files, Usage usage, params string[] languages)
        {
            var result = new Result();
            var foundIn = new Dictionary<string, string>();
            foreach (var (name, csv) in files)
            {
                var rows = Rows(csv, out bool open);
                if (open) result.Errors.Add($"{name}: a quote is never closed.");
                var header = rows.Count == 0 ? new List<string>() : rows[0].Select(h => h.Trim()).ToList();
                var missing = languages.Prepend(KeyColumn).Where(l => !header.Contains(l)).ToList();
                if (missing.Count > 0 || header[0] != KeyColumn)
                {
                    result.Errors.Add($"{name}: the first line has to be {string.Join(",", languages.Prepend(KeyColumn))}.");
                    continue;
                }
                foreach (var row in rows.Skip(1))
                {
                    string key = row[0].Trim();
                    if (key.Length == 0)
                    {
                        if (row.Any(f => f.Trim().Length > 0)) result.Errors.Add($"{name}: a text without a key: {string.Join(",", row)}");
                        continue;
                    }
                    if (foundIn.TryGetValue(key, out string first))
                    {
                        result.Errors.Add($"{name}: '{key}' is there twice, first in {first}.");
                        continue;
                    }
                    foundIn[key] = name;
                    CheckRow(name, key, header, row);
                }
            }
            result.Keys = foundIn.Count;

            foreach (var use in usage.Keys.Where(u => !foundIn.ContainsKey(u.Key)).OrderBy(u => u.Key, StringComparer.Ordinal))
                result.Errors.Add($"'{use.Key}' is in no table, used in {use.Value}.");
            var beginnings = new HashSet<string>(foundIn.Keys.Where(k => k.Contains(".")).Select(Beginning));
            foreach (var use in usage.Mentions.Where(u => LooksLikeKey(u.Key) && !foundIn.ContainsKey(u.Key) && !usage.Keys.ContainsKey(u.Key)).OrderBy(u => u.Key, StringComparer.Ordinal))
                result.Errors.Add($"'{use.Key}' looks like a key but is in no table, in {use.Value}.");
            foreach (string prefix in usage.Prefixes.Where(p => LooksLikeKey(p) && !foundIn.Keys.Any(k => k.StartsWith(p, StringComparison.Ordinal))).OrderBy(p => p, StringComparer.Ordinal))
                result.Errors.Add($"No key begins with '{prefix}', but the code puts such keys together.");
            foreach (string key in foundIn.Keys.OrderBy(k => k, StringComparer.Ordinal))
                if (!usage.Keys.ContainsKey(key) && !usage.Mentions.ContainsKey(key) && !usage.Prefixes.Any(p => key.StartsWith(p, StringComparison.Ordinal)))
                    result.Warnings.Add($"{foundIn[key]}: '{key}' is never used.");
            return result;

            string Beginning(string key) => key.Substring(0, key.IndexOf('.') + 1);
            bool LooksLikeKey(string text) => Regex.IsMatch(text, @"^[\w-]+\.[\w.-]*$") && beginnings.Contains(Beginning(text));

            void CheckRow(string name, string key, List<string> header, List<string> row)
            {
                if (key.Any(char.IsWhiteSpace)) result.Errors.Add($"{name}: '{key}' has a space in its key.");
                if (row.Count != header.Count)
                {
                    result.Errors.Add($"{name}: '{key}' has {row.Count} fields instead of {header.Count}. A text with a comma needs quotes.");
                    return;
                }
                string Text(string language) => row[header.IndexOf(language)];
                foreach (string language in languages.Where(l => Text(l).Trim().Length == 0)) result.Errors.Add($"{name}: '{key}' has no text in {language}.");
                var filled = languages.Where(l => Text(l).Trim().Length > 0).ToList();
                if (filled.Count == 0) return;

                foreach (string language in filled.Where(l => !CanBeFilled(Text(l)))) result.Errors.Add($"{name}: '{key}' has broken braces in {language}: {Text(language)}");
                var expected = Placeholders(Text(filled[0]));
                foreach (string language in filled.Skip(1).Where(l => !Placeholders(Text(l)).SetEquals(expected)))
                    result.Errors.Add($"{name}: '{key}' has {Named(expected)} in {filled[0]} but {Named(Placeholders(Text(language)))} in {language}.");
                if (expected.Count > 0 && expected.Max() != expected.Count - 1) result.Errors.Add($"{name}: '{key}' leaves out a number: it has {Named(expected)}.");
            }

            string Named(HashSet<int> numbers) => numbers.Count == 0 ? "no {n}" : string.Join(" ", numbers.OrderBy(n => n).Select(n => "{" + n + "}"));
        }

        /// <summary>The n of every {n}, {n:0} or {n,5}. Doubled braces are letters.</summary>
        public static HashSet<int> Placeholders(string text) => new HashSet<int>(
            Regex.Matches(text.Replace("{{", "").Replace("}}", ""), @"\{(\d{1,3})[^{}]*\}").Cast<Match>().Select(m => int.Parse(m.Groups[1].Value)));

        /// <summary>Without any {n} the text is never formatted, and braces are only braces.</summary>
        static bool CanBeFilled(string text)
        {
            var numbers = Placeholders(text);
            if (numbers.Count == 0) return !Regex.IsMatch(text, @"\{\s*\d");
            try
            {
                string.Format(CultureInfo.InvariantCulture, text, Enumerable.Repeat((object)1, numbers.Max() + 1).ToArray());
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }
    }
}
