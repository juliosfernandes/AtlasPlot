using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using AtlasPlot.WinForms.Inspection;

namespace AtlasPlot.WinForms
{
    /// <summary>
    /// A property panel for a figure: a tree of its elements, their plottables and parts (axes, camera, lights,
    /// legend, grids, players...), and a <see cref="PropertyGrid"/> that edits every public property and field of the
    /// selected one, nested objects included. Colors, fonts, line patterns, marker shapes, colormaps, palettes,
    /// structs and interfaces have their own editors (<see cref="InspectedObject"/>). After a change it calls
    /// Invalidate() on the objects from the selected one up to its element and raises <see cref="Changed"/>; give it
    /// the control showing the figure (<see cref="View"/>) and it redraws it.
    /// </summary>
    public class FigureInspector : UserControl
    {
        private readonly TreeView tree = new TreeView { Dock = DockStyle.Fill, HideSelection = false, BorderStyle = BorderStyle.None };
        private readonly PropertyGrid grid = new PropertyGrid { Dock = DockStyle.Fill, ToolbarVisible = true, HelpVisible = true, PropertySort = PropertySort.Alphabetical };
        private readonly SplitContainer split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 5 };
        private readonly Label empty = new Label { Text = "No figure", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = SystemColors.GrayText };
        private Figure figure;
        private const string Placeholder = "…";

        /// <summary>An empty panel; set <see cref="Figure"/> (and <see cref="View"/> to redraw on changes).</summary>
        public FigureInspector()
        {
            split.Panel1.Controls.Add(tree);
            split.Panel2.Controls.Add(grid);
            Controls.Add(split);
            Controls.Add(empty);
            empty.BringToFront();

            tree.BeforeExpand += (s, e) => Fill(e.Node);
            tree.AfterSelect += (s, e) => Select(e.Node);
            grid.PropertyValueChanged += (s, e) => OnChanged();
            InspectorChanges.Changed += OnEditorChanged;
            Disposed += (s, e) => InspectorChanges.Changed -= OnEditorChanged;
            Load += (s, e) => { if (split.Height > 200) split.SplitterDistance = split.Height * 2 / 5; };
        }

        /// <summary>The figure inspected; setting it rebuilds the tree.</summary>
        public Figure Figure
        {
            get { return figure; }
            set
            {
                figure = value;
                Rebuild();
            }
        }

        /// <summary>The control showing the figure, redrawn after each change (optional).</summary>
        public FigureControl View { get; set; }

        /// <summary>Raised after a property changed.</summary>
        public event EventHandler Changed;

        /// <summary>The object whose properties are shown.</summary>
        public object SelectedObject
        {
            get
            {
                var shown = grid.SelectedObject as InspectedObject;
                return shown == null ? null : shown.Target;
            }
        }

        /// <summary>The grid, to change its look (sorting, help, toolbar).</summary>
        public PropertyGrid Grid { get { return grid; } }

        /// <summary>Reads the values again (they change as the user turns the view or an animation plays).</summary>
        public void RefreshValues()
        {
            if (grid.SelectedObject != null && !grid.ContainsFocus) grid.Refresh();
        }

        /// <summary>Builds the tree again from the figure (after elements or plottables were added or removed).</summary>
        public void Rebuild()
        {
            tree.BeginUpdate();
            tree.Nodes.Clear();
            grid.SelectedObject = null;
            empty.Visible = figure == null;
            if (figure != null)
            {
                TreeNode root = Node("Figure", figure);
                tree.Nodes.Add(root);
                root.Expand();
                // the elements open too when there are few of them
                if (figure.Elements.Count <= 3)
                    foreach (TreeNode n in root.Nodes) n.Expand();
                tree.SelectedNode = root;
            }
            tree.EndUpdate();
        }

        #region tree

        private static TreeNode Node(string text, object value)
        {
            var node = new TreeNode(text) { Tag = value };
            if (HasChildren(value)) node.Nodes.Add(Placeholder);   // filled when opened
            return node;
        }

        private static bool HasChildren(object value)
        {
            if (value == null || value is string) return false;
            if (value is IEnumerable) return true;
            return Children(value).Any();
        }

        // fills a node the first time it opens
        private void Fill(TreeNode node)
        {
            if (node.Nodes.Count != 1 || node.Nodes[0].Text != Placeholder || node.Nodes[0].Tag != null) return;
            node.Nodes.Clear();
            var ancestors = new HashSet<object>(ReferenceEqualityComparer.Instance);
            for (TreeNode n = node; n != null; n = n.Parent) if (n.Tag != null) ancestors.Add(n.Tag);

            var list = node.Tag as IEnumerable;
            if (list != null && !(node.Tag is string) && !(node.Tag is Figure))
            {
                int i = 0;
                foreach (object item in list)
                {
                    if (i++ >= 200) { node.Nodes.Add(new TreeNode("…")); break; }
                    if (item != null) node.Nodes.Add(Node(Members.Describe(item, "null"), item));
                }
                return;
            }
            foreach (KeyValuePair<string, object> child in Children(node.Tag))
            {
                if (ancestors.Contains(child.Value)) continue;
                var items = child.Value as ICollection;
                string text = items != null ? child.Key + " (" + items.Count + ")" : child.Key + ": " + Members.Describe(child.Value, "");
                node.Nodes.Add(Node(text, child.Value));
            }
        }

        // the children of an object in the tree: the figure's elements, a 2D plot's plottables, and every member
        // holding an object of the plotting libraries (or a collection of them)
        private static IEnumerable<KeyValuePair<string, object>> Children(object value)
        {
            var figure = value as Figure;
            if (figure != null)
            {
                foreach (FigureElement e in figure.Elements)
                    yield return new KeyValuePair<string, object>(e.GetType().Name, e);
            }

            var plot = value as ScottPlot.Plot;
            if (plot != null)
            {
                ScottPlot.IPlottable[] plottables = null;
                try { plottables = plot.GetPlottables().ToArray(); }
                catch (Exception) { }
                if (plottables != null) yield return new KeyValuePair<string, object>("Plottables", plottables);
            }

            foreach (MemberInfo m in Members.Of(value.GetType()))
            {
                Type type = Members.TypeOf(m);
                if (type.IsValueType || type == typeof(string) || value is Figure && m.Name == "Elements") continue;
                bool collection = Members.IsCollection(type);
                if (!collection && !Adapters.Browsable(type)) continue;
                object child;
                try { child = Members.Get(m, value); }
                catch (Exception) { continue; }
                if (child == null) continue;
                if (collection && !ObjectsIn(child)) continue;
                yield return new KeyValuePair<string, object>(m.Name, child);
            }
        }

        // a collection worth a node: of objects of the plotting libraries, not numbers
        private static bool ObjectsIn(object collection)
        {
            Type t = collection.GetType();
            Type element = t.IsArray ? t.GetElementType() : t.IsGenericType ? t.GetGenericArguments().LastOrDefault() : null;
            if (element == null || element.IsPrimitive || element.IsValueType || element == typeof(string)) return false;
            return element.IsInterface || Adapters.Browsable(element) || element == typeof(object);
        }

        private void Select(TreeNode node)
        {
            object value = node == null ? null : node.Tag;
            grid.SelectedObject = value == null ? null : new InspectedObject(value);
        }

        #endregion

        #region changes

        private void OnEditorChanged(object sender, EventArgs e)
        {
            if (IsDisposed || grid.SelectedObject == null) return;
            if (InvokeRequired) { BeginInvoke(new Action(OnChanged)); return; }
            grid.Refresh();
            OnChanged();
        }

        // what was cached from the changed values (meshes, colors) is dropped, up to the element; then a redraw
        private void OnChanged()
        {
            for (TreeNode n = tree.SelectedNode; n != null; n = n.Parent)
            {
                if (n.Tag == null || n.Tag is IEnumerable || n.Tag is Figure) continue;
                MethodInfo invalidate = n.Tag.GetType().GetMethod("Invalidate", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
                if (invalidate == null) continue;
                try { invalidate.Invoke(n.Tag, null); }
                catch (Exception) { }
            }
            if (View != null) View.Redraw();
            EventHandler handler = Changed;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        #endregion

        private sealed class ReferenceEqualityComparer : IEqualityComparer<object>
        {
            public static readonly ReferenceEqualityComparer Instance = new ReferenceEqualityComparer();
            public new bool Equals(object a, object b) { return ReferenceEquals(a, b); }
            public int GetHashCode(object o) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o); }
        }
    }
}
