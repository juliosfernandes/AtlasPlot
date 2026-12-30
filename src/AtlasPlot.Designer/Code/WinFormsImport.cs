using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace AtlasPlot.Designer.Code
{
    /// <summary>What <see cref="WinFormsImport.Convert"/> made of a designer file of Windows Forms.</summary>
    public sealed class WinFormsImportResult
    {
        /// <summary>The view, without its handlers (<see cref="Events"/> adds them, with their methods).</summary>
        public DesignDocument Document;

        /// <summary>The handlers of the events kept: the field (or "this"), the event of AtlasPlot, the method.</summary>
        public List<string[]> Events = new List<string[]>();

        /// <summary>What was not taken as it was: a control with no equivalent, a property, an event, a layout changed.</summary>
        public List<string> Report = new List<string>();

        /// <summary>The title of the form (a view has none: the window that shows it sets it).</summary>
        public string Title;
    }

    /// <summary>
    /// Turns the InitializeComponent of a form or user control of Windows Forms into a view of AtlasPlot: its controls
    /// into the equivalent ones, Dock into a DockPanel, Location and Anchor into the edges of a Canvas, a TableLayoutPanel
    /// into a Grid, a SplitContainer into a Grid with a splitter, menus and tool bars into a Menu and stack panels; the
    /// handlers of the events AtlasPlot has too are kept. What has no equivalent is listed in the report.
    /// </summary>
    public static class WinFormsImport
    {
        private sealed class W
        {
            public string Field, Type;
            public readonly Dictionary<string, string> Props = new Dictionary<string, string>();
            public readonly List<string[]> Events = new List<string[]>();
            public readonly List<W> Children = new List<W>();
            public readonly List<int[]> Cells = new List<int[]>();   // the column and row given to Controls.Add of a table, by child
            public readonly List<W> Panel1 = new List<W>(), Panel2 = new List<W>();
            public readonly List<string> Items = new List<string>();
            public readonly List<W> Columns = new List<W>();   // the columns of a DataGridView, in order
            public readonly List<string> ColumnStyles = new List<string>(), RowStyles = new List<string>();
            public readonly Dictionary<string, int> Spans = new Dictionary<string, int>();
            public W Parent;
        }

        private static readonly Regex Init = new Regex(@"void\s+InitializeComponent\s*\(\s*\)\s*\{");
        private static readonly Regex New = new Regex(@"^this\.(\w+)\s*=\s*new\s+([\w.]+)\s*\((.*)\)$", RegexOptions.Singleline);
        private static readonly Regex Add = new Regex(@"^this(?:\.(\w+))?(?:\.(Panel1|Panel2))?\.Controls\.Add\(\s*this\.(\w+)\s*(?:,\s*(\d+)\s*,\s*(\d+)\s*)?\)$");
        private static readonly Regex AddRange = new Regex(@"^this(?:\.(\w+))?(?:\.(Panel1|Panel2))?\.(Controls|Items|DropDownItems|Columns)\.AddRange\(\s*new\s+[\w.]*\s*\[\s*\]\s*\{(.*)\}\s*\)$", RegexOptions.Singleline);
        private static readonly Regex ItemAdd = new Regex(@"^this\.(\w+)\.(Items|DropDownItems|Columns)\.Add\((.*)\)$", RegexOptions.Singleline);
        private static readonly Regex Style = new Regex(@"^this\.(\w+)\.(ColumnStyles|RowStyles)\.Add\(\s*new\s+[\w.]*(?:ColumnStyle|RowStyle)\s*\((.*)\)\s*\)$");
        private static readonly Regex Span = new Regex(@"^this\.(\w+)\.Set(ColumnSpan|RowSpan|Column|Row)\(\s*this\.(\w+)\s*,\s*(\d+)\s*\)$");
        private static readonly Regex Prop = new Regex(@"^this(?:\.(\w+))?\.(\w+)\s*=\s*(.+)$", RegexOptions.Singleline);
        private static readonly Regex Event = new Regex(@"^this(?:\.(\w+))?\.(\w+)\s*\+=\s*(?:new\s+[\w.<>]+\(\s*)?this\.(\w+)\s*\)?$");
        // a cell style of the columns of a DataGridView: declared as a local, then its Format and Alignment set
        private static readonly Regex StyleLocal = new Regex(@"^[\w.]*DataGridViewCellStyle\s+(\w+)\s*=\s*new\s+[\w.]*DataGridViewCellStyle\s*\(\s*\)$");
        private static readonly Regex StyleSet = new Regex(@"^(\w+)\.(\w+)\s*=\s*(.+)$", RegexOptions.Singleline);
        private static readonly Regex Ignored = new Regex(@"(SuspendLayout|ResumeLayout|PerformLayout|BeginInit|EndInit|ApplyResources|ISupportInitialize)\s*\(|^resources\b|ComponentResourceManager");

        /// <summary>
        /// Converts the designer file of Windows Forms <paramref name="text"/> into a view <paramref name="className"/> in
        /// <paramref name="ns"/>.
        /// </summary>
        public static WinFormsImportResult Convert(string text, string ns, string className)
        {
            var result = new WinFormsImportResult();
            Match init = Init.Match(text);
            if (!init.Success) throw new FormatException("no InitializeComponent in the file");
            int open = init.Index + init.Length - 1, close = CSharpText.Matching(text, open);
            if (close < 0) throw new FormatException("InitializeComponent is not closed");
            var nodes = new Dictionary<string, W>(StringComparer.Ordinal);
            var form = new W { Field = "this", Type = "Form" };
            nodes["this"] = form;
            Func<string, W> node = f => f == null ? form : (nodes.ContainsKey(f) ? nodes[f] : null);
            var unknownStatements = new List<string>();
            var cellStyles = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            foreach (string raw in CSharpText.Statements(text.Substring(open + 1, close - open - 1)))
            {
                string s = raw.Trim().TrimEnd(';').Trim();
                if (s.Length == 0 || Ignored.IsMatch(s)) continue;
                Match m;
                if ((m = New.Match(s)).Success && !IsValue(m.Groups[2].Value))
                {
                    string type = m.Groups[2].Value;
                    nodes[m.Groups[1].Value] = new W { Field = m.Groups[1].Value, Type = type.Substring(type.LastIndexOf('.') + 1) };
                }
                else if ((m = Add.Match(s)).Success)
                {
                    W parent = node(m.Groups[1].Success ? m.Groups[1].Value : null), child = node(m.Groups[3].Value);
                    if (parent == null || child == null) continue;
                    Attach(parent, child, m.Groups[2].Value);
                    if (m.Groups[4].Success) parent.Cells.Add(new[] { child.GetHashCode(), int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture), int.Parse(m.Groups[5].Value, CultureInfo.InvariantCulture) });
                }
                else if ((m = AddRange.Match(s)).Success)
                {
                    W parent = node(m.Groups[1].Success ? m.Groups[1].Value : null);
                    if (parent == null) continue;
                    foreach (string part in CSharpText.SplitTopLevel(m.Groups[4].Value, ','))
                    {
                        string p = part.Trim();
                        if (p.Length == 0) continue;
                        if (p.StartsWith("this.", StringComparison.Ordinal) && node(p.Substring(5)) != null && m.Groups[3].Value == "Columns") parent.Columns.Add(node(p.Substring(5)));
                        else if (p.StartsWith("this.", StringComparison.Ordinal) && node(p.Substring(5)) != null) Attach(parent, node(p.Substring(5)), m.Groups[2].Value);
                        else if (p.StartsWith("\"", StringComparison.Ordinal) || p.StartsWith("@\"", StringComparison.Ordinal)) parent.Items.Add(p);
                    }
                }
                else if ((m = ItemAdd.Match(s)).Success)
                {
                    W parent = node(m.Groups[1].Value);
                    string p = m.Groups[3].Value.Trim();
                    if (parent == null) continue;
                    if (p.StartsWith("this.", StringComparison.Ordinal) && node(p.Substring(5)) != null && m.Groups[2].Value == "Columns") parent.Columns.Add(node(p.Substring(5)));
                    else if (p.StartsWith("this.", StringComparison.Ordinal) && node(p.Substring(5)) != null) Attach(parent, node(p.Substring(5)), "");
                    else if (m.Groups[2].Value == "Columns")
                    {
                        // Columns.Add("name", "header"): a text column with that header
                        List<string> parts = CSharpText.SplitTopLevel(p, ',').Select(x => x.Trim()).ToList();
                        string header = parts.Count == 2 ? CSharpText.Unquote(parts[1]) : null;
                        if (header == null) { unknownStatements.Add(s); continue; }
                        var column = new W { Field = CSharpText.Unquote(parts[0]) ?? "column", Type = "DataGridViewTextBoxColumn" };
                        column.Props["HeaderText"] = CSharpText.Quote(header);
                        parent.Columns.Add(column);
                    }
                    else if (p.StartsWith("\"", StringComparison.Ordinal)) parent.Items.Add(p);
                }
                else if ((m = Style.Match(s)).Success)
                {
                    W table = node(m.Groups[1].Value);
                    if (table != null) (m.Groups[2].Value == "ColumnStyles" ? table.ColumnStyles : table.RowStyles).Add(Length(m.Groups[3].Value));
                }
                else if ((m = Span.Match(s)).Success)
                {
                    W child = node(m.Groups[3].Value);
                    if (child != null) child.Spans[m.Groups[2].Value] = int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture);
                }
                else if ((m = Event.Match(s)).Success)
                {
                    W target = node(m.Groups[1].Success ? m.Groups[1].Value : null);
                    if (target != null) target.Events.Add(new[] { m.Groups[2].Value, m.Groups[3].Value });
                }
                else if ((m = Prop.Match(s)).Success)
                {
                    W target = node(m.Groups[1].Success ? m.Groups[1].Value : null);
                    if (target != null) target.Props[m.Groups[2].Value] = m.Groups[3].Value.Trim();
                }
                else if ((m = StyleLocal.Match(s)).Success) cellStyles[m.Groups[1].Value] = new Dictionary<string, string>();
                else if ((m = StyleSet.Match(s)).Success && cellStyles.ContainsKey(m.Groups[1].Value)) cellStyles[m.Groups[1].Value][m.Groups[2].Value] = m.Groups[3].Value.Trim();
                else unknownStatements.Add(s);
            }

            DesignDocument doc = DesignerFile.New(ns, className);
            result.Document = doc;
            int[] size = Pair(form.Props.ContainsKey("ClientSize") ? form.Props["ClientSize"] : null);
            if (size != null) { doc.DesignWidth = size[0]; doc.DesignHeight = size[1]; }
            if (form.Props.ContainsKey("Text")) result.Title = CSharpText.Unquote(form.Props["Text"]);
            var context = new Context { Doc = doc, Result = result, Nodes = nodes, CellStyles = cellStyles };
            doc.Root = context.Container(form, "root", doc.DesignWidth, doc.DesignHeight, form.Children);
            doc.Root.Parent = null;
            context.MenuOf(form, doc.View);   // the form's own context menu: the view's
            foreach (string[] e in form.Events) result.Report.Add("The form's " + e[0] + " → " + e[1] + ": a view has no such event (the window that shows it does): copy what " + e[1] + " does by hand");
            foreach (string s in unknownStatements.Take(20)) result.Report.Add("Not understood, left out: " + Shorten(s));
            if (unknownStatements.Count > 20) result.Report.Add("... and " + (unknownStatements.Count - 20) + " more statements left out");
            return result;
        }

        private static void Attach(W parent, W child, string panel)
        {
            if (child.Parent != null) { child.Parent.Children.Remove(child); child.Parent.Panel1.Remove(child); child.Parent.Panel2.Remove(child); }
            child.Parent = parent;
            if (panel == "Panel1") parent.Panel1.Add(child);
            else if (panel == "Panel2") parent.Panel2.Add(child);
            else parent.Children.Add(child);
        }

        private sealed class Context
        {
            public DesignDocument Doc;
            public WinFormsImportResult Result;
            public Dictionary<string, W> Nodes;
            public Dictionary<string, Dictionary<string, string>> CellStyles;
            private readonly Dictionary<string, DesignNode> menus = new Dictionary<string, DesignNode>(StringComparer.Ordinal);

            // a ContextMenuStrip of a control: a ContextMenu of the view (a component, made once however many share it)
            public void MenuOf(W c, DesignNode n)
            {
                string code = Prop(c, "ContextMenuStrip");
                W strip;
                if (code == null || !code.StartsWith("this.", StringComparison.Ordinal) || !Nodes.TryGetValue(code.Substring(5), out strip) || strip.Type != "ContextMenuStrip") return;
                DesignNode menu;
                if (!menus.TryGetValue(strip.Field, out menu))
                {
                    menu = Make(Name(strip.Field), "ContextMenu");
                    MenuItems(menu, strip.Children);
                    Doc.Components.Add(menu);
                    menus[strip.Field] = menu;
                    foreach (string e in strip.Events.Select(x => x[0]).Distinct()) Result.Report.Add(strip.Field + "." + e + ": the events of the menu itself are left out (those of its items are kept)");
                }
                n.Set("ContextMenu", "this." + menu.Field);
            }
            private readonly HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);

            private string Name(string wanted)
            {
                string name = CSharpText.IsIdentifier(wanted) ? wanted : "control";
                string n = name;
                for (int i = 2; names.Contains(n) || n == "root" && wanted != "root"; i++) n = name + i;
                names.Add(n);
                return n;
            }

            private static DesignNode Make(string field, string type)
            {
                return new DesignNode { Field = field, TypeName = type, Slot = SlotOf(type) };
            }

            private static string SlotOf(string type)
            {
                switch (type)
                {
                    case "Grid": case "StackPanel": case "DockPanel": case "Canvas": return "Children";
                    case "Border": return "Child";
                    case "GroupBox": case "ScrollViewer": case "Expander": return "Stack";
                    case "Menu": case "MenuItem": case "ContextMenu": return "Items";
                    default: return null;
                }
            }

            private static void Hold(DesignNode parent, DesignNode child)
            {
                child.Parent = parent;
                parent.Children.Add(child);
            }

            // the controls of a form, a panel, a page: docked ones in a DockPanel, placed ones in a Canvas
            public DesignNode Container(W owner, string field, int width, int height, List<W> children)
            {
                Func<W, string> dockOf = c => c.Type == "MenuStrip" || c.Type == "ToolStrip" ? (Prop(c, "Dock") ?? "Top")
                    : c.Type == "StatusStrip" ? (Prop(c, "Dock") ?? "Bottom") : Prop(c, "Dock");
                List<W> docked = children.Where(c => dockOf(c) != null && dockOf(c) != "None" && dockOf(c) != "Fill").Reverse().ToList();
                List<W> fill = children.Where(c => dockOf(c) == "Fill").ToList();
                List<W> placed = children.Where(c => dockOf(c) == null || dockOf(c) == "None").ToList();
                if (docked.Count == 0 && fill.Count == 0)
                    return Placed(owner, Name(field), width, height, placed);
                DesignNode dock = Make(Name(field), "DockPanel");
                foreach (W c in docked)
                {
                    DesignNode n = Control(c);
                    string side = dockOf(c);
                    n.SetAttached("DockPanel", "Dock", "Dock." + side);
                    if (side == "Top" || side == "Bottom") n.Properties.RemoveAll(p => p.Name == "Width"); else n.Properties.RemoveAll(p => p.Name == "Height");
                    Hold(dock, n);
                }
                if (placed.Count > 0)
                {
                    if (fill.Count > 0) Result.Report.Add(owner.Field + ": a control docked to fill and others placed by location: the placed ones go in a canvas over the rest of the room");
                    Hold(dock, Placed(owner, Name(owner.Field == "this" ? "canvas" : owner.Field + "Canvas"), width, height, placed));
                }
                foreach (W c in fill)
                {
                    DesignNode n = Control(c);
                    n.Properties.RemoveAll(p => p.Name == "Width" || p.Name == "Height");
                    Hold(dock, n);
                }
                if (fill.Count > 1) Result.Report.Add(owner.Field + ": " + fill.Count + " controls docked to fill: only the last fills, the others are docked at the left");
                return dock;
            }

            // controls placed by Location and Size: a Canvas, Anchor kept by the edges they are held by
            private DesignNode Placed(W owner, string field, int width, int height, List<W> children)
            {
                DesignNode canvas = Make(field, "Canvas");
                var inv = CultureInfo.InvariantCulture;
                foreach (W c in children)
                {
                    DesignNode n = Control(c);
                    int[] at = Pair(Prop(c, "Location")) ?? new[] { 0, 0 }, size = Pair(Prop(c, "Size"));
                    string anchor = Prop(c, "Anchor") ?? "Top, Left";
                    bool left = anchor.Contains("Left"), right = anchor.Contains("Right"), top = anchor.Contains("Top"), bottom = anchor.Contains("Bottom");
                    if (!left && !right) left = true;
                    if (!top && !bottom) top = true;
                    int w = size != null ? size[0] : 0, h = size != null ? size[1] : 0;
                    if (left) n.SetAttached("Canvas", "Left", at[0].ToString(inv) + "d");
                    if (right && width > 0) n.SetAttached("Canvas", "Right", Math.Max(0, width - at[0] - w).ToString(inv) + "d");
                    if (top) n.SetAttached("Canvas", "Top", at[1].ToString(inv) + "d");
                    if (bottom && height > 0) n.SetAttached("Canvas", "Bottom", Math.Max(0, height - at[1] - h).ToString(inv) + "d");
                    if (left && right && width > 0) n.Properties.RemoveAll(p => p.Name == "Width");
                    if (top && bottom && height > 0) n.Properties.RemoveAll(p => p.Name == "Height");
                    Hold(canvas, n);
                }
                return canvas;
            }

            // a control and what it holds
            private DesignNode Control(W c)
            {
                string field = Name(c.Field);
                var inv = CultureInfo.InvariantCulture;
                int[] size = Pair(Prop(c, "Size"));
                DesignNode n;
                switch (c.Type)
                {
                    case "Panel":
                    case "UserControl":
                        n = Container(c, field, size != null ? size[0] : 0, size != null ? size[1] : 0, c.Children);
                        if (Prop(c, "AutoScroll") == "true")
                        {
                            DesignNode scroll = Make(Name(field + "Scroll"), "ScrollViewer");
                            Hold(scroll, n);
                            n = scroll;
                        }
                        break;
                    case "GroupBox":
                        n = Make(field, "GroupBox");
                        Text(n, "Header", c);
                        Hold(n, Container(c, field + "Panel", size != null ? size[0] : 0, size != null ? size[1] : 0, c.Children));
                        break;
                    case "TableLayoutPanel":
                        n = Table(c, field);
                        break;
                    case "FlowLayoutPanel":
                        // wrapping (WrapContents, true by default): a WrapPanel, across by default; else a StackPanel
                        string direction = Prop(c, "FlowDirection") ?? "LeftToRight";
                        bool across = direction == "LeftToRight" || direction == "RightToLeft";
                        if (Prop(c, "WrapContents") != "false")
                        {
                            n = Make(field, "WrapPanel");
                            if (!across) n.Set("Orientation", "Orientation.Vertical");
                            n.Set("ItemSpacing", "6f");
                            n.Set("LineSpacing", "6f");
                        }
                        else
                        {
                            n = Make(field, "StackPanel");
                            if (across) n.Set("Orientation", "Orientation.Horizontal");
                            n.Set("Spacing", "6f");
                        }
                        if (direction == "RightToLeft" || direction == "BottomUp") Result.Report.Add(c.Field + ": its controls go " + direction + " in Windows Forms; here in their order, from the start");
                        foreach (W child in c.Children) { DesignNode k = Control(child); Hold(n, k); }
                        break;
                    case "SplitContainer":
                        n = Split(c, field, size);
                        break;
                    case "TabControl":
                        n = Make(field, "StackPanel");
                        Result.Report.Add(c.Field + ": a TabControl has no equivalent: its pages are group boxes one under the other");
                        foreach (W page in c.Children)
                        {
                            DesignNode box = Make(Name(page.Field), "GroupBox");
                            Text(box, "Header", page);
                            int[] ps = Pair(Prop(page, "Size")) ?? size;
                            Hold(box, Container(page, page.Field + "Panel", ps != null ? ps[0] : 0, ps != null ? ps[1] : 0, page.Children));
                            Hold(n, box);
                        }
                        break;
                    case "MenuStrip":
                        n = Make(field, "Menu");
                        MenuItems(n, c.Children);
                        break;
                    case "ToolStrip":
                    case "StatusStrip":
                        n = Make(field, "StackPanel");
                        n.Set("Orientation", "Orientation.Horizontal");
                        n.Set("Spacing", "4f");
                        foreach (W item in c.Children)
                        {
                            DesignNode k = null;
                            if (item.Type == "ToolStripButton") { k = Make(Name(item.Field), "Button"); Text(k, "Content", item); }
                            else if (item.Type == "ToolStripLabel" || item.Type == "ToolStripStatusLabel") { k = Make(Name(item.Field), "TextBlock"); Text(k, "Text", item); k.Set("VerticalAlignment", "VerticalAlignment.Center"); }
                            else if (item.Type != "ToolStripSeparator") Result.Report.Add(item.Field + ": a " + item.Type + " has no equivalent in a tool bar: left out");
                            if (k == null) continue;
                            Events(k, item, item.Type == "ToolStripButton" ? "Button" : "TextBlock");
                            Hold(n, k);
                        }
                        break;
                    default:
                        n = Simple(c, field);
                        break;
                }
                // what every control has
                // (a PictureBox of AutoSize is the size of its picture)
                bool ownSize = c.Type == "PictureBox" && (Prop(c, "SizeMode") ?? "").EndsWith("AutoSize", StringComparison.Ordinal);
                if (size != null && !ownSize && c.Type != "MenuStrip" && c.Type != "ToolStrip" && c.Type != "StatusStrip")
                {
                    n.Set("Width", size[0].ToString(inv) + "f");
                    n.Set("Height", size[1].ToString(inv) + "f");
                }
                MenuOf(c, n);
                if (Prop(c, "Enabled") == "false") n.Set("IsEnabled", "false");
                if (Prop(c, "Visible") == "false") n.Set("IsVisible", "false");
                string tab = Prop(c, "TabIndex");
                if (tab != null && tab != "0" && Regex.IsMatch(tab, @"^\d+$")) n.Set("TabIndex", tab);
                if (Prop(c, "TabStop") == "false") n.Set("IsTabStop", "false");
                string tip = null;
                if (c.Props.TryGetValue("ToolTipText", out tip) && tip.StartsWith("\"", StringComparison.Ordinal)) n.Set("ToolTip", tip);
                foreach (string skipped in c.Props.Keys.Where(k => !Known.Contains(k)).OrderBy(k => k, StringComparer.Ordinal))
                    Result.Report.Add(c.Field + "." + skipped + " left out");
                return n;
            }

            private static readonly HashSet<string> Known = new HashSet<string>(StringComparer.Ordinal)
            {
                "Location", "Size", "Name", "Text", "Dock", "Anchor", "TabIndex", "TabStop", "Enabled", "Visible", "AutoSize", "AutoScroll",
                "Checked", "LinkVisited", "LinkArea", "UseMnemonic", "Minimum", "Maximum", "Value", "DecimalPlaces", "Multiline", "ReadOnly", "PasswordChar", "UseSystemPasswordChar", "ContextMenuStrip", "UseVisualStyleBackColor", "FormattingEnabled",
                "ColumnCount", "RowCount", "FlowDirection", "Orientation", "SplitterDistance", "Margin", "Padding", "ToolTipText", "ScrollBars",
                "TabStop", "SelectedIndex", "PlaceholderText", "Mask", "Font", "ForeColor", "BackColor", "ImageScalingSize", "GripStyle", "SizeMode", "Image", "WrapContents",
            };

            // a control that holds nothing: its equivalent, its text, values and events
            private DesignNode Simple(W c, string field)
            {
                string type;
                switch (c.Type)
                {
                    case "Button": type = "Button"; break;
                    case "Label": type = "TextBlock"; break;
                    case "LinkLabel":
                        DesignNode partial = PartialLink(c, field);
                        if (partial != null) return partial;
                        type = "HyperlinkButton";
                        break;
                    case "TextBox": case "MaskedTextBox": case "RichTextBox": type = Prop(c, "Multiline") == "true" || c.Type == "RichTextBox" ? "TextArea" : "TextBox"; break;
                    case "CheckBox": type = "CheckBox"; break;
                    case "RadioButton": type = "RadioButton"; break;
                    case "ComboBox": type = "ComboBox"; break;
                    case "ListBox": case "CheckedListBox": case "ListView": type = "ListBox"; break;
                    case "NumericUpDown": type = "NumericUpDown"; break;
                    case "TrackBar": type = "Slider"; break;
                    case "ProgressBar": type = "ProgressBar"; break;
                    case "DateTimePicker": case "MonthCalendar": type = "CalendarDatePicker"; break;
                    case "TreeView": type = "TreeView"; break;
                    case "DataGridView": type = "DataGrid"; break;
                    case "PictureBox": type = "Image"; break;
                    default:
                        DesignNode unknown = Make(field, "TextBlock");
                        unknown.Set("Text", CSharpText.Quote("[" + c.Field + ": " + c.Type + "]"));
                        Result.Report.Add(c.Field + ": a " + c.Type + " has no equivalent: a text marks its place");
                        return unknown;
                }
                DesignNode n = Make(field, type);
                if (c.Type == "ListView" || c.Type == "CheckedListBox") Result.Report.Add(c.Field + ": a " + c.Type + " became a ListBox");
                if (c.Type == "RichTextBox") Result.Report.Add(c.Field + ": a RichTextBox has no equivalent (text that is edited with its formatting): it became a TextArea of plain text");
                switch (type)
                {
                    case "Button": case "CheckBox": case "RadioButton": case "HyperlinkButton": Text(n, "Content", c); break;
                    case "TextBlock": case "TextArea": Text(n, "Text", c); break;
                    case "TextBox": if (!Password(n, c)) Text(n, "Text", c); break;
                }
                if (c.Type == "MaskedTextBox") Mask(n, c);
                if (type == "Image") Picture(n, c);
                if (Prop(c, "Checked") == "true") n.Set("IsChecked", "true");
                if (Prop(c, "ReadOnly") == "true") n.Set("IsReadOnly", "true");
                if (type == "HyperlinkButton" && Prop(c, "LinkVisited") == "true") n.Set("IsVisited", "true");
                foreach (string v in new[] { "Minimum", "Maximum", "Value" })
                {
                    double? number = Number(Prop(c, v));
                    if (number.HasValue && (type == "NumericUpDown" || type == "Slider" || type == "ProgressBar")) n.Set(v, number.Value.ToString("R", CultureInfo.InvariantCulture) + "d");
                }
                string places = Prop(c, "DecimalPlaces");
                if (type == "NumericUpDown" && places != null && Regex.IsMatch(places, @"^\d+$")) n.Set("FormatString", CSharpText.Quote(int.Parse(places, CultureInfo.InvariantCulture) == 0 ? "0" : "0." + new string('0', int.Parse(places, CultureInfo.InvariantCulture))));
                if (type == "DataGrid") foreach (W column in c.Columns) n.AddExtra(GridColumn(column).Write(n.Field));
                if (c.Items.Count > 0 && (type == "ComboBox" || type == "ListBox")) n.AddExtra("this." + n.Field + ".Items.AddRange(new[] { " + string.Join(", ", c.Items) + " })");
                string selected = Prop(c, "SelectedIndex");
                if (selected != null && Regex.IsMatch(selected, @"^\d+$") && (type == "ComboBox" || type == "ListBox")) n.Set("SelectedIndex", selected);
                Events(n, c, type);
                return n;
            }

            // a column of a DataGridView: a column of the type it is (text, check box, list), or a number or a date where its
            // cell style formats one, with its header, property, width and switches
            private ColumnSpec GridColumn(W c)
            {
                var spec = new ColumnSpec { Header = Unquoted(Prop(c, "HeaderText")) ?? "", Width = 100 };
                string property = Unquoted(Prop(c, "DataPropertyName"));
                if (!string.IsNullOrEmpty(property)) spec.BindingPath = property;
                Dictionary<string, string> style;
                string styleName = Prop(c, "DefaultCellStyle");
                if (styleName == null || !CellStyles.TryGetValue(styleName, out style)) style = new Dictionary<string, string>();
                string format = style.ContainsKey("Format") ? Unquoted(style["Format"]) : null;
                switch (c.Type)
                {
                    case "DataGridViewCheckBoxColumn":
                        spec.Kind = "CheckBox";
                        spec.IsThreeState = Prop(c, "ThreeState") == "true";
                        spec.Width = 70;
                        break;
                    case "DataGridViewComboBoxColumn":
                        spec.Kind = "ComboBox";
                        if (c.Items.Count > 0) spec.Options = c.Items.Select(CSharpText.Unquote).Where(x => x != null).ToArray();
                        string display = Unquoted(Prop(c, "DisplayMember"));
                        if (!string.IsNullOrEmpty(display)) spec.DisplayPath = display;
                        if (Prop(c, "DataSource") != null) Result.Report.Add(c.Field + ": the DataSource of a combo box column is set in code (its ItemsSource)");
                        break;
                    case "DataGridViewTextBoxColumn":
                        Match number = Regex.Match(format ?? "", @"^([NnFfCcPp])(\d*)$");
                        if (format != null && number.Success && !(format == "F" || format == "f"))
                        {
                            spec.Kind = "Numeric";
                            spec.AlignRight = true;
                            if (number.Groups[2].Value.Length > 0) spec.DecimalPlaces = int.Parse(number.Groups[2].Value, CultureInfo.InvariantCulture);
                            if ("PpCc".IndexOf(format[0]) >= 0) Result.Report.Add(c.Field + ": its format " + format + " shows a " + ("Pp".IndexOf(format[0]) >= 0 ? "percent" : "currency") + ": the number column shows the number (set its Unit)");
                        }
                        else if (format != null && (Regex.IsMatch(format, @"^[dDgGfFtTMmYy]$") || format.Contains("yy") || format.Contains("dd")))
                        {
                            spec.Kind = "Date";
                            spec.ShowTime = format == "g" || format == "G" || format == "f" || format == "F" || format.Contains("H") || format.Contains("h");
                            if (format != "d" && format != "g") spec.DateFormat = format;   // the culture's short date (and time) is the column's own
                        }
                        break;
                    default:
                        Result.Report.Add(c.Field + ": a " + c.Type + " became a text column");
                        break;
                }
                if (style.ContainsKey("Alignment")) spec.AlignRight = style["Alignment"].EndsWith("Right", StringComparison.Ordinal);
                int? width = Int(Prop(c, "Width"));
                if (width.HasValue) spec.Width = width.Value;
                string fill = Prop(c, "AutoSizeMode");
                if (fill != null && fill.EndsWith(".Fill", StringComparison.Ordinal)) spec.Width = 0;
                int? min = Int(Prop(c, "MinimumWidth"));
                if (min.HasValue) spec.MinWidth = min.Value;
                if (Prop(c, "ReadOnly") == "true") spec.IsReadOnly = true;
                if (Prop(c, "Visible") == "false") spec.IsVisible = false;
                string resizable = Prop(c, "Resizable");
                if (resizable != null && resizable.EndsWith(".False", StringComparison.Ordinal)) spec.CanUserResize = false;
                return spec;
            }

            private static string Unquoted(string code) { return code == null ? null : CSharpText.Unquote(code); }

            // the Mask of a MaskedTextBox: a Pattern of the same form, with its message and the characters it lets in
            private void Mask(DesignNode n, W c)
            {
                string mask = Unquoted(Prop(c, "Mask"));
                if (string.IsNullOrEmpty(mask)) return;
                List<string> lost;
                string message, allowed;
                string pattern = MaskToPattern(mask, out message, out allowed, out lost);
                if (pattern == null)
                {
                    Result.Report.Add(c.Field + ": its Mask " + mask + " has no pattern of the same form: left out");
                    return;
                }
                n.Set("Pattern", CSharpText.Quote(pattern));
                n.Set("PatternMessage", CSharpText.Quote(message));
                if (allowed != null) n.Set("AllowedCharacters", CSharpText.Quote(allowed));
                foreach (string l in lost) Result.Report.Add(c.Field + ": its Mask " + mask + ": " + l);
            }

            // a mask of Windows Forms as a regular expression ("00000-000" is \d{5}-\d{3}), a message showing its form, and the
            // characters it lets in when it takes digits only; null when it cannot be one
            internal static string MaskToPattern(string mask, out string message, out string allowed, out List<string> lost)
            {
                lost = new List<string>();
                var pattern = new System.Text.StringBuilder();
                var shown = new System.Text.StringBuilder();
                var literals = new HashSet<char>();
                bool digitsOnly = true, caseLost = false, cultureLost = false;
                for (int i = 0; i < mask.Length; i++)
                {
                    char ch = mask[i];
                    switch (ch)
                    {
                        case '0': pattern.Append(@"\d"); shown.Append('0'); break;
                        case '9': pattern.Append(@"\d?"); shown.Append('0'); break;
                        case '#': pattern.Append(@"[\d+\- ]?"); shown.Append('0'); break;
                        case 'L': pattern.Append(@"\p{L}"); shown.Append('A'); digitsOnly = false; break;
                        case '?': pattern.Append(@"\p{L}?"); shown.Append('A'); digitsOnly = false; break;
                        case 'A': pattern.Append(@"[\p{L}\d]"); shown.Append('A'); digitsOnly = false; break;
                        case 'a': pattern.Append(@"[\p{L}\d]?"); shown.Append('A'); digitsOnly = false; break;
                        case '&': pattern.Append("."); shown.Append('x'); digitsOnly = false; break;
                        case 'C': pattern.Append(".?"); shown.Append('x'); digitsOnly = false; break;
                        case '<': case '>': case '|': caseLost = true; break;
                        case '\\':
                            if (i + 1 >= mask.Length) return Fail(out message, out allowed);
                            i++;
                            pattern.Append(System.Text.RegularExpressions.Regex.Escape(mask[i].ToString()));
                            shown.Append(mask[i]);
                            literals.Add(mask[i]);
                            break;
                        case '.': case ',': case ':': case '/': case '$':
                            cultureLost = true;   // the culture's separator in a MaskedTextBox: here the character itself
                            goto default;
                        default:
                            pattern.Append(System.Text.RegularExpressions.Regex.Escape(ch.ToString()));
                            shown.Append(ch);
                            literals.Add(ch);
                            break;
                    }
                }
                if (pattern.Length == 0) return Fail(out message, out allowed);
                if (caseLost) lost.Add("the change to capitals or small letters (<, >) is left out");
                if (cultureLost) lost.Add("the separators of the culture (. , : / $) are taken as written");
                message = "Write it as " + shown;
                // digits and the literals of the mask: the others cannot be typed, as in a MaskedTextBox ("-" last, itself)
                if (digitsOnly)
                {
                    string signs = new string(literals.Where(x => x != '-').OrderBy(x => x).ToArray()) + (literals.Contains('-') || mask.Contains('#') ? "-" : "");
                    allowed = "0-9" + (mask.Contains('#') ? "+ " : "") + signs;
                }
                else allowed = null;
                return pattern.ToString();
            }

            private static string Fail(out string message, out string allowed) { message = null; allowed = null; return null; }

            // a TextBox with PasswordChar or UseSystemPasswordChar: a password field, with no text written in the view
            private bool Password(DesignNode n, W c)
            {
                string mark = Prop(c, "PasswordChar");
                bool system = Prop(c, "UseSystemPasswordChar") == "true";
                Match ch = Regex.Match(mark ?? "", @"^'(\\?.)'$");
                if (!system && (!ch.Success || ch.Groups[1].Value == "\\0")) return false;
                n.Set("PasswordChar", system || ch.Groups[1].Value.StartsWith("\\") ? "'\\u25CF'" : mark);
                if (!string.IsNullOrEmpty(Prop(c, "Text")) && Prop(c, "Text") != "\"\"")
                    Result.Report.Add(c.Field + ": a password field: its Text is left out (it would be in the code)");
                return true;
            }

            // a PictureBox: an Image, its SizeMode as a Stretch; its picture (in the resources of the form) is chosen again
            private void Picture(DesignNode n, W c)
            {
                string mode = Prop(c, "SizeMode") ?? "";
                mode = mode.Substring(mode.LastIndexOf('.') + 1);
                switch (mode)
                {
                    case "StretchImage": n.Set("Stretch", "AtlasPlot.Icons.Stretch.Fill"); break;
                    case "Zoom": break;   // Uniform, the default
                    case "AutoSize":
                        // the size of its picture (no Width nor Height)
                        n.Set("Stretch", "AtlasPlot.Icons.Stretch.None");
                        break;
                    case "CenterImage": n.Set("Stretch", "AtlasPlot.Icons.Stretch.None"); break;
                    default:
                        // Normal: at its own size, cut; a PictureBox puts it at its top left, an Image in its middle
                        n.Set("Stretch", "AtlasPlot.Icons.Stretch.None");
                        Result.Report.Add(c.Field + ": its picture is at its own size, in the middle of the image (in the PictureBox, at its top left)");
                        break;
                }
                if (c.Props.ContainsKey("Image")) Result.Report.Add(c.Field + ": the picture of the PictureBox is in the resources of the form: choose it again (Source)");
            }

            // a TableLayoutPanel: a Grid of its column and row styles, each control in its cell
            private DesignNode Table(W c, string field)
            {
                DesignNode grid = Make(field, "Grid");
                int columns = Int(Prop(c, "ColumnCount")) ?? Math.Max(1, c.ColumnStyles.Count), rows = Int(Prop(c, "RowCount")) ?? Math.Max(1, c.RowStyles.Count);
                Func<List<string>, int, string> lengths = (styles, count) => string.Join(",", Enumerable.Range(0, Math.Max(1, count)).Select(i => i < styles.Count ? styles[i] : "*"));
                grid.Set("ColumnDefinitions", "new ColumnDefinitions(" + CSharpText.Quote(lengths(c.ColumnStyles, columns)) + ")");
                grid.Set("RowDefinitions", "new RowDefinitions(" + CSharpText.Quote(lengths(c.RowStyles, rows)) + ")");
                var inv = CultureInfo.InvariantCulture;
                foreach (W child in c.Children)
                {
                    DesignNode n = Control(child);
                    if (Prop(child, "Dock") == "Fill") n.Properties.RemoveAll(p => p.Name == "Width" || p.Name == "Height");
                    int[] cell = c.Cells.FirstOrDefault(x => x[0] == child.GetHashCode());
                    int column = cell != null ? cell[1] : child.Spans.ContainsKey("Column") ? child.Spans["Column"] : 0;
                    int row = cell != null ? cell[2] : child.Spans.ContainsKey("Row") ? child.Spans["Row"] : 0;
                    if (column > 0) n.SetAttached("Grid", "Column", column.ToString(inv));
                    if (row > 0) n.SetAttached("Grid", "Row", row.ToString(inv));
                    int span;
                    if (child.Spans.TryGetValue("ColumnSpan", out span) && span > 1) n.SetAttached("Grid", "ColumnSpan", span.ToString(inv));
                    if (child.Spans.TryGetValue("RowSpan", out span) && span > 1) n.SetAttached("Grid", "RowSpan", span.ToString(inv));
                    Hold(grid, n);
                }
                return grid;
            }

            // a SplitContainer: a grid of its two panels with a splitter between
            private DesignNode Split(W c, string field, int[] size)
            {
                bool rows = (Prop(c, "Orientation") ?? "").EndsWith("Horizontal", StringComparison.Ordinal);
                int distance = Int(Prop(c, "SplitterDistance")) ?? 200;
                DesignNode grid = Make(field, "Grid");
                string lengths = distance.ToString(CultureInfo.InvariantCulture) + ",Auto,*";
                grid.Set(rows ? "RowDefinitions" : "ColumnDefinitions", (rows ? "new RowDefinitions(" : "new ColumnDefinitions(") + CSharpText.Quote(lengths) + ")");
                int w = size != null ? size[0] : 0, h = size != null ? size[1] : 0;
                DesignNode first = Container(c, field + "Panel1", rows ? w : distance, rows ? distance : h, c.Panel1);
                DesignNode splitter = Make(Name(field + "Splitter"), "GridSplitter");
                DesignNode second = Container(c, field + "Panel2", rows ? w : Math.Max(0, w - distance - 4), rows ? Math.Max(0, h - distance - 4) : h, c.Panel2);
                string cell = rows ? "Row" : "Column";
                splitter.SetAttached("Grid", cell, "1");
                second.SetAttached("Grid", cell, "2");
                Hold(grid, first);
                Hold(grid, splitter);
                Hold(grid, second);
                return grid;
            }

            private void MenuItems(DesignNode parent, List<W> items)
            {
                foreach (W item in items)
                {
                    if (item.Type == "ToolStripSeparator") continue;
                    if (item.Type != "ToolStripMenuItem") { Result.Report.Add(item.Field + ": a " + item.Type + " in a menu has no equivalent: left out"); continue; }
                    DesignNode n = Make(Name(item.Field), "MenuItem");
                    Text(n, "Header", item);
                    Events(n, item, "MenuItem");
                    MenuItems(n, item.Children);
                    Hold(parent, n);
                }
            }

            // the text of a control, its mnemonic (&) left out
            private static void Text(DesignNode n, string property, W c)
            {
                string t;
                if (!c.Props.TryGetValue("Text", out t) || !t.StartsWith("\"", StringComparison.Ordinal)) return;
                string plain = CSharpText.Unquote(t);
                if (plain == null) return;
                if (Prop(c, "UseMnemonic") != "false") plain = Regex.Replace(plain, "&(.)", "$1");
                n.Set(property, CSharpText.Quote(plain));
            }

            // a LinkLabel whose LinkArea is a part of its text: a TextBlock whose text has that part as a link (null: the whole
            // text is the link, a HyperlinkButton)
            private DesignNode PartialLink(W c, string field)
            {
                string area = Prop(c, "LinkArea"), text = Unquoted(Prop(c, "Text"));
                if (area == null || text == null) return null;
                Match m = Regex.Match(area, @"LinkArea\(\s*(\d+)\s*,\s*(\d+)\s*\)");
                if (!m.Success) return null;
                int start = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), length = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                start = Math.Min(start, text.Length);
                length = Math.Min(length, text.Length - start);
                if (length <= 0 || (start == 0 && length == text.Length)) return null;
                // the & of a mnemonic left out, as in the text of the other controls (the LinkArea counts it)
                bool mnemonic = Prop(c, "UseMnemonic") != "false";
                Func<string, string> shown = t => mnemonic ? Regex.Replace(t, "&(.)", "$1") : t;
                var pieces = new List<InlinePiece>();
                if (start > 0) pieces.Add(new InlinePiece { Text = shown(text.Substring(0, start)) });
                pieces.Add(new InlinePiece { Text = shown(text.Substring(start, length)), Link = "" });
                if (start + length < text.Length) pieces.Add(new InlinePiece { Text = shown(text.Substring(start + length)) });
                TypeResolver names = Doc.Resolver();
                DesignNode n = Make(field, "TextBlock");
                n.Set("Inlines", InlineCode.Write(pieces, names));
                foreach (string ns in names.Added) if (!Doc.Usings.Contains("using " + ns + ";")) Doc.Usings.Add("using " + ns + ";");
                if (Prop(c, "LinkVisited") == "true") Result.Report.Add(c.Field + ": its LinkVisited is left out (the Hyperlink of its text has IsVisited)");
                Result.Report.Add(c.Field + ": a LinkLabel whose link is a part of its text became a TextBlock with a Hyperlink: set its NavigateUri, or handle LinkClicked");
                foreach (string[] e in c.Events)
                {
                    if (e[0] == "LinkClicked")
                    {
                        Result.Events.Add(new[] { n.Field, "LinkClicked", e[1] });
                        Result.Report.Add(c.Field + ".LinkClicked → " + e[1] + ": its handler now gets a LinkClickedEventArgs (Link, NavigateUri), not a LinkLabelLinkClickedEventArgs");
                    }
                    else if (typeof(AtlasPlot.Controls.TextBlock).GetEvent(e[0]) != null) Result.Events.Add(new[] { n.Field, e[0], e[1] });
                    else Result.Report.Add(c.Field + "." + e[0] + " → " + e[1] + ": a TextBlock has no such event: copy what " + e[1] + " does by hand");
                }
                return n;
            }

            // the handlers of the events AtlasPlot has too, by their name there
            private void Events(DesignNode n, W c, string type)
            {
                foreach (string[] e in c.Events)
                {
                    string name = e[0];
                    if (name == "CheckedChanged") name = "IsCheckedChanged";
                    else if (name == "SelectedIndexChanged" || name == "AfterSelect") name = "SelectionChanged";
                    else if (name == "Scroll" && type == "Slider") name = "ValueChanged";
                    else if (name == "LinkClicked" && type == "HyperlinkButton") name = "Click";
                    Type t = typeof(AtlasPlot.Controls.Button).Assembly.GetType("AtlasPlot.Controls." + type);
                    if (t != null && t.GetEvent(name) != null) Result.Events.Add(new[] { n.Field, name, e[1] });
                    else Result.Report.Add(c.Field + "." + e[0] + " → " + e[1] + ": a " + type + " has no such event: copy what " + e[1] + " does by hand");
                }
            }

            private static string Prop(W c, string name)
            {
                string v;
                if (!c.Props.TryGetValue(name, out v)) return null;
                if (name == "Dock" || name == "Anchor" || name == "FlowDirection" || name == "Orientation")
                {
                    MatchCollection words = Regex.Matches(v, @"(?:DockStyle|AnchorStyles|FlowDirection|Orientation)\.(\w+)");
                    return words.Count == 0 ? v : string.Join(", ", words.Cast<Match>().Select(m => m.Groups[1].Value));
                }
                return v;
            }
        }

        // a value, not a control: a point, a size, a font, a padding, a color (this.ClientSize = new System.Drawing.Size(...))
        private static bool IsValue(string type)
        {
            string name = type.Substring(type.LastIndexOf('.') + 1);
            return type.StartsWith("System.Drawing.", StringComparison.Ordinal) || name == "Padding" || name == "Point" || name == "Size" || name == "SizeF" || name == "Font";
        }

        // "new System.Drawing.Point(12, 34)" or a Size: its two numbers
        private static int[] Pair(string code)
        {
            if (code == null) return null;
            Match m = Regex.Match(code, @"\(\s*(-?\d+)\s*,\s*(-?\d+)\s*\)");
            return m.Success ? new[] { int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) } : null;
        }

        private static int? Int(string code)
        {
            int v;
            return code != null && int.TryParse(code.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : (int?)null;
        }

        // a number as Windows Forms writes it: 5, 2.5F, new decimal(new int[] { 25, 0, 0, 65536 })
        private static double? Number(string code)
        {
            if (code == null) return null;
            Match d = Regex.Match(code, @"new\s+decimal\s*\(\s*new\s+int\s*\[\s*\]\s*\{\s*(-?\d+)\s*,\s*(-?\d+)\s*,\s*(-?\d+)\s*,\s*(-?\d+)\s*\}\s*\)");
            if (d.Success)
            {
                long low = long.Parse(d.Groups[1].Value, CultureInfo.InvariantCulture) & 0xFFFFFFFFL;
                int flags = int.Parse(d.Groups[4].Value, CultureInfo.InvariantCulture);
                int scale = (flags >> 16) & 0xFF;
                double v = low / Math.Pow(10, scale);
                return flags < 0 ? -v : v;
            }
            double plain;
            return double.TryParse(code.Trim().TrimEnd('F', 'f', 'D', 'd', 'M', 'm'), NumberStyles.Float, CultureInfo.InvariantCulture, out plain) ? plain : (double?)null;
        }

        // a column or row style: Percent 50 → 50*, Absolute 120 → 120, AutoSize → Auto
        private static string Length(string args)
        {
            if (args.Contains("AutoSize") || args.Trim().Length == 0) return "Auto";
            double? n = Number(CSharpText.SplitTopLevel(args, ',').Last());
            if (args.Contains("Percent")) return (n ?? 1).ToString("0.##", CultureInfo.InvariantCulture) + "*";
            if (args.Contains("Absolute")) return (n ?? 0).ToString("0.##", CultureInfo.InvariantCulture);
            return "*";
        }

        private static string Shorten(string s)
        {
            s = Regex.Replace(s, @"\s+", " ");
            return s.Length > 90 ? s.Substring(0, 90) + "..." : s;
        }
    }
}
