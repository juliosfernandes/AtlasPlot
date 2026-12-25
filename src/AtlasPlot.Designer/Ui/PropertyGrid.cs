using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AtlasPlot.Controls;
using AtlasPlot.Designer.Code;

namespace AtlasPlot.Designer.Ui
{
    /// <summary>
    /// The properties of the control selected, as the preview described them: a row each, with an editor for its kind. An
    /// editor gives back C# code (never an object of the project), which the session writes in the file.
    /// </summary>
    public sealed class PropertyGrid : ScrollViewer
    {
        private readonly Grid rows = new Grid { ColumnDefinitions = new ColumnDefinitions("136,*,18"), RowSpacing = 4, ColumnSpacing = 6 };
        private readonly TextBox search = new TextBox { PlaceholderText = "Search the properties", ToolTip = "Shows the properties whose name has this" };
        private readonly CheckBox onlySet = new CheckBox("Set only") { ToolTip = "Shows only the properties the designer file sets", Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        private bool filling;
        private PropertyDescription[] all = new PropertyDescription[0];
        private ItemsDescription shownItems;

        /// <summary>An empty grid.</summary>
        public PropertyGrid()
        {
            rows.Margin = new Thickness(8, 4, 8, 8);
            var bar = new DockPanel { Margin = new Thickness(8, 4, 8, 0) };
            DockPanel.SetDock(onlySet, Dock.Right);
            bar.Children.Add(onlySet);
            bar.Children.Add(search);
            search.TextChanged += (s, e) => Refill();
            onlySet.IsCheckedChanged += (s, e) => Refill();
            var stack = new StackPanel();
            stack.Children.Add(bar);
            stack.Children.Add(rows);
            Content = stack;
        }

        /// <summary>Only the properties whose name (or group) has this text are shown; empty: all.</summary>
        public string Filter { get { return search.Text ?? ""; } set { search.Text = value ?? ""; } }

        /// <summary>True to show only the properties the designer file sets.</summary>
        public bool OnlySet { get { return onlySet.IsChecked == true; } set { onlySet.IsChecked = value; } }

        /// <summary>Puts a property back to its default (it is no longer written); false when it has no default to go back to.</summary>
        public bool Reset(PropertyDescription p)
        {
            if (p == null || p.FileCode == null || p.DefaultCode == null || Commit == null) return false;
            Commit(p, p.DefaultCode);
            return true;
        }

        private void Refill()
        {
            if (!filling) Show(all, shownItems);
        }

        /// <summary>The properties shown.</summary>
        public PropertyDescription[] Properties { get; private set; } = new PropertyDescription[0];

        /// <summary>Called with a property and the code its editor made (the default code puts it back to its default).</summary>
        public Action<PropertyDescription, string> Commit { get; set; }

        /// <summary>Called when the editor of an icon is clicked.</summary>
        public Action<PropertyDescription> IconRequested { get; set; }

        /// <summary>Called when the button of a file path is clicked, with what to do with the path chosen.</summary>
        public Action<PropertyDescription, Action<string>> FileRequested { get; set; }

        /// <summary>Called when the button of the items is clicked.</summary>
        public Action<ItemsDescription> ItemsRequested { get; set; }

        /// <summary>The editor of a list open (the items, or rows or columns), for the self-test; null when none.</summary>
        public ListEditor OpenListEditor { get; private set; }

        /// <summary>Called when an editor cannot make code of what was typed.</summary>
        public Action<string> Problem { get; set; }

        /// <summary>The names of the types, to write the code of colors and margins.</summary>
        public Func<TypeResolver> Names { get; set; }

        /// <summary>Shows <paramref name="properties"/> (none: empty).</summary>
        public void Show(IEnumerable<PropertyDescription> properties, ItemsDescription items = null)
        {
            filling = true;
            try
            {
                all = (properties ?? new PropertyDescription[0]).ToArray();
                shownItems = items;
                string filter = Filter.Trim();
                // by group ([Category]), the usual groups first, then by name; those searched for, or set
                Properties = all
                    .Where(p => filter.Length == 0 || (p.DisplayName ?? p.Name).IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 || p.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
                        || (p.Category ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                    .Where(p => !OnlySet || p.FileCode != null)
                    .OrderBy(p => CategoryOrder(p.Category)).ThenBy(p => p.Category ?? "", StringComparer.Ordinal)
                    .ThenBy(p => p.DisplayName ?? p.Name, StringComparer.Ordinal).ToArray();
                rows.Children.Clear();
                var lines = new RowDefinitions();
                string category = null;
                // the items of a list first: they are what one edits most in it
                if (items != null)
                {
                    lines.Add(new RowDefinition(GridLength.Auto));
                    var name = new TextBlock("Items") { VerticalAlignment = VerticalAlignment.Center, FontWeight = items.Texts.Length > 0 ? FontWeight.Bold : FontWeight.Normal, Foreground = Fluent.Text };
                    string shown = items.Texts.Length == 0 ? "Add items..." : items.Texts.Length + (items.Texts.Length == 1 ? " item..." : " items...");
                    var edit = new Button(shown) { ToolTip = items.Texts.Length == 0 ? "Add, remove, order and rename the items" : string.Join(", ", items.Texts.Take(8)) + (items.Texts.Length > 8 ? "..." : ""), HorizontalAlignment = HorizontalAlignment.Stretch };
                    edit.Click += (s, e) => { if (ItemsRequested != null) ItemsRequested(items); };
                    Grid.SetColumn(edit, 1);
                    rows.Children.Add(name);
                    rows.Children.Add(edit);
                }
                foreach (PropertyDescription p in Properties)
                {
                    string group = p.Category ?? "Misc";
                    if (group != category)
                    {
                        category = group;
                        int at = lines.Count;
                        lines.Add(new RowDefinition(GridLength.Auto));
                        var header = new TextBlock(group) { FontWeight = FontWeight.Bold, Foreground = Fluent.SelectedText, Margin = new Thickness(0, at == 0 ? 0 : 8, 0, 0) };
                        Grid.SetRow(header, at);
                        Grid.SetColumnSpan(header, 3);
                        rows.Children.Add(header);
                    }
                    int row = lines.Count;
                    lines.Add(new RowDefinition(GridLength.Auto));
                    var name = new TextBlock(p.DisplayName ?? p.Name)
                    {
                        VerticalAlignment = VerticalAlignment.Center,
                        Foreground = p.FileCode != null ? Fluent.Text : Fluent.Muted,
                        FontWeight = p.FileCode != null ? FontWeight.Bold : FontWeight.Normal,
                        ToolTip = (p.Description != null ? p.Description + "\n" : "") + p.Name + ": " + p.TypeName + (p.FileCode != null ? " = " + p.FileCode : " (default)"),
                    };
                    FigureElement editor = Editor(p);
                    Grid.SetRow(name, row);
                    Grid.SetRow(editor, row);
                    Grid.SetColumn(editor, 1);
                    rows.Children.Add(name);
                    rows.Children.Add(editor);
                    // set in the file, with a default: a small button puts it back
                    if (p.FileCode != null && p.DefaultCode != null)
                    {
                        PropertyDescription reset = p;
                        var back = new Button("") { Icon = Fluent.Undo, IconSize = 12, ToolTip = "Back to the default (" + p.DefaultCode + "): not written", MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
                        back.Click += (s, e) => Reset(reset);
                        Grid.SetRow(back, row);
                        Grid.SetColumn(back, 2);
                        rows.Children.Add(back);
                    }
                }
                if (Properties.Length == 0 && all.Length > 0)
                {
                    lines.Add(new RowDefinition(GridLength.Auto));
                    var none = new TextBlock(OnlySet && Filter.Trim().Length == 0 ? "Nothing set in the file" : "No property has \"" + Filter.Trim() + "\"") { Foreground = Fluent.Muted };
                    Grid.SetRow(none, lines.Count - 1);
                    Grid.SetColumnSpan(none, 3);
                    rows.Children.Add(none);
                }
                rows.RowDefinitions = lines;
            }
            finally { filling = false; }
            Invalidate();
        }

        private static int CategoryOrder(string category)
        {
            switch (category)
            {
                case "Common": return 1;
                case "Layout": return 2;
                case "Appearance": return 3;
                case "Behavior": return 4;
                case null:
                case "Misc": return 5;
                default: return 0;   // the groups of the control's own first, by name
            }
        }

        /// <summary>The editor of a property, by its kind.</summary>
        public FigureElement Editor(PropertyDescription p)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            // code the designer would not write itself (a field, a call, a style): kept and edited as code
            bool ownCode = p.IsOwnCode;
            if (p.Editor == "Code") ownCode = true;
            if (!ownCode && p.Kind == PropertyKind.Text && p.Editor == "MultilineText") return MultilineEditor(p);
            if (!ownCode && p.Kind == PropertyKind.Text && p.Editor == "FilePath") return FileEditor(p);
            switch (ownCode ? PropertyKind.Code : p.Kind)
            {
                case PropertyKind.Bool:
                    {
                        var box = new CheckBox(null, p.ValueText == "True");
                        box.IsCheckedChanged += (s, e) => Send(p, box.IsChecked == true ? "true" : "false");
                        return box;
                    }
                case PropertyKind.Enum:
                    {
                        var box = new ComboBox(p.EnumNames) { SelectedIndex = Array.IndexOf(p.EnumNames, p.ValueText) };
                        box.SelectionChanged += (s, e) => { if (box.SelectedIndex >= 0) Send(p, p.EnumCodes[box.SelectedIndex]); };
                        return box;
                    }
                case PropertyKind.Icon:
                    {
                        var choose = new Button(p.FileCode != null ? "Change..." : "Choose...") { ToolTip = p.FileCode ?? "No icon" };
                        choose.Click += (s, e) => { if (IconRequested != null) IconRequested(p); };
                        if (p.FileCode == null) return choose;
                        var clear = new Button("×") { ToolTip = "No icon" };
                        clear.Click += (s, e) => Send(p, p.DefaultCode ?? "null");
                        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
                        row.Children.AddRange(new FigureElement[] { choose, clear });
                        return row;
                    }
                case PropertyKind.Code:
                    return TextEditor(p, p.FileCode ?? p.ValueCode ?? "", "(C# code)", text => text.Length == 0 ? p.DefaultCode : text);
                case PropertyKind.Text:
                    return TextEditor(p, p.ValueText ?? "", "", text => CSharpText.Quote(text));
                case PropertyKind.Integer:
                    return TextEditor(p, p.ValueText, "0", text =>
                    {
                        long v;
                        if (!long.TryParse(text, NumberStyles.Integer, inv, out v)) throw new FormatException("a whole number");
                        return v.ToString(inv);
                    });
                case PropertyKind.Float:
                case PropertyKind.Double:
                    return TextEditor(p, p.ValueText, "0", text =>
                    {
                        double v;
                        if (!double.TryParse(text.TrimEnd('f', 'F', 'd', 'D'), NumberStyles.Float, inv, out v)) throw new FormatException("a number");
                        return p.Kind == PropertyKind.Float ? CodeValues.ToCode((float)v, typeof(float), null) : CodeValues.ToCode(v, typeof(double), null);
                    });
                case PropertyKind.Color:
                    return TextEditor(p, p.ValueText, "#RRGGBB", text => CodeValues.ToCode(string.Equals(text, "Transparent", StringComparison.OrdinalIgnoreCase) ? ScottPlot.Colors.Transparent : new ScottPlot.Color(text.StartsWith("#", StringComparison.Ordinal) ? text : "#" + text), typeof(ScottPlot.Color), Resolver()));
                case PropertyKind.Thickness:
                    return TextEditor(p, p.ValueText, "left, top, right, bottom", text => CodeValues.ToCode(Thickness.Parse(text), typeof(Thickness), Resolver()));
                case PropertyKind.Rows:
                    return SizesEditor(p, "rows", text => CodeValues.ToCode(new RowDefinitions(text), typeof(RowDefinitions), Resolver()));
                case PropertyKind.Columns:
                    return SizesEditor(p, "columns", text => CodeValues.ToCode(new ColumnDefinitions(text), typeof(ColumnDefinitions), Resolver()));
                default:
                    return new TextBlock(p.ValueText);
            }
        }

        private TypeResolver Resolver()
        {
            TypeResolver names = Names != null ? Names() : new TypeResolver(new[] { "AtlasPlot", "AtlasPlot.Controls" }, null);
            names.Added.Clear();
            return names;
        }

        // a text box: what is typed becomes code when it is submitted or left
        private FigureElement TextEditor(PropertyDescription p, string text, string placeholder, Func<string, string> code)
        {
            var box = new TextBox { Text = text ?? "", PlaceholderText = placeholder, ToolTip = p.Name + ": " + p.TypeName };
            string shown = box.Text;
            EventHandler commit = (s, e) =>
            {
                string typed = (box.Text ?? "").Trim();
                if (filling || typed == shown) return;
                shown = typed;
                string made;
                try { made = code(typed); }
                catch (Exception x) { if (Problem != null) Problem(p.Name + " is not changed: " + typed + " is not " + (x is FormatException && x.Message.StartsWith("a ", StringComparison.Ordinal) ? x.Message : "a value of " + p.TypeName)); return; }
                Send(p, made);
            };
            box.Submitted += commit;
            box.LostFocus += commit;
            return box;
        }

        // the rows or columns of a grid: typed ("Auto,120,*"), or edited one by one in a list
        private FigureElement SizesEditor(PropertyDescription p, string what, Func<string, string> code)
        {
            var row = new DockPanel();
            var open = new Button("...") { ToolTip = "Edit the " + what + " one by one", Margin = new Thickness(4, 0, 0, 0) };
            DockPanel.SetDock(open, Dock.Right);
            FigureElement box = TextEditor(p, p.ValueText, "Auto,*", code);
            open.Click += (s, e) =>
            {
                if (Figure == null) return;
                string[] now = (p.ValueText ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToArray();
                OpenListEditor = ListEditor.Show(Figure, "The " + what + " of the grid", "Auto: as tall or wide as what is in it; pixels; or a share (*) of what is left.", ListEditorKind.GridLengths, now, list =>
                {
                    OpenListEditor = null;
                    string text = string.Join(",", list);
                    string made;
                    try { made = list.Count == 0 ? (p.DefaultCode ?? code(text)) : code(text); }
                    catch (Exception x) { if (Problem != null) Problem(p.Name + " is not changed: " + x.Message); return; }
                    Send(p, made);
                });
                OpenListEditor.Dialog.Closed += (s2, e2) => OpenListEditor = null;
            };
            row.Children.AddRange(new FigureElement[] { open, box });
            return row;
        }

        /// <summary>Opens the editor of the items given (see <see cref="ItemsRequested"/>); <paramref name="done"/> gets them on OK.</summary>
        public ListEditor EditItems(ItemsDescription items, bool replacesCode, Action<List<string>> done)
        {
            if (Figure == null) return null;
            string message = replacesCode ? "These items are written with more than their texts: on OK they are written again as texts alone." : null;
            OpenListEditor = ListEditor.Show(Figure, "Items", message, ListEditorKind.Texts, items.Texts, list => { OpenListEditor = null; done(list); });
            OpenListEditor.Dialog.Closed += (s, e) => OpenListEditor = null;
            return OpenListEditor;
        }

        // a text of several lines: written when it is left
        private FigureElement MultilineEditor(PropertyDescription p)
        {
            var area = new TextArea { Text = p.ValueText ?? "", Height = 72, ToolTip = p.Name + ": several lines" };
            string shown = area.Text;
            area.LostFocus += (s, e) =>
            {
                if (filling || area.Text == shown) return;
                shown = area.Text;
                Send(p, CSharpText.Quote(area.Text.Replace("\r\n", "\n")));
            };
            return area;
        }

        // the path of a file: typed, or chosen in a dialog
        private FigureElement FileEditor(PropertyDescription p)
        {
            var row = new DockPanel();
            var browse = new Button("...") { ToolTip = "Choose a file" + (p.Filter != null ? " (" + p.Filter + ")" : "") };
            DockPanel.SetDock(browse, Dock.Right);
            FigureElement box = TextEditor(p, p.ValueText ?? "", "(path)", text => CSharpText.Quote(text));
            browse.Click += (s, e) => { if (FileRequested != null) FileRequested(p, path => Send(p, CSharpText.Quote(path))); };
            browse.Margin = new Thickness(4, 0, 0, 0);
            row.Children.AddRange(new FigureElement[] { browse, box });
            return row;
        }

        private void Send(PropertyDescription p, string code)
        {
            if (filling || code == null || Commit == null) return;
            Commit(p, code);
        }
    }
}
