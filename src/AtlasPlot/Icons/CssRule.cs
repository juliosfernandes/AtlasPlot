using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace AtlasPlot.Icons
{
    /// <summary>
    /// A rule of an SVG's &lt;style&gt; sheet, as design tools write them: <c>.cls-1, path.a { fill: #f00 }</c>. The
    /// selectors read are tags, <c>*</c>, <c>.classes</c> and <c>#ids</c>, compound (<c>path.a.b</c>), with descendant
    /// (space) and child (<c>&gt;</c>) combinators; a selector with anything else (attributes, pseudo-classes) matches
    /// nothing. <c>@media</c> blocks are read as on a screen in light colors: those for print or for a dark color scheme are
    /// left out; other at-rules are skipped.
    /// </summary>
    internal sealed class CssRule
    {
        private sealed class Compound
        {
            public string Tag;   // null: any
            public string Id;
            public readonly List<string> Classes = new List<string>();
            public bool Child;   // joined to the compound before it by '>'

            public bool Matches(XElement e)
            {
                if (Tag != null && e.Name.LocalName != Tag) return false;
                if (Id != null && (string)e.Attribute("id") != Id) return false;
                if (Classes.Count == 0) return true;
                string[] own = ((string)e.Attribute("class") ?? "").Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                return Classes.All(c => own.Contains(c));
            }
        }

        private sealed class Selector
        {
            public readonly List<Compound> Parts = new List<Compound>();
            public int Specificity;
        }

        private readonly List<Selector> selectors = new List<Selector>();

        /// <summary>The declarations, by property.</summary>
        public readonly Dictionary<string, string> Declarations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The declarations marked <c>!important</c>.</summary>
        public readonly Dictionary<string, string> Important = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The rule's place in the sheets (a later rule wins over one as specific).</summary>
        public int Order;

        /// <summary>The specificity of the rule's most specific selector that matches <paramref name="e"/>, or -1.</summary>
        public int Specificity(XElement e)
        {
            int best = -1;
            foreach (Selector s in selectors)
                if (s.Specificity > best && Matches(s.Parts, s.Parts.Count - 1, e)) best = s.Specificity;
            return best;
        }

        private static bool Matches(List<Compound> parts, int i, XElement e)
        {
            if (!parts[i].Matches(e)) return false;
            if (i == 0) return true;
            if (parts[i].Child) return e.Parent != null && Matches(parts, i - 1, e.Parent);
            for (XElement up = e.Parent; up != null; up = up.Parent)
                if (Matches(parts, i - 1, up)) return true;
            return false;
        }

        /// <summary>Reads the rules of <paramref name="css"/> into <paramref name="rules"/>.</summary>
        public static void Parse(string css, List<CssRule> rules)
        {
            if (string.IsNullOrEmpty(css)) return;
            css = StripComments(css);
            int i = 0;
            while (i < css.Length)
            {
                int open = css.IndexOf('{', i);
                if (open < 0) return;
                string prelude = css.Substring(i, open - i).Trim();
                int close = MatchingBrace(css, open);
                string body = css.Substring(open + 1, Math.Max(0, close - open - 1));
                i = close + 1;
                if (prelude.StartsWith("@", StringComparison.Ordinal))
                {
                    // other at-rules (font-face...) are skipped
                    if (prelude.StartsWith("@media", StringComparison.OrdinalIgnoreCase) && Applies(prelude.Substring(6))) Parse(body, rules);
                    continue;
                }
                var rule = new CssRule { Order = rules.Count };
                foreach (string text in prelude.Split(','))
                {
                    Selector selector = ParseSelector(text.Trim());
                    if (selector != null) rule.selectors.Add(selector);
                }
                ReadDeclarations(body, rule.Declarations, rule.Important);
                if (rule.selectors.Count > 0 && rule.Declarations.Count + rule.Important.Count > 0) rules.Add(rule);
            }
        }

        // a media query list: one of its queries is for a screen in light colors (sizes and the rest are taken as true)
        private static bool Applies(string media)
        {
            foreach (string query in media.Split(','))
            {
                string q = query.Trim().ToLowerInvariant();
                bool not = q.StartsWith("not ", StringComparison.Ordinal);
                if (not) q = q.Substring(4).Trim();
                bool other = q.StartsWith("print", StringComparison.Ordinal) || q.StartsWith("speech", StringComparison.Ordinal)
                    || (q.Contains("prefers-color-scheme") && q.Contains("dark"));
                if (not ? other : !other) return true;
            }
            return false;
        }

        /// <summary>Reads <c>name: value; ...</c> into <paramref name="values"/>, and those marked <c>!important</c> into <paramref name="importantValues"/>.</summary>
        public static void ReadDeclarations(string text, Dictionary<string, string> values, Dictionary<string, string> importantValues)
        {
            foreach (string item in text.Split(';'))
            {
                int colon = item.IndexOf(':');
                if (colon <= 0) continue;
                string value = item.Substring(colon + 1).Trim();
                int important = value.IndexOf("!important", StringComparison.OrdinalIgnoreCase);
                if (important >= 0) value = value.Substring(0, important).Trim();
                (important >= 0 ? importantValues : values)[item.Substring(0, colon).Trim()] = value;
            }
        }

        private static string StripComments(string css)
        {
            var sb = new System.Text.StringBuilder(css.Length);
            for (int i = 0; i < css.Length; i++)
            {
                if (css[i] == '/' && i + 1 < css.Length && css[i + 1] == '*')
                {
                    int end = css.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    if (end < 0) break;
                    i = end + 1;
                    continue;
                }
                sb.Append(css[i]);
            }
            return sb.ToString();
        }

        private static int MatchingBrace(string css, int open)
        {
            int depth = 0;
            for (int i = open; i < css.Length; i++)
            {
                if (css[i] == '{') depth++;
                else if (css[i] == '}' && --depth == 0) return i;
            }
            return css.Length;
        }

        // "g > path.a #b": compounds joined by spaces or '>'; null for a selector this reader does not handle
        private static Selector ParseSelector(string text)
        {
            if (text.Length == 0) return null;
            var selector = new Selector();
            bool child = false;
            foreach (string token in text.Replace(">", " > ").Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (token == ">") { child = true; continue; }
                Compound c = ParseCompound(token);
                if (c == null) return null;
                c.Child = child && selector.Parts.Count > 0;
                child = false;
                selector.Parts.Add(c);
                selector.Specificity += (c.Id != null ? 100 : 0) + 10 * c.Classes.Count + (c.Tag != null ? 1 : 0);
            }
            return selector.Parts.Count > 0 ? selector : null;
        }

        private static Compound ParseCompound(string token)
        {
            var c = new Compound();
            int i = 0;
            Func<string> name = () =>
            {
                int start = i;
                while (i < token.Length && (char.IsLetterOrDigit(token[i]) || token[i] == '-' || token[i] == '_')) i++;
                return token.Substring(start, i - start);
            };
            if (i < token.Length && token[i] == '*') i++;
            else if (i < token.Length && char.IsLetter(token[i])) c.Tag = name();
            while (i < token.Length)
            {
                char k = token[i++];
                string n = name();
                if (n.Length == 0) return null;
                if (k == '.') c.Classes.Add(n);
                else if (k == '#') c.Id = n;
                else return null;   // [attributes], :pseudo-classes and the rest are not read
            }
            return c;
        }
    }
}
