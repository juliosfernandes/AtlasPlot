using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AtlasPlot.Controls;

namespace AtlasPlot.Designer.Code
{
    /// <summary>A value a panel keeps for each of its children, set with a static method: Grid.SetRow, DockPanel.SetDock.</summary>
    public sealed class AttachedInfo
    {
        /// <summary>The panel type.</summary>
        public Type Owner { get; set; }

        /// <summary>The name ("Row" for SetRow and GetRow).</summary>
        public string Name { get; set; }

        /// <summary>The type of the value.</summary>
        public Type ValueType { get; set; }

        /// <summary>Its value for an element.</summary>
        public object Get(FigureElement element)
        {
            MethodInfo get = Owner.GetMethod("Get" + Name, BindingFlags.Public | BindingFlags.Static);
            return get != null ? get.Invoke(null, new object[] { element }) : null;
        }

        /// <summary>Sets it for an element.</summary>
        public void Set(FigureElement element, object value)
        {
            MethodInfo set = Owner.GetMethod("Set" + Name, BindingFlags.Public | BindingFlags.Static);
            if (set != null) set.Invoke(null, new[] { element, CodeEvaluator.Convert(value, ValueType) });
        }
    }

    /// <summary>What the designer knows of the types of controls: which can be made, which hold others and how, what can be set.</summary>
    public static class DesignTypes
    {
        // what the inspector of the designer leaves out: what is not written to the file
        private static readonly HashSet<string> HiddenProperties = new HashSet<string>
        {
            "Name", "DataContext", "Placement", "ZIndex", "IsExported", "Children", "Figure", "Parent",
            "Focusable", "LastRect", "DesiredSize", "IsFocused", "HasOwnDataContext",
        };

        /// <summary>
        /// How a node of <paramref name="type"/> holds its children: "Children", "Child", "Stack" (a GroupBox, an Expander, a
        /// ScrollViewer, a page of a TabControl: one child is its Content, which fills it; several are its Children, stacked),
        /// a list of parts ("Tabs", "Groups", "Items"), or null for none.
        /// </summary>
        public static string SlotOf(Type type)
        {
            if (type == null) return null;
            // the parts of ribbons and menus: lists of parts
            if (typeof(Ribbon).IsAssignableFrom(type)) return "Tabs";
            if (typeof(RibbonTab).IsAssignableFrom(type)) return "Groups";
            if (typeof(RibbonGroup).IsAssignableFrom(type)) return "Items";
            if (typeof(RibbonButton).IsAssignableFrom(type) || typeof(Menu).IsAssignableFrom(type) || typeof(ContextMenu).IsAssignableFrom(type) || typeof(MenuItem).IsAssignableFrom(type)) return "Items";
            if (typeof(StackPanel).IsAssignableFrom(type) || typeof(DockPanel).IsAssignableFrom(type) || typeof(Grid).IsAssignableFrom(type) || typeof(Canvas).IsAssignableFrom(type)
                || typeof(WrapPanel).IsAssignableFrom(type)
                || typeof(TabControl).IsAssignableFrom(type)) return "Children";
            if (typeof(UserControl).IsAssignableFrom(type)) return null;   // a control of the project builds what it holds
            if (typeof(Border).IsAssignableFrom(type)) return "Child";
            if (typeof(StackContainer).IsAssignableFrom(type)) return "Stack";
            return null;
        }

        /// <summary>True for a slot that holds a list (Children, Stack, Tabs, Groups, Items), written <c>this.a.Items.Add(this.b)</c>.</summary>
        public static bool IsCollection(string slot)
        {
            return slot == "Children" || slot == "Stack" || slot == "Tabs" || slot == "Groups" || slot == "Items";
        }

        /// <summary>
        /// The statements that put the children in a node holding them in <paramref name="slot"/>: <c>this.a.Children.Add(this.b)</c>,
        /// <c>this.a.Child = this.b</c>; in a Stack, <c>this.a.Content = this.b</c> for one child, else <c>this.a.Children.Add</c> for each.
        /// </summary>
        public static IEnumerable<string> ChildStatements(string field, string slot, IList<string> children)
        {
            if (slot == "Stack") slot = children.Count == 1 ? "Content" : "Children";
            foreach (string c in children)
                yield return IsCollection(slot) || slot == null ? "this." + field + "." + (slot ?? "Children") + ".Add(this." + c + ");" : "this." + field + "." + slot + " = this." + c + ";";
        }

        /// <summary>True if a node holding children in <paramref name="slot"/> can take one more, having <paramref name="count"/>.</summary>
        public static bool CanTake(string slot, int count)
        {
            return IsCollection(slot) || (slot != null && count == 0);
        }

        /// <summary>
        /// What a node of <paramref name="type"/> is, for what may hold it: "Element" (a control or panel), "RibbonTab",
        /// "RibbonGroup", "RibbonItem", "MenuItem", "TabItem" (a page of a TabControl) or "ContextMenu" (a component of the
        /// file, set as a control's ContextMenu); null for anything else.
        /// </summary>
        public static string KindOf(Type type)
        {
            if (type == null) return null;
            if (typeof(RibbonTab).IsAssignableFrom(type)) return "RibbonTab";
            if (typeof(RibbonGroup).IsAssignableFrom(type)) return "RibbonGroup";
            if (typeof(RibbonItem).IsAssignableFrom(type)) return "RibbonItem";
            if (typeof(TabItem).IsAssignableFrom(type)) return "TabItem";
            if (typeof(MenuItem).IsAssignableFrom(type)) return "MenuItem";
            if (typeof(ContextMenu).IsAssignableFrom(type)) return "ContextMenu";   // a component, held by no panel
            return typeof(FigureElement).IsAssignableFrom(type) ? "Element" : null;
        }

        /// <summary>The kind of node (see <see cref="KindOf"/>) a node of <paramref name="type"/> holds, or null when it holds none.</summary>
        public static string AcceptsOf(Type type)
        {
            if (type == null) return null;
            if (typeof(Ribbon).IsAssignableFrom(type)) return "RibbonTab";
            if (typeof(TabControl).IsAssignableFrom(type)) return "TabItem";   // its pages; what a page shows goes in the page
            if (typeof(RibbonTab).IsAssignableFrom(type)) return "RibbonGroup";
            if (typeof(RibbonGroup).IsAssignableFrom(type)) return "RibbonItem";
            if (SlotOf(type) == "Items") return "MenuItem";
            return SlotOf(type) != null ? "Element" : null;
        }

        /// <summary>
        /// True when <paramref name="parent"/> can hold one more node of <paramref name="kind"/> (null: a control), as the
        /// preview described it: a panel takes controls, a ribbon tabs, a tab groups, a group items, a menu menu items.
        /// </summary>
        public static bool Accepts(DesignNode parent, string kind, int count)
        {
            if (parent == null) return false;
            string slot = parent.Slot ?? (parent.Info != null ? parent.Info.Slot : null);
            if (slot == null) return false;
            string accepts = parent.Info != null && parent.Info.Accepts != null ? parent.Info.Accepts : (parent.Type != null ? AcceptsOf(parent.Type) : null) ?? "Element";
            return accepts == (kind ?? "Element") && CanTake(slot, count);
        }

        /// <summary>The kind of a node of the document, as the preview described it (a control when it has not).</summary>
        public static string KindOf(DesignNode node)
        {
            if (node == null) return "Element";
            if (node.Info != null && node.Info.Kind != null) return node.Info.Kind;
            if (node.Type != null) return KindOf(node.Type) ?? "Element";
            return node.TypeName == "ContextMenu" || node.TypeName.EndsWith(".ContextMenu", StringComparison.Ordinal) ? "ContextMenu" : "Element";   // not described yet
        }

        /// <summary>True if a node of <paramref name="type"/> can take one more child, having <paramref name="count"/>.</summary>
        public static bool CanTake(Type type, int count)
        {
            string slot = SlotOf(type);
            return slot == "Children" || (slot != null && count == 0);
        }

        /// <summary>The types of controls the toolbox offers: elements of the loaded assemblies that can be made with no arguments.</summary>
        public static List<Type> Toolbox(IEnumerable<Assembly> assemblies, Func<Type, bool> exclude = null)
        {
            var list = new List<Type>();
            foreach (Assembly a in assemblies)
                foreach (Type t in TypeResolver.TypesOf(a))
                {
                    if (!t.IsPublic || t.IsAbstract || t.IsGenericTypeDefinition || !typeof(FigureElement).IsAssignableFrom(t)) continue;
                    if ((!CodeEvaluator.CanCreate(t) && AxesOf(t) == null) || (exclude != null && exclude(t))) continue;
                    var item = (System.ComponentModel.ToolboxItemAttribute)Attribute.GetCustomAttribute(t, typeof(System.ComponentModel.ToolboxItemAttribute), true);
                    if (item != null && string.IsNullOrEmpty(item.ToolboxItemTypeName)) continue;   // [ToolboxItem(false)]
                    if (t.Assembly == typeof(FigureElement).Assembly && !IsOffered(t)) continue;
                    list.Add(t);
                }
            return list;
        }

        // figure-level and inner parts of other controls: not dropped in a view
        private static readonly HashSet<string> NotOffered = new HashSet<string>
        {
            "UserControl", "FigureInspector", "ContextMenu", "Dialog", "FloatingWindow", "Toasts", "Tooltips", "HoverPanel",
            "OverviewNavigator", "Thumb",
        };

        // of AtlasPlot: the controls and panels, and the axes
        private static bool IsOffered(Type t)
        {
            string ns = t.Namespace ?? "";
            if (ns == "AtlasPlot") return t.Name == "Axes2D" || t.Name == "Axes3D" || t.Name == "AxesPolar";
            if (ns != "AtlasPlot.Controls" || NotOffered.Contains(t.Name) || typeof(ContextMenu).IsAssignableFrom(t)) return false;
            if (t.Name.EndsWith("Item", StringComparison.Ordinal)) return false;
            return !t.Name.StartsWith("Ribbon", StringComparison.Ordinal) || t.Name == "Ribbon";
        }

        /// <summary>The group of a type in the toolbox: "Layout", "Controls", "Plots" or the name of its assembly.</summary>
        public static string GroupOf(Type t)
        {
            if (t.Assembly != typeof(FigureElement).Assembly) return t.Assembly.GetName().Name;
            if (SlotOf(t) != null || t == typeof(GridSplitter)) return "Layout";
            if ((t.Namespace ?? "") == "AtlasPlot") return "Plots";
            return "Controls";
        }

        /// <summary>
        /// The type of axes a control is made for, when its constructor takes one first and nothing else it needs (a ViewCube
        /// takes an Axes3D, a LegendView any Axes): it is made as <c>new ViewCube(this.axes3D1)</c>. Null for any other.
        /// </summary>
        public static Type AxesOf(Type t)
        {
            if (t == null || t.IsAbstract) return null;
            foreach (ConstructorInfo c in t.GetConstructors())
            {
                ParameterInfo[] ps = c.GetParameters();
                if (ps.Length >= 1 && typeof(Axes).IsAssignableFrom(ps[0].ParameterType)
                    && ps.Skip(1).All(p => p.IsOptional || p.IsDefined(typeof(ParamArrayAttribute), false))) return ps[0].ParameterType;
            }
            return null;
        }

        /// <summary>The group of a type in the toolbox: its [ToolboxGroup], else as <see cref="GroupOf"/>.</summary>
        public static string ToolboxGroupOf(Type t)
        {
            var g = (AtlasPlot.Design.ToolboxGroupAttribute)Attribute.GetCustomAttribute(t, typeof(AtlasPlot.Design.ToolboxGroupAttribute), false);
            return g != null && !string.IsNullOrEmpty(g.Group) ? g.Group : GroupOf(t);
        }

        /// <summary>False for a member marked [Browsable(false)] or, a property, [DesignerSerializationVisibility(Hidden)].</summary>
        public static bool IsBrowsable(MemberInfo m)
        {
            var b = (System.ComponentModel.BrowsableAttribute)Attribute.GetCustomAttribute(m, typeof(System.ComponentModel.BrowsableAttribute), true);
            if (b != null && !b.Browsable) return false;
            var v = (System.ComponentModel.DesignerSerializationVisibilityAttribute)Attribute.GetCustomAttribute(m, typeof(System.ComponentModel.DesignerSerializationVisibilityAttribute), true);
            return v == null || v.Visibility != System.ComponentModel.DesignerSerializationVisibility.Hidden;
        }

        /// <summary>
        /// What a member or a type is: its [Description], else the summary of its comment (///) in the XML file of
        /// documentation beside its assembly (AtlasPlot.xml, or a project's own when it writes one), on the type that
        /// declares it or one below; null when neither says.
        /// </summary>
        public static string DescriptionOf(MemberInfo m)
        {
            var d = (System.ComponentModel.DescriptionAttribute)Attribute.GetCustomAttribute(m, typeof(System.ComponentModel.DescriptionAttribute), true);
            if (d != null && !string.IsNullOrEmpty(d.Description)) return d.Description;
            try { return XmlSummary(m); }
            catch (Exception) { return null; }   // no file, or one that does not read: no description
        }

        // the summaries of the XML files of documentation read, by assembly (null: none beside it)
        private static readonly Dictionary<string, Dictionary<string, string>> summaries = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        // the summary of a member in the XML file beside its assembly; a property or an event inherited is looked for on
        // the types it comes down from
        private static string XmlSummary(MemberInfo m)
        {
            Type t = m as Type;
            for (Type owner = t ?? m.DeclaringType; owner != null; owner = t != null ? null : owner.BaseType)
            {
                Dictionary<string, string> docs = SummariesOf(owner.Assembly);
                if (docs == null) continue;
                string id = t != null ? "T:" + Id(t) : (m.MemberType == MemberTypes.Event ? "E:" : m.MemberType == MemberTypes.Method ? "M:" : m.MemberType == MemberTypes.Field ? "F:" : "P:") + Id(owner) + "." + m.Name;
                string found;
                if (docs.TryGetValue(id, out found)) return found;
            }
            return null;
        }

        private static string Id(Type t) { return (t.IsGenericType ? t.GetGenericTypeDefinition() : t).FullName.Replace('+', '.'); }

        private static Dictionary<string, string> SummariesOf(Assembly a)
        {
            string path;
            try { path = a.IsDynamic ? null : a.Location; }
            catch (Exception) { path = null; }
            string key = string.IsNullOrEmpty(path) ? a.FullName : path;
            Dictionary<string, string> docs;
            if (summaries.TryGetValue(key, out docs)) return docs;
            docs = null;
            string xml = string.IsNullOrEmpty(path) ? null : System.IO.Path.ChangeExtension(path, ".xml");
            if (xml != null && System.IO.File.Exists(xml))
            {
                docs = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (System.Xml.Linq.XElement member in System.Xml.Linq.XDocument.Load(xml).Descendants("member"))
                {
                    var name = (string)member.Attribute("name");
                    System.Xml.Linq.XElement summary = member.Element("summary");
                    if (name != null && summary != null) docs[name] = PlainText(summary);
                }
            }
            summaries[key] = docs;
            return docs;
        }

        // the text of a summary: <see cref="X"/> as the short name of X, <c>code</c> as its text, the spaces of the lines as one
        internal static string PlainText(System.Xml.Linq.XElement e)
        {
            var b = new System.Text.StringBuilder();
            foreach (System.Xml.Linq.XNode n in e.Nodes())
            {
                var text = n as System.Xml.Linq.XText;
                if (text != null) { b.Append(text.Value); continue; }
                var el = n as System.Xml.Linq.XElement;
                if (el == null) continue;
                string cref = (string)el.Attribute("cref") ?? (string)el.Attribute("langword") ?? (string)el.Attribute("name");
                if (el.Name.LocalName == "see" || el.Name.LocalName == "seealso" || el.Name.LocalName == "paramref" || el.Name.LocalName == "typeparamref")
                {
                    if (!string.IsNullOrEmpty(el.Value)) b.Append(el.Value);
                    else if (cref != null)
                    {
                        string shortName = cref.Contains(":") ? cref.Substring(cref.IndexOf(':') + 1) : cref;
                        int paren = shortName.IndexOf('(');
                        if (paren >= 0) shortName = shortName.Substring(0, paren);
                        string[] parts = shortName.Split('.');
                        b.Append(parts.Length >= 2 && char.IsUpper(parts[parts.Length - 1][0]) && (cref.StartsWith("P:") || cref.StartsWith("M:") || cref.StartsWith("E:") || cref.StartsWith("F:")) ? parts[parts.Length - 2] + "." + parts[parts.Length - 1] : parts[parts.Length - 1]);
                    }
                }
                else b.Append(PlainText(el));
            }
            return System.Text.RegularExpressions.Regex.Replace(b.ToString(), @"\s+", " ").Trim();
        }

        // the groups of the inspector for the properties of AtlasPlot's controls, which carry no [Category]
        private static readonly Dictionary<string, string> Categories = Group(
            "Common", "Content Text Header Label Value Minimum Maximum Increment SelectedIndex PlaceholderText Items IsChecked Color Title Source Icon",
            "Layout", "Width Height MinWidth MinHeight MaxWidth MaxHeight Margin Padding HorizontalAlignment VerticalAlignment HorizontalContentAlignment VerticalContentAlignment Orientation Spacing RowDefinitions ColumnDefinitions RowSpacing ColumnSpacing LastChildFill",
            "Appearance", "Background Foreground BorderBrush BorderThickness CornerRadius Opacity Style IconSize IconPlacement FontSize FontWeight FontName FontFamily FontStyle TextAlignment TextWrapping Theme",
            "Behavior", "IsEnabled IsVisible IsReadOnly ToolTip Cursor Command CommandParameter AcceptsReturn MaxLength SelectionMode IsExpanded");

        private static Dictionary<string, string> Group(params string[] pairs)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < pairs.Length; i += 2)
                foreach (string name in pairs[i + 1].Split(' ')) map[name] = pairs[i];
            return map;
        }

        /// <summary>The group of a property in the inspector: its [Category], else the designer's group for its name, else "Misc".</summary>
        public static string CategoryOf(PropertyInfo p)
        {
            var c = (System.ComponentModel.CategoryAttribute)Attribute.GetCustomAttribute(p, typeof(System.ComponentModel.CategoryAttribute), true);
            if (c != null && !string.IsNullOrEmpty(c.Category) && c.Category != "Misc" && c.Category != "Default") return c.Category;
            string group;
            return Categories.TryGetValue(p.Name, out group) ? group : "Misc";
        }

        /// <summary>True when the designer's inspector shows this property (the element a panel holds is in the outline, not here).</summary>
        public static bool IsShown(string name, Type type)
        {
            if (HiddenProperties.Contains(name)) return false;
            if (type != null && typeof(Delegate).IsAssignableFrom(type)) return false;   // a command's Execute: written as a handler
            return !((name == "Content" || name == "Child") && type != null && typeof(FigureElement).IsAssignableFrom(type));
        }

        /// <summary>The properties the designer can set on a <paramref name="type"/>: public, with a getter and a setter.</summary>
        public static IEnumerable<PropertyInfo> Settable(Type type)
        {
            return type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead && p.CanWrite && p.GetSetMethod() != null && p.GetIndexParameters().Length == 0 && IsShown(p.Name, p.PropertyType));
        }

        /// <summary>The events of a <paramref name="type"/>, by name.</summary>
        public static IEnumerable<EventInfo> Events(Type type)
        {
            return type.GetEvents(BindingFlags.Public | BindingFlags.Instance).OrderBy(e => e.Name, StringComparer.Ordinal);
        }

        /// <summary>The values a panel of <paramref name="panel"/> keeps for each child.</summary>
        public static List<AttachedInfo> AttachedOf(Type panel)
        {
            var list = new List<AttachedInfo>();
            if (panel == null) return list;
            for (Type t = panel; t != null && t != typeof(object); t = t.BaseType)
                foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                {
                    if (!m.Name.StartsWith("Set", StringComparison.Ordinal) || m.GetParameters().Length != 2 || !typeof(FigureElement).IsAssignableFrom(m.GetParameters()[0].ParameterType)) continue;
                    string name = m.Name.Substring(3);
                    if (t.GetMethod("Get" + name, BindingFlags.Public | BindingFlags.Static) == null || list.Any(a => a.Name == name)) continue;
                    list.Add(new AttachedInfo { Owner = t, Name = name, ValueType = m.GetParameters()[1].ParameterType });
                }
            return list;
        }

        /// <summary>The signature of a handler of <paramref name="e"/>: "object sender, EventArgs e".</summary>
        public static string HandlerParameters(EventInfo e, TypeResolver names)
        {
            MethodInfo invoke = e.EventHandlerType.GetMethod("Invoke");
            return string.Join(", ", invoke.GetParameters().Select(p => names.NameOf(p.ParameterType) + " " + p.Name));
        }
    }
}
