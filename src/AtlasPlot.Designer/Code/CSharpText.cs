using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AtlasPlot.Designer.Code
{
    /// <summary>The pieces of C# text the designer reads and writes: statements, literals, names, lists of arguments.</summary>
    public static class CSharpText
    {
        /// <summary>
        /// The statements of a block of code, each without its ';' and trimmed, comments left out. Braces, parentheses,
        /// strings and characters are skipped over, so a ';' in a string or a lambda does not end a statement.
        /// </summary>
        public static List<string> Statements(string code)
        {
            var list = new List<string>();
            var current = new StringBuilder();
            int depth = 0;
            for (int i = 0; i < code.Length; i++)
            {
                char c = code[i];
                if (c == '/' && i + 1 < code.Length && code[i + 1] == '/')
                {
                    while (i < code.Length && code[i] != '\n') i++;
                    current.Append(' ');
                    continue;
                }
                if (c == '/' && i + 1 < code.Length && code[i + 1] == '*')
                {
                    int end = code.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    i = end < 0 ? code.Length : end + 1;
                    current.Append(' ');
                    continue;
                }
                if (c == '"' || c == '\'' || (c == '@' && i + 1 < code.Length && code[i + 1] == '"') || (c == '$' && i + 1 < code.Length && (code[i + 1] == '"' || code[i + 1] == '@')))
                {
                    int end = SkipLiteral(code, i);
                    current.Append(code, i, end - i);
                    i = end - 1;
                    continue;
                }
                if (c == '(' || c == '{' || c == '[') depth++;
                else if (c == ')' || c == '}' || c == ']') depth--;
                if (c == ';' && depth <= 0)
                {
                    string s = Collapse(current.ToString());
                    if (s.Length > 0) list.Add(s);
                    current.Clear();
                    continue;
                }
                current.Append(c);
            }
            string last = Collapse(current.ToString());
            if (last.Length > 0) list.Add(last);
            return list;
        }

        /// <summary>The index just after the string or character literal that starts at <paramref name="start"/>.</summary>
        public static int SkipLiteral(string code, int start)
        {
            int i = start;
            bool verbatim = false, interpolated = false;
            while (i < code.Length && (code[i] == '@' || code[i] == '$'))
            {
                if (code[i] == '@') verbatim = true; else interpolated = true;
                i++;
            }
            if (i >= code.Length) return code.Length;
            char quote = code[i++];
            int braces = 0;
            while (i < code.Length)
            {
                char c = code[i];
                if (interpolated && c == '{')
                {
                    if (i + 1 < code.Length && code[i + 1] == '{') { i += 2; continue; }
                    braces++;
                }
                else if (interpolated && c == '}' && braces > 0) braces--;
                else if (braces > 0 && (c == '"' || c == '\'')) { i = SkipLiteral(code, i); continue; }
                else if (verbatim && c == '"')
                {
                    if (i + 1 < code.Length && code[i + 1] == '"') { i += 2; continue; }
                    return i + 1;
                }
                else if (!verbatim && c == '\\') { i += 2; continue; }
                else if (!verbatim && c == quote && braces == 0) return i + 1;
                else if (!verbatim && c == '\n') return i;   // an unclosed literal ends with its line
                i++;
            }
            return code.Length;
        }

        // the text on one line, its runs of spaces made one, outside of literals
        private static string Collapse(string s)
        {
            var b = new StringBuilder(s.Length);
            bool space = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '"' || c == '\'' || ((c == '@' || c == '$') && i + 1 < s.Length && (s[i + 1] == '"' || s[i + 1] == '@' || s[i + 1] == '$')))
                {
                    int end = SkipLiteral(s, i);
                    if (space && b.Length > 0) b.Append(' ');
                    space = false;
                    b.Append(s, i, end - i);
                    i = end - 1;
                    continue;
                }
                if (char.IsWhiteSpace(c)) { space = true; continue; }
                if (space && b.Length > 0) b.Append(' ');
                space = false;
                b.Append(c);
            }
            return b.ToString();
        }

        /// <summary>
        /// Splits <paramref name="text"/> at <paramref name="separator"/> where it is not inside parentheses, brackets,
        /// braces, angle brackets of a generic or literals: the arguments of a call.
        /// </summary>
        public static List<string> SplitTopLevel(string text, char separator)
        {
            var parts = new List<string>();
            int depth = 0, start = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '"' || c == '\'' || ((c == '@' || c == '$') && i + 1 < text.Length && (text[i + 1] == '"' || text[i + 1] == '@' || text[i + 1] == '$')))
                {
                    i = SkipLiteral(text, i) - 1;
                    continue;
                }
                if (c == '(' || c == '[' || c == '{') depth++;
                else if (c == ')' || c == ']' || c == '}') depth--;
                else if (c == separator && depth == 0)
                {
                    parts.Add(text.Substring(start, i - start).Trim());
                    start = i + 1;
                }
            }
            string last = text.Substring(start).Trim();
            if (last.Length > 0 || parts.Count > 0) parts.Add(last);
            return parts;
        }

        /// <summary>The index of the bracket that closes the one at <paramref name="open"/>, or -1.</summary>
        public static int Matching(string text, int open)
        {
            char o = text[open], c = o == '(' ? ')' : o == '[' ? ']' : o == '{' ? '}' : '>';
            int depth = 0;
            for (int i = open; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '"' || ch == '\'' || ((ch == '@' || ch == '$') && i + 1 < text.Length && (text[i + 1] == '"' || text[i + 1] == '@' || text[i + 1] == '$')))
                {
                    i = SkipLiteral(text, i) - 1;
                    continue;
                }
                if (ch == '/' && i + 1 < text.Length && text[i + 1] == '/')
                {
                    while (i < text.Length && text[i] != '\n') i++;
                    continue;
                }
                if (ch == '/' && i + 1 < text.Length && text[i + 1] == '*')
                {
                    int end = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    i = end < 0 ? text.Length : end + 1;
                    continue;
                }
                if (ch == o) depth++;
                else if (ch == c && --depth == 0) return i;
            }
            return -1;
        }

        /// <summary>True for a C# name: a letter or '_' and then letters, digits or '_' (an '@' in front is allowed).</summary>
        public static bool IsIdentifier(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            int i = s[0] == '@' ? 1 : 0;
            if (i >= s.Length || !(char.IsLetter(s[i]) || s[i] == '_')) return false;
            for (i++; i < s.Length; i++) if (!(char.IsLetterOrDigit(s[i]) || s[i] == '_')) return false;
            return true;
        }

        /// <summary>True for a dotted name: identifiers joined by '.', as "AtlasPlot.Controls.Button".</summary>
        public static bool IsDottedName(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (string part in s.Split('.')) if (!IsIdentifier(part.Trim())) return false;
            return true;
        }

        /// <summary>The C# literal of <paramref name="s"/>: a verbatim one for a path with backslashes, else an ordinary one.</summary>
        public static string Quote(string s)
        {
            if (s == null) return "null";
            if (s.IndexOf('\\') >= 0 && s.IndexOfAny(new[] { '\n', '\r', '\t', '\0' }) < 0) return "@\"" + s.Replace("\"", "\"\"") + "\"";
            var b = new StringBuilder("\"");
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': b.Append("\\\""); break;
                    case '\\': b.Append("\\\\"); break;
                    case '\n': b.Append("\\n"); break;
                    case '\r': b.Append("\\r"); break;
                    case '\t': b.Append("\\t"); break;
                    case '\0': b.Append("\\0"); break;
                    default:
                        if (c < ' ') b.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else b.Append(c);
                        break;
                }
            }
            return b.Append('"').ToString();
        }

        /// <summary>The value of a string literal (ordinary or verbatim; not interpolated), or null if it is not one.</summary>
        public static string Unquote(string literal)
        {
            literal = literal.Trim();
            if (literal.Length >= 3 && literal[0] == '@' && literal[1] == '"' && literal[literal.Length - 1] == '"')
                return literal.Substring(2, literal.Length - 3).Replace("\"\"", "\"");
            if (literal.Length < 2 || literal[0] != '"' || literal[literal.Length - 1] != '"' || SkipLiteral(literal, 0) != literal.Length) return null;
            var b = new StringBuilder();
            for (int i = 1; i < literal.Length - 1; i++)
            {
                char c = literal[i];
                if (c != '\\') { b.Append(c); continue; }
                char e = literal[++i];
                switch (e)
                {
                    case 'n': b.Append('\n'); break;
                    case 'r': b.Append('\r'); break;
                    case 't': b.Append('\t'); break;
                    case '0': b.Append('\0'); break;
                    case 'a': b.Append('\a'); break;
                    case 'b': b.Append('\b'); break;
                    case 'f': b.Append('\f'); break;
                    case 'v': b.Append('\v'); break;
                    case 'u':
                        b.Append((char)int.Parse(literal.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4;
                        break;
                    case 'x':
                        int n = 0;
                        while (n < 4 && i + 1 + n < literal.Length - 1 && Uri.IsHexDigit(literal[i + 1 + n])) n++;
                        b.Append((char)int.Parse(literal.Substring(i + 1, n), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += n;
                        break;
                    default: b.Append(e); break;
                }
            }
            return b.ToString();
        }

        /// <summary>
        /// Replaces the name <paramref name="from"/> by <paramref name="to"/> where it is a whole identifier in code, not in
        /// strings or comments: the rename of a field in a file of code.
        /// </summary>
        public static string RenameIdentifier(string code, string from, string to)
        {
            var b = new StringBuilder(code.Length);
            for (int i = 0; i < code.Length; i++)
            {
                char c = code[i];
                if (c == '/' && i + 1 < code.Length && (code[i + 1] == '/' || code[i + 1] == '*'))
                {
                    int end = code[i + 1] == '/' ? code.IndexOf('\n', i) : code.IndexOf("*/", i + 2, StringComparison.Ordinal) + 2;
                    if (end <= i) end = code.Length;
                    b.Append(code, i, end - i);
                    i = end - 1;
                    continue;
                }
                if (c == '"' || c == '\'' || ((c == '@' || c == '$') && i + 1 < code.Length && (code[i + 1] == '"' || code[i + 1] == '@' || code[i + 1] == '$')))
                {
                    int end = SkipLiteral(code, i);
                    b.Append(code, i, end - i);
                    i = end - 1;
                    continue;
                }
                if (char.IsLetter(c) || c == '_')
                {
                    int start = i;
                    while (i < code.Length && (char.IsLetterOrDigit(code[i]) || code[i] == '_')) i++;
                    string word = code.Substring(start, i - start);
                    b.Append(word == from ? to : word);
                    i--;
                    continue;
                }
                b.Append(c);
            }
            return b.ToString();
        }
    }
}
