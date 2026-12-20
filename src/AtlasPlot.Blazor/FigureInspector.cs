using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Color = ScottPlot.Color;

namespace AtlasPlot.Blazor
{
    /// <summary>
    /// A property inspector for a <see cref="AtlasPlot.Figure"/>: a tree of everything in it (axes, their plottables,
    /// cameras, legends, overlays; ScottPlot's 2D plottables too) and editors for the selected item's properties, all
    /// found by reflection, so your own plottables show up without extra code. Editors: checkbox (bool), list (enum,
    /// and interfaces such as colormaps), number, text, color picker with opacity (AtlasPlot and ScottPlot colors), one
    /// number per field (vectors, coordinates). Changing a value calls <c>Invalidate()</c> on the item and the items
    /// above it, then <see cref="OnChanged"/>: redraw the <see cref="FigureView"/> there.
    /// </summary>
    public class FigureInspector : ComponentBase
    {
        /// <summary>The figure to inspect.</summary>
        [Parameter]
        public Figure Figure { get; set; }

        /// <summary>Raised after a property changed, with the edited object (call FigureView.Redraw here).</summary>
        [Parameter]
        public EventCallback<object> OnChanged { get; set; }

        /// <summary>CSS added to the panel's style; it fills its parent by default.</summary>
        [Parameter]
        public string Style { get; set; } = "";

        private sealed class Node
        {
            public string Label;
            public object Target;
            public Node Parent;
            public readonly List<Node> Children = new List<Node>();
            public bool Expanded;
        }

        private Node root, selected;
        private Figure built;

        /// <inheritdoc/>
        protected override void OnParametersSet()
        {
            if (ReferenceEquals(Figure, built)) return;
            built = Figure;
            root = Figure == null ? null : Build(Figure);
            selected = root;
        }

        /// <summary>Rebuilds the tree (after elements or plottables were added or removed).</summary>
        public void Rebuild()
        {
            built = null;
            OnParametersSet();
            StateHasChanged();
        }

        #region Tree

        private static readonly HashSet<string> SkippedTypes = new HashSet<string>
        {
            "AtlasPlot.Figure", "AtlasPlot.Interactivity.UserInputProcessor", "AtlasPlot.Interactivity.FigureHost",
            "ScottPlot.RenderManager", "ScottPlot.PlottableAdder", "ScottPlot.RenderDetails", "ScottPlot.LayoutManager",
        };

        private static readonly HashSet<string> SkippedNames = new HashSet<string>
        {
            "Add", "RenderManager", "Layout", "LastRender", "Benchmark", "Parent", "Figure", "Sync", "SharedX", "SharedY",
            "SharedView", "LastRect", "Plot", "PlottableList",
        };

        private Node Build(Figure figure)
        {
            var visited = new HashSet<object>(ReferenceEqualityComparer.Instance) { figure };
            var r = new Node { Label = "Figure", Target = figure, Expanded = true };
            // a copy: reading a property may add an element (a lazily made part)
            foreach (FigureElement element in new List<FigureElement>(figure.Elements))
            {
                if (!visited.Add(element)) continue;
                var n = new Node { Label = Label(element), Target = element, Parent = r, Expanded = figure.Elements.Count <= 2 };
                r.Children.Add(n);

                // the engine inside an axes: its plottables first, then its parts
                PropertyInfo plotProperty = element.GetType().GetProperty("Plot", BindingFlags.Public | BindingFlags.Instance);
                object plot = plotProperty == null ? null : SafeGet(plotProperty, element);
                if (plot != null && visited.Add(plot))
                {
                    IList plottables = Plottables(plot);
                    if (plottables != null)
                    {
                        var group = new Node { Label = "Plottables (" + plottables.Count + ")", Parent = n, Expanded = true };
                        foreach (object p in plottables)
                        {
                            if (p == null || !visited.Add(p)) continue;
                            var child = new Node { Label = Label(p), Target = p, Parent = group };
                            group.Children.Add(child);
                            AddChildren(child, visited, 1);
                        }
                        n.Children.Add(group);
                    }
                    var engine = new Node { Target = plot, Parent = n };
                    AddChildren(engine, visited, 1);   // camera, lighting, axes, legend, backgrounds...
                    foreach (Node part in engine.Children) { part.Parent = n; n.Children.Add(part); }
                }
                AddChildren(n, visited, 1);
            }
            return r;
        }

        /// <summary>The plottables of a 3D engine (PlottableList) or of a ScottPlot plot (GetPlottables()).</summary>
        private static IList Plottables(object plot)
        {
            PropertyInfo list = plot.GetType().GetProperty("PlottableList", BindingFlags.Public | BindingFlags.Instance);
            object value = list == null ? null : SafeGet(list, plot);
            if (value == null)
            {
                MethodInfo get = plot.GetType().GetMethod("GetPlottables", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
                try { value = get == null ? null : get.Invoke(plot, null); } catch { value = null; }
            }
            var items = value as IEnumerable;
            return items == null ? null : items.Cast<object>().ToList();
        }

        private static string Label(object o)
        {
            string text = null;
            foreach (string name in new[] { "LegendText", "Title", "Label", "Text" })
            {
                PropertyInfo p = o.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
                if (p != null && p.PropertyType == typeof(string)) text = SafeGet(p, o) as string;
                if (!string.IsNullOrWhiteSpace(text)) break;
            }
            string type = o.GetType().Name;
            return string.IsNullOrWhiteSpace(text) ? type : text + " (" + type + ")";
        }

        private static bool IsModelType(Type t)
        {
            return t != null && t.Namespace != null && (t.Namespace.StartsWith("AtlasPlot") || t.Namespace.StartsWith("ScottPlot"))
                && !SkippedTypes.Contains(t.FullName);
        }

        private static bool IsBrowsable(PropertyInfo p)
        {
            var browsable = (System.ComponentModel.BrowsableAttribute)Attribute.GetCustomAttribute(p, typeof(System.ComponentModel.BrowsableAttribute));
            return browsable == null || browsable.Browsable;
        }

        private static object SafeGet(PropertyInfo p, object target)
        {
            try { return p.GetValue(target); }
            catch { return null; }
        }

        private static void AddChildren(Node node, HashSet<object> visited, int depth)
        {
            if (depth > 3 || node.Target == null) return;
            foreach (PropertyInfo prop in node.Target.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (prop.GetIndexParameters().Length > 0 || !prop.CanRead || SkippedNames.Contains(prop.Name)) continue;
                if (!IsBrowsable(prop)) continue;   // reading it would make something (an axes' shape layer)
                Type t = prop.PropertyType;
                if (t.IsValueType || t == typeof(string) || typeof(Delegate).IsAssignableFrom(t)) continue;
                object value = SafeGet(prop, node.Target);
                if (value == null) continue;
                var list = value as IEnumerable;
                if (list != null)
                {
                    List<object> items;
                    try { items = list.Cast<object>().Where(o => o != null && !o.GetType().IsValueType && IsModelType(o.GetType())).Take(50).ToList(); }
                    catch { continue; }
                    if (items.Count == 0) continue;
                    var group = new Node { Label = prop.Name + " (" + items.Count + ")", Parent = node };
                    foreach (object item in items)
                    {
                        if (!visited.Add(item)) continue;
                        var child = new Node { Label = Label(item), Target = item, Parent = group };
                        group.Children.Add(child);
                        AddChildren(child, visited, depth + 1);
                    }
                    if (group.Children.Count > 0) node.Children.Add(group);
                    continue;
                }
                if (!IsModelType(value.GetType()) || !visited.Add(value)) continue;
                // settable interface values (colormaps...) are chosen in a list, not expanded
                if (prop.CanWrite && prop.GetSetMethod() != null && (t.IsInterface || t.IsAbstract)) continue;
                var n = new Node { Label = prop.Name, Target = value, Parent = node };
                node.Children.Add(n);
                AddChildren(n, visited, depth + 1);
            }
        }

        #endregion

        #region Rendering

        /// <inheritdoc/>
        protected override void BuildRenderTree(RenderTreeBuilder b)
        {
            b.OpenElement(0, "style");
            b.AddContent(1, Css);
            b.CloseElement();

            b.OpenElement(2, "div");
            b.AddAttribute(3, "class", "ai");
            if (!string.IsNullOrEmpty(Style)) b.AddAttribute(300, "style", Style);

            b.OpenElement(4, "div");
            b.AddAttribute(5, "class", "ai-tree");
            if (root != null) RenderNode(b, root, 0);
            b.CloseElement();

            b.OpenElement(6, "div");
            b.AddAttribute(7, "class", "ai-props");
            if (selected != null && selected.Target != null)
            {
                b.OpenElement(8, "div");
                b.AddAttribute(9, "class", "ai-title");
                b.AddContent(10, selected.Label);
                b.CloseElement();
                List<PropertyInfo> props = EditableProperties(selected.Target).ToList();
                if (props.Count == 0)
                {
                    b.OpenElement(11, "p");
                    b.AddAttribute(12, "class", "ai-empty");
                    b.AddContent(13, "No editable properties: open the items under it in the tree.");
                    b.CloseElement();
                }
                foreach (PropertyInfo p in props)
                {
                    b.OpenElement(20, "div");
                    b.SetKey(p);
                    b.AddAttribute(21, "class", "ai-row");
                    b.OpenElement(22, "label");
                    b.AddAttribute(23, "title", p.PropertyType.Name);
                    b.AddContent(24, p.Name);
                    b.CloseElement();
                    b.OpenElement(25, "div");
                    b.AddAttribute(26, "class", "ai-editor");
                    RenderEditor(b, selected, p);
                    b.CloseElement();
                    b.CloseElement();
                }
            }
            else
            {
                b.OpenElement(30, "p");
                b.AddAttribute(31, "class", "ai-empty");
                b.AddContent(32, "Select an item in the tree.");
                b.CloseElement();
            }
            b.CloseElement();

            b.CloseElement();
        }

        private void RenderNode(RenderTreeBuilder b, Node node, int level)
        {
            bool hasChildren = node.Children.Count > 0;
            b.OpenElement(40, "div");
            b.SetKey(node);
            b.AddAttribute(41, "class", "ai-node" + (node == selected ? " selected" : ""));
            b.AddAttribute(42, "style", "padding-left:" + (level * 14 + 4) + "px");
            b.AddAttribute(43, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, e => Select(node)));
            b.OpenElement(44, "span");
            b.AddAttribute(45, "class", "ai-toggle");
            b.AddAttribute(46, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, e => node.Expanded = !node.Expanded));
            b.AddEventStopPropagationAttribute(47, "onclick", true);
            b.AddContent(48, hasChildren ? (node.Expanded ? "▾" : "▸") : "");
            b.CloseElement();
            b.OpenElement(49, "span");
            b.AddContent(50, node.Label);
            b.CloseElement();
            b.CloseElement();
            if (hasChildren && node.Expanded)
                foreach (Node child in node.Children) RenderNode(b, child, level + 1);
        }

        private void Select(Node node)
        {
            selected = node;
            if (node.Target == null) node.Expanded = !node.Expanded;   // a group: opens or closes
            else if (node.Children.Count > 0) node.Expanded = true;
        }

        private void RenderEditor(RenderTreeBuilder b, Node node, PropertyInfo p)
        {
            object target = node.Target;
            object value = SafeGet(p, target);
            Type t = p.PropertyType;
            Type u = Nullable.GetUnderlyingType(t) ?? t;

            if (u == typeof(bool))
            {
                b.OpenElement(60, "input");
                b.AddAttribute(61, "type", "checkbox");
                b.AddAttribute(62, "checked", value is bool && (bool)value);
                b.AddAttribute(63, "onchange", EventCallback.Factory.Create<ChangeEventArgs>(this, e => Set(node, p, e.Value is bool && (bool)e.Value)));
                b.CloseElement();
            }
            else if (u.IsEnum)
            {
                b.OpenElement(64, "select");
                b.AddAttribute(65, "onchange", EventCallback.Factory.Create<ChangeEventArgs>(this, e => Set(node, p, Enum.Parse(u, (string)e.Value))));
                foreach (string name in Enum.GetNames(u))
                {
                    b.OpenElement(66, "option");
                    b.AddAttribute(67, "value", name);
                    b.AddAttribute(68, "selected", value != null && value.ToString() == name);
                    b.AddContent(69, name);
                    b.CloseElement();
                }
                b.CloseElement();
            }
            else if (IsColor(u))
            {
                bool isNull = value == null;
                byte[] rgba = isNull ? new byte[] { 0, 0, 0, 255 } : ColorBytes(value);
                b.OpenElement(70, "span");
                b.AddAttribute(71, "class", "ai-color");
                if (t != u)
                {
                    b.OpenElement(72, "label");
                    b.OpenElement(73, "input");
                    b.AddAttribute(74, "type", "checkbox");
                    b.AddAttribute(75, "checked", isNull);
                    b.AddAttribute(76, "onchange", EventCallback.Factory.Create<ChangeEventArgs>(this, e =>
                        Set(node, p, e.Value is bool && (bool)e.Value ? null : MakeColor(u, rgba))));
                    b.CloseElement();
                    b.AddContent(77, " auto");
                    b.CloseElement();
                }
                // a swatch and the hex code; a click drops AtlasPlot's own color chooser (a ColorPanel) below
                bool open = colorNode == node && colorProp == p;
                string css = string.Format(CultureInfo.InvariantCulture, "rgba({0},{1},{2},{3:0.###})", rgba[0], rgba[1], rgba[2], rgba[3] / 255.0);
                b.OpenElement(200, "button");
                b.AddAttribute(201, "class", "ai-swatch");
                b.AddAttribute(202, "disabled", isNull);
                b.AddAttribute(203, "title", "Choose a color");
                b.AddAttribute(204, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, () => ToggleChooser(node, p, u, rgba)));
                b.OpenElement(205, "span");
                b.AddAttribute(206, "style", "background:" + css);
                b.CloseElement();
                b.CloseElement();
                b.OpenElement(207, "span");
                b.AddAttribute(208, "class", "ai-hex");
                b.AddContent(209, isNull ? "auto" : "#" + rgba[0].ToString("X2") + rgba[1].ToString("X2") + rgba[2].ToString("X2") + (rgba[3] < 255 ? rgba[3].ToString("X2") : ""));
                b.CloseElement();
                if (open && colorFigure != null)
                {
                    ScottPlot.PixelSize size = AtlasPlot.Widgets.ColorPanel.PreferredSize();
                    b.OpenElement(210, "div");
                    b.AddAttribute(211, "class", "ai-chooser");
                    b.OpenComponent<FigureView>(212);
                    b.SetKey(colorFigure);
                    b.AddAttribute(213, "Figure", colorFigure);
                    b.AddAttribute(214, "Rendering", FigureRendering.Skia);
                    b.AddAttribute(215, "ShowContextMenu", false);
                    b.AddAttribute(216, "Style", string.Format(CultureInfo.InvariantCulture, "width:{0}px;height:{1}px", Math.Ceiling(size.Width), Math.Ceiling(size.Height)));
                    b.CloseComponent();
                    b.CloseElement();
                }
                b.CloseElement();
            }
            else if (IsNumber(u))
            {
                b.OpenElement(91, "input");
                b.AddAttribute(92, "type", "number");
                b.AddAttribute(93, "inputmode", u == typeof(float) || u == typeof(double) ? "decimal" : "numeric");
                b.AddAttribute(94, "step", u == typeof(float) || u == typeof(double) ? "any" : "1");
                b.AddAttribute(95, "value", Format(value));
                b.AddAttribute(96, "onchange", EventCallback.Factory.Create<ChangeEventArgs>(this, e => SetNumber(node, p, u, (string)e.Value)));
                b.CloseElement();
            }
            else if (u == typeof(string))
            {
                b.OpenElement(97, "input");
                b.AddAttribute(98, "type", "text");
                b.AddAttribute(99, "value", value as string);
                b.AddAttribute(100, "onchange", EventCallback.Factory.Create<ChangeEventArgs>(this, e => Set(node, p, (string)e.Value)));
                b.CloseElement();
            }
            else if (u.IsValueType)
            {
                b.OpenElement(101, "span");
                b.AddAttribute(102, "class", "ai-fields");
                foreach (FieldInfo f in NumericFields(u))
                {
                    FieldInfo field = f;
                    b.OpenElement(103, "input");
                    b.SetKey(field);
                    b.AddAttribute(104, "type", "number");
                    b.AddAttribute(105, "step", "any");
                    b.AddAttribute(106, "inputmode", "decimal");
                    b.AddAttribute(107, "title", field.Name);
                    b.AddAttribute(108, "placeholder", field.Name);
                    b.AddAttribute(109, "value", value == null ? "" : Format(field.GetValue(value)));
                    b.AddAttribute(110, "onchange", EventCallback.Factory.Create<ChangeEventArgs>(this, e => SetField(node, p, field, (string)e.Value)));
                    b.CloseElement();
                }
                b.CloseElement();
            }
            else
            {
                List<Type> options = Implementations(u);
                b.OpenElement(111, "select");
                b.AddAttribute(112, "onchange", EventCallback.Factory.Create<ChangeEventArgs>(this, e =>
                {
                    Type type = options.FirstOrDefault(o => o.FullName == (string)e.Value);
                    return type == null ? Task.CompletedTask : Set(node, p, Activator.CreateInstance(type));
                }));
                if (value == null)
                {
                    b.OpenElement(113, "option");
                    b.AddAttribute(114, "selected", true);
                    b.AddContent(115, "(none)");
                    b.CloseElement();
                }
                foreach (Type o in options)
                {
                    b.OpenElement(116, "option");
                    b.AddAttribute(117, "value", o.FullName);
                    b.AddAttribute(118, "selected", value != null && value.GetType() == o);
                    b.AddContent(119, o.Namespace != null && o.Namespace.StartsWith("ScottPlot") ? o.Name + " (ScottPlot)" : o.Name);
                    b.CloseElement();
                }
                b.CloseElement();
            }
        }

        #endregion

        #region Properties and values

        private static IEnumerable<PropertyInfo> EditableProperties(object target)
        {
            return target.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead && p.CanWrite && p.GetSetMethod() != null && p.GetIndexParameters().Length == 0 && IsEditable(p.PropertyType) && IsBrowsable(p))
                .OrderBy(p => p.Name);
        }

        private static bool IsEditable(Type t)
        {
            Type u = Nullable.GetUnderlyingType(t) ?? t;
            if (u == typeof(bool) || u == typeof(string) || u.IsEnum || IsColor(u) || IsNumber(u)) return true;
            if (u.IsValueType && NumericFields(u).Length > 0) return true;
            return (u.IsInterface || u.IsAbstract) && Implementations(u).Count > 0;
        }

        private static bool IsNumber(Type t)
        {
            return t == typeof(int) || t == typeof(float) || t == typeof(double) || t == typeof(long) || t == typeof(short) || t == typeof(byte);
        }

        private static bool IsColor(Type t)
        {
            return t == typeof(Color) || t.FullName == "ScottPlot.Color";
        }

        /// <summary>R, G, B, A of an AtlasPlot or ScottPlot color.</summary>
        private static byte[] ColorBytes(object color)
        {
            if (color is Color)
            {
                var c = (Color)color;
                return new[] { c.R, c.G, c.B, c.A };
            }
            Type t = color.GetType();
            return new[] { "Red", "Green", "Blue", "Alpha" }.Select(name =>
            {
                FieldInfo f = t.GetField(name);
                if (f != null) return Convert.ToByte(f.GetValue(color));
                PropertyInfo p = t.GetProperty(name);
                return p != null ? Convert.ToByte(p.GetValue(color)) : (byte)255;
            }).ToArray();
        }

        private static object MakeColor(Type t, byte[] rgba)
        {
            if (t == typeof(Color)) return new Color(rgba[0], rgba[1], rgba[2], rgba[3]);
            ConstructorInfo ctor = t.GetConstructor(new[] { typeof(byte), typeof(byte), typeof(byte), typeof(byte) });
            return ctor != null ? ctor.Invoke(new object[] { rgba[0], rgba[1], rgba[2], rgba[3] }) : null;
        }

        private static FieldInfo[] NumericFields(Type t)
        {
            FieldInfo[] fields = t.GetFields(BindingFlags.Public | BindingFlags.Instance);
            return fields.Length > 0 && fields.Length <= 4 && fields.All(f => IsNumber(f.FieldType)) ? fields : new FieldInfo[0];
        }

        private static readonly Dictionary<Type, List<Type>> implementations = new Dictionary<Type, List<Type>>();

        /// <summary>Concrete public types with a parameterless constructor that implement an interface (colormaps...).</summary>
        private static List<Type> Implementations(Type t)
        {
            List<Type> list;
            if (implementations.TryGetValue(t, out list)) return list;
            list = new List<Type>();
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                string name = assembly.GetName().Name;
                if (!name.StartsWith("AtlasPlot") && !name.StartsWith("ScottPlot")) continue;
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(x => x != null).ToArray(); }
                catch { continue; }
                list.AddRange(types.Where(x => x.IsPublic && !x.IsAbstract && !x.IsGenericTypeDefinition && t.IsAssignableFrom(x)
                    && x.GetConstructor(Type.EmptyTypes) != null));
            }
            list.Sort((a, c) => string.CompareOrdinal(a.Name, c.Name));
            implementations[t] = list;
            return list;
        }

        private static string Format(object v)
        {
            var f = v as IFormattable;
            return f != null ? f.ToString(null, CultureInfo.InvariantCulture) : (v == null ? "" : v.ToString());
        }

        private Task SetNumber(Node node, PropertyInfo p, Type u, string text)
        {
            double d;
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return Task.CompletedTask;
            return Set(node, p, Convert.ChangeType(d, u, CultureInfo.InvariantCulture));
        }

        private Task SetField(Node node, PropertyInfo p, FieldInfo f, string text)
        {
            double d;
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return Task.CompletedTask;
            object boxed = SafeGet(p, node.Target) ?? Activator.CreateInstance(Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType);
            f.SetValue(boxed, Convert.ChangeType(d, f.FieldType, CultureInfo.InvariantCulture));
            return Set(node, p, boxed);
        }

        private Node colorNode;
        private PropertyInfo colorProp;
        private Figure colorFigure;

        /// <summary>Opens AtlasPlot's color chooser for property <paramref name="p"/> of <paramref name="node"/> (or closes it).</summary>
        private void ToggleChooser(Node node, PropertyInfo p, Type type, byte[] rgba)
        {
            if (colorNode == node && colorProp == p) { CloseChooser(); return; }
            var panel = new AtlasPlot.Widgets.ColorPanel(new Color(rgba[0], rgba[1], rgba[2], rgba[3]));
            panel.Style.ShadowColor = ScottPlot.Colors.Transparent;
            panel.Style.CornerRadius = 8;
            ScottPlot.PixelSize size = panel.Size;
            var figure = new Figure { Padding = 0 };
            figure.Add(panel, new PixelPlacement(new ScottPlot.PixelRect(0, size.Width, size.Height, 0)));
            figure.Input.DrawsContextMenus = false;
            // live: each change of the panel is set on the property, as the color is dragged
            panel.ColorChanged += (s, e) =>
            {
                Color c = panel.Color;
                var task = InvokeAsync(() => Set(node, p, MakeColor(type, new[] { c.R, c.G, c.B, c.A })));
            };
            panel.CloseRequested += (s, e) => { var task = InvokeAsync(() => { CloseChooser(); StateHasChanged(); }); };
            colorNode = node;
            colorProp = p;
            colorFigure = figure;
        }

        private void CloseChooser()
        {
            colorNode = null;
            colorProp = null;
            colorFigure = null;
        }

        private async Task Set(Node node, PropertyInfo p, object value)
        {
            try { p.SetValue(node.Target, value); }
            catch (Exception ex)
            {
                Console.WriteLine("AtlasPlot inspector: " + p.Name + ": " + (ex.InnerException ?? ex).Message);
                return;
            }
            // cached geometry (meshes, colors) is rebuilt by Invalidate() on the item and the items above it
            for (Node n = node; n != null; n = n.Parent)
            {
                if (n.Target == null) continue;
                MethodInfo invalidate = n.Target.GetType().GetMethod("Invalidate", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
                try { if (invalidate != null) invalidate.Invoke(n.Target, null); } catch { }
            }
            if (node.Parent != null && node.Parent.Label.StartsWith("Plottables")) node.Label = Label(node.Target);
            await OnChanged.InvokeAsync(node.Target);
        }

        #endregion

        private const string Css = @"
.ai{display:flex;flex-direction:column;height:100%;min-height:0;font:14px system-ui,sans-serif;color:#222}
.ai-tree{flex:0 0 auto;max-height:40%;overflow:auto;border-bottom:1px solid #ddd;padding:4px 0}
.ai-node{display:flex;align-items:center;min-height:34px;cursor:pointer;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.ai-node.selected{background:#e8f0fe;font-weight:600}
.ai-toggle{display:inline-block;width:22px;text-align:center;color:#666;flex:none}
.ai-props{flex:1 1 auto;overflow:auto;padding:6px 10px 16px}
.ai-title{font-weight:600;margin:4px 0 8px}
.ai-empty{color:#777}
.ai-row{display:flex;align-items:center;gap:8px;min-height:40px;border-bottom:1px solid #f0f0f0}
.ai-row label{flex:0 0 42%;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;color:#444}
.ai-editor{flex:1;min-width:0;display:flex;align-items:center}
.ai-editor input[type=number],.ai-editor input[type=text],.ai-editor select{width:100%;min-width:0;font-size:16px;padding:6px;box-sizing:border-box;border:1px solid #ccc;border-radius:6px;background:#fff}
.ai-editor input[type=checkbox]{width:22px;height:22px}
.ai-color{display:flex;flex-wrap:wrap;align-items:center;gap:6px;width:100%}
.ai-swatch{width:44px;height:30px;padding:3px;border:1px solid #ccc;border-radius:6px;cursor:pointer;
background:repeating-conic-gradient(#ccc 0% 25%,#fff 0% 50%) 50%/10px 10px}
.ai-swatch span{display:block;width:100%;height:100%;border-radius:3px}
.ai-swatch:disabled{opacity:.4;cursor:default}
.ai-hex{font:12px ui-monospace,monospace;color:#555}
.ai-chooser{flex-basis:100%;margin:6px 0 4px;border:1px solid #e5e7eb;border-radius:9px;overflow:hidden;width:max-content;box-shadow:0 6px 18px rgba(0,0,0,.12)}
.ai-fields{display:flex;gap:4px;width:100%}
.ai-fields input{flex:1}
@media (min-width:1000px){.ai{font-size:13px}.ai-node{min-height:26px}.ai-row{min-height:32px}
.ai-editor input[type=number],.ai-editor input[type=text],.ai-editor select{font-size:13px;padding:3px}}
";
    }
}
