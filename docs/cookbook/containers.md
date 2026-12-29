[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Containers

Elements that hold other elements: their children are placed by them, clipped to them, and hidden with them. Scroll panels, group boxes and expanders, floating windows, dialogs, and toasts.

Recipes on this page:

- [A scroll panel](#containers-scroll-panel-recipe)
- [Group boxes and expanders](#containers-expanders)
- [Tabs](#containers-tabs)
- [Tabs along the other edges](#containers-tab-placements)
- [Tabs of documents](#containers-document-tabs)
- [Floating windows](#containers-floating-windows)
- [A dialog](#containers-dialog-recipe)
- [Dropdowns in a dialog](#containers-dropdowns-in-dialog)
- [Axes in a dialog](#containers-axes-in-dialog)
- [Axes in a scroll panel](#containers-axes-in-scroll-panel)
- [Toasts](#containers-toasts-recipe)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="containers-scroll-panel-recipe"></a>

## A scroll panel

ScrollViewer stacks controls, each as wide as the panel and as high as it wants (or as given), and scrolls them when they do not fit: the wheel, a drag on the panel (a finger) or its scroll bar. Here a side panel anchored to the right, scrolled down a little.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/containers-scroll-panel-recipe.png" alt="A scroll panel">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/containers-scroll-panel-recipe.png) · source: [`Containers.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Containers.cs) → `Containers.ScrollPanelRecipe`</sub>

```cs
Axes2D axes = figure.AddAxes2D(AnchorPlacement.Fill(0));
((AnchorPlacement)axes.Placement).MarginRight = 250;
var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3).Select(y => y + 4).ToArray());
line.LegendText = "Signal";
axes.Plot.HideLegend();   // until it is asked for
var patterns = new[] { ScottPlot.LinePattern.Solid, ScottPlot.LinePattern.Dashed, ScottPlot.LinePattern.Dotted };

var panel = new ScrollViewer();
figure.Add(panel, AnchorPlacement.Right(236, 6));
panel.Add(new TextBlock("Display") { FontWeight = FontWeight.Bold });
panel.Add(new ToggleSwitch("Grid", true)).IsCheckedChanged += (sender, e) => axes.Plot.Grid.IsVisible = ((ToggleSwitch)sender).IsChecked == true;
panel.Add(new ToggleSwitch("Markers")).IsCheckedChanged += (sender, e) => line.MarkerSize = ((ToggleSwitch)sender).IsChecked == true ? 6 : 0;
panel.Add(new ToggleSwitch("Legend")).IsCheckedChanged += (sender, e) => { if (((ToggleSwitch)sender).IsChecked == true) axes.Plot.ShowLegend(); else axes.Plot.HideLegend(); };
panel.Add(new TextBlock("Line") { FontWeight = FontWeight.Bold });
panel.Add(new Slider("Width", 0.5, 6, 1.5)).ValueChanged += (sender, e) => line.LineWidth = (float)((Slider)sender).Value;
panel.Add(new ColorPicker("Color", line.Color)).ColorChanged += (sender, e) => line.Color = ((ColorPicker)sender).Color;
panel.Add(new SegmentedControl("Solid", "Dash", "Dot")).SelectionChanged += (sender, e) => line.LinePattern = patterns[((SegmentedControl)sender).SelectedIndex];
panel.Add(new TextBlock("Axes") { FontWeight = FontWeight.Bold });
panel.Add(new NumericUpDown("Top", 8, 2, 20)).ValueChanged += (sender, e) => axes.Plot.Axes.SetLimitsY(0.5, ((NumericUpDown)sender).Value);
panel.Add(new ComboBox("Linear", "Log") { SelectedIndex = 0 }).SelectionChanged += (sender, e) => axes.YScale = ((ComboBox)sender).SelectedIndex == 1 ? AxisScaleType.Log10 : AxisScaleType.Linear;
panel.Add(new Button("Autoscale") { Style = ControlStyle.Accent() }).Click += (sender, e) => axes.Plot.Axes.AutoScale();

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
Pixel over = new Pixel(panel.LastRect.Left + 40, panel.LastRect.Top + 120);
input.Process(new MouseWheelDown(over));   // scrolled down a little
```

<a id="containers-expanders"></a>

## Group boxes and expanders

GroupBox is a card with a title over the controls it stacks. Expander folds its controls away: a click on its header opens or closes it; expanders with the same Group form an accordion (opening one closes the others). Placed by their desired size (here in a ScrollViewer, or an anchor without a height) they shrink to their header when closed.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/containers-expanders.png" alt="Group boxes and expanders">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/containers-expanders.png) · source: [`Containers.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Containers.cs) → `Containers.Expanders`</sub>

```cs
Axes2D axes = figure.AddAxes2D(AnchorPlacement.Fill(0));
((AnchorPlacement)axes.Placement).MarginLeft = 270;
var signal = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3).Select(y => y + 4).ToArray());
signal.LineWidth = 2;
signal.MaximumMarkerSize = 0;

var side = new ScrollViewer { Style = PanelStyle.Light() };
side.Style.FillColor = new Color(249, 250, 251);
figure.Add(side, AnchorPlacement.Left(260, 6));

var info = side.Add(new GroupBox("Series"));
info.Add(new TextBlock("Sine, 200 points"));
var line = side.Add(new Expander("Line", isExpanded: true) { Group = "settings" });
line.Add(new Slider("Width", 0.5, 6, 2)).ValueChanged += (sender, e) => signal.LineWidth = (float)((Slider)sender).Value;
line.Add(new ColorPicker("Color", signal.Color)).ColorChanged += (sender, e) => signal.Color = ((ColorPicker)sender).Color;
var markers = side.Add(new Expander("Markers") { Group = "settings" });
var show = markers.Add(new ToggleSwitch("Show"));
var size = markers.Add(new NumericUpDown("Size", 5, 1, 20));
Action mark = () => signal.MaximumMarkerSize = show.IsChecked == true ? (float)size.Value : 0;
show.IsCheckedChanged += (sender, e) => mark();
size.ValueChanged += (sender, e) => mark();
var axesBox = side.Add(new Expander("Axes") { Group = "settings" });
axesBox.Add(new ToggleSwitch("Grid", true)).IsCheckedChanged += (sender, e) => axes.Plot.Grid.IsVisible = ((ToggleSwitch)sender).IsChecked == true;
axesBox.Add(new SegmentedControl("Linear", "Log")).SelectionChanged += (sender, e) => axes.YScale = ((SegmentedControl)sender).SelectedIndex == 1 ? AxisScaleType.Log10 : AxisScaleType.Linear;
foreach (GroupBox box in new GroupBox[] { info, line, markers, axesBox }) box.Style.ShadowColor = ScottPlot.Colors.Transparent;
```

<a id="containers-tabs"></a>

## Tabs

TabControl shows one of its pages at a time, chosen by its tabs: a click, or the arrow keys while it has the keyboard. A TabItem is a page and its tab: a Header, an Icon, and what is on the page, one Content that fills it (here an axes) or several controls stacked. SelectionChanged tells which page is shown.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/containers-tabs.png" alt="Tabs">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/containers-tabs.png) · source: [`Containers.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Containers.cs) → `Containers.Tabs`</sub>

```cs
var plot = new Axes2D();
var line = plot.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

var settings = new TabItem("Settings");
settings.Add(new ToggleSwitch("Grid", true)).IsCheckedChanged += (sender, e) => plot.Plot.Grid.IsVisible = ((ToggleSwitch)sender).IsChecked == true;
settings.Add(new Slider("Width", 0.5, 6, 1.5)).ValueChanged += (sender, e) => line.LineWidth = (float)((Slider)sender).Value;

var tabs = new TabControl(new TabItem("Signal", plot), settings, new TabItem("Spectrum") { IsEnabled = false });
tabs.SelectionChanged += (sender, e) => Console.WriteLine("page " + tabs.SelectedIndex);
figure.Content = tabs;
```

<a id="containers-tab-placements"></a>

## Tabs along the other edges

TabStripPlacement puts the tabs of a TabControl along the bottom, or in a column at the left or the right. UnderlinesTab marks the chosen one with a line instead of a box. Tabs that do not fit scroll: with the wheel, or the two arrows at their end.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/containers-tab-placements.png" alt="Tabs along the other edges">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/containers-tab-placements.png) · source: [`Containers.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Containers.cs) → `Containers.TabPlacements`</sub>

```cs
var left = new TabControl { TabStripPlacement = Dock.Left };
foreach (string name in new[] { "General", "Axes", "Legend", "Export" })
    left.Items.Add(new TabItem(name, new TextBlock(name + " settings") { Margin = new Thickness(12) }));

var many = new TabControl { UnderlinesTab = true };
for (int run = 1; run <= 12; run++) many.Items.Add(new TabItem("Run " + run, new TextBlock("Results of run " + run) { Margin = new Thickness(12) }));
many.SelectedIndex = 5;   // the tabs scroll to it

var bottom = new TabControl(new TabItem("Table"), new TabItem("Chart")) { TabStripPlacement = Dock.Bottom, SelectedIndex = 1 };

var grid = new Grid { RowDefinitions = new RowDefinitions("*,*"), ColumnDefinitions = new ColumnDefinitions("*,*"), RowSpacing = 16, ColumnSpacing = 16, Margin = new Thickness(16) };
Grid.SetColumn(bottom, 1);
Grid.SetRow(many, 1);
Grid.SetColumnSpan(many, 2);
grid.Children.AddRange(new FigureElement[] { left, bottom, many });
figure.Content = grid;
```

<a id="containers-document-tabs"></a>

## Tabs of documents

TabStyle.Documents gives a TabControl the tabs of an editor of code: square tabs on a strip, the chosen one with a line of the accent. A TabItem with CanClose has a cross (on the chosen tab and the one under the mouse; a click with the middle button and the menu of the tab close it too), and IsModified puts a dot in its place. TabClosing can keep a tab (to ask about saving it); CanReorderTabs lets a drag move a tab, and TabMoved tells of it. ToolTip is shown over a tab, Description after its header. Here the mouse is over the second tab, the third was changed.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/containers-document-tabs.png" alt="Tabs of documents">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/containers-document-tabs.png) · source: [`Containers.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Containers.cs) → `Containers.DocumentTabs`</sub>

```cs
var tabs = new TabControl { Style = TabStyle.Documents(), CanReorderTabs = true };
foreach (string name in new[] { "MainView", "SettingsView", "RunsView" })
{
    var plot = new Axes2D();
    plot.Plot.Add.Signal(SampleData.Sin(200, amplitude: 1 + name.Length % 3));
    tabs.Items.Add(new TabItem(name, plot) { CanClose = true, ToolTip = "C:\\Projects\\Demo\\Views\\" + name + ".cs" });
}
((TabItem)tabs.Items[2]).IsModified = true;
((TabItem)tabs.Items[2]).Description = "Views";
tabs.TabClosing += (sender, e) => Console.WriteLine("closing " + ((TabItem)e.Item).Header);
tabs.TabMoved += (sender, e) => Console.WriteLine("moved from " + e.OldIndex + " to " + e.NewIndex);
figure.Content = tabs;

Simulate.Move(figure.Input, new Pixel(1, 1));   // lays the figure out
PixelRect second = tabs.TabRect(tabs.Items[1]);
Simulate.Move(figure.Input, new Pixel((second.Left + second.Right) / 2, (second.Top + second.Bottom) / 2));
```

<a id="containers-floating-windows"></a>

## Floating windows

FloatingWindow is a window drawn in the figure: its title bar drags it (it stays inside the figure), its buttons collapse it to the title bar and close it, and a press brings it in front. Its controls scroll when they do not fit. Add it with figure.Add(window). Here a tool palette was dragged to the right, and a second window is collapsed.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/containers-floating-windows.png" alt="Floating windows">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/containers-floating-windows.png) · source: [`Containers.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Containers.cs) → `Containers.FloatingWindows`</sub>

```cs
Axes3D axes = figure.AddAxes3D();
var surface = axes.Plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3);
surface.ShowEdges = false;

var tools = new FloatingWindow("Tools", 20, 20, 220, 0);
FigureIntent[] drags = { FigureIntent.ZoomToRectangle, FigureIntent.Pan, FigureIntent.Rotate };   // what a left drag does
tools.Add(new SegmentedControl("Zoom", "Pan", "Rotate")).SelectionChanged += (sender, e) => figure.Input.DragMode = drags[((SegmentedControl)sender).SelectedIndex];
tools.Add(new Slider("Ambient light", 0, 1, surface.Ambient)).ValueChanged += (sender, e) => surface.Ambient = (float)((Slider)sender).Value;
tools.Add(new ToggleSwitch("Edges")).IsCheckedChanged += (sender, e) => surface.ShowEdges = ((ToggleSwitch)sender).IsChecked == true;
tools.Add(new Button("Top view")).Click += (sender, e) => axes.Plot.SetView(ViewPreset.XY);
figure.Add(tools);

var info = new FloatingWindow("Info", 20, 260, 220, 120) { IsCollapsed = true };
info.Add(new TextBlock("sin(x) · cos(y)"));
figure.Add(info);

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
var title = new Pixel(tools.LastRect.Left + 50, tools.LastRect.Top + 16);
input.Process(new MouseMove(title));
input.Process(new LeftMouseDown(title));
input.Process(new MouseMove(new Pixel(title.X + 200, title.Y + 30)));
input.Process(new MouseMove(new Pixel(title.X + 380, title.Y + 40)));
input.Process(new LeftMouseUp(new Pixel(title.X + 380, title.Y + 40)));
```

<a id="containers-dialog-recipe"></a>

## A dialog

Dialog.Show(figure, title, message, buttons) shows a modal dialog: the figure dims and takes no input; Enter presses the first button (the default), Escape closes it with no result; Closed and Result tell which. Controls added to it go between the message and the buttons. The mouse is over Save.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/containers-dialog-recipe.png" alt="A dialog">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/containers-dialog-recipe.png) · source: [`Containers.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Containers.cs) → `Containers.DialogRecipe`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
var dialog = new Dialog("Save the figure", "Choose a name and a format. The image goes to the temporary folder.", "Save", "Cancel");
var name = dialog.Add(new TextBox("Name", "figure-1"));
var format = dialog.Add(new SegmentedControl("PNG", "SVG", "PDF"));
dialog.Closed += (sender, e) =>
{
    if (dialog.Result != "Save") { axes.Plot.Title("Not saved"); return; }
    axes.Plot.Title(name.Text);
    SampleData.Save(figure, format.SelectedItem, name.Text);
};
dialog.Show(figure);

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));
ScottPlot.PixelRect r = dialog.LastRect;
Simulate.Move(input, new Pixel(r.Right - 12 - 40, r.Bottom - 12 - 16));   // over Save
```

<a id="containers-dropdowns-in-dialog"></a>

## Dropdowns in a dialog

The lists and panels that controls open (a search box's suggestions, a combo box's or a menu button's menu, the calendar of a date picker, the panel of a color picker) are drawn above the control that opened them, so they work in a dialog too, over its dimmed backdrop. Here \"te\" was typed in the search box.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/containers-dropdowns-in-dialog.png" alt="Dropdowns in a dialog">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/containers-dropdowns-in-dialog.png) · source: [`Containers.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Containers.cs) → `Containers.DropdownsInDialog`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
var dialog = new Dialog("Add a series", "Find the quantity to plot.", "Add", "Cancel");
var search = new AutoCompleteBox("Find a series…");
search.ItemsSource.AddRange(new[] { "Pressure", "Temperature", "Tension", "Torque", "Turbidity", "Velocity" });
dialog.Add(search);
dialog.Closed += (sender, e) =>
{
    if (dialog.Result != "Add") return;
    int n = axes.Plot.GetPlottables().Count();
    axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3, phase: n)).LegendText = search.Text;
    axes.Plot.ShowLegend();
};
dialog.Show(figure);

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));
Simulate.Click(input, new Pixel(search.LastRect.HorizontalCenter, search.LastRect.VerticalCenter));
input.Process(new TextInput("t"));
input.Process(new TextInput("e"));
```

<a id="containers-axes-in-dialog"></a>

## Axes in a dialog

A 2D or 3D axes is an element like a button: Add it to a dialog, a panel, a group box or a window (240 pixels high unless given a height, AxesHeight). It pans, zooms and turns with the mouse there as anywhere, above the dialog's backdrop, and what it holds (a view cube, its shapes) goes with it, even when added before the dialog is shown. Here the wheel zoomed the 2D axes.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/containers-axes-in-dialog.png" alt="Axes in a dialog">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/containers-axes-in-dialog.png) · source: [`Containers.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Containers.cs) → `Containers.AxesInDialog`</sub>

```cs
Axes2D back = figure.AddAxes2D();
back.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

var dialog = new Dialog("Compare the views", null, "Close") { PreferredWidth = 520 };
Axes2D flat = dialog.Add(new Axes2D(), 150);
flat.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
Axes3D surface = dialog.Add(new Axes3D(), 190);
surface.Plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3);
ViewCube.AddTo(surface, 70);   // before the dialog is shown: it joins with the axes
dialog.Show(figure);

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
var center = new Pixel(flat.LastRect.HorizontalCenter, flat.LastRect.VerticalCenter);
Simulate.Move(input, center);
input.Process(new MouseWheelUp(center));
input.Process(new MouseWheelUp(center));
```

<a id="containers-axes-in-scroll-panel"></a>

## Axes in a scroll panel

Axes in a scroll panel scroll with it and are cut at its edges, with everything they hold, 3D included; in a collapsed expander they are hidden. The wheel over an axes zooms it; elsewhere in the panel it scrolls. Here the panel was scrolled down a little.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/containers-axes-in-scroll-panel.png" alt="Axes in a scroll panel">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/containers-axes-in-scroll-panel.png) · source: [`Containers.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Containers.cs) → `Containers.AxesInScrollPanel`</sub>

```cs
Axes2D main = figure.AddAxes2D(AnchorPlacement.Fill(0));
((AnchorPlacement)main.Placement).MarginRight = 290;
main.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

var panel = new ScrollViewer();
figure.Add(panel, AnchorPlacement.Right(280, 6));
panel.Add(new TextBlock("Spectrum") { FontWeight = FontWeight.Bold });
Axes2D spectrum = panel.Add(new Axes2D(), 150);
spectrum.Plot.Add.Bars(new double[] { 1, 6, 3, 2, 1.2, 0.6, 0.3 });
var view = panel.Add(new Expander("3D view", isExpanded: true));
Axes3D surface = view.Add(new Axes3D(), 220);
surface.Plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3);
ViewCube.AddTo(surface, 64);
var hidden = panel.Add(new Expander("Histogram"));   // collapsed: its axes is hidden
hidden.Add(new Axes2D(), 150).Plot.Add.Signal(SampleData.Sin(50));

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
panel.ScrollOffset = 120;
```

<a id="containers-toasts-recipe"></a>

## Toasts

figure.Toasts().Show(message, kind, seconds, actionText, action) shows a notification in a corner: the icon and color of its kind (Info, Success, Warning, Error), a close button, and an action such as Undo. Toasts fade in and go away after their time; the mouse over them pauses it. Position and ToastStyle (Light, Dark, Frosted) change where and how.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/containers-toasts-recipe.png" alt="Toasts">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/containers-toasts-recipe.png) · source: [`Containers.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Containers.cs) → `Containers.ToastsRecipe`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
Toasts toasts = figure.Toasts();
toasts.Show("Figure saved as figure-1.png", ToastKind.Success);
toasts.Show("3 points deleted", ToastKind.Info, 8, "Undo", () => axes.Plot.Title("undone"));
toasts.Show("The data has gaps: they are drawn as breaks in the line.", ToastKind.Warning);
toasts.Show("Could not reach the server", ToastKind.Error, 0, "Retry", () => toasts.Show("Connected", ToastKind.Success));
```

---

← [Controls and clickable plottables](controls.md) · [Cookbook index](README.md) · [3D: Quickstart](3d-quickstart.md) →
