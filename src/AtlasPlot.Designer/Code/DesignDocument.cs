using System;
using System.Collections.Generic;
using System.Linq;

namespace AtlasPlot.Designer.Code
{
    /// <summary>A property set in the designer file: <c>this.button1.Text = "Open";</c>.</summary>
    public sealed class DesignProperty
    {
        /// <summary>The property's name.</summary>
        public string Name { get; set; }

        /// <summary>The code of its value, as written.</summary>
        public string Code { get; set; }

        /// <summary>Its place among the properties and the statements kept of its node, as in the file.</summary>
        public int Order { get; set; }
    }

    /// <summary>A value a panel keeps for a child: <c>Grid.SetRow(this.button1, 1);</c>.</summary>
    public sealed class DesignAttached
    {
        /// <summary>The type that sets it, as written ("Grid", "DockPanel").</summary>
        public string Owner { get; set; }

        /// <summary>What is set: "Row", "Column", "RowSpan", "ColumnSpan", "Dock".</summary>
        public string Name { get; set; }

        /// <summary>The code of the value.</summary>
        public string Code { get; set; }
    }

    /// <summary>A handler of an event: <c>this.button1.Click += this.OnOpenClick;</c>.</summary>
    public sealed class DesignEvent
    {
        /// <summary>The event's name.</summary>
        public string Name { get; set; }

        /// <summary>The method in the code-behind.</summary>
        public string Handler { get; set; }
    }

    /// <summary>
    /// A control of the view: a field of the class, made in InitializeComponent, with its properties, the values its panel
    /// keeps, its handlers, its children, and the statements the designer does not understand, which it keeps as they are.
    /// </summary>
    public sealed class DesignNode
    {
        /// <summary>The name of the field.</summary>
        public string Field { get; set; }

        /// <summary>The modifiers of the field ("private" by default).</summary>
        public string Modifiers { get; set; } = "private";

        /// <summary>The type, as written in the code.</summary>
        public string TypeName { get; set; }

        /// <summary>The type found, or null while it is not loaded (a control of the project not built yet).</summary>
        public Type Type { get; set; }

        /// <summary>The arguments of its constructor, as written ("" for none).</summary>
        public string ConstructorArguments { get; set; } = "";

        /// <summary>The properties set, in order.</summary>
        public List<DesignProperty> Properties { get; } = new List<DesignProperty>();

        /// <summary>The values its panel keeps for it.</summary>
        public List<DesignAttached> Attached { get; } = new List<DesignAttached>();

        /// <summary>Its handlers.</summary>
        public List<DesignEvent> Events { get; } = new List<DesignEvent>();

        /// <summary>Statements about it the designer keeps as written (bindings, calls).</summary>
        public List<string> Extra { get; } = new List<string>();

        /// <summary>The place of a statement of <see cref="Extra"/> among the properties, as in the file (none: after them).</summary>
        public Dictionary<string, int> ExtraOrder { get; } = new Dictionary<string, int>();

        /// <summary>The next place, after every property and statement.</summary>
        public int NextOrder()
        {
            int max = 0;
            foreach (DesignProperty p in Properties) max = Math.Max(max, p.Order);
            foreach (int o in ExtraOrder.Values) max = Math.Max(max, o);
            return max + 1;
        }

        /// <summary>Keeps a statement as written, after what is there.</summary>
        public void AddExtra(string statement)
        {
            ExtraOrder[statement] = NextOrder();
            Extra.Add(statement);
        }

        /// <summary>The controls in it, in order.</summary>
        public List<DesignNode> Children { get; } = new List<DesignNode>();

        /// <summary>The node it is in (null for the root and for the components).</summary>
        public DesignNode Parent { get; set; }

        /// <summary>How it holds its children ("Children", "Child", "Content"; null: none), as the file or the preview says.</summary>
        public string Slot { get; set; }

        /// <summary>
        /// The designer file of the view of the project this node is (in the preview): it is drawn from that file, not
        /// from the build. Null for any other node.
        /// </summary>
        public string ViewFile { get; set; }

        /// <summary>What the preview found of it last: its type, where it is drawn, its panel's rows and columns.</summary>
        public NodeInfo Info { get; set; }

        /// <summary>The live object (only in the AppDomain of the preview; null in the designer's).</summary>
        public object Live { get; set; }

        /// <summary>Why it could not be made, or a property not applied.</summary>
        public List<string> Problems { get; } = new List<string>();

        /// <summary>The code of a property, or null if it is not set.</summary>
        public string Get(string name)
        {
            DesignProperty p = Properties.FirstOrDefault(x => x.Name == name);
            return p != null ? p.Code : null;
        }

        /// <summary>Sets the code of a property (null removes it).</summary>
        public void Set(string name, string code)
        {
            DesignProperty p = Properties.FirstOrDefault(x => x.Name == name);
            if (code == null) { if (p != null) Properties.Remove(p); return; }
            if (p == null) Properties.Add(new DesignProperty { Name = name, Code = code, Order = NextOrder() });
            else p.Code = code;
        }

        /// <summary>The code of a value its panel keeps, or null.</summary>
        public string GetAttached(string name)
        {
            DesignAttached a = Attached.FirstOrDefault(x => x.Name == name);
            return a != null ? a.Code : null;
        }

        /// <summary>Sets a value its panel keeps (null removes it).</summary>
        public void SetAttached(string owner, string name, string code)
        {
            DesignAttached a = Attached.FirstOrDefault(x => x.Name == name);
            if (code == null) { if (a != null) Attached.Remove(a); return; }
            if (a == null) Attached.Add(new DesignAttached { Owner = owner, Name = name, Code = code });
            else { a.Owner = owner; a.Code = code; }
        }

        /// <summary>It and every node in it, depth first.</summary>
        public IEnumerable<DesignNode> SelfAndDescendants()
        {
            yield return this;
            foreach (DesignNode c in Children)
                foreach (DesignNode d in c.SelfAndDescendants()) yield return d;
        }

        /// <inheritdoc/>
        public override string ToString() { return Field + " (" + TypeName + ")"; }
    }

    /// <summary>A designer file: the usings, the class, its controls and what the designer keeps as written.</summary>
    public sealed class DesignDocument
    {
        /// <summary>The using lines, as written ("using AtlasPlot.Controls;").</summary>
        public List<string> Usings { get; } = new List<string>();

        /// <summary>The namespace of the class.</summary>
        public string Namespace { get; set; } = "MyApp";

        /// <summary>The name of the class (the view).</summary>
        public string ClassName { get; set; } = "MainView";

        /// <summary>The size the view is shown at in the designer.</summary>
        public int DesignWidth { get; set; } = 800;

        /// <summary>The size the view is shown at in the designer.</summary>
        public int DesignHeight { get; set; } = 600;

        /// <summary>The control the view holds (its Content).</summary>
        public DesignNode Root { get; set; }

        /// <summary>
        /// The view itself (<c>this</c>, a UserControl): its own properties (<c>this.Padding = ...</c>) and handlers. It is the
        /// top of the tree, above <see cref="Root"/>; it has no field, so it is not one of <see cref="Nodes"/>.
        /// </summary>
        public DesignNode View { get; } = new DesignNode { Field = "this", TypeName = "UserControl", Type = typeof(AtlasPlot.Controls.UserControl) };

        /// <summary>The type of the data the view shows (its view model), for the bindings the designer offers; null: none said.</summary>
        public string DataType { get; set; }

        /// <summary>The fields of the controls locked on the page: not moved nor sized by the mouse (a line of the header of the file).</summary>
        public HashSet<string> Locked { get; } = new HashSet<string>();

        /// <summary>Controls of the file in no panel: menus and other things set as properties of others.</summary>
        public List<DesignNode> Components { get; } = new List<DesignNode>();

        /// <summary>Statements of InitializeComponent about no control, kept as written.</summary>
        public List<string> Extra { get; } = new List<string>();

        /// <summary>Other members of the class (fields with values, methods), kept as written.</summary>
        public List<string> OtherMembers { get; } = new List<string>();

        /// <summary>Every node: the tree of the root, then the components.</summary>
        public IEnumerable<DesignNode> Nodes
        {
            get
            {
                if (Root != null) foreach (DesignNode n in Root.SelfAndDescendants()) yield return n;
                foreach (DesignNode c in Components)
                    foreach (DesignNode n in c.SelfAndDescendants()) yield return n;
            }
        }

        /// <summary>The node of a field, or null.</summary>
        public DesignNode Find(string field) { return Nodes.FirstOrDefault(n => n.Field == field); }

        /// <summary>The node whose live object is <paramref name="live"/> (the view itself too), or null.</summary>
        public DesignNode FindLive(object live)
        {
            if (live == null) return null;
            if (ReferenceEquals(View.Live, live)) return View;
            return Nodes.FirstOrDefault(n => ReferenceEquals(n.Live, live));
        }

        /// <summary>The namespaces of the usings.</summary>
        public List<string> Namespaces
        {
            get
            {
                var list = new List<string>();
                foreach (string u in Usings)
                {
                    string t = u.Trim().TrimEnd(';').Trim();
                    if (!t.StartsWith("using ", StringComparison.Ordinal) || t.Contains("=") || t.StartsWith("using static ", StringComparison.Ordinal)) continue;
                    list.Add(t.Substring(6).Trim());
                }
                return list;
            }
        }

        /// <summary>The aliases of the usings: "Color" → "ScottPlot.Color".</summary>
        public Dictionary<string, string> Aliases
        {
            get
            {
                var map = new Dictionary<string, string>();
                foreach (string u in Usings)
                {
                    string t = u.Trim().TrimEnd(';').Trim();
                    int eq = t.IndexOf('=');
                    if (!t.StartsWith("using ", StringComparison.Ordinal) || eq < 0) continue;
                    map[t.Substring(6, eq - 6).Trim()] = t.Substring(eq + 1).Trim();
                }
                return map;
            }
        }

        /// <summary>A resolver of the names of this file.</summary>
        public TypeResolver Resolver()
        {
            return new TypeResolver(Namespaces, Aliases) { OwnNamespace = Namespace };
        }

        /// <summary>A name for a new field of <paramref name="type"/>: button1, button2...</summary>
        /// <summary>
        /// The nodes in the order they are made: one made with another (<c>new ViewCube(this.axes3D1)</c>) after it, the
        /// others as <see cref="Nodes"/> has them.
        /// </summary>
        public List<DesignNode> CreationOrder()
        {
            var result = new List<DesignNode>();
            var done = new HashSet<DesignNode>();
            var going = new HashSet<DesignNode>();
            Action<DesignNode> visit = null;
            visit = n =>
            {
                if (done.Contains(n) || going.Contains(n)) return;
                going.Add(n);
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(n.ConstructorArguments ?? "", @"\bthis\.(\w+)"))
                {
                    DesignNode first = Find(m.Groups[1].Value);
                    if (first != null && first != n) visit(first);
                }
                going.Remove(n);
                done.Add(n);
                result.Add(n);
            };
            foreach (DesignNode n in Nodes.ToList()) visit(n);
            return result;
        }

        public string NewFieldName(string typeName)
        {
            string stem = typeName.Length == 0 ? "control" : char.ToLowerInvariant(typeName[0]) + typeName.Substring(1);
            var taken = new HashSet<string>(Nodes.Select(n => n.Field));
            for (int i = 1; ; i++)
                if (!taken.Contains(stem + i)) return stem + i;
        }
    }
}
