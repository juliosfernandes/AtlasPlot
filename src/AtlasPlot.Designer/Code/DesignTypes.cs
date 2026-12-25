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
            "Focusable", "TabIndex", "IsTabStop", "LastRect", "DesiredSize", "IsFocused", "HasOwnDataContext",
        };

        /// <summary>How a node of <paramref name="type"/> holds its children: "Children", "Child", "Content", or null for none.</summary>
        public static string SlotOf(Type type)
        {
            if (type == null) return null;
            if (typeof(StackPanel).IsAssignableFrom(type) || typeof(DockPanel).IsAssignableFrom(type) || typeof(Grid).IsAssignableFrom(type)) return "Children";
            if (typeof(UserControl).IsAssignableFrom(type)) return null;   // a control of the project builds what it holds
            if (typeof(Border).IsAssignableFrom(type)) return "Child";
            if (typeof(StackContainer).IsAssignableFrom(type)) return "Content";
            return null;
        }

        /// <summary>True if a node holding children in <paramref name="slot"/> can take one more, having <paramref name="count"/>.</summary>
        public static bool CanTake(string slot, int count)
        {
            return slot == "Children" || (slot != null && count == 0);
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
                    if (!CodeEvaluator.CanCreate(t) || (exclude != null && exclude(t))) continue;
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
            "ViewCube", "LegendView", "OverviewNavigator", "NavigationPad", "Thumb",
        };

        // of AtlasPlot: the controls and panels, and the axes
        private static bool IsOffered(Type t)
        {
            string ns = t.Namespace ?? "";
            if (ns == "AtlasPlot") return t.Name == "Axes2D" || t.Name == "Axes3D";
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

        /// <summary>The [Description] of a member or a type, or null.</summary>
        public static string DescriptionOf(MemberInfo m)
        {
            var d = (System.ComponentModel.DescriptionAttribute)Attribute.GetCustomAttribute(m, typeof(System.ComponentModel.DescriptionAttribute), true);
            return d != null && !string.IsNullOrEmpty(d.Description) ? d.Description : null;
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
