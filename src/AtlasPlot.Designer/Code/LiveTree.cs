using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using AtlasPlot.Controls;

namespace AtlasPlot.Designer.Code
{
    /// <summary>
    /// Makes the live controls of a document for the preview: each node's object, its properties worked out from their
    /// code, its place in its panel. What fails is noted on the node, and the rest is still shown.
    /// </summary>
    public sealed class LiveTree
    {
        private static readonly Dictionary<Type, object> Defaults = new Dictionary<Type, object>();
        private readonly DesignDocument doc;
        private readonly ProjectInfo project;
        private readonly List<string> outer;      // the views this one is drawn in (a view in itself is not drawn again)
        private List<ProjectView> views;          // the views of the project, read once per preview
        private readonly List<string> used;       // the designer files of the views drawn in this one

        /// <summary>The designer files of the views of the project drawn in this one, nested ones too (to tell when one changed).</summary>
        public IList<string> ViewFiles { get { return used; } }

        /// <summary>A builder for <paramref name="doc"/>, whose resources and paths are those of <paramref name="project"/> (may be null).</summary>
        public LiveTree(DesignDocument doc, ProjectInfo project) : this(doc, project, new List<string>(), null, new List<string>()) { }

        private LiveTree(DesignDocument doc, ProjectInfo project, List<string> outer, List<ProjectView> views, List<string> used)
        {
            this.used = used;
            this.doc = doc;
            this.project = project;
            this.outer = outer;
            this.views = views;
            Resolver = doc.Resolver();
            Evaluator = new CodeEvaluator(Resolver)
            {
                Field = name => { DesignNode n = doc.Find(name); return n != null ? n.Live : name == "this" ? doc.View.Live : null; },
                ResolvePath = path => project != null ? project.ResolvePath(path) : path,
                OpenResource = name => project != null ? project.OpenResource(name) : null,
                ResxValue = name => ResxValue != null ? ResxValue(name) : null,
            };
        }

        /// <summary>The names of the document.</summary>
        public TypeResolver Resolver { get; private set; }

        /// <summary>The evaluator of its code.</summary>
        public CodeEvaluator Evaluator { get; private set; }

        /// <summary>Reads an image of the .resx of the project by name (System.Drawing lives in the Windows part).</summary>
        public static Func<string, object> ResxValue { get; set; }

        /// <summary>Makes every node's object, then sets their properties and puts them in their panels.</summary>
        public void Build()
        {
            foreach (DesignNode n in doc.CreationOrder()) Make(n);
            doc.View.Problems.Clear();
            doc.View.Live = new UserControl();
            foreach (DesignNode n in doc.Nodes) Apply(n);
            Apply(doc.View);
            foreach (DesignNode n in doc.Nodes) Place(n);
            if (doc.Root != null && doc.Root.Live is FigureElement) ((UserControl)doc.View.Live).Content = (FigureElement)doc.Root.Live;
        }

        /// <summary>The type of a node, found from its name.</summary>
        public Type TypeOf(DesignNode n)
        {
            return n.Type ?? (n.Type = Resolver.Resolve(n.TypeName));
        }

        // the view of the project a node is: found among the designer files by its class name, never in the build
        private ProjectView ViewOf(DesignNode n)
        {
            if (project == null || n.ConstructorArguments.Trim().Length > 0) return null;
            if (views == null)
            {
                try { views = project.Views(); }
                catch (Exception) { views = new List<ProjectView>(); }
            }
            string name = n.TypeName.Trim();
            if (name.StartsWith("global::", StringComparison.Ordinal)) name = name.Substring(8);
            int dot = name.LastIndexOf('.');
            string bare = dot < 0 ? name : name.Substring(dot + 1);
            List<ProjectView> same = views.Where(v => v.ClassName == bare && (dot < 0 || v.FullName == name || v.FullName.EndsWith("." + name, StringComparison.Ordinal))).ToList();
            if (same.Count <= 1) return same.FirstOrDefault();
            // two views of that name: the one the usings of the file see, else that of the same namespace
            return same.FirstOrDefault(v => v.Namespace == doc.Namespace) ?? same.FirstOrDefault(v => doc.Namespaces.Contains(v.Namespace)) ?? same[0];
        }

        // a view of the project in this one: its own designer file is read and drawn, with what it sets on itself
        // (this.Padding...); this file then sets on it what it sets on any control (Margin, Width, DockPanel.Dock)
        private bool MakeView(DesignNode n)
        {
            ProjectView view = ViewOf(n);
            if (view == null) return false;
            n.ViewFile = view.DesignerPath;
            if (!used.Contains(view.DesignerPath)) used.Add(view.DesignerPath);
            n.Type = typeof(UserControl);
            string key = view.DesignerPath.ToLowerInvariant();
            if (outer.Contains(key) || outer.Count > 8)
            {
                n.Problems.Add(view.ClassName + " holds itself: not drawn again");
                n.Live = new UserControl { Content = Placeholder(view.ClassName) };
                return true;
            }
            try
            {
                DesignDocument inner = DesignerFile.Read(File.ReadAllText(view.DesignerPath));
                var tree = new LiveTree(inner, project, new List<string>(outer) { key }, views, used);
                tree.Build();
                n.Live = inner.View.Live;
                int problems = inner.Nodes.Sum(x => x.Problems.Count) + inner.View.Problems.Count;
                if (problems > 0) n.Problems.Add(view.ClassName + ": " + problems + (problems == 1 ? " problem" : " problems") + " in " + Path.GetFileName(view.DesignerPath));
            }
            catch (Exception e)
            {
                n.Problems.Add(view.ClassName + " not drawn from " + Path.GetFileName(view.DesignerPath) + ": " + Message(e));
                n.Live = new UserControl { Content = Placeholder(view.ClassName + " (not read)") };
            }
            return true;
        }

        private void Make(DesignNode n)
        {
            n.Problems.Clear();
            n.Live = null;
            n.ViewFile = null;
            if (n != doc.View && MakeView(n)) return;
            Type t = TypeOf(n);
            if (t == null)
            {
                n.Problems.Add("the type " + n.TypeName + " is not found: build the project, or add its using");
                n.Live = Placeholder(n.TypeName + "?");
                return;
            }
            try
            {
                n.Live = n.ConstructorArguments.Trim().Length == 0 ? CodeEvaluator.Create(t) : Evaluator.Evaluate("new " + n.TypeName + "(" + n.ConstructorArguments + ")");
            }
            catch (Exception e)
            {
                n.Problems.Add("not made: " + Message(e));
                n.Live = Placeholder(n.TypeName + " (not made)");
            }
        }

        /// <summary>Sets the properties of a node from their code; a property that fails is noted.</summary>
        public void Apply(DesignNode n)
        {
            if (n.Live == null || n.Type == null || !n.Type.IsInstanceOfType(n.Live)) return;
            // the properties and the statements kept, in the order of the file (Items.AddRange before SelectedIndex)
            var steps = new List<KeyValuePair<int, object>>();
            foreach (DesignProperty p in n.Properties) steps.Add(new KeyValuePair<int, object>(p.Order, p));
            foreach (string x in n.Extra)
            {
                int o;
                steps.Add(new KeyValuePair<int, object>(n.ExtraOrder.TryGetValue(x, out o) ? o : int.MaxValue / 2, x));
            }
            foreach (KeyValuePair<int, object> step in steps.Select((kv, i) => new { kv, i }).OrderBy(x => x.kv.Key).ThenBy(x => x.i).Select(x => x.kv))
            {
                var p = step.Value as DesignProperty;
                if (p != null) ApplyProperty(n, p);
                else Run(n, (string)step.Value);
            }
            var element = n.Live as FigureElement;
            foreach (DesignAttached a in n.Attached)
            {
                Type owner = Resolver.Resolve(a.Owner);
                AttachedInfo info = owner == null ? null : DesignTypes.AttachedOf(owner).FirstOrDefault(x => x.Name == a.Name);
                if (info == null || element == null) { n.Problems.Add(a.Owner + ".Set" + a.Name + " is not known"); continue; }
                object value;
                string error;
                if (Evaluator.TryEvaluate(a.Code, info.ValueType, out value, out error)) info.Set(element, value);
                else n.Problems.Add(a.Owner + "." + a.Name + ": " + error);
            }
        }

        // a statement kept as written, run for the preview when it can be: a call, or an assignment of a member
        private void Run(DesignNode n, string statement)
        {
            try
            {
                int eq = TopLevelAssignment(statement);
                if (eq < 0) { Evaluator.Evaluate(statement); return; }
                string target = statement.Substring(0, eq).Trim(), value = statement.Substring(eq + 1).Trim();
                int dot = target.LastIndexOf('.');
                if (dot < 0) return;
                object owner = Evaluator.Evaluate(target.Substring(0, dot));
                if (owner != null) CodeEvaluator.Assign(owner, target.Substring(dot + 1), Evaluator.Evaluate(value));
            }
            catch (Exception) { }   // not shown in the preview; it is still in the file, and runs in the program
        }

        // the '=' of "a.B = c" outside parentheses and strings, not of ==, <=, >=, != or =>
        private static int TopLevelAssignment(string s)
        {
            int depth = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '"' || c == '\'' || c == '@') { if (c != '@' || (i + 1 < s.Length && s[i + 1] == '"')) { i = CSharpText.SkipLiteral(s, i) - 1; continue; } }
                if (c == '(' || c == '[' || c == '{') depth++;
                else if (c == ')' || c == ']' || c == '}') depth--;
                else if (c == '=' && depth == 0)
                {
                    char before = i > 0 ? s[i - 1] : ' ', after = i + 1 < s.Length ? s[i + 1] : ' ';
                    if (after == '=' || after == '>' || before == '=' || before == '!' || before == '<' || before == '>' || before == '+' || before == '-') return -1;
                    return i;
                }
            }
            return -1;
        }

        /// <summary>Sets one property of a node from its code; false and a problem noted if it fails.</summary>
        public bool ApplyProperty(DesignNode n, DesignProperty p)
        {
            n.Problems.RemoveAll(x => x.StartsWith(p.Name + ":", StringComparison.Ordinal));
            PropertyInfo info = n.Type.GetProperty(p.Name, BindingFlags.Public | BindingFlags.Instance);
            if (info == null || !info.CanWrite)
            {
                // a view drawn from its designer file is a UserControl: a property of its own code is set when the program runs
                n.Problems.Add(p.Name + (n.ViewFile != null ? ": a property of the code of " + n.TypeName + ", not shown in the preview" : ": no such property to set on " + n.Type.Name));
                return false;
            }
            object value;
            string error;
            if (!Evaluator.TryEvaluate(p.Code, info.PropertyType, out value, out error))
            {
                n.Problems.Add(p.Name + ": " + error);
                return false;
            }
            try
            {
                info.SetValue(n.Live, value);
                return true;
            }
            catch (Exception e)
            {
                n.Problems.Add(p.Name + ": " + Message(e));
                return false;
            }
        }

        private void Place(DesignNode n)
        {
            if (n.Children.Count == 0 || n.Type == null || !n.Type.IsInstanceOfType(n.Live)) return;
            string slot = DesignTypes.SlotOf(n.Type);
            var container = n.Live as ContainerElement;
            // one child of a GroupBox, a ScrollViewer, a page: its Content, which fills it; several, stacked
            if (slot == "Stack") slot = n.Children.Count == 1 ? "Content" : "Children";
            foreach (DesignNode c in n.Children)
            {
                object part = c.Live;
                var child = part as FigureElement;
                if (part == null) continue;
                try
                {
                    if (slot == "Children" && container != null && child != null) container.Children.Add(child);
                    else if (DesignTypes.IsCollection(slot))
                    {
                        // a list of parts: the tabs of a ribbon, the items of a group or a menu
                        PropertyInfo list = n.Type.GetProperty(slot, BindingFlags.Public | BindingFlags.Instance);
                        var items = list != null ? list.GetValue(n.Live) as System.Collections.IList : null;
                        Type element = items != null && list.PropertyType.IsGenericType ? list.PropertyType.GetGenericArguments()[0] : null;
                        if (items == null || (element != null && !element.IsInstanceOfType(part))) n.Problems.Add(c.Field + " cannot go in the " + slot + " of a " + n.TypeName);
                        else items.Add(part);
                    }
                    else if (slot != null && child != null) n.Type.GetProperty(slot).SetValue(n.Live, child);
                    else n.Problems.Add(c.Field + " is in a " + n.TypeName + ", which does not hold it");
                }
                catch (Exception e) { n.Problems.Add(c.Field + " not placed: " + Message(e)); }
            }
        }

        /// <summary>A gray frame with a text, shown for a control that could not be made.</summary>
        public static FigureElement Placeholder(string text)
        {
            return new Border
            {
                BorderBrush = new ScottPlot.Color(189, 189, 189),
                BorderThickness = 1,
                Background = new ScottPlot.Color(245, 245, 245),
                Padding = new Thickness(6),
                MinHeight = 28,
                Child = new TextBlock(text) { Foreground = new ScottPlot.Color(97, 97, 97) },
            };
        }

        /// <summary>The value of a property of a new object of <paramref name="type"/>: what the file need not set.</summary>
        public static object DefaultOf(Type type, PropertyInfo property)
        {
            object made;
            lock (Defaults)
            {
                if (!Defaults.TryGetValue(type, out made))
                {
                    try { made = CodeEvaluator.Create(type); }
                    catch (Exception) { made = null; }
                    Defaults[type] = made;
                }
            }
            if (made == null) return null;
            try { return property.GetValue(made); }
            catch (Exception) { return null; }
        }

        /// <summary>The message of an exception, that of the call inside it for a reflection call.</summary>
        public static string Message(Exception e)
        {
            while (e is TargetInvocationException && e.InnerException != null) e = e.InnerException;
            return e.Message;
        }
    }
}
