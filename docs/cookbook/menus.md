[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Menus, bars and panels

Context menus, menu bars, drop-downs, toolbars, title and status bars, and panels of settings that open on hover.

Recipes on this page:

- [A drawn context menu](#controls-drawn-context-menu)
- [A menu of a control](#controls-control-menu)
- [A toolbar for any window](#controls-toolbar-for-any-window)
- [A menu bar and a dropdown](#controls-menu-bar-and-dropdown)
- [Menu bars on any side](#controls-menu-bars-on-sides)
- [A settings panel on hover](#controls-settings-panel)
- [Panel styles](#controls-panel-styles)
- [Frosted glass](#controls-frosted-glass)
- [Tabs in a panel](#controls-panel-tabs)
- [A title bar](#controls-title-bar-recipe)
- [A status bar](#controls-status-bar-recipe)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="controls-drawn-context-menu"></a>

## A drawn context menu

The context menu is drawn in the figure (DrawsContextMenus, on by default), so it looks the same in every control and its ContextMenuStyle is yours: here the Accent preset. Items can have check marks (MenuItem.Check), shortcuts, separators and submenus (MenuItem.Submenu). The arrow keys move through it, Enter chooses, Escape or a click outside closes it.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-drawn-context-menu.png" alt="A drawn context menu">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-drawn-context-menu.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.DrawnContextMenu`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
var input = figure.Input;
input.ContextMenuStyle = MenuStyle.Accent();
bool grid = true;
input.ContextMenuRequested += (sender, menu) =>
{
    menu.Items.Add(MenuItem.Separator());
    menu.Items.Add(MenuItem.Check("Show grid", grid, on => { grid = on; axes.Plot.Grid.IsVisible = on; }));
    menu.Items.Add(MenuItem.Submenu("Line color",
        new MenuItem("Blue", () => line.Color = new Color(37, 99, 235)),
        new MenuItem("Red", () => line.Color = new Color(220, 38, 38)),
        new MenuItem("Green", () => line.Color = new Color(22, 163, 74))));
    menu.Items.Add(MenuItem.Separator());
    menu.Items.Add(new MenuItem("Thicker", () => line.LineWidth++));
    menu.Items.Add(new MenuItem("Thinner", () => line.LineWidth--) { IsEnabled = line.LineWidth > 1 });
};

Simulate.RightClick(input, new Pixel(200, 140));
ContextMenu popup = figure.Elements.OfType<ContextMenu>().First();
Simulate.Move(input, Center(popup.ItemRect("Line color")));   // opens the submenu
Simulate.Move(input, Center(popup.ItemRect("Red")));
```

<a id="controls-control-menu"></a>

## A menu of a control

ContextMenu on any control (or panel, or axes) opens on a right click, with the menu key, or with Shift+F10 beside the control that has the keyboard. Its items read the DataContext of the control that opened it: here one menu is given to three buttons, each with a series as its data, and its items bind their Header and Command to it (Bind). A control with no menu passes the click to the panel around it that has one; an axes with a ContextMenu shows it instead of its own. The second button was right clicked.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-control-menu.png" alt="A menu of a control">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-control-menu.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.ControlMenu`</sub>

```cs
var axes = figure.AddAxes2D();
var signals = new List<ScottPlot.Plottables.Signal>();
var menu = new ContextMenu();
var hide = new MenuItem();
hide.Bind("Header", new Binding("Name") { StringFormat = "Hide {0}" });
hide.Bind("Command", new Binding("Hide"));
var only = new MenuItem();
only.Bind("Header", new Binding("Name") { StringFormat = "Show only {0}" });
only.Bind("Command", new Binding("ShowOnly"));
menu.Items.Add(hide);
menu.Items.Add(only);

var side = new StackPanel { Spacing = 6, Margin = new Thickness(8), Width = 150 };
string[] names = { "Pressure", "Temperature", "Flow" };
for (int i = 0; i < names.Length; i++)
{
    ScottPlot.Plottables.Signal signal = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: i + 1, phase: i));
    signals.Add(signal);
    var data = new
    {
        Name = names[i],
        Hide = new FigureCommand(null, () => signal.IsVisible = false),
        ShowOnly = new FigureCommand(null, () => signals.ForEach(s => s.IsVisible = s == signal)),
    };
    var button = new Button(names[i]) { DataContext = data, ContextMenu = menu };
    button.Click += (sender, e) => signals.ForEach(s => s.LineWidth = s == signal ? 3 : 1);   // a click marks its series
    side.Children.Add(button);
}
var root = new DockPanel();
root.Children.Add(side);
root.Children.Add(axes);
figure.Content = root;

figure.Layout(640, 480);
Simulate.RightClick(figure.Input, Center(side.Children[1].LastRect));
```

<a id="controls-toolbar-for-any-window"></a>

## A toolbar for any window

A StackPanel lays out combo boxes, a date picker, a color picker and a button in a row, each as large as it wants. The second combo box chooses several (SelectionMode Multiple): its list has a check box per option and stays open as they are checked, ShowsSelectAll adds an item that checks them all, and the box shows the texts chosen, or how many where they do not fit; SelectedValues holds what is chosen (the objects of an ItemsSource), in a collection of yours if you give one, and follows it both ways. Here two series are checked. Here it is docked at the top of a figure; in a Windows Forms window, form.Controls.Add(new ControlHost(toolbar)) puts the same panel among the other controls of a form, where the lists, the calendar and the colors open past its edges.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-toolbar-for-any-window.png" alt="A toolbar for any window">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-toolbar-for-any-window.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.ToolbarForAnyWindow`</sub>

```cs
var axes = new Axes2D();
var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
var cosine = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 2, phase: Math.PI / 2));
var slow = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 1, phase: 1));

var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = 8 };
var width = new ComboBox("Thin", "Medium", "Thick") { SelectedItem = "Medium" };
width.SelectionChanged += (sender, e) => { line.LineWidth = 1 + 2 * width.SelectedIndex; axes.Invalidate(); };
line.LineWidth = 1 + 2 * width.SelectedIndex;
var color = new ColorPicker("Color", new Color(37, 99, 235));
color.ColorChanged += (sender, e) => { line.Color = color.Color; axes.Invalidate(); };
line.Color = color.Color;
var date = new CalendarDatePicker(new DateTime(2026, 3, 14)) { CustomDateFormatString = "yyyy-MM-dd" };
date.SelectedDateChanged += (sender, e) => { axes.Plot.Title(string.Format("Measured on {0:yyyy-MM-dd}", date.SelectedDate)); axes.Invalidate(); };
var fit = new Button("Fit");
fit.Click += (sender, e) => { axes.Plot.Axes.AutoScale(); axes.Invalidate(); };
var series = new ComboBox("Sine", "Cosine", "Shifted") { SelectionMode = SelectionMode.Multiple, ShowsSelectAll = true, PlaceholderText = "Series" };
Action showSeries = () =>
{
    line.IsVisible = series.SelectedItems.Contains("Sine");
    cosine.IsVisible = series.SelectedItems.Contains("Cosine");
    slow.IsVisible = series.SelectedItems.Contains("Shifted");
    axes.Invalidate();
};
series.SelectionChanged += (sender, e) => showSeries();
series.SelectedValues.Add("Sine");
series.SelectedValues.Add("Cosine");
toolbar.Children.Add(width);
toolbar.Children.Add(series);
toolbar.Children.Add(date);
toolbar.Children.Add(color);
toolbar.Children.Add(fit);

figure.Add(toolbar, DockPlacement.Top);
figure.Add(axes);
figure.Layout(640, 480);
series.Open();   // the list of several, open
```

<a id="controls-menu-bar-and-dropdown"></a>

## A menu bar and a dropdown

Menu draws a bar of menus (File, Line, View...) whose items are MenuItem.Submenu; with a menu open, moving along the bar switches menus. DropDownButton is a button that drops a menu down. Both use a MenuStyle. Docked along the top (DockPlacement.Top) the bar takes its height from the figure: the axes, the anchored controls and the floating windows stay below it. Here the View menu is open and the mouse is on Grid.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-menu-bar-and-dropdown.png" alt="A menu bar and a dropdown">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-menu-bar-and-dropdown.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.MenuBarAndDropdown`</sub>

```cs
var axes = new Axes2D();
var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
line.LegendText = "Signal";
axes.Plot.HideLegend();   // until it is asked for
var bar = new Menu(
    MenuItem.Submenu("File",
        MenuItem.Submenu("Export",
            new MenuItem("PNG", () => SampleData.Save(figure, "PNG")),
            new MenuItem("SVG", () => SampleData.Save(figure, "SVG")),
            new MenuItem("PDF", () => SampleData.Save(figure, "PDF")))),
    MenuItem.Submenu("Line", new MenuItem("Thicker", () => line.LineWidth++), new MenuItem("Thinner", () => line.LineWidth = Math.Max(1, line.LineWidth - 1))),
    MenuItem.Submenu("View",
        MenuItem.Check("Grid", true, on => axes.Plot.Grid.IsVisible = on),
        MenuItem.Check("Legend", false, on => { if (on) axes.Plot.ShowLegend(); else axes.Plot.HideLegend(); }),
        MenuItem.Separator(),
        new MenuItem("Autoscale", () => axes.AutoScale())),
    MenuItem.Submenu("Help", new MenuItem("About", () => Dialog.Show(figure, "About", "A menu bar drawn in the figure.", "Close"))));
figure.Add(bar, DockPlacement.Top);
figure.Add(axes);

var color = new DropDownButton("Color",
    new MenuItem("Blue", () => line.Color = new Color(37, 99, 235)),
    new MenuItem("Red", () => line.Color = new Color(220, 38, 38)),
    new MenuItem("Green", () => line.Color = new Color(22, 163, 74)))
{
    Style = ControlStyle.Accent(),
    MenuStyle = MenuStyle.Accent(),
};
figure.Add(color, new FigureRect(0.76, 0.12, 0.2, 0.075));

var input = figure.Input;
input.Process(new MouseMove(new Pixel(1, 1)));   // lays the figure out
ContextMenu view = bar.OpenMenu(2);                // what a click on "View" does
Simulate.Move(input, Center(view.ItemRect("Grid")));
```

<a id="controls-menu-bars-on-sides"></a>

## Menu bars on any side

A Menu follows the side it is docked on: along the bottom its menus open above it; on the left or right side its titles stand one below the other, as wide as the longest, and their menus open toward the figure (submenus too). DesiredSize gives the strip its size. In a panel, Add(bar, Dock.Left) docks it the same way. Here bars on the left and at the bottom; the left one's View menu is open.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-menu-bars-on-sides.png" alt="Menu bars on any side">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-menu-bars-on-sides.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.MenuBarsOnSides`</sub>

```cs
var axes = new Axes2D();
double[] ys = SampleData.Sin(40, amplitude: 3);
Action<Action> plot = add => { axes.Plot.Clear(); add(); axes.AutoScale(); };   // one plottable in place of another
plot(() => axes.Plot.Add.Signal(ys));

var side = new Menu(
    MenuItem.Submenu("File", new MenuItem("Save", () => SampleData.Save(figure))),
    MenuItem.Submenu("View",
        MenuItem.Check("Grid", true, on => axes.Plot.Grid.IsVisible = on),
        new MenuItem("Autoscale", () => axes.AutoScale()),
        MenuItem.Submenu("Theme", new MenuItem("Light", () => figure.Theme = Theme.Light()), new MenuItem("Dark", () => figure.Theme = Theme.Dark()))),
    MenuItem.Submenu("Help", new MenuItem("About", () => Dialog.Show(figure, "About", "Menu bars on two sides.", "Close"))));
figure.Add(side, DockPlacement.Left);
var bottom = new Menu(
    MenuItem.Submenu("Plot",
        new MenuItem("Line", () => plot(() => axes.Plot.Add.Signal(ys))),
        new MenuItem("Bars", () => plot(() => axes.Plot.Add.Bars(ys))),
        new MenuItem("Points", () => plot(() => axes.Plot.Add.ScatterPoints(ScottPlot.Generate.Consecutive(ys.Length), ys)))),
    MenuItem.Submenu("Zoom", new MenuItem("In", () => axes.Plot.Axes.ZoomIn(1.25, 1.25)), new MenuItem("Out", () => axes.Plot.Axes.ZoomOut(1.25, 1.25))));
figure.Add(bottom, DockPlacement.Bottom);
figure.Add(axes);

Simulate.Move(figure.Input, new Pixel(1, 1));
side.OpenMenu(1);
```

<a id="controls-settings-panel"></a>

## A settings panel on hover

HoverPanel is a button (a gear here; also Tune, Menu, Dots, Info, Palette, or a picture of your own) that opens a panel of controls when the mouse comes over it. The panel stays open while the mouse is over the button or the panel, and closes shortly after it leaves; on a touch screen a tap opens it and a tap outside closes it. Add any controls: they are stacked one per row.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-settings-panel.png" alt="A settings panel on hover">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-settings-panel.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.SettingsPanel`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
double[] ys = SampleData.Sin(120, amplitude: 2);
var line = axes.Plot.Add.Signal(ys);
line.LineWidth = 2;

var panel = new HoverPanel("Plot settings", PanelIcon.Gear);
figure.Add(panel, AnchorPlacement.TopRight(36, 36));
panel.Add(new ToggleSwitch("Grid", true)).IsCheckedChanged += (sender, e) => axes.Plot.Grid.IsVisible = ((ToggleSwitch)sender).IsChecked == true;
panel.Add(new ToggleSwitch("Markers")).IsCheckedChanged += (sender, e) => line.MarkerSize = ((ToggleSwitch)sender).IsChecked == true ? 6 : 0;
var width = panel.Add(new Slider("Width", 0.5, 6, 2));
width.ValueChanged += (sender, e) => line.LineWidth = (float)width.Value;
var amplitude = panel.Add(new Slider("Amplitude", 0, 4, 2));
amplitude.ValueChanged += (sender, e) =>
{
    double[] fresh = SampleData.Sin(120, amplitude: amplitude.Value);
    Array.Copy(fresh, ys, ys.Length);
};
panel.Add(new DropDownButton("Color",
    new MenuItem("Blue", () => line.Color = new Color(37, 99, 235)),
    new MenuItem("Orange", () => line.Color = new Color(234, 88, 12))));
panel.Add(new Button("Autoscale") { Style = ControlStyle.Accent() }).Click += (sender, e) => axes.Plot.Axes.AutoScale();

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));                                   // lays the figure out
Simulate.Move(input, Center(panel.LastRect));                            // over the gear: the panel opens
Simulate.Move(input, Center(width.LastRect));                            // into the panel: it stays open
```

<a id="controls-panel-styles"></a>

## Panel styles

PanelStyle presets: Dark (here with dark controls, behind a Tune icon, opening up from the bottom) and Glass, translucent so the plot shows through (behind a Palette icon); any color may have alpha. Side says where the panel opens (Auto: toward the middle of the figure). Both are opened from code with Open.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-panel-styles.png" alt="Panel styles">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-panel-styles.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.PanelStyles`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 2, phase: Math.PI / 2)).LegendText = "Cosine";
line.LegendText = "Sine";
line.LineWidth = 3;

var dark = new HoverPanel("Display", PanelIcon.Tune) { Style = PanelStyle.Dark(), ButtonStyle = ControlStyle.Dark() };
figure.Add(dark, AnchorPlacement.BottomLeft(36, 36));
ToggleStyle toggle = ToggleStyle.Ios(new Color(96, 165, 250));
toggle.LabelColor = new Color(243, 244, 246);
toggle.TrackOffColor = new Color(75, 85, 99);
axes.Plot.ShowLegend();
var legend = dark.Add(new ToggleSwitch("Legend", true) { Style = toggle });
legend.IsCheckedChanged += (sender, e) => { if (legend.IsChecked == true) axes.Plot.ShowLegend(); else axes.Plot.HideLegend(); };
var grid = dark.Add(new ToggleSwitch("Grid", true) { Style = toggle });
grid.IsCheckedChanged += (sender, e) => axes.Plot.Grid.IsVisible = grid.IsChecked == true;
var opacity = dark.Add(new Slider("Opacity", 0, 1, 0.8) { Style = SliderStyle.Dark(), ValueFormat = "0%" });

var glass = new HoverPanel("Colors", PanelIcon.Palette) { Style = PanelStyle.Glass(170) };
figure.Add(glass, AnchorPlacement.TopRight(36, 36));
var hue = glass.Add(new Slider("Hue", 0, 360, 220) { Style = SliderStyle.Material(), ValueFormat = "0°" });
var saturation = glass.Add(new Slider("Saturation", 0, 1, 0.6) { Style = SliderStyle.Minimal(), ValueFormat = "0%" });
Action paint = () => line.Color = Color.FromHSL((float)hue.Value / 360, (float)saturation.Value, 0.45f, (float)opacity.Value);
foreach (Slider slider in new[] { opacity, hue, saturation }) slider.ValueChanged += (sender, e) => paint();
paint();

Simulate.Move(figure.Input, new Pixel(1, 1));   // lays the figure out
dark.Open();
glass.Open();
```

<a id="controls-frosted-glass"></a>

## Frosted glass

BackdropBlur in a PanelStyle or a MenuStyle blurs what lies below the panel or the menu, under a translucent fill: frosted glass. The presets Frosted and FrostedDark set both. The plot below is drawn again, blurred, only where the glass is; vector output (SVG, PDF) leaves the blur out. Here a dark frosted panel and a light frosted menu over a heatmap.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-frosted-glass.png" alt="Frosted glass">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-frosted-glass.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.FrostedGlass`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
var data = new double[60, 80];
for (int r = 0; r < 60; r++)
    for (int c = 0; c < 80; c++)
        data[r, c] = Math.Sin(c / 9.0) * Math.Cos(r / 7.0) + 0.5 * Math.Sin((r + c) / 5.0);
var heatmap = axes.Plot.Add.Heatmap(data);
var colorbar = axes.Plot.Add.ColorBar(heatmap);
colorbar.IsVisible = false;
axes.Plot.Axes.Margins(0, 0);

var panel = new HoverPanel("Layers", PanelIcon.Tune) { Style = PanelStyle.FrostedDark(), ButtonStyle = ControlStyle.Dark() };
figure.Add(panel, AnchorPlacement.TopRight(36, 36));
ToggleStyle toggle = ToggleStyle.Ios();
toggle.LabelColor = new Color(243, 244, 246);
toggle.TrackOffColor = new Color(255, 255, 255, 60);
panel.Add(new ToggleSwitch("Heatmap", true) { Style = toggle }).IsCheckedChanged += (sender, e) => heatmap.IsVisible = ((ToggleSwitch)sender).IsChecked == true;
panel.Add(new ToggleSwitch("Colorbar") { Style = toggle }).IsCheckedChanged += (sender, e) => colorbar.IsVisible = ((ToggleSwitch)sender).IsChecked == true;
panel.Add(new Slider("Opacity", 0, 1, 1) { Style = SliderStyle.Dark(), ValueFormat = "0%" }).ValueChanged += (sender, e) => heatmap.Opacity = ((Slider)sender).Value;

Simulate.Move(figure.Input, new Pixel(1, 1));   // lays the figure out
panel.Open();
ContextMenu.Show(figure, new[]
{
    new MenuItem("Autoscale", () => axes.AutoScale()),
    MenuItem.Check("Interpolate", false, on => heatmap.Smooth = on),
    MenuItem.Separator(),
    new MenuItem("Save image", () => SampleData.Save(figure)),
}, new Pixel(70, 160), MenuStyle.Frosted());
```

<a id="controls-panel-tabs"></a>

## Tabs in a panel

AddTab splits a HoverPanel into tabs: the controls added after it go in that tab, a click on a tab shows them, and the panel takes their height. Here the Axes tab is shown.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-panel-tabs.png" alt="Tabs in a panel">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-panel-tabs.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.PanelTabs`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3).Select(y => y + 4).ToArray());

var panel = new HoverPanel("Settings");
figure.Add(panel, AnchorPlacement.TopRight(36, 36));
panel.AddTab("Line");
var width = panel.Add(new Slider("Width", 0.5, 6, 2));
width.ValueChanged += (sender, e) => line.LineWidth = (float)width.Value;
panel.Add(new ToggleSwitch("Markers")).IsCheckedChanged += (sender, e) => line.MarkerSize = ((ToggleSwitch)sender).IsChecked == true ? 6 : 0;
panel.AddTab("Axes");
panel.Add(new ToggleSwitch("Grid", true)).IsCheckedChanged += (sender, e) => axes.Plot.Grid.IsVisible = ((ToggleSwitch)sender).IsChecked == true;
panel.Add(new SegmentedControl("Linear", "Log")).SelectionChanged += (sender, e) => axes.YScale = ((SegmentedControl)sender).SelectedIndex == 1 ? AxisScaleType.Log10 : AxisScaleType.Linear;
panel.Add(new NumericUpDown("Top", 8, 2, 20, 1)).ValueChanged += (sender, e) => axes.Plot.Axes.SetLimitsY(0.5, ((NumericUpDown)sender).Value);
panel.AddTab("Colors");
panel.Add(new ColorPicker("Line", line.Color)).ColorChanged += (sender, e) => line.Color = ((ColorPicker)sender).Color;

Simulate.Move(figure.Input, new Pixel(1, 1));   // lays the figure out
panel.Open();
panel.SelectedTab = 1;                            // what a click on "Axes" does
```

<a id="controls-title-bar-recipe"></a>

## A title bar

TitleBar is a window's title bar drawn in the figure: an icon, a title, and minimize, maximize (restore) and close buttons, in a TitleBarStyle (Light, Dark, Accent). Docked along the top, a drag on it moves the window, a double click maximizes it and the buttons do what they say, through the window the control gives the figure (Figure.Window); ButtonClicked comes first and can cancel (ask before closing). FigureControl.ReplaceTitleBar() in WinForms (and FigureView.ReplaceTitleBar() in Avalonia) puts one in place of the form's own bar, keeping the resize edges, snapping and the taskbar. Here the mouse is on the close button.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-title-bar-recipe.png" alt="A title bar">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-title-bar-recipe.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.TitleBarRecipe`</sub>

```cs
var bar = new TitleBar("Data viewer — sample.csv")
{
    Icon = AtlasPlot.Icons.IconSource.FromResource(typeof(SampleData).Assembly, "icon-weather.svg"),
    Style = TitleBarStyle.Accent(),
};
figure.Add(bar, DockPlacement.Top);
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

Simulate.Move(figure.Input, new Pixel(1, 1));   // lays the figure out
Simulate.Move(figure.Input, new Pixel(bar.LastRect.Right - 20, bar.LastRect.Top + 14));
```

<a id="controls-status-bar-recipe"></a>

## A status bar

StatusBar.AddTo(figure) puts a bar along the bottom of the figure: at the left what is under the mouse (the coordinates in a 2D axes, the point hit in a 3D axes; PointerText to say it your way), at the right the texts of Items, which the application keeps up to date. The mouse is over the plot.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-status-bar-recipe.png" alt="A status bar">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-status-bar-recipe.png) · source: [`PlotControls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/PlotControls.cs) → `Controls.StatusBarRecipe`</sub>

```cs
Axes2D axes = figure.AddAxes2D(AnchorPlacement.Fill(0));
((AnchorPlacement)axes.Placement).MarginBottom = 30;
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
StatusBar status = StatusBar.AddTo(figure);
status.Items.Add("Tool: Pan");
status.Items.Add("200 points");
status.Items.Add("Zoom 100%");
Simulate.Move(figure.Input, new Pixel(1, 1));
Simulate.Move(figure.Input, new Pixel(260, 180));
```

---

← [Lists, trees and grids](lists.md) · [Cookbook index](README.md) · [Controls for a plot](plot-controls.md) →
