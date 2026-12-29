[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Lists, trees and grids

ListBox, TreeView and DataGrid draw only the rows in view, so they hold many thousands. They share columns that resize, sort, move and hide, check boxes, icons and the selection.

Recipes on this page:

- [A long list](#controls-long-list)
- [Select several items](#controls-select-several)
- [A tree of objects with columns](#controls-object-tree)
- [The figure as a tree](#controls-figure-tree)
- [Plus and minus boxes, and lines](#controls-tree-lines)
- [The selection of a tree](#controls-tree-selection)
- [Many rows and columns](#controls-many-columns)
- [Show a node of a tree](#controls-show-node)
- [A file explorer](#controls-file-explorer)
- [Resize the columns](#controls-resize-columns)
- [Sort and reorder the columns](#controls-sort-and-reorder-columns)
- [The menu of the columns](#controls-column-menu)
- [Search and sort by several columns](#controls-search-and-sort-columns)
- [A list of columns with no header](#controls-list-without-headers)
- [Keep the columns as the user left them](#controls-keep-column-layout)
- [An editable grid](#controls-data-grid-recipe)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="controls-long-list"></a>

## A long list

Only the rows in view are drawn, so a ListBox can hold many thousands of items. Here its ItemsSource is a live list of 100 000 objects of the application (an ObservableCollection): each column shows its Binding (\"0.000\" as a StringFormat; AlignRight for numbers), the texts of a row read only when it is drawn. A run added to the collection shows at once, the selection staying on the same rows, and a run whose property changes is drawn again; SelectedValue is the object of the selected row. The wheel, a drag on the rows (a finger) or the scroll bar scroll it; with SelectionMode.Multiple, Ctrl adds an item and Shift a range. Here, in the Dark style, it was scrolled with the wheel, a range selected with Shift, then a run inserted at the top and one renamed.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-long-list.png" alt="A long list">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-long-list.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.LongList`</sub>

```cs
var random = new Random(3);
var runs = new ObservableCollection<SampleRun>();
for (int i = 0; i < 100000; i++) runs.Add(new SampleRun("run " + (i + 1), random.Next(100, 5000), random.NextDouble()));
var list = new ListBox { Style = ListStyle.Dark(), SelectionMode = SelectionMode.Multiple };
list.Columns.Add(new DataGridColumn("Name") { Binding = new Binding("Name") });
list.Columns.Add(new DataGridColumn("Steps", 90, alignRight: true) { Binding = new Binding("Steps") });
list.Columns.Add(new DataGridColumn("Error", 90, alignRight: true) { Binding = new Binding("Error") { StringFormat = "0.000" } });
list.ItemsSource = runs;
var status = new TextBlock("") { Foreground = ScottPlot.Colors.White };
list.SelectionChanged += (sender, e) => status.Text = list.SelectedValue is SampleRun ? "First selected: " + ((SampleRun)list.SelectedValue).Name : "";
figure.Add(list, new FigureRect(0.05, 0.04, 0.9, 0.84));
figure.Add(status, new FigureRect(0.05, 0.9, 0.9, 0.06));
figure.Background = Theme.Dark().Background;

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
var over = Center(list.LastRect);
for (int k = 0; k < 4; k++) input.Process(new MouseWheelDown(over));   // 4 × 3 rows down
Simulate.Click(input, Center(list.ItemRect(list.Items[14])));
input.Process(new KeyDown(Key.Shift));
Simulate.Click(input, Center(list.ItemRect(list.Items[18])));
input.Process(new KeyUp(Key.Shift));
runs.Insert(0, new SampleRun("a new run", 1200, 0.001));   // the rows move down, the same ones selected
runs[16].Name = "renamed";
Simulate.Move(input, Center(list.ItemRect(list.Items[22])));
```

<a id="controls-select-several"></a>

## Select several items

With SelectionMode.Multiple a list or a tree selects several items: Ctrl adds or removes one, Shift takes a range (Ctrl + Shift adds it), Ctrl + A takes all; Ctrl with the arrows moves without selecting and Space changes the item there. With SelectionMode.Toggle each click adds or removes one, with no key held, as a finger needs. From code: SelectedItems (or SelectedIndexes in a ListBox), Select, Unselect, SelectRange, SelectAll and UnselectAll. SelectionChanged comes once, with AddedItems and RemovedItems. Here the lines of the selected items are drawn thick; two were selected by code and a third with Ctrl.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-select-several.png" alt="Select several items">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-select-several.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.SelectSeveral`</sub>

```cs
Axes2D axes = figure.AddAxes2D(new FigureRect(0.3, 0, 0.7, 1));
var list = new ListBox { SelectionMode = SelectionMode.Multiple };
for (int i = 0; i < 6; i++)
{
    var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: i + 1));
    ViewItem item = list.Add("Signal " + (i + 1));
    item.Swatch = line.Color;
    item.Tag = line;
}
list.SelectionChanged += (sender, e) =>
{
    foreach (ViewItem item in e.AddedItems) ((ScottPlot.Plottables.Signal)item.Tag).LineWidth = 4;
    foreach (ViewItem item in e.RemovedItems) ((ScottPlot.Plottables.Signal)item.Tag).LineWidth = 1;
    axes.Plot.Title(list.SelectedItems.Count() + " selected");
    axes.Invalidate();
};
figure.Add(list, new FigureRect(0.02, 0.1, 0.26, 0.5));
figure.Add(new Button("All"), new FigureRect(0.02, 0.63, 0.12, 0.07)).Click += (sender, e) => list.SelectAll();
figure.Add(new Button("None"), new FigureRect(0.16, 0.63, 0.12, 0.07)).Click += (sender, e) => list.UnselectAll();

list.SelectedIndexes = new[] { 1, 2 };
Simulate.Move(figure.Input, new Pixel(1, 1));   // lays the figure out
Simulate.Click(figure.Input, Center(list.ItemRect(list.Items[4])), Key.Control);
```

<a id="controls-object-tree"></a>

## A tree of objects with columns

A TreeView of objects of the application: ItemsSource holds the top ones, ChildrenPath names the property with the children of each, read when its node opens (so a large or deep tree opens at once, and data that loops back on itself stops there). The columns are the same at every level, a cell empty where a class has no such property (a study has no steps); a click on a header sorts each branch by its values, numbers as numbers. Here the second study was opened and the rows sorted by their steps, fewest first.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-object-tree.png" alt="A tree of objects with columns">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-object-tree.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.ObjectTree`</sub>

```cs
var studies = new ObservableCollection<SampleStudy> { new SampleStudy("Mesh study"), new SampleStudy("Time step study") };
studies[0].Children.Add(new SampleRun("coarse", 400, 0.08));
studies[0].Children.Add(new SampleRun("fine", 3200, 0.004));
var dt = new SampleRun("dt = 0.01", 1000, 0.02);
dt.Children.Add(new SampleRun("restart at t = 5", 600, 0.019));
studies[1].Children.Add(dt);
studies[1].Children.Add(new SampleRun("dt = 0.001", 10000, 0.002));
studies[1].Children.Add(new SampleRun("dt = 0.1", 120, 0.31));

var tree = new TreeView { ChildrenPath = "Children" };
tree.Columns.Add(new DataGridColumn("Name") { Binding = new Binding("Name") });
tree.Columns.Add(new DataGridColumn("Steps", 80, alignRight: true) { Binding = new Binding("Steps") });
tree.Columns.Add(new DataGridColumn("Error", 80, alignRight: true) { Binding = new Binding("Error") { StringFormat = "0.000" } });
tree.ItemsSource = studies;
figure.Add(tree, AnchorPlacement.Fill(10));

tree.Items[1].IsExpanded = true;
tree.SortBy(tree.Columns[1], System.ComponentModel.ListSortDirection.Ascending);
```

<a id="controls-figure-tree"></a>

## The figure as a tree

A TreeView of the figure: its axes, and in each axes its plottables, with columns for the type and a check box that shows and hides each one. Nodes open and close with their arrow, a double click or the Left and Right keys; ExpandAll opens them all. ListStyle.Frosted is frosted glass over the plot.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-figure-tree.png" alt="The figure as a tree">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-figure-tree.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.FigureTree`</sub>

```cs
Axes2D plane = figure.AddAxes2D(new FigureRect(0, 0, 0.6, 0.5));
plane.Plot.Add.Signal(SampleData.Sin(100, amplitude: 2));
plane.Plot.Add.Signal(SampleData.Sin(100, amplitude: 1, phase: 1));
Axes3D space = figure.AddAxes3D(new FigureRect(0, 0.5, 1, 0.5));
space.Plot.Add.Sphere(new Coordinates3D(0, 0, 0), 1, 32, 20).LegendText = "Ball";
space.Plot.Add.Cylinder(new Coordinates3D(3, 0, -1), 0.6, 2).LegendText = "Post";

var tree = new TreeView { Style = ListStyle.Frosted() };
tree.Columns.Add(new DataGridColumn("Element"));
tree.Columns.Add(new DataGridColumn("Type", 120));
ViewItem root = tree.Add("Figure", "Figure");
int n = 0;
foreach (FigureElement element in figure.Elements)
{
    ViewItem node = root.Add("Axes " + ++n, element.GetType().Name);
    var axes2 = element as Axes2D;
    var axes3 = element as Axes3D;
    if (axes2 != null)
        foreach (ScottPlot.IPlottable p in axes2.Plot.GetPlottables())
        {
            ViewItem leaf = node.Add(p.GetType().Name.ToLowerInvariant(), p.GetType().Name);
            leaf.IsChecked = p.IsVisible;
            leaf.Tag = p;
        }
    if (axes3 != null)
        foreach (IPlottable3D p in axes3.Plot.GetPlottables())
        {
            var b = p as Plottable3DBase;
            ViewItem leaf = node.Add(b != null && b.LegendText != null ? b.LegendText : p.GetType().Name, p.GetType().Name);
            leaf.IsChecked = p.IsVisible;
            leaf.Tag = p;
        }
}
tree.ItemChecked += (sender, e) =>
{
    var p2 = e.Item.Tag as ScottPlot.IPlottable;
    var p3 = e.Item.Tag as IPlottable3D;
    if (p2 != null) p2.IsVisible = e.Item.IsChecked == true;
    if (p3 != null) p3.IsVisible = e.Item.IsChecked == true;
};
tree.ExpandAll();
figure.Add(tree, new FigureRect(0.62, 0.02, 0.36, 0.62));

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
ViewItem post = root.Items[1].Items[1];
ScottPlot.PixelRect r = tree.ItemRect(post);
Simulate.Click(input, Center(r));                                               // selects "Post"
Simulate.Click(input, new Pixel(r.Left + 8 + 2 * 16 + 16 + 8, (r.Top + r.Bottom) / 2));   // its check box: hidden
```

<a id="controls-tree-lines"></a>

## Plus and minus boxes, and lines

A tree in the classic look: ExpanderKind = PlusMinus opens and closes the nodes with a + and − box instead of an arrow, and ShowLines draws the lines that join each node to its parent (ListStyle.TreeLineColor is their color). Each works without the other: on the right, the lines with the arrows, in the dark style.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-tree-lines.png" alt="Plus and minus boxes, and lines">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-tree-lines.png) · [SVG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-tree-lines.svg) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.TreeLines`</sub>

```cs
var classic = new TreeView { ExpanderKind = TreeExpanderKind.PlusMinus, ShowLines = true };
var arrows = new TreeView { ShowLines = true, Style = ListStyle.Dark() };
foreach (TreeView tree in new[] { classic, arrows })
{
    ViewItem station = tree.Add("Weather station");
    ViewItem air = station.Add("Air");
    air.Add("Temperature");
    air.Add("Humidity").Add("Raw signal");
    station.Add("Wind").Add("Speed");
    station.Add("Rain");
    tree.Add("Archive").Add("2025");
    tree.ExpandAll();
    tree.Expand(station.Items[1], false);   // Wind is closed: a +
}
figure.Add(classic, new FigureRect(0.03, 0.05, 0.45, 0.6));
figure.Add(arrows, new FigureRect(0.52, 0.05, 0.45, 0.6));
```

<a id="controls-tree-selection"></a>

## The selection of a tree

SelectionMode says how many nodes can be selected: None, Single, Multiple (Ctrl, Shift, Ctrl + A), MultipleSameLevel (the same, all on one level of the tree) or Toggle (each click adds or removes one). SelectedItem and SelectedItems read and set the selection, SelectionChanged tells what it added and removed. With AlwaysSelected it is never emptied: Clear leaves one node. HideSelection = true highlights the selected nodes only while the tree has the keyboard focus. A list has the same properties.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-tree-selection.png" alt="The selection of a tree">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-tree-selection.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.TreeSelection`</sub>

```cs
var tree = new TreeView { SelectionMode = SelectionMode.MultipleSameLevel, ExpanderKind = TreeExpanderKind.PlusMinus, ShowLines = true };
ViewItem air = tree.Add("Air"), ground = tree.Add("Ground");
foreach (string name in new[] { "Temperature", "Humidity", "Pressure" }) air.Add(name);
ground.Add("Moisture");
tree.ExpandAll();
var status = new TextBlock();
tree.SelectionChanged += (sender, e) => status.Text = "Selected: " + string.Join(", ", tree.SelectedItems);
tree.SelectedItems = new[] { air.Items[0], air.Items[2], ground.Items[0] };
tree.AlwaysSelected = true;

var clear = new Button("Clear");
clear.Click += (sender, e) => tree.UnselectAll();
var hide = new ToggleSwitch("Hide selection");
hide.IsCheckedChanged += (sender, e) => tree.HideSelection = hide.IsChecked == true;
var mode = new ComboBox("Single", "Multiple", "MultipleSameLevel", "Toggle") { SelectedItem = "MultipleSameLevel" };
mode.SelectionChanged += (sender, e) => tree.SelectionMode = (SelectionMode)Enum.Parse(typeof(SelectionMode), mode.SelectedItem);
figure.Add(tree, new FigureRect(0.03, 0.05, 0.5, 0.5));
figure.Add(status, new FigureRect(0.03, 0.58, 0.9, 0.08));
figure.Add(clear, new FigureRect(0.6, 0.05, 0.2, 0.08));
figure.Add(hide, new FigureRect(0.6, 0.17, 0.36, 0.08));
figure.Add(mode, new FigureRect(0.6, 0.29, 0.36, 0.08));
```

<a id="controls-many-columns"></a>

## Many rows and columns

Columns that do not fit scroll sideways: with the bar at the bottom, Shift and the wheel, a drag on the rows, or from code (HorizontalScrollOffset, or ScrollIntoView with an item and a column). FrozenColumnCount keeps the first columns in place. Only the cells in sight are drawn, so thousands of rows and columns take no longer than a few. After changing the Items of a node directly (not with Add), call Invalidate, which makes the list of open nodes again. Here 200 stations of 24 readings and 365 columns, scrolled to March 1.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-many-columns.png" alt="Many rows and columns">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-many-columns.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.ManyColumns`</sub>

```cs
var tree = new TreeView { ExpanderKind = TreeExpanderKind.PlusMinus, ShowLines = true, FrozenColumnCount = 1 };
tree.Columns.Add(new DataGridColumn("Station", 150));
var day = new DateTime(2026, 1, 1);
for (int d = 0; d < 365; d++) tree.Columns.Add(new DataGridColumn(day.AddDays(d).ToString("MM/dd"), 64, alignRight: true));
for (int s = 1; s <= 200; s++)
{
    ViewItem station = tree.Add("Station " + s);
    for (int h = 0; h < 24; h++)
    {
        var values = new string[365];
        for (int d = 0; d < 365; d++) values[d] = ((s * 7 + h * 3 + d) % 40).ToString();
        station.Add(h.ToString("00") + ":00", values);
    }
}
tree.ExpandAll();
figure.Add(tree, new FigureRect(0.03, 0.05, 0.94, 0.9));
tree.ScrollIntoView(tree.Items[99].Items[12], tree.Columns[60]);
```

<a id="controls-show-node"></a>

## Show a node of a tree

ScrollIntoView makes a node visible, as EnsureVisible in Windows Forms: it expands the closed parents (ItemExpanded is raised for each) and scrolls as little as needed, leaving the selection alone. Setting SelectedItem does the same and selects the node. Here every node was closed, and the button's click showed and selected Sensor 7 of Station 12.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-show-node.png" alt="Show a node of a tree">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-show-node.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.ShowNode`</sub>

```cs
var tree = new TreeView { ExpanderKind = TreeExpanderKind.PlusMinus, ShowLines = true };
for (int s = 1; s <= 20; s++)
{
    ViewItem station = tree.Add("Station " + s);
    for (int k = 1; k <= 9; k++) station.Add("Sensor " + k);
}
ViewItem wanted = tree.Items[11].Items[6];

var show = new Button("Show");
show.Click += (sender, e) => tree.ScrollIntoView(wanted);
var select = new Button("Show and select");
select.Click += (sender, e) => tree.SelectedItem = wanted;
figure.Add(tree, new FigureRect(0.03, 0.05, 0.5, 0.7));
figure.Add(show, new FigureRect(0.6, 0.05, 0.34, 0.08));
figure.Add(select, new FigureRect(0.6, 0.17, 0.34, 0.08));

Simulate.Move(figure.Input, new Pixel(1, 1));   // lays the figure out
Simulate.Click(figure.Input, Center(select.LastRect));
```

<a id="controls-file-explorer"></a>

## A file explorer

An example only (made with no file system): a TreeView with columns, as Windows Explorer shows a folder in details view. Each ViewItem has an Icon, here SVG text, and folders also an ExpandedIcon, shown while they are open; the columns hold the metadata (date modified, type, size), sizes aligned right. A double click or the arrow opens a folder; the bar above shows the path of the selected item.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-file-explorer.png" alt="A file explorer">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-file-explorer.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.FileExplorer`</sub>

```cs
IconSource folder = IconSource.FromSvg(FolderSvg), open = IconSource.FromSvg(OpenFolderSvg);
IconSource text = FileIcon("#6B7280", "<path d='M6 15.5h8M6 17.5h6' stroke='#fff' stroke-width='1'/>");
IconSource csv = FileIcon("#16A34A", "<path d='M6 15h8M6 17.5h8M10 13.5v6' stroke='#fff' stroke-width='0.9'/>");
IconSource image = FileIcon("#7C3AED", "<path d='M5.5 19l3-3.2 2 2 2-1.6 2 2.8z' fill='#fff'/><circle cx='12.8' cy='14.8' r='1' fill='#fff'/>");
IconSource pdf = FileIcon("#DC2626", "<path d='M6 15.5h8M6 17.5h5' stroke='#fff' stroke-width='1.2'/>");
IconSource code = FileIcon("#2563EB", "<path d='M8.5 14.5l-2 2 2 2M11.5 14.5l2 2-2 2' fill='none' stroke='#fff' stroke-width='1' stroke-linecap='round' stroke-linejoin='round'/>");

var tree = new TreeView();
tree.Style.IconSize = 18;
// on a narrow screen (a phone) the other columns give way, down to their MinWidth
tree.Columns.Add(new DataGridColumn("Name") { MinWidth = 140 });
tree.Columns.Add(new DataGridColumn("Date modified", 140) { MinWidth = 84 });
tree.Columns.Add(new DataGridColumn("Type", 135) { MinWidth = 70 });
tree.Columns.Add(new DataGridColumn("Size", 85, alignRight: true) { MinWidth = 72 });

Func<ViewItem, string, string, ViewItem> dir = (parent, name, date) =>
{
    var item = new ViewItem(name, date, "File folder", "") { Icon = folder, ExpandedIcon = open };
    if (parent == null) tree.Items.Add(item); else parent.Add(item);
    return item;
};
Func<ViewItem, string, string, string, string, IconSource, ViewItem> file = (parent, name, date, type, size, icon) =>
    parent.Add(new ViewItem(name, date, type, size) { Icon = icon });

ViewItem project = dir(null, "Weather station 2026", "12/18/2026 16:42");
project.IsExpanded = true;
ViewItem data = dir(project, "Data", "12/18/2026 16:40");
data.IsExpanded = true;
ViewItem runs = dir(data, "Readings", "12/17/2026 09:15");
file(runs, "run_001.csv", "12/15/2026 10:03", "CSV file", "1,284 KB", csv);
file(runs, "run_002.csv", "12/15/2026 10:41", "CSV file", "1,311 KB", csv);
file(data, "calibration.csv", "12/12/2026 14:20", "CSV file", "48 KB", csv);
file(data, "sensors.txt", "12/10/2026 08:55", "Text document", "3 KB", text);
ViewItem figures = dir(project, "Figures", "12/18/2026 16:41");
figures.IsExpanded = true;
file(figures, "temperature_trend.png", "12/18/2026 16:41", "PNG image", "212 KB", image);
file(figures, "pressure_map.png", "12/18/2026 16:39", "PNG image", "540 KB", image);
dir(project, "Scripts", "12/16/2026 11:02").Add(new ViewItem("analysis.py", "12/16/2026 11:02", "Python file", "9 KB") { Icon = code });
file(project, "report.pdf", "12/18/2026 17:05", "PDF document", "2,906 KB", pdf);
file(project, "notes.txt", "12/14/2026 19:30", "Text document", "1 KB", text);
dir(null, "Archive", "11/30/2026 12:00").Add(new ViewItem("2025.zip", "11/30/2026 12:00", "Compressed folder", "88,120 KB") { Icon = text });

var path = new TextBlock("Weather station 2026") { FontSize = 13 };
figure.Add(path, new FigureRect(0.02, 0.01, 0.96, 0.07));
figure.Add(tree, new FigureRect(0.02, 0.08, 0.96, 0.9));

// the path of the selected item, as in the address bar
tree.SelectionChanged += (sender, e) =>
{
    var names = new System.Collections.Generic.List<string>();
    for (ViewItem item = tree.SelectedItem; item != null; item = Parent(tree, item)) names.Insert(0, item.Text);
    path.Text = string.Join("  >  ", names);   // redrawn with the click that selected it
};
tree.SelectedItem = tree.AllItems.First(i => i.Text == "temperature_trend.png");
```

<a id="controls-resize-columns"></a>

## Resize the columns

The line at a column's right end in the header can be dragged to change its width (the pointer shows a double arrow over it); a filling column (Width 0) gives or takes the room. CanUserResizeColumns = false keeps every width, DataGridColumn.CanUserResize = false keeps one, MinWidth is the narrowest one can get, and ColumnResized tells when the user changed one. Here the columns have fixed widths and the line after Name was dragged 110 pixels to the right: Name is wider, and the columns after it moved along.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-resize-columns.png" alt="Resize the columns">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-resize-columns.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.ResizeColumns`</sub>

```cs
var list = new ListBox();
list.Columns.Add(new DataGridColumn("Name", 170));
list.Columns.Add(new DataGridColumn("Value", 80, alignRight: true));
list.Columns.Add(new DataGridColumn("Unit", 70) { CanUserResize = false });   // this one keeps its width
ViewItem first = list.Add("Air temperature", "21.4", "°C");
list.Add("Relative humidity", "63", "%");
list.Add("Wind speed", "4.2", "m/s");
list.Add("Air pressure", "1013", "hPa");
figure.Add(list, new FigureRect(0.05, 0.05, 0.9, 0.5));

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
var line = new Pixel(list.CellRect(first, 1).Left, list.LastRect.Top + 12);
Simulate.Move(input, line);
Simulate.Drag(input, line, new Pixel(line.X + 110, line.Y));
```

<a id="controls-sort-and-reorder-columns"></a>

## Sort and reorder the columns

A click on a header sorts the rows by its column: ascending, then descending, then as they were, with a small arrow in the header. Numbers sort as numbers, texts as the culture compares them; a tree sorts each level under its parent, and Items keeps its order (SortBy does it from code; Sorting with Handled = true lets the application sort Items itself). A header dragged sideways puts its column at another place (DisplayIndex, ColumnReordered), the first column staying first; a line shows where it would go. A double click on the line between two headers fits the column to its content (FitColumn). CanUserSortColumns, CanUserReorderColumns and DataGridColumn.CanUserSort, CanUserReorder say no. Here the tree is sorted by size, descending, and the Kind header is being dragged before Size.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-sort-and-reorder-columns.png" alt="Sort and reorder the columns">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-sort-and-reorder-columns.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.SortAndReorderColumns`</sub>

```cs
var tree = new TreeView();
tree.Columns.Add(new DataGridColumn("Name", 190));
tree.Columns.Add(new DataGridColumn("Size (kB)", 100, alignRight: true));
tree.Columns.Add(new DataGridColumn("Kind", 110));
ViewItem results = tree.Add("results", "", "folder");
results.Add("mesh.vtk", "2048", "mesh");
results.Add("history.csv", "96", "table");
results.Add("fields.h5", "15360", "data");
results.IsExpanded = true;
ViewItem inputs = tree.Add("inputs", "", "folder");
inputs.Add("case.json", "4", "settings");
inputs.Add("geometry.stl", "880", "mesh");
inputs.IsExpanded = true;
tree.Add("readme.txt", "2", "text");
figure.Add(tree, new FigureRect(0.05, 0.05, 0.9, 0.7));

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
tree.SortBy(tree.Columns[1], System.ComponentModel.ListSortDirection.Descending);
// the Kind header pressed and dragged before Size: the line shows where it would go
ViewItem first = tree.Items[0];
float y = tree.LastRect.Top + 12;
var kind = new Pixel(tree.CellRect(first, 2).Left + 30, y);
input.Process(new LeftMouseDown(kind));
input.Process(new MouseMove(new Pixel(kind.X - 60, y)));
input.Process(new MouseMove(new Pixel(tree.CellRect(first, 1).Left + 20, y)));
```

<a id="controls-column-menu"></a>

## The menu of the columns

With two columns or more, the small button at the right end of the header (or a right click on the header) opens the menu of the columns: a check box shows or hides each one (DataGridColumn.IsVisible, ColumnVisibilityChanged; the first always shows), \"Fit the columns to their content\" makes each as wide as its widest text, and \"Restore the columns\" puts back the widths, the order and the columns given, not sorted (ResetColumns). ShowsColumnMenu = false takes the button and the menu away; OpenColumnMenu opens it from code. Here Unit was hidden and the menu is open.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-column-menu.png" alt="The menu of the columns">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-column-menu.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.ColumnMenu`</sub>

```cs
var list = new ListBox();
list.Columns.Add(new DataGridColumn("Quantity", 170));
list.Columns.Add(new DataGridColumn("Value", 90, alignRight: true));
list.Columns.Add(new DataGridColumn("Unit", 70));
list.Columns.Add(new DataGridColumn("Source", 0));
list.Add("Air temperature", "21.4", "°C", "station 1");
list.Add("Relative humidity", "63", "%", "station 1");
list.Add("Wind speed", "4.2", "m/s", "mast");
list.Add("Air pressure", "1013", "hPa", "station 2");
list.Columns[2].IsVisible = false;
figure.Add(list, new FigureRect(0.05, 0.05, 0.9, 0.45));

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
Simulate.Click(input, new Pixel(list.LastRect.Right - 12, list.LastRect.Top + 12));
```

<a id="controls-search-and-sort-columns"></a>

## Search and sort by several columns

FilterText shows only the rows with a cell that contains the text typed (the case ignored): a search box is one line, search.TextChanged += (s, e) => list.FilterText = search.Text. Filter takes a test of your own (RefreshFilter applies it again after what it looks at changed); in a tree the nodes above a match open while filtered, their IsExpanded kept. A Shift+click on a header sorts by its column after those that sort already, and a small number beside each arrow says in what order (SortColumns; SortBy(column, direction, keepOthers) from code). Items is never changed. Here the search is \"e\", the rows are sorted by team, then by age, descending.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-search-and-sort-columns.png" alt="Search and sort by several columns">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-search-and-sort-columns.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.SearchAndSortColumns`</sub>

```cs
var search = new TextBox { PlaceholderText = "Search", Text = "e" };
figure.Add(search, new FigureRect(0.05, 0.04, 0.4, 0.08));
var list = new ListBox();
list.Columns.Add(new DataGridColumn("Name", 170));
list.Columns.Add(new DataGridColumn("Team", 120));
list.Columns.Add(new DataGridColumn("Age", 80, alignRight: true));
list.Add("Helena", "Solvers", "41");
list.Add("Rafael", "Meshes", "29");
list.Add("Bruno", "Solvers", "35");
list.Add("Camila", "Meshes", "33");
list.Add("Otávio", "Plots", "52");
list.Add("Teresa", "Solvers", "27");
list.Add("Luís", "Plots", "38");
figure.Add(list, new FigureRect(0.05, 0.15, 0.9, 0.55));
search.TextChanged += (sender, e) => list.FilterText = search.Text;
list.FilterText = search.Text;
list.SortBy(list.Columns[1], System.ComponentModel.ListSortDirection.Ascending);
list.SortBy(list.Columns[2], System.ComponentModel.ListSortDirection.Descending, true);
Simulate.Move(figure.Input, new Pixel(1, 1));   // lays the figure out
```

<a id="controls-list-without-headers"></a>

## A list of columns with no header

HeadersVisibility = DataGridHeadersVisibility.None hides the headers of the columns: a list of commands with their shortcuts aligned at the right, as a palette of commands shows them, or any table whose columns speak for themselves.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-list-without-headers.png" alt="A list of columns with no header">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-list-without-headers.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.ListWithoutHeaders`</sub>

```cs
var list = new ListBox { HeadersVisibility = DataGridHeadersVisibility.None };
list.Columns.Add(new DataGridColumn("Command", 0));
list.Columns.Add(new DataGridColumn("Shortcut", 110, alignRight: true));
list.Add("File: Save", "Ctrl+S");
list.Add("File: Open", "Ctrl+O");
list.Add("Edit: Undo", "Ctrl+Z");
list.Add("Edit: Redo", "Ctrl+Y");
list.Add("View: Find a control", "Ctrl+F");
list.Select(list.Items[0]);
figure.Add(list, new FigureRect(0.1, 0.1, 0.8, 0.5));
```

<a id="controls-keep-column-layout"></a>

## Keep the columns as the user left them

SaveColumnLayout writes the widths, the order, the columns shown and the sort as one line of text, and RestoreColumnLayout puts them back, each column found by its header (columns added since keep what they have). ColumnLayoutChanged tells when the user changed any of them: the place to write the line into the settings of the application. Here the line saved from the list on the left (Value moved first after Name, Unit hidden, sorted by value) was restored in the list on the right, which has a column more.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-keep-column-layout.png" alt="Keep the columns as the user left them">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-keep-column-layout.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.KeepColumnLayout`</sub>

```cs
Func<ListBox> make = () =>
{
    var l = new ListBox();
    l.Columns.Add(new DataGridColumn("Quantity", 140));
    l.Columns.Add(new DataGridColumn("Unit", 60));
    l.Columns.Add(new DataGridColumn("Value", 70, alignRight: true));
    l.Add("Temperature", "°C", "21.4");
    l.Add("Humidity", "%", "63");
    l.Add("Pressure", "hPa", "1013");
    return l;
};
ListBox left = make();
left.Columns[2].DisplayIndex = 1;
left.Columns[1].IsVisible = false;
left.SortBy(left.Columns[2], System.ComponentModel.ListSortDirection.Descending);
string saved = left.SaveColumnLayout();   // e.g. kept in Properties.Settings.Default.Columns
figure.Add(left, new FigureRect(0.03, 0.05, 0.45, 0.45));

ListBox right = make();
right.Columns.Add(new DataGridColumn("Source", 0));
right.RestoreColumnLayout(saved);
figure.Add(right, new FigureRect(0.52, 0.05, 0.45, 0.45));
figure.Add(new TextBlock(saved) { FontSize = 11 }, new FigureRect(0.03, 0.55, 0.94, 0.08));
```

<a id="controls-data-grid-recipe"></a>

## An editable grid

DataGrid is a ListBox whose cells can be edited, each column as its type edits: a text (DataGridColumn, DataGridTextColumn) in a field over the cell; a check box (DataGridCheckBoxColumn) with one click or Space; a list (DataGridComboBoxColumn) from its options, here the values of the enum it is bound to; a number (DataGridNumericColumn) as a NumericUpDown edits it, within its Minimum and Maximum, rounded to its DecimalPlaces, ↑ and ↓ a step; a date (DataGridDateColumn) in the calendar of a CalendarDatePicker. A double click on a cell (or Enter on a row) starts the edit; Enter, Tab or a click elsewhere keeps it, Escape does not. Its ItemsSource here is a list of objects of the application: each column shows its Binding, and an edit is written to the object (a value refused shows the object's value again). Each type sorts and is found by its value, and Ctrl+C copies the rows selected. CellEditEnding can check a text first or refuse it; CellEditEnded tells it changed (here the total below follows). Columns with IsReadOnly are not edited. The start of the second run is being chosen.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-data-grid-recipe.png" alt="An editable grid">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-data-grid-recipe.png) · source: [`InputControls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/InputControls.cs) → `Controls.DataGridRecipe`</sub>

```cs
var runs = new List<SampleRun>
{
    new SampleRun("coarse", 400, 0.08) { Done = true, Method = SampleMethod.Euler, Started = new DateTime(2026, 3, 2) },
    new SampleRun("medium", 1200, 0.02) { Done = true, Method = SampleMethod.RungeKutta, Started = new DateTime(2026, 3, 9) },
    new SampleRun("fine", 3200, 0.004) { Method = SampleMethod.Adaptive, Started = new DateTime(2026, 3, 16) },
    new SampleRun("finest", 9000, 0.001) { Method = SampleMethod.Adaptive, Started = new DateTime(2026, 3, 23) },
};
var grid = new DataGrid(
    new DataGridTextColumn("Run", 110) { Binding = new Binding("Name"), IsReadOnly = true },
    new DataGridCheckBoxColumn("Done", 60) { Binding = new Binding("Done") },
    new DataGridComboBoxColumn("Method", 120) { Binding = new Binding("Method") },
    new DataGridNumericColumn("Steps", 90) { Binding = new Binding("Steps"), Minimum = 0, Maximum = 100000, Increment = 100, DecimalPlaces = 0 },
    new DataGridNumericColumn("Error", 80) { Binding = new Binding("Error"), Minimum = 0, DecimalPlaces = 3 },
    new DataGridDateColumn("Started", 0) { Binding = new Binding("Started") });
grid.ItemsSource = runs;
var total = new TextBlock("Total: " + runs.Sum(r => r.Steps) + " steps");
grid.CellEditEnded += (s, e) => total.Text = "Total: " + runs.Sum(r => r.Steps) + " steps";   // the objects have the new values
figure.Add(grid, new FigureRect(0.02, 0.02, 0.96, 0.8));
figure.Add(total, new FigureRect(0.02, 0.86, 0.96, 0.08));
Simulate.Move(figure.Input, new Pixel(1, 1));
grid.BeginEdit(grid.Items[1], 5);   // the calendar of the date
```

---

← [Buttons and inputs](controls.md) · [Cookbook index](README.md) · [Menus, bars and panels](menus.md) →
