using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using AtlasPlot.Controls;
using AtlasPlot.Controls.Documents;

namespace AtlasPlot.Designer.Code
{
    /// <summary>
    /// A piece of the formatted text of a TextBlock as the designer edits it: its text, bold, italic, underlined, a color and a
    /// link; or a line break.
    /// </summary>
    [Serializable]
    public sealed class InlinePiece
    {
        /// <summary>The text (empty for a line break).</summary>
        public string Text = "";

        /// <summary>Bold, italic, underlined.</summary>
        public bool Bold, Italic, Underline;

        /// <summary>Its color (null: the TextBlock's), as red, green, blue and alpha.</summary>
        public byte[] Color;

        /// <summary>The address of the link it is (null: no link; "" a link with no address yet).</summary>
        public string Link;

        /// <summary>A line break.</summary>
        public bool IsBreak;

        /// <summary>A copy.</summary>
        public InlinePiece Clone()
        {
            return new InlinePiece { Text = Text, Bold = Bold, Italic = Italic, Underline = Underline, Color = Color == null ? null : (byte[])Color.Clone(), Link = Link, IsBreak = IsBreak };
        }

        /// <summary>The same piece.</summary>
        public bool SameAs(InlinePiece o)
        {
            return o != null && Text == o.Text && Bold == o.Bold && Italic == o.Italic && Underline == o.Underline && Link == o.Link && IsBreak == o.IsBreak
                && ((Color == null && o.Color == null) || (Color != null && o.Color != null && Color.SequenceEqual(o.Color)));
        }
    }

    /// <summary>
    /// Reads the formatted text of a TextBlock as pieces the designer edits, and writes pieces as the code of its Inlines:
    /// <c>new InlineCollection { new Run("Read the "), new Hyperlink(new Run("guide")) { NavigateUri = new System.Uri("…") } }</c>.
    /// </summary>
    public static class InlineCode
    {
        /// <summary>
        /// The pieces of <paramref name="inlines"/>; <paramref name="beyond"/> tells that something the editor does not edit is
        /// there (a size, a background, a font, a line through, a link with formatting of its own…), which the editor would lose.
        /// </summary>
        public static List<InlinePiece> Read(IEnumerable<Inline> inlines, out bool beyond)
        {
            var pieces = new List<InlinePiece>();
            bool more = false;
            Read(inlines, new InlinePiece(), pieces, ref more);
            beyond = more;
            return pieces;
        }

        private static void Read(IEnumerable<Inline> inlines, InlinePiece outer, List<InlinePiece> pieces, ref bool beyond)
        {
            Hyperlink before = null;
            foreach (Inline i in inlines)
            {
                // two links side by side to one address would be written as one; a line break in a link splits it
                var after = i as Hyperlink;
                if (after != null && before != null && Equals(after.NavigateUri, before.NavigateUri)) beyond = true;
                before = after;
                if (i is LineBreak && outer.Link != null) beyond = true;
                if (i.FontWeight.HasValue && i.FontWeight.Value != FontWeight.Bold && i.FontWeight.Value != FontWeight.Normal) beyond = true;
                if (i.FontSize.HasValue || i.FontFamily != null || i.Background.HasValue || (i.TextDecorations.HasValue && (i.TextDecorations.Value & TextDecorations.Strikethrough) != 0)
                    || (i.FontWeight.HasValue && i.FontWeight.Value < FontWeight.Bold && outer.Bold) || (i.FontStyle.HasValue && i.FontStyle.Value == FontStyle.Normal && outer.Italic))
                    beyond = true;
                var p = outer.Clone();
                p.Text = "";
                if (i.FontWeight.HasValue) p.Bold = i.FontWeight.Value >= FontWeight.Bold;
                if (i.FontStyle.HasValue) p.Italic = i.FontStyle.Value == FontStyle.Italic;
                if (i.TextDecorations.HasValue && (i.TextDecorations.Value & TextDecorations.Underline) != 0) p.Underline = true;
                if (i.Foreground.HasValue) { ScottPlot.Color c = i.Foreground.Value; p.Color = new[] { c.R, c.G, c.B, c.A }; }
                var link = i as Hyperlink;
                if (link != null)
                {
                    if (outer.Link != null) beyond = true;
                    p.Link = link.NavigateUri == null ? "" : link.NavigateUri.OriginalString;
                    if (link.IsVisited) beyond = true;
                }
                var run = i as Run;
                if (run != null)
                {
                    if (run.Bindings.Count > 0) beyond = true;
                    p.Text = run.Text ?? "";
                    pieces.Add(p);
                    continue;
                }
                if (i is LineBreak) { pieces.Add(new InlinePiece { IsBreak = true }); continue; }
                var span = i as Span;
                if (span != null) Read(span.Inlines, p, pieces, ref beyond);
                else beyond = true;
            }
        }

        /// <summary>The code that makes <paramref name="pieces"/> (null for none: the property is not written).</summary>
        public static string Write(IList<InlinePiece> pieces, TypeResolver names)
        {
            if (pieces == null || pieces.Count == 0) return null;
            var parts = new List<string>();
            // pieces of one link side by side are one link
            for (int i = 0; i < pieces.Count; i++)
            {
                InlinePiece p = pieces[i];
                if (p.IsBreak) { parts.Add("new " + names.NameOf(typeof(LineBreak)) + "()"); continue; }
                if (p.Link == null) { parts.Add(RunCode(p, names)); continue; }
                var runs = new List<string> { RunCode(p, names) };
                while (p.Link.Length > 0 && i + 1 < pieces.Count && !pieces[i + 1].IsBreak && pieces[i + 1].Link == p.Link) runs.Add(RunCode(pieces[++i], names));
                string made = "new " + names.NameOf(typeof(Hyperlink)) + "(" + string.Join(", ", runs) + ")";
                if (p.Link.Length > 0) made += " { NavigateUri = " + UriCode(p.Link, names) + " }";
                parts.Add(made);
            }
            return "new " + names.NameOf(typeof(InlineCollection)) + " { " + string.Join(", ", parts) + " }";
        }

        private static string RunCode(InlinePiece p, TypeResolver names)
        {
            string made = "new " + names.NameOf(typeof(Run)) + "(" + CSharpText.Quote(p.Text ?? "") + ")";
            var sets = new List<string>();
            if (p.Bold) sets.Add("FontWeight = " + CodeValues.ToCode(FontWeight.Bold, typeof(FontWeight), names));
            if (p.Italic) sets.Add("FontStyle = " + CodeValues.ToCode(FontStyle.Italic, typeof(FontStyle), names));
            if (p.Underline && p.Link == null) sets.Add("TextDecorations = " + CodeValues.ToCode(TextDecorations.Underline, typeof(TextDecorations), names));
            if (p.Color != null) sets.Add("Foreground = " + CodeValues.ToCode(new ScottPlot.Color(p.Color[0], p.Color[1], p.Color[2], p.Color[3]), typeof(ScottPlot.Color), names));
            return sets.Count == 0 ? made : made + " { " + string.Join(", ", sets) + " }";
        }

        // an address as written: absolute, or relative (which opens nothing, and Problems says so); one no Uri can hold
        // (https://, a space in the host) is refused, since the code would throw when the view is made
        private static string UriCode(string address, TypeResolver names)
        {
            Uri uri;
            if (Uri.TryCreate(address, UriKind.Absolute, out uri)) return CodeValues.ToCode(uri, typeof(Uri), names);
            if (!Uri.TryCreate(address, UriKind.RelativeOrAbsolute, out uri)) throw new ArgumentException(Wrong(address));
            return "new " + names.NameOf(typeof(Uri)) + "(" + CSharpText.Quote(address) + ", " + names.NameOf(typeof(UriKind)) + ".RelativeOrAbsolute)";
        }

        private static readonly Regex Literal = new Regex(@"@""(?:[^""]|"""")*""|""(?:[^""\\]|\\.)*""", RegexOptions.CultureInvariant);

        /// <summary>
        /// True when some text or address of <paramref name="pieces"/> is not written in <paramref name="code"/> as it is
        /// (a constant, a member, a call): the editor would write it as a literal and lose what the code says.
        /// </summary>
        public static bool RefersToCode(IEnumerable<InlinePiece> pieces, string code)
        {
            if (string.IsNullOrEmpty(code)) return false;
            var written = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match m in Literal.Matches(code)) { string t = CSharpText.Unquote(m.Value); if (t != null) written.Add(t); }
            foreach (InlinePiece p in pieces)
            {
                if (p.IsBreak) continue;
                if (!string.IsNullOrEmpty(p.Text) && !written.Contains(p.Text)) return true;
                if (!string.IsNullOrEmpty(p.Link) && !written.Contains(p.Link) && !written.Any(w => Same(w, p.Link))) return true;
            }
            return false;
        }

        // two ways to write one address (System.Uri gives https://example.org/ for https://example.org)
        private static bool Same(string a, string b)
        {
            Uri x, y;
            return Uri.TryCreate(a, UriKind.Absolute, out x) && Uri.TryCreate(b, UriKind.Absolute, out y) && x == y;
        }

        /// <summary>The plain text of the pieces (a line break as a new line).</summary>
        public static string TextOf(IEnumerable<InlinePiece> pieces)
        {
            var sb = new StringBuilder();
            foreach (InlinePiece p in pieces) sb.Append(p.IsBreak ? "\n" : p.Text);
            return sb.ToString();
        }

        private static readonly Regex UriInCode = new Regex(@"Uri\(\s*(@""(?:[^""]|"""")*""|""(?:[^""\\]|\\.)*"")", RegexOptions.CultureInvariant);

        /// <summary>The addresses written in <paramref name="code"/> (<c>new System.Uri("…")</c>).</summary>
        public static IEnumerable<string> Addresses(string code)
        {
            if (string.IsNullOrEmpty(code)) yield break;
            foreach (Match m in UriInCode.Matches(code))
            {
                string address = CSharpText.Unquote(m.Groups[1].Value);
                if (address != null) yield return address;
            }
        }

        /// <summary>Why a link to <paramref name="address"/> opens nothing (null: it opens).</summary>
        public static string Wrong(string address)
        {
            Uri uri;
            if (!Uri.TryCreate(address ?? "", UriKind.Absolute, out uri)) return "\"" + address + "\" is no address (write it whole, as https://example.org)";
            if (!HyperlinkButton.Opens(uri)) return "\"" + address + "\" opens nothing: a link opens only http, https and mailto addresses";
            return null;
        }
    }
}
