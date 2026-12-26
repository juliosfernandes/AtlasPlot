using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace AtlasPlot.Designer.Code
{
    /// <summary>
    /// Reads and writes the designer file of a view (MainView.Designer.cs): a partial class with a field for each control
    /// and InitializeComponent, which makes them, sets their properties, puts them in their panels and adds the handlers.
    /// What it does not understand it keeps as written, so code changed by hand survives a save.
    /// </summary>
    public static class DesignerFile
    {
        private const string Field = @"(?:this\.)?(@?\w+)";

        private static readonly Regex UsingLine = new Regex(@"^\s*using\s+[^;(]+;", RegexOptions.Multiline);
        private static readonly Regex SizeLine = new Regex(@"DesignSize:\s*(\d+)\s*[x×]\s*(\d+)");
        private static readonly Regex LockedLine = new Regex(@"^//\s*Locked:\s*(.*)$", RegexOptions.Multiline);
        private static readonly Regex DataTypeLine = new Regex(@"^//\s*DataType:\s*([\w.+`]+)\s*$", RegexOptions.Multiline);
        private static readonly Regex NamespaceStart = new Regex(@"\bnamespace\s+([\w.]+)\s*\{");
        private static readonly Regex ClassStart = new Regex(@"\b(?:(?:public|internal|private|protected|sealed|abstract|static)\s+)*partial\s+class\s+(\w+)[^{]*\{");
        private static readonly Regex InitStart = new Regex(@"(?:(?:private|public|internal|protected)\s+)?void\s+InitializeComponent\s*\(\s*\)\s*\{");
        private static readonly Regex FieldLine = new Regex(@"^\s*((?:(?:private|internal|public|protected|readonly)\s+)*)([\w.]+\??)\s+(@?\w+)\s*$", RegexOptions.Singleline);

        private static readonly Regex Create = new Regex(@"^" + Field + @"\s*=\s*new\s+([\w.]+)\s*(?:\((.*?)\))?\s*(\{.*\})?$", RegexOptions.Singleline);
        private static readonly Regex Root = new Regex(@"^this\.Content\s*=\s*" + Field + "$");
        private static readonly Regex ChildAdd = new Regex(@"^" + Field + @"\.(Children|Tabs|Groups|Items)\.Add\(\s*" + Field + @"\s*\)$");
        private static readonly Regex ChildSet = new Regex(@"^" + Field + @"\.(Child|Content)\s*=\s*" + Field + "$");
        private static readonly Regex AttachedSet = new Regex(@"^([\w.]+)\.Set(\w+)\(\s*" + Field + @"\s*,\s*(.+)\)$", RegexOptions.Singleline);
        private static readonly Regex EventAdd = new Regex(@"^" + Field + @"\.(\w+)\s*\+=\s*(?:new\s+[\w.<>]+\(\s*)?(?:this\.)?(\w+)\s*\)?$");
        private static readonly Regex PropertySet = new Regex(@"^" + Field + @"\.(\w+)\s*=\s*(.+)$", RegexOptions.Singleline);
        private static readonly Regex SelfSet = new Regex(@"^this\.(\w+)\s*=\s*(.+)$", RegexOptions.Singleline);
        private static readonly Regex SelfEvent = new Regex(@"^this\.(\w+)\s*\+=\s*(?:new\s+[\w.<>]+\(\s*)?(?:this\.)?(\w+)\s*\)?$");
        private static readonly Regex StartsWithField = new Regex(@"^(?:this\.)?(@?\w+)\b");

        /// <summary>A new document: a view holding an empty grid.</summary>
        public static DesignDocument New(string ns, string className)
        {
            var doc = new DesignDocument { Namespace = ns, ClassName = className };
            doc.Usings.Add("using AtlasPlot;");
            doc.Usings.Add("using AtlasPlot.Controls;");
            doc.Root = new DesignNode { Field = "root", TypeName = "Grid", Type = typeof(AtlasPlot.Controls.Grid), Slot = "Children" };
            return doc;
        }

        /// <summary>Reads a designer file.</summary>
        public static DesignDocument Read(string text)
        {
            var doc = new DesignDocument();
            text = text.Replace("\r\n", "\n");
            int ns = NamespaceStart.Match(text) is Match nsMatch && nsMatch.Success ? nsMatch.Index : text.Length;
            foreach (Match m in UsingLine.Matches(text.Substring(0, ns))) doc.Usings.Add(m.Value.Trim());
            Match size = SizeLine.Match(text);
            if (size.Success)
            {
                doc.DesignWidth = int.Parse(size.Groups[1].Value, CultureInfo.InvariantCulture);
                doc.DesignHeight = int.Parse(size.Groups[2].Value, CultureInfo.InvariantCulture);
            }
            Match dataType = DataTypeLine.Match(text.Substring(0, ns));
            if (dataType.Success) doc.DataType = dataType.Groups[1].Value;
            Match locked = LockedLine.Match(text.Substring(0, ns));
            if (locked.Success)
                foreach (string f in locked.Groups[1].Value.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0)) doc.Locked.Add(f);
            Match nsm = NamespaceStart.Match(text);
            if (nsm.Success) doc.Namespace = nsm.Groups[1].Value;
            Match cls = ClassStart.Match(text);
            if (!cls.Success) throw new FormatException("no partial class in the file");
            doc.ClassName = cls.Groups[1].Value;
            int open = cls.Index + cls.Length - 1, close = CSharpText.Matching(text, open);
            if (close < 0) throw new FormatException("the class is not closed");
            string body = text.Substring(open + 1, close - open - 1);

            // InitializeComponent, and the rest of the class
            string init = "";
            Match im = InitStart.Match(body);
            if (im.Success)
            {
                int io = im.Index + im.Length - 1, ic = CSharpText.Matching(body, io);
                if (ic < 0) throw new FormatException("InitializeComponent is not closed");
                init = body.Substring(io + 1, ic - io - 1);
                body = body.Substring(0, im.Index) + body.Substring(ic + 1);
            }

            var declared = new Dictionary<string, string[]>();   // field → modifiers, type
            foreach (string member in Members(body))
            {
                Match f = FieldLine.Match(member);
                if (f.Success && !member.Contains("=") && !member.Contains("("))
                {
                    string mods = f.Groups[1].Value.Trim();
                    declared[f.Groups[3].Value] = new[] { mods.Length == 0 ? "private" : mods, f.Groups[2].Value };
                }
                else if (member.Trim().Length > 0) doc.OtherMembers.Add(member.Trim());
            }

            var nodes = new Dictionary<string, DesignNode>();
            Func<string, DesignNode> node = name =>
            {
                DesignNode n;
                return nodes.TryGetValue(name, out n) ? n : null;
            };
            List<string> statements = CSharpText.Statements(init);

            // first the controls made, so that the order of the statements does not matter
            foreach (string s in statements)
            {
                Match c = Create.Match(s);
                if (!c.Success || !declared.ContainsKey(c.Groups[1].Value) || nodes.ContainsKey(c.Groups[1].Value)) continue;
                string[] d = declared[c.Groups[1].Value];
                var n = new DesignNode { Field = c.Groups[1].Value, Modifiers = d[0], TypeName = c.Groups[2].Value, ConstructorArguments = c.Groups[3].Success ? c.Groups[3].Value.Trim() : "" };
                if (c.Groups[4].Success) ReadInitializer(n, c.Groups[4].Value);
                nodes[n.Field] = n;
            }

            var created = new HashSet<string>();
            foreach (string s in statements)
            {
                Match m;
                if ((m = Create.Match(s)).Success && nodes.ContainsKey(m.Groups[1].Value) && created.Add(m.Groups[1].Value)) continue;
                if ((m = Root.Match(s)).Success && node(m.Groups[1].Value) != null && doc.Root == null)
                {
                    doc.Root = node(m.Groups[1].Value);
                    continue;
                }
                if ((m = ChildAdd.Match(s)).Success && node(m.Groups[1].Value) != null && node(m.Groups[3].Value) != null && node(m.Groups[3].Value).Parent == null)
                {
                    node(m.Groups[1].Value).Slot = m.Groups[2].Value;
                    Adopt(node(m.Groups[1].Value), node(m.Groups[3].Value));
                    continue;
                }
                if ((m = ChildSet.Match(s)).Success && node(m.Groups[1].Value) != null && node(m.Groups[3].Value) != null && node(m.Groups[3].Value).Parent == null)
                {
                    node(m.Groups[1].Value).Slot = m.Groups[2].Value;
                    Adopt(node(m.Groups[1].Value), node(m.Groups[3].Value));
                    continue;
                }
                if ((m = AttachedSet.Match(s)).Success && node(m.Groups[3].Value) != null)
                {
                    node(m.Groups[3].Value).SetAttached(m.Groups[1].Value, m.Groups[2].Value, m.Groups[4].Value.Trim());
                    continue;
                }
                if ((m = EventAdd.Match(s)).Success && node(m.Groups[1].Value) != null)
                {
                    node(m.Groups[1].Value).Events.Add(new DesignEvent { Name = m.Groups[2].Value, Handler = m.Groups[3].Value });
                    continue;
                }
                // the view's own properties and handlers: this.Padding = ..., this.Loaded += ...
                if ((m = SelfSet.Match(s)).Success && node(m.Groups[1].Value) == null && !declared.ContainsKey(m.Groups[1].Value) && m.Groups[1].Value != "Content")
                {
                    doc.View.Set(m.Groups[1].Value, m.Groups[2].Value.Trim());
                    continue;
                }
                if ((m = SelfEvent.Match(s)).Success && node(m.Groups[1].Value) == null && !declared.ContainsKey(m.Groups[1].Value))
                {
                    doc.View.Events.Add(new DesignEvent { Name = m.Groups[1].Value, Handler = m.Groups[2].Value });
                    continue;
                }
                if ((m = PropertySet.Match(s)).Success && node(m.Groups[1].Value) != null && m.Groups[2].Value != "Children")
                {
                    node(m.Groups[1].Value).Set(m.Groups[2].Value, m.Groups[3].Value.Trim());
                    continue;
                }
                m = StartsWithField.Match(s);
                DesignNode about = m.Success ? node(m.Groups[1].Value) : null;
                if (about != null) about.AddExtra(s);
                else doc.Extra.Add(s);
            }

            // fields declared but not made here: kept as they are
            foreach (KeyValuePair<string, string[]> d in declared)
                if (!nodes.ContainsKey(d.Key)) doc.OtherMembers.Insert(0, d.Value[0] + " " + d.Value[1] + " " + d.Key + ";");

            foreach (DesignNode n in nodes.Values)
                if (n.Parent == null && n != doc.Root) doc.Components.Add(n);
            return doc;
        }

        private static void Adopt(DesignNode parent, DesignNode child)
        {
            // a node cannot be in itself
            for (DesignNode p = parent; p != null; p = p.Parent) if (p == child) return;
            child.Parent = parent;
            parent.Children.Add(child);
        }

        // new Button { Text = "Open", Width = 80 }: properties
        private static void ReadInitializer(DesignNode n, string braces)
        {
            string inner = braces.Trim();
            inner = inner.Substring(1, inner.Length - 2);
            foreach (string part in CSharpText.SplitTopLevel(inner, ','))
            {
                if (part.Length == 0) continue;
                int eq = part.IndexOf('=');
                string name = eq > 0 ? part.Substring(0, eq).Trim() : null;
                if (name != null && CSharpText.IsIdentifier(name) && (eq + 1 >= part.Length || part[eq + 1] != '=')) n.Set(name, part.Substring(eq + 1).Trim());
                else n.AddExtra("this." + n.Field + ".Add(" + part + ")");   // an item of a collection initializer
            }
        }

        // the members of a class body: statements ended by ';' at depth 0, and members with a body in braces
        private static IEnumerable<string> Members(string body)
        {
            var current = new StringBuilder();
            for (int i = 0; i < body.Length; i++)
            {
                char c = body[i];
                if (c == '/' && i + 1 < body.Length && (body[i + 1] == '/' || body[i + 1] == '*'))
                {
                    int end = body[i + 1] == '/' ? body.IndexOf('\n', i) : body.IndexOf("*/", i + 2, StringComparison.Ordinal) + 2;
                    if (end <= i) end = body.Length;
                    i = end - 1;
                    continue;
                }
                if (c == '"' || c == '\'' || ((c == '@' || c == '$') && i + 1 < body.Length && (body[i + 1] == '"' || body[i + 1] == '@' || body[i + 1] == '$')))
                {
                    int end = CSharpText.SkipLiteral(body, i);
                    current.Append(body, i, end - i);
                    i = end - 1;
                    continue;
                }
                if (c == '{')
                {
                    int end = CSharpText.Matching(body, i);
                    if (end < 0) end = body.Length - 1;
                    current.Append(body, i, end - i + 1);
                    i = end;
                    // a property with an initializer goes on to its ';'
                    int j = i + 1;
                    while (j < body.Length && char.IsWhiteSpace(body[j])) j++;
                    if (j < body.Length && body[j] == '=') continue;
                    yield return current.ToString();
                    current.Clear();
                    continue;
                }
                if (c == ';')
                {
                    yield return current.ToString();
                    current.Clear();
                    continue;
                }
                current.Append(c);
            }
            if (current.ToString().Trim().Length > 0) yield return current.ToString();
        }

        /// <summary>The text of the designer file of <paramref name="doc"/>.</summary>
        public static string Write(DesignDocument doc)
        {
            var b = new StringBuilder();
            b.AppendLine("// <auto-generated>");
            b.AppendLine("// Written by AtlasPlot.Designer: changes made here are lost when the designer saves.");
            b.AppendLine("// Write the code of " + doc.ClassName + " in " + doc.ClassName + ".cs.");
            b.AppendLine("// DesignSize: " + doc.DesignWidth.ToString(CultureInfo.InvariantCulture) + " x " + doc.DesignHeight.ToString(CultureInfo.InvariantCulture));
            List<string> locked = doc.Nodes.Where(n => doc.Locked.Contains(n.Field)).Select(n => n.Field).ToList();
            if (locked.Count > 0) b.AppendLine("// Locked: " + string.Join(", ", locked));
            if (!string.IsNullOrEmpty(doc.DataType)) b.AppendLine("// DataType: " + doc.DataType);
            b.AppendLine("// </auto-generated>");
            foreach (string u in doc.Usings.Distinct()) b.AppendLine(u);
            b.AppendLine();
            b.AppendLine("namespace " + doc.Namespace);
            b.AppendLine("{");
            b.AppendLine("    partial class " + doc.ClassName);
            b.AppendLine("    {");
            List<DesignNode> nodes = doc.Nodes.ToList();
            foreach (DesignNode n in nodes) b.AppendLine("        " + n.Modifiers + " " + n.TypeName + " " + n.Field + ";");
            foreach (string m in doc.OtherMembers.Where(m => !m.Contains("{")))
                b.AppendLine("        " + m.Trim().TrimEnd(';') + ";");
            if (nodes.Count > 0) b.AppendLine();
            b.AppendLine("        private void InitializeComponent()");
            b.AppendLine("        {");
            foreach (DesignNode n in nodes) b.AppendLine("            this." + n.Field + " = new " + n.TypeName + "(" + n.ConstructorArguments + ");");
            foreach (DesignNode n in nodes)
            {
                var lines = new List<string>();
                // the properties and the statements kept, in the order of the file: Items.AddRange before SelectedIndex
                var ordered = new List<KeyValuePair<int, string>>();
                foreach (DesignProperty p in n.Properties) ordered.Add(new KeyValuePair<int, string>(p.Order, "this." + n.Field + "." + p.Name + " = " + p.Code + ";"));
                var after = new List<string>();
                foreach (string x in n.Extra)
                {
                    int o;
                    if (n.ExtraOrder.TryGetValue(x, out o)) ordered.Add(new KeyValuePair<int, string>(o, x + ";"));
                    else after.Add(x + ";");
                }
                lines.AddRange(ordered.Select((kv, i) => new { kv, i }).OrderBy(x => x.kv.Key).ThenBy(x => x.i).Select(x => x.kv.Value));
                lines.AddRange(after);
                foreach (DesignAttached a in n.Attached) lines.Add(a.Owner + ".Set" + a.Name + "(this." + n.Field + ", " + a.Code + ");");
                string slot = n.Slot ?? DesignTypes.SlotOf(n.Type);
                foreach (DesignNode c in n.Children)
                    lines.Add(DesignTypes.IsCollection(slot) || slot == null ? "this." + n.Field + "." + (slot ?? "Children") + ".Add(this." + c.Field + ");" : "this." + n.Field + "." + slot + " = this." + c.Field + ";");
                foreach (DesignEvent e in n.Events) lines.Add("this." + n.Field + "." + e.Name + " += this." + e.Handler + ";");
                if (lines.Count == 0) continue;
                b.AppendLine();
                b.AppendLine("            // " + n.Field);
                foreach (string l in lines) b.AppendLine("            " + l);
            }
            if (doc.Extra.Count > 0) b.AppendLine();
            foreach (string x in doc.Extra) b.AppendLine("            " + x + ";");
            // the view itself, last: its properties, its handlers, what it holds
            b.AppendLine();
            b.AppendLine("            // " + doc.ClassName);
            foreach (DesignProperty p in doc.View.Properties.OrderBy(p => p.Order)) b.AppendLine("            this." + p.Name + " = " + p.Code + ";");
            foreach (DesignEvent e in doc.View.Events) b.AppendLine("            this." + e.Name + " += this." + e.Handler + ";");
            if (doc.Root != null) b.AppendLine("            this.Content = this." + doc.Root.Field + ";");
            b.AppendLine("        }");
            foreach (string m in doc.OtherMembers.Where(m => m.Contains("{")))
            {
                b.AppendLine();
                foreach (string line in m.Split('\n')) b.AppendLine("        " + line.TrimEnd());
            }
            b.AppendLine("    }");
            b.AppendLine("}");
            return b.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n");
        }
    }
}
