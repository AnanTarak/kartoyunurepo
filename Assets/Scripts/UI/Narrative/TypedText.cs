using System;
using System.Collections.Generic;
using System.Text;

namespace PatatesJoe.UI
{
    /// <summary>
    /// A rich text of uGUI that can be shown up to any letter. What is still to come is there already, but invisible, so that
    /// words never jump to the next line while they are written, and a tag is never cut in two.
    /// </summary>
    public sealed class TypedText
    {
        const string Hidden = "<color=#00000000>";
        static readonly string[] Tags = { "b", "i", "size", "color", "material" };

        /// <summary>A run of plain characters, or one tag.</summary>
        readonly struct Piece
        {
            public readonly string Text, Tag;
            public readonly bool Closes;

            public Piece(string text, string tag = null, bool closes = false)
            {
                Text = text;
                Tag = tag;
                Closes = closes;
            }
        }

        readonly List<Piece> _pieces = new List<Piece>();
        readonly StringBuilder _plain = new StringBuilder();
        readonly string _full;

        public TypedText(string rich)
        {
            _full = rich ?? "";
            var run = new StringBuilder();
            for (int i = 0; i < _full.Length; i++)
            {
                if (_full[i] == '<' && ReadTag(i, out var tag, out int end))
                {
                    EndRun();
                    _pieces.Add(tag);
                    i = end;
                    continue;
                }
                run.Append(_full[i]);
            }
            EndRun();

            void EndRun()
            {
                if (run.Length == 0) return;
                _pieces.Add(new Piece(run.ToString()));
                _plain.Append(run);
                run.Clear();
            }
        }

        /// <summary>Number of characters that are seen.</summary>
        public int Length => _plain.Length;

        /// <summary>The text without its tags.</summary>
        public string Plain => _plain.ToString();

        public char this[int index] => _plain[index];

        /// <summary>The first count characters, and room for the others.</summary>
        public string UpTo(int count)
        {
            if (count >= Length) return _full;
            if (count > 0 && char.IsHighSurrogate(_plain[count - 1])) count--;
            var text = new StringBuilder(_full.Length + 64);
            var open = new Stack<Piece>();
            int left = Math.Max(0, count);
            bool hidden = false;
            foreach (var piece in _pieces)
            {
                if (piece.Tag == null)
                {
                    if (hidden)
                    {
                        text.Append(piece.Text);
                        continue;
                    }
                    int shown = Math.Min(left, piece.Text.Length);
                    text.Append(piece.Text, 0, shown);
                    left -= shown;
                    if (shown == piece.Text.Length) continue;
                    Hide();
                    text.Append(piece.Text, shown, piece.Text.Length - shown);
                    continue;
                }
                // A colour inside the hidden part would show it again.
                bool skip = hidden && piece.Tag == "color";
                if (!piece.Closes) open.Push(piece);
                else if (open.Count > 0) open.Pop();
                if (!skip) text.Append(piece.Text);
            }
            while (open.Count > 0) // Somebody forgot to close one.
            {
                var piece = open.Pop();
                if (!(hidden && piece.Tag == "color")) text.Append("</" + piece.Tag + ">");
            }
            if (hidden) text.Append("</color>");
            return text.ToString();

            // Closes what is open, and opens it again inside the invisible colour: uGUI wants tags properly nested.
            void Hide()
            {
                hidden = true;
                var again = open.ToArray();
                foreach (var piece in again) text.Append("</" + piece.Tag + ">");
                text.Append(Hidden);
                for (int i = again.Length - 1; i >= 0; i--)
                    if (again[i].Tag != "color") text.Append(again[i].Text);
            }
        }

        bool ReadTag(int start, out Piece piece, out int end)
        {
            piece = default;
            end = _full.IndexOf('>', start);
            if (end < 0) return false;
            string inner = _full.Substring(start + 1, end - start - 1);
            bool closes = inner.StartsWith("/");
            string name = (closes ? inner.Substring(1) : inner).Split('=')[0].Trim().ToLowerInvariant();
            if (Array.IndexOf(Tags, name) < 0) return false; // "<3" is a text like any other.
            piece = new Piece(_full.Substring(start, end - start + 1), name, closes);
            return true;
        }
    }
}
