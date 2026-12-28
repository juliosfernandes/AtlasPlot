using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace AtlasPlot.Designer.Code
{
    /// <summary>
    /// The file of code of a view (MainView.cs), the user's: the designer only makes it when it is missing, adds a handler
    /// for an event when asked, and renames a field in it.
    /// </summary>
    public sealed class CodeBehind
    {
        /// <summary>The code-behind of the designer file at <paramref name="designerPath"/>.</summary>
        public CodeBehind(string designerPath)
        {
            string dir = System.IO.Path.GetDirectoryName(designerPath) ?? "";
            string name = System.IO.Path.GetFileName(designerPath);
            if (name.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - ".Designer.cs".Length) + ".cs";
            Path = System.IO.Path.Combine(dir, name);
        }

        /// <summary>Its path.</summary>
        public string Path { get; private set; }

        /// <summary>
        /// Called with the path before the file is read to be changed (or made); it throws to stop the change. Null: the
        /// file is changed at once.
        /// </summary>
        public Action<string> BeforeWrite { get; set; }

        private void Ask() { if (BeforeWrite != null) BeforeWrite(Path); }

        /// <summary>True if the file exists.</summary>
        public bool Exists { get { return File.Exists(Path); } }

        /// <summary>The designer file of a code-behind or of a designer file: MainView.cs → MainView.Designer.cs.</summary>
        public static string DesignerPathOf(string path)
        {
            if (path.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase)) return path;
            if (path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) return path.Substring(0, path.Length - 3) + ".Designer.cs";
            return path + ".Designer.cs";
        }

        /// <summary>Makes the file for the view if it does not exist: the class, its constructor calling InitializeComponent.</summary>
        public bool CreateIfMissing(DesignDocument doc)
        {
            if (Exists) return false;
            Ask();
            var b = new StringBuilder();
            b.AppendLine("using System;");
            b.AppendLine("using AtlasPlot;");
            b.AppendLine("using AtlasPlot.Controls;");
            b.AppendLine();
            b.AppendLine("namespace " + doc.Namespace);
            b.AppendLine("{");
            b.AppendLine("    public partial class " + doc.ClassName + " : UserControl");
            b.AppendLine("    {");
            b.AppendLine("        public " + doc.ClassName + "()");
            b.AppendLine("        {");
            b.AppendLine("            InitializeComponent();");
            b.AppendLine("        }");
            b.AppendLine("    }");
            b.AppendLine("}");
            string written = b.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n");
            TextFile.Retry(Path, () => File.WriteAllText(Path, written, new UTF8Encoding(true)));
            return true;
        }

        /// <summary>True if the file has a method of that name.</summary>
        public bool HasMethod(string name)
        {
            if (!Exists) return false;
            return HasMethod(TextFile.Read(Path), null, name);
        }

        // what a method looks like: a type (or a keyword), then its name and "(" (the name: a word, captured)
        private static readonly Regex MethodLike = new Regex(@"\b[\w.<>\[\]?]+\s+(\w+)\s*\(", RegexOptions.Compiled);

        /// <summary>
        /// The names of the methods of a code-behind's text (see <see cref="HasMethod(string, HashSet{string}, string)"/>):
        /// the text read once, for the many handlers of a view.
        /// </summary>
        public static HashSet<string> MethodNames(string text)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match m in MethodLike.Matches(text ?? "")) names.Add(m.Groups[1].Value);
            return names;
        }

        /// <summary>
        /// True if <paramref name="text"/> has a method named <paramref name="name"/>; <paramref name="names"/>, from
        /// <see cref="MethodNames"/> of the same text (null: worked out here), answers for a name that is a word.
        /// </summary>
        public static bool HasMethod(string text, HashSet<string> names, string name)
        {
            if (string.IsNullOrEmpty(name) || !Regex.IsMatch(name, @"^\w+$"))
                return Regex.IsMatch(text ?? "", @"\b[\w.<>\[\]?]+\s+" + Regex.Escape(name ?? "") + @"\s*\(");
            return (names ?? MethodNames(text)).Contains(name);
        }

        /// <summary>
        /// Adds an empty handler <c>private void name(parameters) { }</c> at the end of the class, if the file has no method
        /// of that name. Returns the line it starts at (1-based), or 0 if it was there.
        /// </summary>
        public int AddHandler(string className, string name, string parameters)
        {
            if (!Exists) return 0;
            Ask();
            if (HasMethod(name)) return 0;
            Encoding encoding;
            string text = TextFile.Read(Path, out encoding);
            string newline = text.Contains("\r\n") ? "\r\n" : "\n";
            Match cls = Regex.Match(text, @"\bclass\s+" + Regex.Escape(className) + @"\b[^{]*\{");
            if (!cls.Success) throw new InvalidOperationException("no class " + className + " in " + System.IO.Path.GetFileName(Path));
            int close = CSharpText.Matching(text, cls.Index + cls.Length - 1);
            if (close < 0) throw new InvalidOperationException("the class " + className + " is not closed");
            int lineStart = text.LastIndexOf('\n', close) + 1;
            string indent = text.Substring(lineStart, close - lineStart);
            if (indent.Trim().Length > 0) indent = "    ";
            string inner = indent + "    ";
            string before = text.Substring(0, lineStart).TrimEnd(' ', '\t', '\r', '\n');
            bool empty = before.EndsWith("{", StringComparison.Ordinal);
            string method = (empty ? "" : newline) + inner + "private void " + name + "(" + parameters + ")" + newline + inner + "{" + newline + inner + "}" + newline;
            string result = before + newline + method + text.Substring(lineStart);
            TextFile.Write(Path, result, encoding);
            int line = 1;
            for (int i = 0; i < before.Length + newline.Length + (empty ? 0 : newline.Length); i++) if (result[i] == '\n') line++;
            return line;
        }

        /// <summary>The line (1-based) the method <paramref name="name"/> starts at, or 0 if the file has none.</summary>
        public int LineOf(string name)
        {
            if (!Exists || string.IsNullOrEmpty(name)) return 0;
            Encoding encoding;
            string text = TextFile.Read(Path, out encoding);
            Match m = Regex.Match(text, @"\b[\w.<>\[\]?]+\s+" + Regex.Escape(name) + @"\s*\(");
            if (!m.Success) return 0;
            int line = 1;
            int at = m.Index + m.Value.IndexOf(name, StringComparison.Ordinal);
            for (int i = 0; i < at; i++) if (text[i] == '\n') line++;
            return line;
        }

        /// <summary>The whole text of the method <paramref name="name"/> (from the start of its line to its closing brace), or null.</summary>
        public string MethodText(string name)
        {
            if (!Exists) return null;
            string text = TextFile.Read(Path);
            Match m = Regex.Match(text, @"\b[\w.<>\[\]?]+\s+" + Regex.Escape(name) + @"\s*\(");
            if (!m.Success) return null;
            int start = text.LastIndexOf('\n', m.Index) + 1;
            int open = text.IndexOf('{', m.Index + m.Length);
            if (open < 0) return null;
            int close = CSharpText.Matching(text, open);
            if (close < 0) return null;
            return text.Substring(start, close - start + 1);
        }

        /// <summary>
        /// Adds members written elsewhere (methods copied from another code-behind) at the end of the class
        /// <paramref name="className"/>, each after an empty line. Returns how many were added.
        /// </summary>
        public int AddMembers(string className, System.Collections.Generic.IEnumerable<string> members)
        {
            if (!Exists) return 0;
            Ask();
            Encoding encoding;
            string text = TextFile.Read(Path, out encoding);
            string newline = text.Contains("\r\n") ? "\r\n" : "\n";
            Match cls = Regex.Match(text, @"\bclass\s+" + Regex.Escape(className) + @"\b[^{]*\{");
            if (!cls.Success) throw new InvalidOperationException("no class " + className + " in " + System.IO.Path.GetFileName(Path));
            int close = CSharpText.Matching(text, cls.Index + cls.Length - 1);
            if (close < 0) throw new InvalidOperationException("the class " + className + " is not closed");
            int lineStart = text.LastIndexOf('\n', close) + 1;
            string before = text.Substring(0, lineStart).TrimEnd(' ', '\t', '\r', '\n');
            var b = new StringBuilder();
            int added = 0;
            foreach (string member in members)
            {
                if (string.IsNullOrWhiteSpace(member)) continue;
                b.Append(newline).Append(newline).Append(member.Replace("\r\n", "\n").Replace("\n", newline).TrimEnd());
                added++;
            }
            if (added == 0) return 0;
            TextFile.Write(Path, before + b + newline + text.Substring(lineStart), encoding);
            return added;
        }

        /// <summary>The names the file can use: its usings, in the namespace of the view.</summary>
        public TypeResolver Resolver(string ns)
        {
            var namespaces = new System.Collections.Generic.List<string>();
            var aliases = new System.Collections.Generic.Dictionary<string, string>();
            if (Exists)
                foreach (Match m in Regex.Matches(TextFile.Read(Path), @"^\s*using\s+(?:(\w+)\s*=\s*)?([\w.]+)\s*;", RegexOptions.Multiline))
                {
                    if (m.Groups[1].Success) aliases[m.Groups[1].Value] = m.Groups[2].Value;
                    else namespaces.Add(m.Groups[2].Value);
                }
            return new TypeResolver(namespaces, aliases) { OwnNamespace = ns };
        }

        /// <summary>Adds using lines for <paramref name="namespaces"/> after the last using of the file; returns the number added.</summary>
        public int AddUsings(System.Collections.Generic.IEnumerable<string> namespaces)
        {
            if (!Exists) return 0;
            Ask();
            Encoding encoding;
            string text = TextFile.Read(Path, out encoding);
            string newline = text.Contains("\r\n") ? "\r\n" : "\n";
            MatchCollection usings = Regex.Matches(text, @"^\s*using\s+[\w.=\s]+;[^\n]*\n", RegexOptions.Multiline);
            int at = usings.Count > 0 ? usings[usings.Count - 1].Index + usings[usings.Count - 1].Length : 0;
            var b = new StringBuilder();
            int added = 0;
            foreach (string ns in namespaces)
            {
                if (Regex.IsMatch(text, @"^\s*using\s+" + Regex.Escape(ns) + @"\s*;", RegexOptions.Multiline)) continue;
                b.Append("using ").Append(ns).Append(';').Append(newline);
                added++;
            }
            if (added > 0) TextFile.Write(Path, text.Insert(at, b.ToString()), encoding);
            return added;
        }

        /// <summary>Renames a field in the file, where it is a whole name in code (not in strings or comments).</summary>
        public void Rename(string from, string to)
        {
            if (!Exists) return;
            Ask();
            Encoding encoding;
            string text = TextFile.Read(Path, out encoding);
            string renamed = CSharpText.RenameIdentifier(text, from, to);
            if (renamed != text) TextFile.Write(Path, renamed, encoding);
        }
    }
}
