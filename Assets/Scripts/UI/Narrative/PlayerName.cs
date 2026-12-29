using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace PatatesJoe.UI
{
    /// <summary>
    /// What a player may be called: 1 to 16 characters of any language, no line breaks and nothing that uGUI would read as rich
    /// text, for the name is written into dialogues.
    /// </summary>
    public static class PlayerName
    {
        public const int MaxLength = 16;

        static readonly Regex Tag = new Regex("<[^<>]*>"), Gap = new Regex(@"\s+");

        /// <summary>The name as it is kept. Empty when nothing usable is left.</summary>
        public static string Clean(string typed)
        {
            if (string.IsNullOrEmpty(typed)) return "";
            string text = Gap.Replace(Tag.Replace(typed, ""), " ");
            var kept = new StringBuilder();
            foreach (char c in text)
                if (IsAllowed(c)) kept.Append(c);
            string name = kept.ToString().Trim();
            if (name.Length <= MaxLength) return name;
            // Never through the middle of a letter that takes two chars.
            int end = 0;
            foreach (int start in StringInfo.ParseCombiningCharacters(name))
                if (start <= MaxLength) end = start;
            return name.Substring(0, end).TrimEnd();
        }

        public static bool IsValid(string typed) => Clean(typed).Length > 0;

        internal static bool IsAllowed(char c)
        {
            if (c == '<' || c == '>') return false;
            var kind = char.GetUnicodeCategory(c);
            return kind != UnicodeCategory.Control && kind != UnicodeCategory.Format && kind != UnicodeCategory.LineSeparator && kind != UnicodeCategory.ParagraphSeparator;
        }
    }
}
