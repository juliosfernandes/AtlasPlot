[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Panels and docking

Panels that place what is in them (grid, dock, stack, canvas, tables), splitters that resize them, and elements anchored or docked in the figure.

Recipes on this page:

- [Anchored controls](#layout-anchored-controls)
- [A table layout](#layout-table-form)
- [A tree of panels](#layout-tree-of-panels)
- [Controls that wrap (WrapPanel)](#layout-wrapping)
- [Panes resized with a GridSplitter](#layout-splitters)
- [The look of a splitter](#layout-splitter-styles)
- [Docked elements](#layout-docked)
- [A canvas](#controls-canvas-recipe)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="layout-anchored-controls"></a>

## Anchored controls

An AnchorPlacement holds an element at given distances from edges, as WinForms anchors do: held at one edge of a direction it keeps its size, at both it stretches, at neither it is centered. Here the tool selector stays in the top left and the buttons in the top right at their own size (IDesiredSize), the slider stretches along the bottom, and the axes fills what is left. Resize the figure and nothing stretches that should not.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-anchored-controls.png" alt="Anchored controls">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-anchored-controls.png) · source: [`Layout.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Layout.cs) → `Layout.AnchoredControls`</sub>

```cs
Axes2D axes = figure.AddAxes2D(AnchorPlacement.Fill(0));
((AnchorPlacement)axes.Placement).MarginTop = 48;
((AnchorPlacement)axes.Placement).MarginBottom = 44;
double[] ys = SampleData.Sin(200, amplitude: 3);
axes.Plot.Add.Signal(ys);

var tool = new SegmentedControl("Zoom", "Pan");   // what a left drag does
tool.SelectionChanged += (sender, e) => figure.Input.DragMode = tool.SelectedIndex == 1 ? AtlasPlot.Interactivity.FigureIntent.Pan : null;
figure.Add(tool, AnchorPlacement.TopLeft(margin: 6));
var export = new Button("Export") { Style = ControlStyle.Accent() };
export.Click += (sender, e) => SampleData.Save(figure);
figure.Add(export, AnchorPlacement.TopRight(margin: 6));
var reset = new Button("Reset");
reset.Click += (sender, e) => axes.Plot.Axes.AutoScale();
var beside = AnchorPlacement.TopRight(margin: 6);
beside.MarginRight = 96;   // left of Export
figure.Add(reset, beside);
var amplitude = new Slider("Amplitude", 0, 5, 3);
amplitude.ValueChanged += (sender, e) => Array.Copy(SampleData.Sin(200, amplitude: amplitude.Value), ys, ys.Length);
figure.Add(amplitude, AnchorPlacement.Bottom(36, 6));
```

<a id="layout-table-form"></a>

## A table layout

A TableLayout sizes its columns and rows each its own way: Auto (as large as their elements want), Pixels, a Fraction of the region, or a Star share of what is left. Elements go in cells, which may span rows and columns, and fill them or sit aligned at their desired size. Here a form: a column of labels (Auto), a column of controls (200 pixels), and the plot in a Star column spanning every row.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-table-form.png" alt="A table layout">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-table-form.png) · source: [`Layout.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Layout.cs) → `Layout.TableForm`</sub>

```cs
var table = new TableLayout(
    new[] { TableSize.Auto, TableSize.Pixels(200), TableSize.Star() },
    new[] { TableSize.Auto, TableSize.Auto, TableSize.Auto, TableSize.Auto, TableSize.Auto, TableSize.Star() })
{
    ColumnSpacing = 12,
    RowSpacing = 8,
};
Axes2D axes = figure.AddAxes2D(table.Cell(0, 2, rowSpan: 6));
double[] ys = new double[300];
var line = axes.Plot.Add.Signal(ys, 0.05);
line.LineWidth = 2;

var amplitude = new Slider(null, 0, 4, 2) { ShowValue = true };
var frequency = new NumericUpDown(null, 1, 0.5, 6, 0.5) { Unit = " Hz" };
var color = new ColorPicker(null, line.Color);
var grid = new ToggleSwitch(null, true);
var style = new SegmentedControl("Line", "Points");
Action update = () =>
{
    for (int i = 0; i < ys.Length; i++) ys[i] = amplitude.Value * Math.Sin(i * 0.05 * frequency.Value);
};
amplitude.ValueChanged += (sender, e) => update();
frequency.ValueChanged += (sender, e) => update();
color.ColorChanged += (sender, e) => line.Color = color.Color;
grid.IsCheckedChanged += (sender, e) => axes.Plot.Grid.IsVisible = grid.IsChecked == true;
style.SelectionChanged += (sender, e) =>
{
    line.LineWidth = style.SelectedIndex == 0 ? 2 : 0;
    line.MaximumMarkerSize = style.SelectedIndex == 0 ? 0 : 5;
};
update();

string[] labels = { "Amplitude", "Frequency", "Color", "Grid", "Style" };
FigureElement[] controls = { amplitude, frequency, color, grid, style };
for (int r = 0; r < labels.Length; r++)
{
    figure.Add(new TextBlock(labels[r]), table.Cell(r, 0, vertical: CellAlignment.Center));
    // a toggle keeps its size; the others fill the column
    CellAlignment across = controls[r] is ToggleSwitch ? CellAlignment.Start : CellAlignment.Stretch;
    figure.Add(controls[r], table.Cell(r, 1, horizontal: across, vertical: CellAlignment.Center));
}
```

<a id="layout-tree-of-panels"></a>

## A tree of panels

Panels place what is in them, and a panel in a panel makes the tree of a user interface, as in WPF and Avalonia: figure.Content is its root and fills the figure. DockPanel puts its children along its sides and gives the last one the rest, Grid has rows and columns (Auto, pixels, or shares as 2*), StackPanel puts one after another, and Border frames one. Every element, an axes too, has Margin, Width, Height, their Min and Max, HorizontalAlignment and VerticalAlignment. The form works: its fields draw the two channels again.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-tree-of-panels.png" alt="A tree of panels">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-tree-of-panels.png) · source: [`Layout.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Layout.cs) → `Layout.TreeOfPanels`</sub>

```cs
var bar = new Border { Background = new Color(30, 41, 59), Padding = new Thickness(14, 8) };
bar.Child = new TextBlock("Two channels") { Foreground = Colors.White, FontSize = 16, FontWeight = FontWeight.Bold };
DockPanel.SetDock(bar, Dock.Top);

// a form: the labels as wide as they want, the fields what is left
var form = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto"), ColumnSpacing = 10, RowSpacing = 8 };
var name = new TextBox(null, "Signal 1");
var shape = new ComboBox("Sine", "Square") { SelectedIndex = 0 };
var points = new NumericUpDown(null, 200, 10, 1000, 10);
FigureElement[] fields = { name, shape, points };
string[] labels = { "Name", "Shape", "Points" };
for (int row = 0; row < fields.Length; row++)
{
    var label = new TextBlock(labels[row]);
    Grid.SetRow(label, row);
    Grid.SetRow(fields[row], row);
    Grid.SetColumn(fields[row], 1);
    form.Children.Add(label);
    form.Children.Add(fields[row]);
}

var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
var reset = new Button("Reset");
reset.Click += (sender, e) => { name.Text = "Signal 1"; shape.SelectedIndex = 0; points.Value = 200; };
var fit = new Button("Fit") { Style = ControlStyle.Accent() };
buttons.Children.Add(reset);
buttons.Children.Add(fit);

var settings = new StackPanel { Spacing = 14 };
settings.Children.Add(form);
settings.Children.Add(buttons);
var card = new Border
{
    Child = settings, Width = 240, Margin = 12, Padding = 14, VerticalAlignment = VerticalAlignment.Top,
    Background = new Color(248, 250, 252), BorderBrush = new Color(203, 213, 225), BorderThickness = 1, CornerRadius = 8,
};
DockPanel.SetDock(card, Dock.Left);

// the plots: the first takes twice the room of the second
var plots = new Grid { RowDefinitions = new RowDefinitions("2*,*"), RowSpacing = 6, Margin = new Thickness(0, 12, 12, 12) };
Axes2D[] channels = { new Axes2D(), new Axes2D() };
for (int row = 0; row < 2; row++)
{
    Grid.SetRow(channels[row], row);
    plots.Children.Add(channels[row]);
}

// the fields draw the channels again as they change
Action draw = () =>
{
    for (int k = 0; k < 2; k++)
    {
        double height = 3 - 2 * k;
        double[] ys = SampleData.Sin((int)points.Value, amplitude: height, phase: k);
        if (shape.SelectedItem == "Square") ys = ys.Select(y => height * Math.Sign(y)).ToArray();
        channels[k].Plot.Clear();
        channels[k].Plot.Add.Signal(ys, 200.0 / ys.Length);   // the same width with any number of points
    }
    channels[0].Plot.Title(name.Text);
};
name.TextChanged += (sender, e) => draw();
shape.SelectionChanged += (sender, e) => draw();
points.ValueChanged += (sender, e) => draw();
fit.Click += (sender, e) => { foreach (Axes2D axes in channels) axes.AutoScale(); };
draw();

var root = new DockPanel();
root.Children.Add(bar);
root.Children.Add(card);
root.Children.Add(plots);
figure.Content = root;
```

<a id="layout-wrapping"></a>

## Controls that wrap (WrapPanel)

WrapPanel puts its children one after another and goes on to a new line where the room ends, as Avalonia's: here tags and tiles in a card that is narrower than the figure. ItemSpacing is the space between two children of a line and LineSpacing between lines; ItemWidth and ItemHeight give every child the same room (the tiles), and Orientation.Vertical makes columns instead of lines. Its height is that of the lines it makes in the width it gets, so a panel below it (the plot) starts right after them.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-wrapping.png" alt="Controls that wrap (WrapPanel)">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-wrapping.png) · source: [`Layout.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Layout.cs) → `Layout.Wrapping`</sub>

```cs
var axes = new Axes2D { Height = 160 };
axes.Plot.Add.Signal(SampleData.Sin(200));
string[] names = { "sine", "square", "triangle", "sawtooth", "noise", "chirp", "pulse", "envelope", "filter", "FFT", "spectrum", "phase" };
var tags = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
foreach (string name in names)
{
    var tag = new Button(name) { Style = ControlStyle.Outline() };
    tag.Click += (sender, e) => axes.Plot.Title(name);   // a tag chosen names the plot
    tags.Children.Add(tag);
}
var tiles = new WrapPanel { ItemWidth = 96, ItemHeight = 56, ItemSpacing = 8, LineSpacing = 8 };
var colors = new[] { new Color(37, 99, 235), new Color(22, 163, 74), new Color(234, 88, 12), new Color(147, 51, 234), new Color(225, 29, 72) };
for (int i = 0; i < 5; i++)
    tiles.Children.Add(new Border { Background = colors[i], CornerRadius = 6, Child = new TextBlock("Channel " + (i + 1)) { Foreground = Colors.White, TextAlignment = TextAlignment.Center } });
var stack = new StackPanel { Spacing = 14, Margin = 12, Width = 420, HorizontalAlignment = HorizontalAlignment.Left };
stack.Children.Add(new TextBlock("Tags") { FontWeight = FontWeight.Bold });
stack.Children.Add(tags);
stack.Children.Add(new TextBlock("Channels") { FontWeight = FontWeight.Bold });
stack.Children.Add(tiles);
stack.Children.Add(axes);
figure.Content = stack;
```

<a id="layout-splitters"></a>

## Panes resized with a GridSplitter

A GridSplitter is the bar between two columns (or rows) of a Grid that the mouse drags, as in Avalonia: in a column of its own (\"220,6,*\"), it resizes the columns before and after it, within their MinWidth and MaxWidth; a column in pixels gets its new width, two shares stay shares with new weights. ResizeDirection is Columns or Rows (or decided by its shape), ResizeBehavior says which columns it resizes, the arrow keys move it and Esc undoes a drag. ShowsPreview shows a line and resizes when the button goes up. Here the left pane was made 80 pixels wider and the bottom one 40 pixels taller.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-splitters.png" alt="Panes resized with a GridSplitter">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-splitters.png) · source: [`Layout.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Layout.cs) → `Layout.Splitters`</sub>

```cs
var tree = new TreeView();
ViewItem signals = tree.Add("Signals");
foreach (string name in new[] { "Pressure", "Temperature", "Flow" }) signals.Add(name);
signals.IsExpanded = true;

var axes = new Axes2D();
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
var log = new TextBlock("Messages: a pane under the plot") { Margin = new Thickness(8) };
tree.SelectionChanged += (sender, e) => log.Text = "Selected: " + string.Join(", ", tree.SelectedItems);

// the columns: the tree (at least 120 pixels), the splitter, the rest
var root = new Grid { ColumnDefinitions = new ColumnDefinitions("220,6,*") };
root.ColumnDefinitions[0].MinWidth = 120;
var columnSplitter = new GridSplitter();   // taller than wide: it resizes columns
Grid.SetColumn(columnSplitter, 1);

// on the right, rows: the plot, a splitter, the messages
var right = new Grid { RowDefinitions = new RowDefinitions("*,6,90") };
var rowSplitter = new GridSplitter { ResizeDirection = GridResizeDirection.Rows };
Grid.SetRow(rowSplitter, 1);
Grid.SetRow(log, 2);
right.Children.Add(axes);
right.Children.Add(rowSplitter);
right.Children.Add(log);
Grid.SetColumn(right, 2);

root.Children.Add(tree);
root.Children.Add(columnSplitter);
root.Children.Add(right);
figure.Content = root;

Simulate.Move(figure.Input, new ScottPlot.Pixel(1, 1));   // lays the figure out
ScottPlot.Pixel c = columnSplitter.LastRect.Center, r = rowSplitter.LastRect.Center;
Simulate.Drag(figure.Input, c, new ScottPlot.Pixel(c.X + 80, c.Y));
Simulate.Drag(figure.Input, r, new ScottPlot.Pixel(r.X, r.Y - 40));
```

<a id="layout-splitter-styles"></a>

## The look of a splitter

GridSplitter.Style is its look: the color and the thickness of the line, others under the mouse and while it is dragged, solid or dashed, the grip in its middle (dots, lines, a bar or none) and the bar behind it. The mouse takes the whole bar, however thin the line is: its size is its column's, or Thickness when the column is Auto. SplitterStyle has presets: Light, Dark and Thin. Here, from the left: the default, Thin with the mouse over it, a dashed line with a handle, and a colored bar with lines.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-splitter-styles.png" alt="The look of a splitter">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-splitter-styles.png) · source: [`Layout.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Layout.cs) → `Layout.SplitterStyles`</sub>

```cs
var dashed = new SplitterStyle
{
    Thickness = 12,
    LineColor = new Color(148, 163, 184), LineThickness = 2, LinePattern = ScottPlot.LinePattern.Dashed, LineMargin = 8,
    Grip = SplitterGrip.Bar, GripSize = 6, GripLength = 40, GripColor = new Color(71, 85, 105),
};
var colored = new SplitterStyle
{
    Thickness = 14,
    FillColor = new Color(224, 231, 255), LineColor = new Color(129, 140, 248), LineThickness = 8, CornerRadius = 4, LineMargin = 20,
    Grip = SplitterGrip.Lines, GripSize = 1.5f, GripLength = 20, GripCount = 5, GripColor = new Color(255, 255, 255),
};
SplitterStyle[] styles = { SplitterStyle.Light(), SplitterStyle.Thin(), dashed, colored };

// the splitters are as thick as their styles say: their columns are Auto
var root = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*,Auto,*,Auto,*,Auto,*") };
var splitters = new GridSplitter[styles.Length];
for (int i = 0; i < 9; i++)
{
    FigureElement part = i % 2 == 0
        ? (FigureElement)new TextBlock("Pane " + (i / 2 + 1)) { Margin = new Thickness(10) }
        : splitters[i / 2] = new GridSplitter { Style = styles[i / 2] };
    Grid.SetColumn(part, i);
    root.Children.Add(part);
}
figure.Content = root;

Simulate.Move(figure.Input, new ScottPlot.Pixel(1, 1));   // lays the figure out
Simulate.Move(figure.Input, splitters[1].LastRect.Center);
```

<a id="layout-docked"></a>

## Docked elements

A DockPlacement keeps an element along one side of the figure and takes that strip from it, as WinForms' Dock and WPF's DockPanel: the title, the axes and every other placement share what is left, so nothing covers a plot. Docked elements take their strips in the order they were added, each as thick as given or as the element wants. Here a toolbar row along the top, a side panel on the left and a status line along the bottom.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-docked.png" alt="Docked elements">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-docked.png) · source: [`Layout.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Layout.cs) → `Layout.Docked`</sub>

```cs
var top = new TextBlock("  Toolbar (docked along the top)") { FontWeight = FontWeight.Bold };
figure.Add(top, new DockPlacement(Dock.Top, 32));
var side = new ScrollViewer();
figure.Add(side, new DockPlacement(Dock.Left, 170));
side.Add(new TextBlock("Side panel") { FontWeight = FontWeight.Bold });
var grid = side.Add(new ToggleSwitch("Grid", true));
var width = side.Add(new Slider("Width", 0.5, 6, 2));
figure.Add(new TextBlock("  Status: ready (docked along the bottom)"), new DockPlacement(Dock.Bottom, 26));
figure.Title = "The axes take what is left";

Axes2D axes = figure.AddAxes2D();
var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
line.LineWidth = 2;
grid.IsCheckedChanged += (sender, e) => axes.Plot.Grid.IsVisible = grid.IsChecked == true;
width.ValueChanged += (sender, e) => line.LineWidth = (float)width.Value;
```

<a id="controls-canvas-recipe"></a>

## A canvas

Canvas puts each child at distances from its edges, as in Avalonia: Canvas.SetLeft and SetTop from the top left, SetRight and SetBottom from the other edges. A child held by its right edge stays there when the figure grows; one held by both edges of a direction and with no size of its own stretches between them (in Avalonia the left and top win). Here a title at the top left, a button at the top right, a note at the bottom right and a slider stretched along the bottom.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-canvas-recipe.png" alt="A canvas">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-canvas-recipe.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.CanvasRecipe`</sub>

```cs
var canvas = new Canvas { Background = new Color(248, 250, 252) };
var title = new TextBlock("Measurements") { FontSize = 18, FontWeight = FontWeight.Bold };
Canvas.SetLeft(title, 16);
Canvas.SetTop(title, 12);
var run = new Button("Run");
Canvas.SetRight(run, 16);
Canvas.SetTop(run, 12);
var note = new TextBlock("Held by the right and bottom edges");
Canvas.SetRight(note, 16);
Canvas.SetBottom(note, 56);
var slider = new Slider();   // held by the left and right edges, no width: it stretches
slider.ValueChanged += (sender, e) => note.Text = "Speed: " + slider.Value.ToString("0") + " %";
run.Click += (sender, e) => { slider.Value = 100; title.Text = "Running"; };
Canvas.SetLeft(slider, 16);
Canvas.SetRight(slider, 16);
Canvas.SetBottom(slider, 16);
canvas.Children.Add(title);
canvas.Children.Add(run);
canvas.Children.Add(note);
canvas.Children.Add(slider);
figure.Content = canvas;
```

---

← [Layout](layout.md) · [Cookbook index](README.md) · [Containers](containers.md) →
