using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace PatatesJoe.Data
{
    /// <summary>
    /// Text by key. The tables are the CSV files in Resources/Localization: key, then one column per language. New text for the
    /// player goes in there and never into code. Texts from before that are still in TurkishText.
    /// </summary>
    public static class Loc
    {
        public const string Folder = "Localization", DefaultLanguage = "tr", FallbackLanguage = "en";

        static Dictionary<string, Dictionary<string, string>> _tables;
        static readonly HashSet<string> Reported = new HashSet<string>();
        static string _language = DefaultLanguage;
        static CultureInfo _culture;

        /// <summary>Texts on the screen have to be set again.</summary>
        public static event Action LanguageChanged;

        public static string Language
        {
            get => _language;
            set
            {
                if (_language == value) return;
                _language = value;
                _culture = null;
                LanguageChanged?.Invoke();
            }
        }

        /// <summary>The languages that have at least one text.</summary>
        public static IEnumerable<string> Languages => Tables.Keys;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset()
        {
            _tables = null;
            _language = DefaultLanguage;
            _culture = null;
            LanguageChanged = null;
            Reported.Clear();
        }

        /// <summary>Reads the tables again, for a text that was edited while the editor is open.</summary>
        public static void Reload()
        {
            _tables = null;
            Reported.Clear();
            LanguageChanged?.Invoke();
        }

        /// <summary>For tests: these tables instead of the ones in Resources. Reset goes back to those.</summary>
        internal static void Use(params (string name, string csv)[] files) => _tables = Read(files);

        /// <summary>Whether T has a text for it, in this language or in one it falls back to.</summary>
        public static bool Has(string key) => Find(key, out _);

        /// <summary>
        /// The text of this key with {0}, {1}... filled in. A text missing in the language comes in Turkish, then in English. An
        /// unknown key shows itself, so that it is noticed. Never throws.
        /// </summary>
        public static string T(string key, params object[] args)
        {
            if (Find(key, out string text)) return args == null || args.Length == 0 ? text : Fill(key, text, args);
            Report(key, "There is no text for this key.");
            return "[" + key + "]";
        }

        static bool Find(string key, out string text)
        {
            text = null;
            return key != null && (In(_language, out text) || In(DefaultLanguage, out text) || In(FallbackLanguage, out text));

            bool In(string language, out string found)
            {
                found = null;
                return language != null && Tables.TryGetValue(language, out var table) && table.TryGetValue(key, out found);
            }
        }

        static string Fill(string key, string text, object[] args)
        {
            try
            {
                return string.Format(Culture, text, args);
            }
            catch (FormatException)
            {
                // A wrong text must not stop the game: fill in what there is.
                Report(key, $"Its text does not fit the {args.Length} value(s) it is given: {text}");
                return Regex.Replace(text, @"\{(\d{1,3})[^{}]*\}", m => int.Parse(m.Groups[1].Value) is int i && i < args.Length ? args[i]?.ToString() ?? "" : m.Value);
            }
        }

        /// <summary>Numbers are written as in the language of the text, not as on this computer.</summary>
        static CultureInfo Culture
        {
            get
            {
                if (_culture != null) return _culture;
                try { _culture = CultureInfo.GetCultureInfo(_language ?? DefaultLanguage); }
                catch (CultureNotFoundException) { _culture = CultureInfo.InvariantCulture; }
                return _culture;
            }
        }

        /// <summary>Once per key: some texts are asked for in every frame.</summary>
        static void Report(string key, string problem)
        {
            if (Reported.Add(key ?? "")) Debug.LogWarning($"Text key '{key}': {problem}");
        }

        static Dictionary<string, Dictionary<string, string>> Tables => _tables = _tables
            ?? Read(Resources.LoadAll<TextAsset>(Folder).Select(file => (file.name, file.text)));

        /// <summary>A key that comes twice keeps its first text, with the files in the order of their names.</summary>
        static Dictionary<string, Dictionary<string, string>> Read(IEnumerable<(string name, string csv)> files)
        {
            var tables = new Dictionary<string, Dictionary<string, string>>();
            foreach (var (name, csv) in files.OrderBy(f => f.name, StringComparer.Ordinal))
            {
                var rows = LocTable.Rows(csv);
                if (rows.Count == 0) continue;
                var languages = rows[0];
                foreach (var row in rows.Skip(1))
                {
                    string key = row[0].Trim();
                    if (key.Length == 0) continue;
                    for (int c = 1; c < languages.Count && c < row.Count; c++)
                    {
                        if (row[c].Length == 0) continue; // Not translated yet.
                        string language = languages[c].Trim();
                        if (!tables.TryGetValue(language, out var table)) tables[language] = table = new Dictionary<string, string>();
                        if (!table.TryAdd(key, row[c])) Report(key, $"It is in the text tables twice, the second time in {name}.");
                    }
                }
            }
            return tables;
        }
    }
}
