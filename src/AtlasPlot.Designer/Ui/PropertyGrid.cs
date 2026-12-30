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
        // as Visual Studio's grid of properties: rows of 22, a strip at the left, the groups in bands that fold, the names
        // and the values in two columns with lines between them and a line that moves between the columns
        internal const float RowHeight = 22, Gutter = 14, SplitterWidth = 5;
        private readonly Grid rows = new Grid { RowSpacing = 0, ColumnSpacing = 0 };
        private readonly TableBackdrop backdrop;
        private readonly TextBox search = new TextBox { PlaceholderText = "Search the properties", ToolTip = "Shows the properties whose name has this" };
        private readonly Button categorized = new Button("") { ToolTip = "Categorized: the properties by group", MinWidth = 0 };
        private readonly Button alphabetical = new Button("") { ToolTip = "Alphabetical: the properties by name", MinWidth = 0 };
        private readonly Button setOnly = new Button("") { ToolTip = "Only the properties the designer file sets", MinWidth = 0 };
        private readonly Button propertiesButton = new Button("") { ToolTip = "Properties", MinWidth = 0 };
        private readonly Button eventsButton = new Button("") { ToolTip = "Events", MinWidth = 0 };
        private bool showsEvents;
        private EventDescription[] events = new EventDescription[0];
        private Dictionary<string, string> handlers = new Dictionary<string, string>();
        private string selectedKey;
        private readonly HashSet<string> collapsed = new HashSet<string>();
        private readonly HashSet<string> expanded = new HashSet<string>();   // the properties of four sides open in their rows
        private string help;
        private bool filling, byName, onlySetValue;
        private float nameWidth = 130;
        private PropertyDescription[] all = new PropertyDescription[0];
        private ItemsDescription shownItems;
        private GridSplitter splitter;

        /// <summary>An empty grid.</summary>
        public PropertyGrid()
        {
            backdrop = new TableBackdrop(this);
            var tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
            foreach (Button b in new[] { categorized, alphabetical, propertiesButton, eventsButton, setOnly })
            {
                b.IconSize = 16; b.Width = 28; b.Height = 26;
                if (b == propertiesButton || b == setOnly) tools.Children.Add(new TextBlock("") { Width = 7 });   // a gap between the kinds of buttons
                tools.Children.Add(b);
            }
            categorized.Click += (s, e) => ByName = false;
            alphabetical.Click += (s, e) => ByName = true;
            setOnly.Click += (s, e) => OnlySet = !OnlySet;
            propertiesButton.Click += (s, e) => ShowsEvents = false;
            eventsButton.Click += (s, e) => ShowsEvents = true;
            var bar = new DockPanel { Margin = new Thickness(4, 2, 4, 3) };
            DockPanel.SetDock(tools, Dock.Left);
            search.Margin = new Thickness(6, 0, 0, 0);
            bar.Children.Add(tools);
            bar.Children.Add(search);
            search.TextChanged += (s, e) => Refill();
            search.Submitted += (s, e) => EditFound();
            var stack = new StackPanel();
            stack.Children.Add(bar);
            stack.Children.Add(rows);
            Content = stack;
            LookTools();
        }

        /// <summary>Only the properties whose name (or group) has this text are shown; empty: all.</summary>
        public string Filter { get { return search.Text ?? ""; } set { search.Text = value ?? ""; } }

        /// <summary>True to list the properties by name, with no groups (Alphabetical); false: by group (Categorized).</summary>
        public bool ByName { get { return byName; } set { if (byName == value) return; byName = value; LookTools(); Refill(); } }

        /// <summary>True to show only the properties the designer file sets.</summary>
        public bool OnlySet { get { return onlySetValue; } set { if (onlySetValue == value) return; onlySetValue = value; LookTools(); Refill(); } }

        /// <summary>A row the view gives the table (the values the panel of the control keeps: Grid.Row, the edges of a canvas...).</summary>
        public sealed class ExtraRow
        {
            /// <summary>The band it goes under.</summary>
            public string Group { get; set; }

            /// <summary>Its name, at the left.</summary>
            public string Name { get; set; }

            /// <summary>Its value, edited in the cell at the right.</summary>
            public FigureElement Editor { get; set; }

            /// <summary>The file sets it: its value in bold.</summary>
            public bool IsSet { get; set; }

            /// <summary>What it is, for the description under the table.</summary>
            public string Help { get; set; }
        }

        private List<ExtraRow> extras = new List<ExtraRow>();

        /// <summary>Rows of the view, first in the table, in their bands (empty: none).</summary>
        public void ShowExtras(IEnumerable<ExtraRow> list)
        {
            extras = (list ?? new ExtraRow[0]).ToList();
            if (!showsEvents) Refill();
        }

        /// <summary>The rows of the view shown.</summary>
        public IReadOnlyList<ExtraRow> Extras { get { return extras; } }

        /// <summary>True: the events of the control (their handlers), as Visual Studio's button with the lightning; false: its properties.</summary>
        public bool ShowsEvents
        {
            get { return showsEvents; }
            set
            {
                if (showsEvents == value) return;
                showsEvents = value;
                SetHelp(null, null);   // the help of a property is not the help of an event
                LookTools();
                Refill();
                if (ShowsEventsChanged != null) ShowsEventsChanged(this, EventArgs.Empty);
            }
        }

        /// <summary>Raised when <see cref="ShowsEvents"/> changes.</summary>
        public event EventHandler ShowsEventsChanged;

        /// <summary>The events of the control selected, and the handlers the file gives them (by the name of the event).</summary>
        public void ShowEvents(IEnumerable<EventDescription> list, IDictionary<string, string> given)
        {
            events = (list ?? new EventDescription[0]).ToArray();
            handlers = given != null ? new Dictionary<string, string>(given) : new Dictionary<string, string>();
            if (showsEvents) Refill();
        }

        /// <summary>Called with an event and the name of its handler typed (empty: none).</summary>
        public Action<string, string> EventCommit { get; set; }

        /// <summary>Called with an event whose name was double-clicked: its handler written if it has none, and shown.</summary>
        public Action<string> EventGoTo { get; set; }

        /// <summary>The event of the row selected, or null.</summary>
        public string SelectedEvent { get { return selectedKey != null && selectedKey.StartsWith("event:", StringComparison.Ordinal) ? selectedKey.Substring(6) : null; } }

        // the group Visual Studio would give an event, by its name
        internal static string EventGroup(string name)
        {
            if (name.StartsWith("Pointer", StringComparison.Ordinal) || name.StartsWith("Mouse", StringComparison.Ordinal) || name.Contains("Click") || name.StartsWith("Tapped", StringComparison.Ordinal) || name.StartsWith("DoubleTapped", StringComparison.Ordinal) || name.Contains("Wheel")) return "Mouse";
            if (name.StartsWith("Key", StringComparison.Ordinal) || name.StartsWith("Text", StringComparison.Ordinal) && name.Contains("Input")) return "Keyboard";
            if (name.Contains("Focus")) return "Focus";
            if (name.StartsWith("Drag", StringComparison.Ordinal) || name.StartsWith("Drop", StringComparison.Ordinal)) return "Drag and drop";
            if (name.EndsWith("Changed", StringComparison.Ordinal)) return "Property changed";
            return "Action";
        }

        /// <summary>The width of the column of the names (the line between the columns moves it).</summary>
        public float NameWidth { get { return nameWidth; } set { nameWidth = Math.Max(40, value); Refill(); } }

        /// <summary>The groups folded: their properties hidden under their band.</summary>
        public ICollection<string> Collapsed { get { return collapsed; } }

        /// <summary>Folds a group, or unfolds it.</summary>
        public void ToggleGroup(string group)
        {
            if (!collapsed.Remove(group)) collapsed.Add(group);
            Refill();
        }

        /// <summary>Opens the rows of the four sides of a margin or a padding under it, or closes them.</summary>
        public void ToggleExpanded(string property)
        {
            if (!expanded.Remove(property)) expanded.Add(property);
            Refill();
        }

        /// <summary>The properties whose four sides show in rows under them.</summary>
        public ICollection<string> Expanded { get { return expanded; } }

        /// <summary>The property of the row selected (a click on its name, or its value edited), or null.</summary>
        public PropertyDescription SelectedProperty { get; private set; }

        /// <summary>What the property under the mouse, or being edited, is: its description and type, for a line under the grid.</summary>
        public string Help { get { return help; } }

        /// <summary>Raised when <see cref="Help"/> changes.</summary>
        public event EventHandler HelpChanged;

        /// <summary>The buttons of the bar again, in the colors and icons of the theme now (it changed).</summary>
        internal void Relook() { LookTools(); search.Invalidate(); }

        // the buttons of the bar, for the self-test
        internal Button PropertiesButton { get { return propertiesButton; } }
        internal Button EventsButton { get { return eventsButton; } }
        internal Button[] ToolButtons { get { return new[] { categorized, alphabetical, propertiesButton, eventsButton, setOnly }; } }

        /// <summary>True when the element is one of the editors of the table or its search: what is typed there is still the user's.</summary>
        internal bool Holds(FigureElement e)
        {
            for (FigureElement x = e; x != null; x = x.Parent)
                if (x == rows || x == search) return true;
            return false;
        }

        // the text box of a property in the table, for the self-test (null: none)
        internal TextBox EditorOf(string property)
        {
            var open = new Stack<FigureElement>();
            open.Push(rows);
            while (open.Count > 0)
            {
                FigureElement e = open.Pop();
                var box = e as TextBox;
                if (box != null && box.ToolTip != null && box.ToolTip.StartsWith(property + ": ", StringComparison.Ordinal)) return box;
                var c = e as ContainerElement;
                if (c != null) foreach (FigureElement child in c.Children) open.Push(child);
            }
            return null;
        }

        // the buttons of the bar: the one of the order shown pressed, as Visual Studio's
        private void LookTools()
        {
            categorized.Icon = Fluent.Categorized;
            alphabetical.Icon = Fluent.Alphabetical;
            setOnly.Icon = Fluent.SetOnly;
            propertiesButton.Icon = Fluent.Wrench;
            eventsButton.Icon = Fluent.Lightning;
            setOnly.IsVisible = !showsEvents;
            search.PlaceholderText = showsEvents ? "Search the events" : "Search the properties";
            foreach (var b in new[] { Tuple.Create(categorized, !byName), Tuple.Create(alphabetical, byName), Tuple.Create(setOnly, onlySetValue), Tuple.Create(propertiesButton, !showsEvents), Tuple.Create(eventsButton, showsEvents) })
                b.Item1.Style = ToolStyle(b.Item2);
        }

        private static ControlStyle ToolStyle(bool on)
        {
            var st = Fluent.Dark ? ControlStyle.Dark() : ControlStyle.Light();
            ScottPlot.Color clear = new ScottPlot.Color(0, 0, 0, 0);
            st.FillColor = on ? Fluent.Selected : clear;
            st.HoverFillColor = on ? Fluent.Selected : Fluent.Dark ? new ScottPlot.Color(255, 255, 255, 25) : new ScottPlot.Color(0, 0, 0, 18);
            st.PressedFillColor = Fluent.Selected;
            st.BorderColor = on ? Fluent.Brand : clear;
            st.HoverBorderColor = st.BorderColor;
            st.CornerRadius = 3;
            st.ShadowColor = clear;
            return st;
        }

        /// <summary>The name of the property or event the help is about, for the bold line of the description under the grid.</summary>
        public string HelpTitle { get; private set; }

        /// <summary>What it is: its description, its type, its value in the file (the text under <see cref="HelpTitle"/>).</summary>
        public string HelpText { get; private set; }

        // the help of a property: its description, its name and type, its value in the file
        private void ShowHelp(PropertyDescription p)
        {
            if (p == null) { SetHelp(null, null); return; }
            SetHelp(p.DisplayName ?? p.Name, (p.Description != null ? p.Description + "\n" : "") + p.TypeName + (p.FileCode != null ? " = " + p.FileCode : " (default)"));
        }

        private void ShowHelp(EventDescription e)
        {
            string handler;
            handlers.TryGetValue(e.Name, out handler);
            SetHelp(e.Name, (e.Description != null ? e.Description + "\n" : "") + "(" + (e.HandlerParameters ?? "") + ")" + (string.IsNullOrEmpty(handler) ? "   no handler: a double click writes one" : "   handled by " + handler));
        }

        private void SetHelp(string title, string text)
        {
            string all = title == null ? null : title + ": " + text;
            if (all == help) return;
            help = all;
            HelpTitle = title;
            HelpText = text;
            if (HelpChanged != null) HelpChanged(this, EventArgs.Empty);
        }

        private void SelectRow(PropertyDescription p)
        {
            SelectedProperty = p;
            selectedKey = p == null ? null : p.Name;
            ShowHelp(p);
            backdrop.Invalidate();
        }

        private void SelectEvent(EventDescription e)
        {
            SelectedProperty = null;
            selectedKey = "event:" + e.Name;
            ShowHelp(e);
            backdrop.Invalidate();
        }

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

        /// <summary>The properties shown (those of folded groups too).</summary>
        public PropertyDescription[] Properties { get; private set; } = new PropertyDescription[0];

        /// <summary>Called with a property and the code its editor made (the default code puts it back to its default).</summary>
        public Action<PropertyDescription, string> Commit { get; set; }

        /// <summary>Called when the editor of an icon is clicked.</summary>
        public Action<PropertyDescription> IconRequested { get; set; }

        /// <summary>The commands of the view (their fields), offered by the row Command of a button, a menu item or a ribbon button.</summary>
        public Func<string[]> Commands { get; set; }

        /// <summary>Asks for a new command of the view, which the row Command of <see cref="PropertyDescription"/> then runs.</summary>
        public Action<PropertyDescription> NewCommandRequested { get; set; }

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

        // a row of the table: a band of a group, or a property (or the items of a list)
        internal sealed class TableRow
        {
            public float Height;
            public string Group;               // a band
            public bool Folded;
            public PropertyDescription Property;
            public EventDescription Event;
            public ExtraRow Extra;
            public bool Expandable, Expanded;   // a margin or a padding: its four sides in the rows under it when open
            public int Side = -1;                // a row of one side (0 left .. 3 bottom) of the property above
            public bool IsSet;
            public string Key { get { return Property != null ? Property.Name + (Side >= 0 ? "." + Side : "") : Event != null ? "event:" + Event.Name : Extra != null ? "extra:" + Extra.Group + "." + Extra.Name : null; } }
        }

        internal readonly List<TableRow> TableRows = new List<TableRow>();

        // the editors higher than a row (the pattern, its test field and what the test says), with their height
        private readonly Dictionary<FigureElement, float> editorHeights = new Dictionary<FigureElement, float>();

        // the editors of the rows shown, in their order, by the name of their property
        private readonly List<KeyValuePair<string, FigureElement>> rowEditors = new List<KeyValuePair<string, FigureElement>>();

        /// <summary>The editor of the row of <paramref name="property"/> shown (null: none), for the self-test.</summary>
        internal FigureElement RowEditor(string property) { return rowEditors.FirstOrDefault(r => r.Key == property).Value; }

        /// <summary>The text of the search box (the rows whose name has it), for the self-test.</summary>
        internal string SearchText { get { return search.Text; } set { search.Text = value ?? ""; } }

        /// <summary>Gives the keyboard to the search box of the table: a name typed shows its rows, Enter edits the first.</summary>
        public void FocusSearch()
        {
            search.Focus();
            search.SelectAll();
        }

        // Enter in the search box: the keyboard to the editor of the property named so, else of the first row shown
        private void EditFound()
        {
            string wanted = (search.Text ?? "").Trim();
            if (rowEditors.Count == 0) return;
            FigureElement editor = rowEditors.FirstOrDefault(r => string.Equals(r.Key, wanted, StringComparison.OrdinalIgnoreCase)).Value ?? rowEditors[0].Value;
            FigureElement first = FirstFocusable(editor, true) ?? FirstFocusable(editor, false);   // its text first (Pattern: the pattern, not Ready)
            if (first != null) first.Focus();
        }

        private static FigureElement FirstFocusable(FigureElement e, bool text)
        {
            if (e == null || !e.IsVisible) return null;
            if (e is Interactivity.IInputElement && e.Focusable && e.CanTakeFocus && (!text || e is TextBox || e is TextArea)) return e;
            var c = e as ContainerElement;
            if (c != null) foreach (FigureElement child in c.Children) { FigureElement found = FirstFocusable(child, text); if (found != null) return found; }
            return null;
        }

        /// <summary>Shows <paramref name="properties"/> (none: empty).</summary>
        public void Show(IEnumerable<PropertyDescription> properties, ItemsDescription items = null)
        {
            filling = true;
            try
            {
                if (rows.ColumnDefinitions.Count > 1 && rows.ColumnDefinitions[1].ActualWidth > 0 && splitter != null && splitter.IsDragging == false)
                    nameWidth = Math.Max(40, (float)rows.ColumnDefinitions[1].ActualWidth);
                all = (properties ?? new PropertyDescription[0]).ToArray();
                shownItems = items;
                if (SelectedProperty != null) SelectedProperty = all.FirstOrDefault(x => x.Name == SelectedProperty.Name);
                string filter = Filter.Trim();
                // by group ([Category]), the usual groups first, then by name; those searched for, or set
                Properties = all
                    .Where(p => filter.Length == 0 || (p.DisplayName ?? p.Name).IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 || p.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
                        || (p.Category ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                    .Where(p => !OnlySet || p.FileCode != null)
                    .OrderBy(p => ByName ? 0 : CategoryOrder(p.Category)).ThenBy(p => ByName ? "" : p.Category ?? "", StringComparer.Ordinal)
                    .ThenBy(p => p.DisplayName ?? p.Name, StringComparer.OrdinalIgnoreCase).ToArray();
                rows.Children.Clear();
                TableRows.Clear();
                rowEditors.Clear();
                editorHeights.Clear();
                rows.ColumnDefinitions = new ColumnDefinitions(Gutter.ToString(CultureInfo.InvariantCulture) + "," + Math.Round(nameWidth).ToString(CultureInfo.InvariantCulture) + "," + SplitterWidth.ToString(CultureInfo.InvariantCulture) + ",*");
                rows.Children.Add(backdrop);
                var cells = new List<Tuple<FigureElement, int, int, int>>();   // element, row, column, span
                if (showsEvents) { FillEvents(cells, filter); items = null; }   // Properties stay as they are, to be read
                // the items of a list first: they are what one edits most in it
                if (items != null)
                {
                    string shown = items.Texts.Length == 0 ? "Add items..." : items.Texts.Length + (items.Texts.Length == 1 ? " item..." : " items...");
                    var edit = new Button(shown) { ToolTip = items.Texts.Length == 0 ? "Add, remove, order and rename the items" : string.Join(", ", items.Texts.Take(8)) + (items.Texts.Length > 8 ? "..." : ""), HorizontalAlignment = HorizontalAlignment.Stretch };
                    edit.Click += (s, e) => { if (ItemsRequested != null) ItemsRequested(items); };
                    AddPropertyRow(cells, "Items", null, edit, items.Texts.Length > 0);
                }
                // the rows of the view (the values the panel keeps), first, in their bands
                if (!showsEvents)
                    foreach (IGrouping<string, ExtraRow> g in extras.Where(x => (filter.Length == 0 || x.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0) && (!OnlySet || x.IsSet)).GroupBy(x => x.Group))
                    {
                        string gname = g.Key;
                        TableRows.Add(new TableRow { Height = RowHeight, Group = gname, Folded = collapsed.Contains(gname) });
                        cells.Add(Tuple.Create((FigureElement)new TextBlock(gname) { FontWeight = FontWeight.Bold, FontSize = 12, Foreground = Fluent.Text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 0, 0) }, TableRows.Count - 1, 1, 3));
                        if (collapsed.Contains(gname)) continue;
                        foreach (ExtraRow x in g) AddExtraRow(cells, x);
                    }
                string category = null;
                foreach (PropertyDescription p in showsEvents ? new PropertyDescription[0] : Properties)
                {
                    string group = ByName ? "" : p.Category ?? "Misc";
                    if (group != category && !ByName)
                    {
                        category = group;
                        bool folded = collapsed.Contains(group);
                        TableRows.Add(new TableRow { Height = RowHeight, Group = group, Folded = folded });
                        var header = new TextBlock(group) { FontWeight = FontWeight.Bold, FontSize = 12, Foreground = Fluent.Text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 0, 0) };
                        string g = group;
                        header.PointerPressed += (s, e) => { e.Handled = true; ToggleGroup(g); };
                        cells.Add(Tuple.Create((FigureElement)header, TableRows.Count - 1, 1, 3));
                        var fold = new TextBlock("") { Height = RowHeight };   // the strip at its left folds it too
                        fold.PointerPressed += (s, e) => { e.Handled = true; ToggleGroup(g); };
                        cells.Add(Tuple.Create((FigureElement)fold, TableRows.Count - 1, 0, 1));
                    }
                    if (!ByName && collapsed.Contains(group)) continue;
                    AddPropertyRow(cells, p.DisplayName ?? p.Name, p, Editor(p), p.FileCode != null);
                }
                if (!showsEvents && Properties.Length == 0 && all.Length > 0)
                {
                    TableRows.Add(new TableRow { Height = RowHeight });
                    var none = new TextBlock(OnlySet && Filter.Trim().Length == 0 ? "Nothing set in the file" : "No property has \"" + Filter.Trim() + "\"") { Foreground = Fluent.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) };
                    cells.Add(Tuple.Create((FigureElement)none, TableRows.Count - 1, 1, 3));
                }
                var lines = new RowDefinitions();
                foreach (TableRow r in TableRows) lines.Add(new RowDefinition(new GridLength(r.Height, GridUnitType.Pixel)));
                if (lines.Count == 0) lines.Add(new RowDefinition(new GridLength(1, GridUnitType.Pixel)));
                rows.RowDefinitions = lines;
                Grid.SetRowSpan(backdrop, Math.Max(1, lines.Count));
                Grid.SetColumnSpan(backdrop, 4);
                foreach (var c in cells)
                {
                    Grid.SetRow(c.Item1, c.Item2);
                    Grid.SetColumn(c.Item1, c.Item3);
                    Grid.SetColumnSpan(c.Item1, c.Item4);
                    rows.Children.Add(c.Item1);
                }
                // the line between the names and the values: it moves
                splitter = new GridSplitter
                {
                    ResizeDirection = GridResizeDirection.Columns,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    ToolTip = "Drag: the width of the names",
                    // the line is drawn under it, broken by the bands of the groups; the splitter only shows when the mouse is on it
                    Style = new SplitterStyle { LineColor = new ScottPlot.Color(0, 0, 0, 0), HoverLineColor = Fluent.Brand, DragLineColor = Fluent.Brand, LineThickness = 1, HoverLineThickness = 2, Thickness = SplitterWidth, Grip = SplitterGrip.None },
                };
                Grid.SetColumn(splitter, 2);
                Grid.SetRowSpan(splitter, Math.Max(1, lines.Count));
                splitter.DragCompleted += (s, e) => { if (rows.ColumnDefinitions.Count > 1 && rows.ColumnDefinitions[1].ActualWidth > 0) nameWidth = (float)rows.ColumnDefinitions[1].ActualWidth; };
                if (lines.Count > 0 && TableRows.Count > 0) rows.Children.Add(splitter);
            }
            finally { filling = false; }
            Invalidate();
        }

        // the events: by group (Mouse, Keyboard, Focus...) or by name, the handler of each typed in its cell
        private void FillEvents(List<Tuple<FigureElement, int, int, int>> cells, string filter)
        {
            EventDescription[] shown = events
                .Where(e => filter.Length == 0 || e.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(e => ByName ? "" : EventGroup(e.Name), StringComparer.Ordinal)
                .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToArray();
            string category = null;
            foreach (EventDescription e in shown)
            {
                string group = ByName ? "" : EventGroup(e.Name);
                if (group != category && !ByName)
                {
                    category = group;
                    TableRows.Add(new TableRow { Height = RowHeight, Group = group, Folded = collapsed.Contains(group) });
                    cells.Add(Tuple.Create((FigureElement)new TextBlock(group) { FontWeight = FontWeight.Bold, FontSize = 12, Foreground = Fluent.Text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 0, 0) }, TableRows.Count - 1, 1, 3));
                }
                if (!ByName && collapsed.Contains(group)) continue;
                string handler;
                handlers.TryGetValue(e.Name, out handler);
                bool set = !string.IsNullOrEmpty(handler);
                TableRows.Add(new TableRow { Height = RowHeight, Event = e, IsSet = set });
                int row = TableRows.Count - 1;
                var name = new TextBlock(e.Name) { VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Foreground = Fluent.Text, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(4, 0, 4, 0) };
                var box = new TextBox { Text = handler ?? "", Height = RowHeight - 1, VerticalAlignment = VerticalAlignment.Top, ToolTip = e.Name + "(" + (e.HandlerParameters ?? "") + ")" };
                Flat(box, set);
                EventDescription ev = e;
                string shownText = box.Text;
                EventHandler commit = (s, a) =>
                {
                    string typed = (box.Text ?? "").Trim();
                    if (filling || typed == shownText) return;
                    shownText = typed;
                    if (EventCommit != null) EventCommit(ev.Name, typed);
                };
                box.Submitted += commit;
                box.LostFocus += commit;
                box.GotFocus += (s, a) => SelectEvent(ev);
                box.PointerMoved += (s, a) => ShowHelp(ev);
                name.PointerMoved += (s, a) => ShowHelp(ev);
                cells.Add(Tuple.Create((FigureElement)name, row, 1, 1));
                cells.Add(Tuple.Create((FigureElement)box, row, 3, 1));
            }
            if (shown.Length == 0 && events.Length > 0)
            {
                TableRows.Add(new TableRow { Height = RowHeight });
                cells.Add(Tuple.Create((FigureElement)new TextBlock("No event has \"" + filter + "\"") { Foreground = Fluent.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) }, TableRows.Count - 1, 1, 3));
            }
        }

        /// <summary>The handler of an event written if it has none, and shown, as a double click on its name does.</summary>
        public void GoToEvent(string eventName)
        {
            if (EventGoTo != null) EventGoTo(eventName);
        }

        // a row of the view: its name at the left, its editor at the right
        private void AddExtraRow(List<Tuple<FigureElement, int, int, int>> cells, ExtraRow x)
        {
            TableRows.Add(new TableRow { Height = RowHeight, Extra = x, IsSet = x.IsSet });
            int row = TableRows.Count - 1;
            var name = new TextBlock(x.Name) { VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Foreground = Fluent.Text, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(4, 0, 4, 0) };
            Flat(x.Editor, x.IsSet);
            x.Editor.Height = RowHeight - 1;
            x.Editor.VerticalAlignment = VerticalAlignment.Top;
            ExtraRow extra = x;
            name.PointerMoved += (s, e) => SetHelp(extra.Name, extra.Help);
            x.Editor.PointerMoved += (s, e) => SetHelp(extra.Name, extra.Help);
            x.Editor.GotFocus += (s, e) => SelectExtra(extra);
            cells.Add(Tuple.Create((FigureElement)name, row, 1, 1));
            cells.Add(Tuple.Create(x.Editor, row, 3, 1));
        }

        private void SelectExtra(ExtraRow x)
        {
            SelectedProperty = null;
            selectedKey = "extra:" + x.Group + "." + x.Name;
            SetHelp(x.Name, x.Help);
            backdrop.Invalidate();
        }

        // a row of a property: its name at the left, its value at the right (in bold when the file sets it)
        private void AddPropertyRow(List<Tuple<FigureElement, int, int, int>> cells, string title, PropertyDescription p, FigureElement editor, bool isSet)
        {
            if (p != null && editor != null) rowEditors.Add(new KeyValuePair<string, FigureElement>(p.Name, editor));
            float tall;
            float height = editor is TextArea ? 72 : editor != null && editorHeights.TryGetValue(editor, out tall) ? tall : RowHeight;
            TableRows.Add(new TableRow { Height = height, Property = p, IsSet = isSet });
            int row = TableRows.Count - 1;
            var name = new TextBlock(title)
            {
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 12,
                Foreground = Fluent.Text,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(4, 0, 4, 0),
                ToolTip = p == null ? null : (p.Description != null ? p.Description + "\n" : "") + p.Name + ": " + p.TypeName + (p.FileCode != null ? " = " + p.FileCode : " (default)"),
            };
            Flat(editor, isSet);
            if (!(editor is TextArea)) editor.Height = height - 1;
            editor.VerticalAlignment = VerticalAlignment.Top;
            if (p != null)
            {
                PropertyDescription described = p;
                name.PointerMoved += (s, e) => ShowHelp(described);
                editor.PointerMoved += (s, e) => ShowHelp(described);
                editor.GotFocus += (s, e) => SelectRow(described);
                name.PointerPressed += (s, e) =>
                {
                    SelectRow(described);
                    if (e.GetCurrentPoint(name).Properties.IsRightButtonPressed) { e.Handled = true; RowMenu(described, e.GetPosition(null)); return; }
                    // a double click on the name: the next value of a choice, as Visual Studio does
                    if (e.ClickCount == 2) { e.Handled = true; NextValue(described); }
                };
            }
            cells.Add(Tuple.Create((FigureElement)name, row, 1, 1));
            cells.Add(Tuple.Create(editor, row, 3, 1));
            // a margin or a padding: an arrow opens its four sides, a row each, as Visual Studio does
            if (p != null && p.Kind == PropertyKind.Thickness && !p.IsOwnCode && p.Editor != "Code")
            {
                TableRows[row].Expandable = true;
                TableRows[row].Expanded = expanded.Contains(p.Name);
                name.Margin = new Thickness(4, 0, 4, 0);
                if (TableRows[row].Expanded) AddSides(cells, p, isSet);
            }
        }

        private static readonly string[] SideNames = { "Left", "Top", "Right", "Bottom" };

        // the four numbers of a margin as the preview gave it ("8", "8, 4", or "8, 4, 8, 4")
        internal static string[] Sides(string text)
        {
            string[] parts = (text ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToArray();
            if (parts.Length == 1) return new[] { parts[0], parts[0], parts[0], parts[0] };
            if (parts.Length == 2) return new[] { parts[0], parts[1], parts[0], parts[1] };
            return parts.Length == 4 ? parts : new[] { "0", "0", "0", "0" };
        }

        // the rows of the sides of a margin, under it, each its number; one typed writes the four
        private void AddSides(List<Tuple<FigureElement, int, int, int>> cells, PropertyDescription p, bool isSet)
        {
            string[] now = Sides(p.ValueText);
            for (int i = 0; i < 4; i++)
            {
                int side = i;
                TableRows.Add(new TableRow { Height = RowHeight, Property = p, Side = side, IsSet = isSet });
                int row = TableRows.Count - 1;
                var name = new TextBlock(SideNames[i]) { VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Foreground = Fluent.Text, Margin = new Thickness(18, 0, 4, 0) };
                var box = new TextBox { Text = now[i], Height = RowHeight - 1, VerticalAlignment = VerticalAlignment.Top, ToolTip = p.Name + ": " + SideNames[i] };
                Flat(box, isSet);
                string shown = now[i];
                EventHandler commit = (s, e) =>
                {
                    string typed = (box.Text ?? "").Trim();
                    if (filling || typed == shown) return;
                    string[] parts = Sides(p.ValueText);
                    parts[side] = typed.Length == 0 ? "0" : typed;
                    string made;
                    try { made = CodeValues.ToCode(Thickness.Parse(string.Join(", ", parts)), typeof(Thickness), Resolver()); }
                    catch (Exception) { if (Problem != null) Problem(p.Name + " is not changed: " + typed + " is not a number"); return; }
                    shown = typed;
                    Send(p, made);
                };
                box.Submitted += commit;
                box.LostFocus += commit;
                PropertyDescription described = p;
                box.GotFocus += (s, e) => { SelectedProperty = described; selectedKey = described.Name + "." + side; SetHelp(described.Name + "." + SideNames[side], "The " + SideNames[side].ToLowerInvariant() + " side of " + described.Name + ", in pixels"); backdrop.Invalidate(); };
                cells.Add(Tuple.Create((FigureElement)name, row, 1, 1));
                cells.Add(Tuple.Create((FigureElement)box, row, 3, 1));
            }
        }

        // the menu of a row: back to the default, its value copied
        private void RowMenu(PropertyDescription p, ScottPlot.Pixel at)
        {
            if (Figure == null) return;
            var items = new List<MenuItem>
            {
                new MenuItem("Reset", () => Reset(p)) { IsEnabled = p.FileCode != null && p.DefaultCode != null },
                MenuItem.Separator(),
                new MenuItem("Copy the value", () => Copy(p.FileCode ?? p.ValueCode ?? p.ValueText ?? "")),
                new MenuItem("Copy the name", () => Copy(p.Name)),
            };
            ContextMenu.Show(Figure, items, at);
        }

        /// <summary>Called to put a text on the clipboard (Copy the value, Copy the name).</summary>
        public Action<string> CopyText { get; set; }

        private void Copy(string text) { if (CopyText != null) CopyText(text); }

        /// <summary>The next value of a choice (true and false, the names of an enum), as a double click on its name gives.</summary>
        public bool NextValue(PropertyDescription p)
        {
            if (p == null) return false;
            if (p.Kind == PropertyKind.Thickness) { ToggleExpanded(p.Name); return true; }   // a double click opens or closes the sides
            if (p.Kind == PropertyKind.Bool) { Send(p, p.ValueText == "True" ? "false" : "true"); return true; }
            if (p.Kind == PropertyKind.Enum && p.EnumNames != null && p.EnumNames.Length > 0)
            {
                int at = Array.IndexOf(p.EnumNames, p.ValueText);
                Send(p, p.EnumCodes[(at + 1) % p.EnumNames.Length]);
                return true;
            }
            return false;
        }

        // an editor as a cell: no border, no corner, the cell's color, the value in bold when the file sets it
        private static void Flat(FigureElement e, bool bold)
        {
            if (e == null) return;
            System.Reflection.PropertyInfo style = e.GetType().GetProperty("Style", typeof(ControlStyle));
            if (style != null && style.CanWrite) style.SetValue(e, CellStyle(bold), null);
            System.Reflection.PropertyInfo children = e.GetType().GetProperty("Children");
            var list = children != null ? children.GetValue(e, null) as System.Collections.IEnumerable : null;
            if (list != null) foreach (object child in list) Flat(child as FigureElement, bold);
        }

        private static ControlStyle CellStyle(bool bold)
        {
            var st = Fluent.Dark ? ControlStyle.Dark() : ControlStyle.Light();
            var clear = new ScottPlot.Color(0, 0, 0, 0);
            st.FillColor = clear;
            st.HoverFillColor = Fluent.Dark ? new ScottPlot.Color(255, 255, 255, 14) : new ScottPlot.Color(0, 0, 0, 10);
            st.PressedFillColor = st.HoverFillColor;
            st.BorderColor = clear;
            st.HoverBorderColor = clear;
            st.BorderWidth = 0;
            st.CornerRadius = 0;
            st.FieldLineColor = clear;
            st.ShadowColor = clear;
            st.TextColor = Fluent.Text;
            st.PaddingX = 5;
            st.PaddingY = 2;
            st.FontSize = 12;
            st.Bold = bold;
            return st;
        }

        /// <summary>The row of an event, in figure pixels (empty when it is not shown), for the self-test.</summary>
        public ScottPlot.PixelRect EventRowRect(string eventName)
        {
            float y = backdrop.LastRect.Top;
            foreach (TableRow r in TableRows)
            {
                if (r.Event != null && r.Event.Name == eventName) return new ScottPlot.PixelRect(backdrop.LastRect.Left, backdrop.LastRect.Right, y + r.Height, y);
                y += r.Height;
            }
            return default(ScottPlot.PixelRect);
        }

        /// <summary>The row a property is in, in figure pixels (empty when it is not shown), for the self-test.</summary>
        public ScottPlot.PixelRect RowRect(PropertyDescription p)
        {
            float y = backdrop.LastRect.Top;
            foreach (TableRow r in TableRows)
            {
                if (r.Property != null && p != null && r.Property.Name == p.Name) return new ScottPlot.PixelRect(backdrop.LastRect.Left, backdrop.LastRect.Right, y + r.Height, y);
                y += r.Height;
            }
            return default(ScottPlot.PixelRect);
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

        // what is drawn under the cells: the strip, the bands of the groups with their arrows, the lines, the row selected
        private sealed class TableBackdrop : FigureElement, AtlasPlot.Skia.ISkiaRenderable, AtlasPlot.Interactivity.IInputElement
        {
            private readonly PropertyGrid grid;
            private PropertyDescription lastPressed;
            private string lastEvent;
            private DateTime lastPress;

            public TableBackdrop(PropertyGrid grid) { this.grid = grid; }

            // the row under a point, and whether it is on the names (left of the line between the columns)
            private TableRow RowAt(ScottPlot.Pixel p, out bool onName)
            {
                onName = p.X < LastRect.Left + Gutter + (grid.rows.ColumnDefinitions.Count > 1 ? (float)grid.rows.ColumnDefinitions[1].ActualWidth : grid.nameWidth);
                float y = LastRect.Top;
                foreach (TableRow r in grid.TableRows)
                {
                    if (p.Y >= y && p.Y < y + r.Height) return r;
                    y += r.Height;
                }
                return null;
            }

            // a press on a band folds its group; on a name selects its row, twice gives the next value of a choice; a
            // right click opens the menu of the row
            public AtlasPlot.Interactivity.InputResult Execute(AtlasPlot.Interactivity.UserInputProcessor input, AtlasPlot.Interactivity.IUserAction action)
            {
                var button = action as AtlasPlot.Interactivity.IMouseButtonAction;
                if (button == null || !button.IsPressed) return AtlasPlot.Interactivity.InputResult.None;
                bool onName;
                TableRow row = RowAt(button.Pixel, out onName);
                if (row == null) return AtlasPlot.Interactivity.InputResult.None;
                if (row.Group != null)
                {
                    if (button.Button == AtlasPlot.Interactivity.MouseButton.Left) grid.ToggleGroup(row.Group);
                    return AtlasPlot.Interactivity.InputResult.Done;
                }
                if (row.Event != null)
                {
                    grid.SelectEvent(row.Event);
                    if (button.Button != AtlasPlot.Interactivity.MouseButton.Left || !onName) return AtlasPlot.Interactivity.InputResult.Done;
                    bool again = lastEvent == row.Event.Name && (action.DateTime - lastPress).TotalMilliseconds < 450;
                    lastEvent = again ? null : row.Event.Name;
                    lastPress = action.DateTime;
                    if (again) grid.GoToEvent(row.Event.Name);
                    return AtlasPlot.Interactivity.InputResult.Done;
                }
                if (row.Extra != null) { grid.SelectExtra(row.Extra); return AtlasPlot.Interactivity.InputResult.Done; }
                if (row.Property == null) return AtlasPlot.Interactivity.InputResult.None;
                // the arrow of a margin (in the strip) opens or closes its sides
                if (row.Expandable && button.Button == AtlasPlot.Interactivity.MouseButton.Left && button.Pixel.X < LastRect.Left + Gutter)
                {
                    grid.ToggleExpanded(row.Property.Name);
                    return AtlasPlot.Interactivity.InputResult.Done;
                }
                grid.SelectRow(row.Property);
                if (button.Button == AtlasPlot.Interactivity.MouseButton.Right) { grid.RowMenu(row.Property, button.Pixel); return AtlasPlot.Interactivity.InputResult.Done; }
                if (button.Button != AtlasPlot.Interactivity.MouseButton.Left || !onName) return AtlasPlot.Interactivity.InputResult.Done;
                bool twice = lastPressed != null && lastPressed.Name == row.Property.Name && (action.DateTime - lastPress).TotalMilliseconds < 450;
                lastPressed = twice ? null : row.Property;
                lastPress = action.DateTime;
                if (twice) grid.NextValue(row.Property);
                return AtlasPlot.Interactivity.InputResult.Done;
            }

            internal static ScottPlot.Color LineColor { get { return Fluent.Dark ? new ScottPlot.Color(63, 63, 70) : new ScottPlot.Color(228, 228, 228); } }
            private static ScottPlot.Color BandColor { get { return Fluent.Dark ? new ScottPlot.Color(51, 51, 55) : new ScottPlot.Color(240, 240, 240); } }
            private static ScottPlot.Color SelectedColor { get { return Fluent.Dark ? new ScottPlot.Color(0, 122, 204) : new ScottPlot.Color(0, 120, 215); } }

            private static SkiaSharp.SKColor Sk(ScottPlot.Color c) { return new SkiaSharp.SKColor(c.R, c.G, c.B, c.A); }

            public void Render(SkiaSharp.SKCanvas canvas, ScottPlot.PixelRect rect, AtlasPlot.Skia.SkiaRenderOptions options)
            {
                float y = rect.Top, gutterRight = rect.Left + Gutter, nameRight = gutterRight + (grid.rows.ColumnDefinitions.Count > 1 && grid.rows.ColumnDefinitions[1].ActualWidth > 0 ? (float)grid.rows.ColumnDefinitions[1].ActualWidth : grid.nameWidth);
                float splitMiddle = nameRight + SplitterWidth / 2;
                using (var band = new SkiaSharp.SKPaint { Color = Sk(BandColor) })
                using (var line = new SkiaSharp.SKPaint { Color = Sk(LineColor) })
                using (var selected = new SkiaSharp.SKPaint { Color = Sk(SelectedColor) })
                using (var ink = new SkiaSharp.SKPaint { Color = Sk(Fluent.Text), IsAntialias = true })
                {
                    float total = 0;
                    foreach (TableRow r in grid.TableRows) total += r.Height;
                    // the strip at the left, all down
                    canvas.DrawRect(new SkiaSharp.SKRect(rect.Left, rect.Top, gutterRight, rect.Top + total), band);
                    foreach (TableRow r in grid.TableRows)
                    {
                        var row = new SkiaSharp.SKRect(rect.Left, y, rect.Right, y + r.Height);
                        if (r.Group != null)
                        {
                            canvas.DrawRect(row, band);
                            // the arrow: down when open, right when folded
                            float cx = rect.Left + Gutter / 2 + 1, cy = row.MidY;
                            using (var arrow = new SkiaSharp.SKPath())
                            {
                                if (r.Folded) { arrow.MoveTo(cx - 2, cy - 4); arrow.LineTo(cx + 2.5f, cy); arrow.LineTo(cx - 2, cy + 4); }
                                else { arrow.MoveTo(cx - 4, cy - 2); arrow.LineTo(cx, cy + 2.5f); arrow.LineTo(cx + 4, cy - 2); }
                                arrow.Close();
                                canvas.DrawPath(arrow, ink);
                            }
                        }
                        else
                        {
                            if (r.Expandable)
                            {
                                // the arrow of a margin: right when closed, down when open, in the strip
                                float ax = rect.Left + Gutter / 2 + 1, ay = row.MidY;
                                using (var arrow = new SkiaSharp.SKPath())
                                using (var pen = new SkiaSharp.SKPaint { Color = Sk(Fluent.Muted), IsAntialias = true, Style = SkiaSharp.SKPaintStyle.Stroke, StrokeWidth = 1.2f })
                                {
                                    if (r.Expanded) { arrow.MoveTo(ax - 3.5f, ay - 1.5f); arrow.LineTo(ax, ay + 2); arrow.LineTo(ax + 3.5f, ay - 1.5f); }
                                    else { arrow.MoveTo(ax - 1.5f, ay - 3.5f); arrow.LineTo(ax + 2, ay); arrow.LineTo(ax - 1.5f, ay + 3.5f); }
                                    canvas.DrawPath(arrow, pen);
                                }
                            }
                            if (r.Key != null && r.Key == grid.selectedKey)
                                canvas.DrawRect(new SkiaSharp.SKRect(gutterRight, row.Top, splitMiddle, row.Bottom), selected);
                            canvas.DrawRect(new SkiaSharp.SKRect(splitMiddle - 0.5f, row.Top, splitMiddle + 0.5f, row.Bottom), line);
                        }
                        canvas.DrawRect(new SkiaSharp.SKRect(r.Group != null ? rect.Left : gutterRight, row.Bottom - 1, rect.Right, row.Bottom), line);
                        y += r.Height;
                    }
                }
            }
        }

        /// <summary>The editor of a property, by its kind.</summary>
        public FigureElement Editor(PropertyDescription p)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            // code the designer would not write itself (a field, a call, a style): kept and edited as code
            bool ownCode = p.IsOwnCode;
            if (p.Editor == "Code") ownCode = true;
            // the commands of the view to choose from: unless it holds code of another kind (a command of the code-behind)
            if (p.Name == "Command" && Commands != null && (p.TypeName == "ICommand" || p.TypeName == "FigureCommand") && p.Editor != "Code"
                && (p.FileCode == null || (p.FileCode.StartsWith("this.", StringComparison.Ordinal) && Commands().Contains(p.FileCode.Substring(5)))))
                return CommandEditor(p);
            if (!ownCode && p.Kind == PropertyKind.Text && p.Editor == "MultilineText") return MultilineEditor(p);
            if (!ownCode && p.Kind == PropertyKind.Text && p.Editor == "FilePath") return FileEditor(p);
            switch (ownCode ? PropertyKind.Code : p.Kind)
            {
                case PropertyKind.Bool:
                    {
                        // False and True to choose, as Visual Studio has it (a double click on the name flips it)
                        var box = new ComboBox(new[] { "False", "True" }) { SelectedIndex = p.ValueText == "True" ? 1 : 0 };
                        box.SelectionChanged += (s, e) => { if (box.SelectedIndex >= 0) Send(p, box.SelectedIndex == 1 ? "true" : "false"); };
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
                    if (p.Name == "FontName" || p.Name == "FontFamily") return FontEditor(p);
                    if (p.Name == "Pattern" && p.TypeName == "String") return PatternEditor(p);
                    if (p.Name == "AllowedCharacters" && p.TypeName == "String") return AllowedCharactersEditor(p);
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
                    return ColorEditor(p);
                case PropertyKind.Thickness:
                    return ThicknessEditor(p);
                case PropertyKind.Inlines:
                    return InlinesEditor(p);
                case PropertyKind.Uri:
                    return TextEditor(p, p.ValueText ?? "", "https://", text =>
                    {
                        if (text.Length == 0) return "null";
                        Uri uri;
                        if (!Uri.TryCreate(text, UriKind.RelativeOrAbsolute, out uri)) throw new FormatException("an address, as https://example.org");
                        return CodeValues.ToCode(uri, typeof(Uri), Resolver());
                    });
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

        /// <summary>Patterns ready to use for a TextBox: name, regular expression, message.</summary>
        internal static readonly string[][] PatternPresets =
        {
            new[] { "Whole number", @"-?\d+", "A whole number" },
            new[] { "Decimal number", @"-?\d+([.,]\d+)?", "A number, as 12.5" },
            new[] { "Postal code (Brazil)", @"\d{5}-\d{3}", "Write it as 12345-678" },
            new[] { "CPF", @"\d{3}\.\d{3}\.\d{3}-\d{2}", "Write it as 123.456.789-01" },
            new[] { "Phone (Brazil)", @"\(\d{2}\) \d{4,5}-\d{4}", "Write it as (11) 91234-5678" },
            new[] { "E-mail", @"[^@\s]+@[^@\s]+\.[^@\s]+", "An e-mail address, as ana@example.com" },
            new[] { "Date (dd/mm/yyyy)", @"(0[1-9]|[12]\d|3[01])/(0[1-9]|1[0-2])/\d{4}", "A date, as 31/12/2026" },
            new[] { "Time (hh:mm)", @"([01]\d|2[0-3]):[0-5]\d", "A time, as 09:30" },
            new[] { "Letters only", @"\p{L}+", "Letters only" },
            new[] { "Color (#RRGGBB)", @"#[0-9A-Fa-f]{6}", "A color, as #1E90FF" },
        };

        /// <summary>Sets of characters ready to use for AllowedCharacters: name, set.</summary>
        internal static readonly string[][] AllowedPresets =
        {
            new[] { "Digits", "0-9" },
            new[] { "Digits, sign and decimal point", "0-9.,-" },
            new[] { "Letters (a-z, A-Z)", "a-zA-Z" },
            new[] { "Hexadecimal", "0-9a-fA-F" },
            new[] { "Digits and phone signs", "0-9() +-" },
        };

        // a pattern: typed, or one of those ready (with its message); below, a text to test it with, and what it gives
        private FigureElement PatternEditor(PropertyDescription p)
        {
            var box = (TextBox)TextEditor(p, p.ValueText ?? "", "(a regular expression)", text => text.Length == 0 ? (p.DefaultCode ?? "null") : CSharpText.Quote(text));
            var ready = new DropDownButton("Ready") { ToolTip = "Patterns ready to use, with their message" };
            foreach (string[] preset in PatternPresets)
            {
                string[] chosen = preset;
                ready.MenuItems.Add(new MenuItem(chosen[0] + "   " + chosen[1], () =>
                {
                    Send(p, CSharpText.Quote(chosen[1]));
                    Send(new PropertyDescription { Name = "PatternMessage", Kind = PropertyKind.Text, TypeName = "String" }, CSharpText.Quote(chosen[2]));
                }));
            }
            var test = new TextBox { PlaceholderText = "Test a text", ToolTip = "A text to test the pattern with" };
            var result = new TextBlock("");
            EventHandler check = (s, e) =>
            {
                string pattern = (box.Text ?? "").Trim();
                if (pattern.Length == 0) { result.Text = ""; return; }
                try
                {
                    string error = TextBox.PatternError(TextBox.MakePattern(pattern), test.Text, null);
                    result.Text = string.IsNullOrEmpty(test.Text) ? "" : error == null ? "✓ matches" : "✗ " + error;
                }
                catch (ArgumentException x) { result.Text = "✗ " + x.Message; }
            };
            test.TextChanged += check;
            box.TextChanged += check;
            var top = new DockPanel();
            DockPanel.SetDock(ready, Dock.Right);
            top.Children.Add(ready);
            top.Children.Add(box);
            var panel = new StackPanel { Spacing = 3 };
            panel.Children.AddRange(new FigureElement[] { top, test, result });
            editorHeights[panel] = RowHeight * 3 + 8;   // three lines: the row grows to hold them, the test field is not over the next row
            return panel;
        }

        // the characters a field lets in: typed ("0-9.,-"), or one of the sets ready
        private FigureElement AllowedCharactersEditor(PropertyDescription p)
        {
            var box = (TextBox)TextEditor(p, p.ValueText ?? "", "(any)", text => text.Length == 0 ? (p.DefaultCode ?? "null") : CSharpText.Quote(text));
            var ready = new DropDownButton("Ready") { ToolTip = "Sets of characters ready to use" };
            foreach (string[] preset in AllowedPresets)
            {
                string[] chosen = preset;
                ready.MenuItems.Add(new MenuItem(chosen[0] + "   " + chosen[1], () => Send(p, CSharpText.Quote(chosen[1]))));
            }
            var row = new DockPanel();
            DockPanel.SetDock(ready, Dock.Right);
            row.Children.Add(ready);
            row.Children.Add(box);
            return row;
        }

        // a color: the box of a ColorPicker, its panel to choose it (written when the panel closes), or a code typed
        private FigureElement ColorEditor(PropertyDescription p)
        {
            ScottPlot.Color now;
            string shown = (p.ValueText ?? "").Trim();
            try { now = string.Equals(shown, "Transparent", StringComparison.OrdinalIgnoreCase) ? ScottPlot.Colors.Transparent : new ScottPlot.Color(shown.StartsWith("#", StringComparison.Ordinal) ? shown : "#" + shown); }
            catch (Exception) { now = ScottPlot.Colors.Black; }
            var picker = new ColorPicker(null, now) { IsAlphaEnabled = true, ToolTip = p.Name + ": " + p.TypeName };
            bool pending = false;
            ScottPlot.Color written = now;
            Action commit = () =>
            {
                if (filling || !pending || picker.IsDropDownOpen) return;
                pending = false;
                if (picker.Color.Equals(written)) return;
                written = picker.Color;
                Send(p, CodeValues.ToCode(picker.Color, typeof(ScottPlot.Color), Resolver()));
            };
            picker.ColorChanged += (s, e) => { if (!filling) { pending = true; commit(); } };
            picker.GotFocus += (s, e) => commit();
            picker.LostFocus += (s, e) => commit();
            picker.PointerMoved += (s, e) => commit();
            return picker;
        }

        // a margin or a padding: its four numbers typed in one cell ("8, 4, 8, 4", or "8" for the four), its sides in
        // the rows its arrow opens
        private FigureElement ThicknessEditor(PropertyDescription p)
        {
            string shownText = string.Join(", ", Sides(p.ValueText));
            return TextEditor(p, shownText, "0, 0, 0, 0", text =>
            {
                try { return CodeValues.ToCode(Thickness.Parse(text.Length == 0 ? "0" : text), typeof(Thickness), Resolver()); }
                catch (Exception) { throw new FormatException("one, two or four numbers"); }
            });
        }

        // the name of a font: typed, or one of the fonts of the system
        private FigureElement FontEditor(PropertyDescription p)
        {
            var box = new AutoCompleteBox("Font") { Text = p.ValueText ?? "", ToolTip = p.Name + ": the name of a font of the system", MaxSuggestions = 12 };
            try { box.ItemsSource.AddRange(SkiaSharp.SKFontManager.Default.FontFamilies.Distinct().OrderBy(f => f, StringComparer.OrdinalIgnoreCase)); }
            catch (Exception) { }
            string shown = box.Text;
            EventHandler commit = (s, e) =>
            {
                string typed = (box.Text ?? "").Trim();
                if (filling || typed == shown) return;
                shown = typed;
                Send(p, typed.Length == 0 ? (p.DefaultCode ?? "null") : CSharpText.Quote(typed));
            };
            box.Submitted += commit;
            box.LostFocus += commit;
            box.SelectionChanged += (s, e) => commit(s, e);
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

        /// <summary>The editor of formatted text open (null: none).</summary>
        public InlineEditor OpenInlineEditor { get; private set; }

        // the formatted text of a TextBlock: what it says, and the editor of its pieces
        private FigureElement InlinesEditor(PropertyDescription p)
        {
            var row = new DockPanel();
            var open = new Button("...") { ToolTip = "Edit the pieces of the text: bold, italic, underlined, a color, a link", Margin = new Thickness(4, 0, 0, 0) };
            DockPanel.SetDock(open, Dock.Right);
            string shown = (p.ValueText ?? "").Replace("\n", " ↵ ");
            var summary = new TextBlock(string.IsNullOrEmpty(shown) ? "(none)" : shown) { TextTrimming = TextTrimming.CharacterEllipsis, Foreground = new ScottPlot.Color(97, 97, 97) };
            open.Click += (s, e) =>
            {
                if (Figure == null) return;
                OpenInlineEditor = InlineEditor.Show(Figure, p.Pieces ?? new InlinePiece[0], p.PiecesBeyondEditor, pieces =>
                {
                    OpenInlineEditor = null;
                    string made;
                    try { made = InlineCode.Write(pieces, Resolver()) ?? p.DefaultCode ?? "null"; }
                    catch (Exception x) { if (Problem != null) Problem(p.Name + " is not changed: " + x.Message); return; }
                    Send(p, made);
                });
                OpenInlineEditor.Dialog.Closed += (s2, e2) => OpenInlineEditor = null;
            };
            row.Children.AddRange(new FigureElement[] { open, summary });
            return row;
        }

        // the commands of the view to choose from, none, or a new one
        private FigureElement CommandEditor(PropertyDescription p)
        {
            string[] commands = Commands();
            string now = p.FileCode != null && p.FileCode.StartsWith("this.", StringComparison.Ordinal) ? p.FileCode.Substring(5) : null;
            var choices = new List<string> { "(none)" };
            choices.AddRange(commands);
            if (now != null && !commands.Contains(now)) choices.Add(now + " (not in the view)");
            choices.Add("New command…");
            int at = now == null ? 0 : Array.IndexOf(commands, now) >= 0 ? Array.IndexOf(commands, now) + 1 : choices.Count - 2;
            var box = new ComboBox(choices.ToArray()) { SelectedIndex = at, ToolTip = "The command it runs: its text, icon and shortcut, where it has none of its own" };
            box.SelectionChanged += (s, e) =>
            {
                int i = box.SelectedIndex;
                if (filling || i < 0 || i == at) return;
                if (i == 0) Send(p, p.DefaultCode ?? "null");
                else if (i == choices.Count - 1) { if (NewCommandRequested != null) NewCommandRequested(p); }
                else if (i <= commands.Length) Send(p, "this." + commands[i - 1]);
            };
            return box;
        }

        private void Send(PropertyDescription p, string code)
        {
            if (filling || code == null || Commit == null) return;
            Commit(p, code);
        }
    }
}
