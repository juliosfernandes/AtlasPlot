[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Controls and clickable plottables

Buttons, and plottables that react to the pointer themselves: IClickable (pressed, released, clicked) and IHoverable (the mouse comes and goes). A ControlStyle gives them a modern look: rounded corners, colors for each state, a border and a soft shadow.

Recipes on this page:

- [Button styles](#controls-button-styles)
- [A button on the data](#controls-button-on-data)
- [Clickable 3D objects](#controls-clickable3-d)
- [A 3D push button and switch](#controls-push-button-and-switch)
- [Toggle styles](#controls-toggle-styles)
- [Sliders](#controls-sliders)
- [A drawn context menu](#controls-drawn-context-menu)
- [A menu bar and a dropdown](#controls-menu-bar-and-dropdown)
- [A settings panel on hover](#controls-settings-panel)
- [Panel styles](#controls-panel-styles)
- [Frosted glass](#controls-frosted-glass)
- [An interactive legend](#controls-interactive-legend)
- [A long list](#controls-long-list)
- [The figure as a tree](#controls-figure-tree)
- [Choices: segmented, combo box, radio](#controls-choices)
- [Tooltips, a range and a number](#controls-tooltips-range-number)
- [Tabs in a panel](#controls-panel-tabs)
- [A color picker](#controls-color-picker-recipe)
- [Text fields](#controls-text-fields)
- [Progress](#controls-progress)
- [A color panel](#controls-color-panel-recipe)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="controls-button-styles"></a>

## Button styles

Four presets of ControlStyle (Light, Dark, Accent, Outline), any of them changed further: here a green pill and a disabled button. Each button lights up under the mouse and sinks a little while pressed; in the image the mouse is over the second one and the third is held down.

<img src="../images/cookbook/controls-button-styles.png" alt="Button styles">

<sub>[PNG](../images/cookbook/controls-button-styles.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.ButtonStyles`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

figure.Add(new Button("Light"), new FigureRect(0.06, 0.06, 0.25, 0.09));
figure.Add(new Button("Dark") { Style = ControlStyle.Dark() }, new FigureRect(0.37, 0.06, 0.25, 0.09));
figure.Add(new Button("Accent") { Style = ControlStyle.Accent() }, new FigureRect(0.68, 0.06, 0.25, 0.09));
figure.Add(new Button("Outline") { Style = ControlStyle.Outline() }, new FigureRect(0.06, 0.18, 0.25, 0.09));

ControlStyle pill = ControlStyle.Accent(new Color(22, 163, 74));   // green, as round as it gets
pill.CornerRadius = 100;
figure.Add(new Button("Pill") { Style = pill }, new FigureRect(0.37, 0.18, 0.25, 0.09));
figure.Add(new Button("Disabled") { Style = ControlStyle.Accent(), IsEnabled = false }, new FigureRect(0.68, 0.18, 0.25, 0.09));

var input = figure.Input;
Simulate.Move(input, new Pixel(318, 50));                    // over "Dark"
input.Process(new LeftMouseDown(new Pixel(518, 50)));        // "Accent" held down
```

<a id="controls-button-on-data"></a>

## A button on the data

A Button2D is a plottable: tied to a point of the data, it moves with pan and zoom and keeps its size on screen. Its Alignment says which part of it sits on the point (here LowerCenter, above the peak) and Clicked tells when it is clicked; the mouse is over it in the image.

<img src="../images/cookbook/controls-button-on-data.png" alt="A button on the data">

<sub>[PNG](../images/cookbook/controls-button-on-data.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.ButtonOnData`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
double[] ys = SampleData.Sin(200, amplitude: 3);
axes.Plot.Add.Signal(ys);
axes.Plot.Axes.SetLimits(0, 200, -4, 5);

var peak = new Button2D("Peak: 3.0", 50, 3)
{
    Alignment = ScottPlot.Alignment.LowerCenter,
    OffsetY = -8,                         // a little above the point
    Style = ControlStyle.Accent(),
};
axes.Plot.Add.Plottable(peak);
var marker = axes.Plot.Add.Marker(50, 3);
marker.IsVisible = false;
peak.Clicked += (sender, e) =>
{
    marker.IsVisible = !marker.IsVisible;   // each click shows or hides a marker on the peak
    axes.Plot.Title(marker.IsVisible ? "marker on" : "marker off");
};

var input = figure.Input;
Pixel onButton = axes.GetPixel(50, 3);
onButton = new Pixel(onButton.X, onButton.Y - 25);   // the button is above the point
Simulate.Click(input, onButton);
Simulate.Move(input, onButton);
```

<a id="controls-clickable3-d"></a>

## Clickable 3D objects

Any 3D plottable becomes clickable by listening to its events: PointerEntered and PointerExited when the mouse comes and goes (here the sphere turns lighter), Clicked when it is pressed and released over it (here it turns orange and the title says which). Where another object covers it, the one in front gets the pointer.

<img src="../images/cookbook/controls-clickable3-d.png" alt="Clickable 3D objects">

<sub>[PNG](../images/cookbook/controls-clickable3-d.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.Clickable3D`</sub>

```cs
Axes3D axes = figure.AddAxes3D();
var normal = new Color(59, 130, 246);
var hover = new Color(147, 197, 253);
var chosen = new Color(249, 115, 22);
ParametricSurface3D picked = null;
for (int k = 0; k < 3; k++)
{
    ParametricSurface3D ball = axes.Plot.Add.Sphere(new Coordinates3D(3 * k, 0, 0), 1, 32, 20);
    ball.SolidColor = normal;
    ball.ShowEdges = false;
    ball.LegendText = "sphere " + (k + 1);
    ball.PointerEntered += (sender, e) => { if (ball != picked) ball.SolidColor = hover; };
    ball.PointerExited += (sender, e) => { if (ball != picked) ball.SolidColor = normal; };
    ball.Clicked += (sender, e) =>
    {
        if (picked != null) picked.SolidColor = normal;
        picked = ball;
        ball.SolidColor = chosen;
        axes.Plot.Title("clicked " + ball.LegendText);
    };
}
axes.Plot.Axes.EqualScale = true;

var input = figure.Input;
Simulate.Click(input, axes.GetPixel(new Coordinates3D(0, 0, 0)));    // the first one is picked
Simulate.Move(input, axes.GetPixel(new Coordinates3D(6, 0, 0)));     // the mouse over the third
```

<a id="controls-push-button-and-switch"></a>

## A 3D push button and switch

Game controls are 3D plottables listening to the pointer. The red button is a cylinder that sinks while pressed (Pressed and Released move its Transform, so nothing is rebuilt) and counts the clicks; the switch is a track and a knob, and a click on either flips it. In the image the switch is on and the button is held down.

<img src="../images/cookbook/controls-push-button-and-switch.png" alt="A 3D push button and switch">

<sub>[PNG](../images/cookbook/controls-push-button-and-switch.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.PushButtonAndSwitch`</sub>

```cs
Axes3D axes = figure.AddAxes3D();
axes.Plot.Axes.EqualScale = true;
axes.Plot.Axes.SetLimits(-2, 6, -2, 2, 0, 2);

// the push button: a dark base and a red cap on it
var dark = new Color(55, 65, 81);
axes.Plot.Add.Cylinder(new Coordinates3D(0, 0, 0), 1.2, 0.3).SolidColor = dark;
ParametricSurface3D cap = axes.Plot.Add.Cylinder(new Coordinates3D(0, 0, 0.3), 0.9, 0.5);
var red = new Color(220, 38, 38);
var redLight = new Color(248, 113, 113);
cap.SolidColor = red;
int clicks = 0;
cap.PointerEntered += (sender, e) => cap.SolidColor = redLight;
cap.PointerExited += (sender, e) => cap.SolidColor = red;
cap.Pressed += (sender, e) => cap.Transform.Translation = new Coordinates3D(0, 0, -0.3);   // sinks into the base
cap.Released += (sender, e) => cap.Transform.Translation = new Coordinates3D(0, 0, 0);
cap.Clicked += (sender, e) => axes.Plot.Title("clicks: " + ++clicks);

// the switch: a track (a flattened cylinder) and a knob that slides along it
ParametricSurface3D track = axes.Plot.Add.Cylinder(new Coordinates3D(0, 0, 0), 0.6, 0.3);
track.Transform.Scale = new System.Numerics.Vector3(2, 1, 1);           // a stadium, 2.4 long
track.Transform.Translation = new Coordinates3D(4, 0, 0);
ParametricSurface3D knob = axes.Plot.Add.Sphere(new Coordinates3D(0, 0, 0.55), 0.5, 32, 20);
knob.SolidColor = new Color(243, 244, 246);
bool on = false;
Action show = () =>
{
    track.SolidColor = on ? new Color(22, 163, 74) : new Color(156, 163, 175);
    knob.Transform.Translation = new Coordinates3D(on ? 4.6 : 3.4, 0, 0);
};
EventHandler<ItemPointerEventArgs> flip = (sender, e) => { on = !on; show(); };
track.Clicked += flip;
knob.Clicked += flip;
show();

var input = figure.Input;
Simulate.Click(input, axes.GetPixel(new Coordinates3D(3.4, 0, 0.6)));                    // switch on
input.Process(new LeftMouseDown(axes.GetPixel(new Coordinates3D(0, 0, 0.8))));           // the button held down
```

<a id="controls-toggle-styles"></a>

## Toggle styles

ToggleSwitch is an on/off control; its ToggleStyle presets are different designs: Ios, Material, Fluent, Square, Labeled and Checkbox, each off (left) and on (right). A click on the switch or its label flips IsOn and raises Toggled; the knob slides. The mouse has just clicked the Fluent switch on (its knob grows under the mouse), and the last row is disabled.

<img src="../images/cookbook/controls-toggle-styles.png" alt="Toggle styles">

<sub>[PNG](../images/cookbook/controls-toggle-styles.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.ToggleStyles`</sub>

```cs
figure.Title = "Toggles";
var styles = new[]
{
    Tuple.Create("iOS", ToggleStyle.Ios()),
    Tuple.Create("Material", ToggleStyle.Material()),
    Tuple.Create("Fluent", ToggleStyle.Fluent()),
    Tuple.Create("Square", ToggleStyle.Square()),
    Tuple.Create("Labeled", ToggleStyle.Labeled()),
    Tuple.Create("Checkbox", ToggleStyle.Checkbox()),
};
for (int i = 0; i < styles.Length; i++)
    for (int on = 0; on < 2; on++)
    {
        var toggle = new ToggleSwitch(styles[i].Item1 + (on == 1 ? " (on)" : ""), on == 1) { Style = styles[i].Item2 };
        toggle.Toggled += (sender, e) => figure.Title = ((ToggleSwitch)sender).Text + (((ToggleSwitch)sender).IsOn ? " on" : " off");
        figure.Add(toggle, new FigureRect(0.08 + 0.46 * on, 0.03 + 0.125 * i, 0.4, 0.1));
    }
figure.Add(new ToggleSwitch("Disabled") { IsEnabled = false }, new FigureRect(0.08, 0.03 + 0.125 * 6, 0.4, 0.1));
figure.Add(new ToggleSwitch("Disabled (on)", true) { IsEnabled = false, Style = ToggleStyle.Checkbox() }, new FigureRect(0.54, 0.03 + 0.125 * 6, 0.4, 0.1));

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out: the toggles know where they are
ToggleSwitch fluent = figure.Elements.OfType<ToggleSwitch>().First(t => t.Text == "Fluent");
var onFluent = new Pixel(fluent.LastRect.Left + 20, (fluent.LastRect.Top + fluent.LastRect.Bottom) / 2);
Simulate.Move(input, onFluent);
Simulate.Click(input, onFluent);   // flips it on: the title says so
```

<a id="controls-sliders"></a>

## Sliders

A Slider sets a value by dragging its thumb, clicking on its track, the wheel or the arrow keys; ValueChanged tells when it changes. Here they shape the curve: SliderStyle presets Modern, Material, Minimal and Bar (with a Step and ticks), and a vertical one. The frequency slider is being dragged.

<img src="../images/cookbook/controls-sliders.png" alt="Sliders">

<sub>[PNG](../images/cookbook/controls-sliders.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.Sliders`</sub>

```cs
Axes2D axes = figure.AddAxes2D(new FigureRect(0, 0, 0.86, 0.56));
double[] ys = new double[400];
ScottPlot.Plottables.Signal signal = axes.Plot.Add.Signal(ys, 0.025);
axes.Plot.Axes.SetLimits(0, 10, -3.2, 3.2);

var amplitude = new Slider("Amplitude", 0, 3, 2) { Style = SliderStyle.Modern() };
var frequency = new Slider("Frequency", 0.1, 3, 1) { Style = SliderStyle.Material() };
var phase = new Slider("Phase", 0, 6.28, 0) { Style = SliderStyle.Minimal() };
var harmonics = new Slider("Harmonics", 1, 7, 1) { Step = 1, TickCount = 7, Style = SliderStyle.Bar() };
var offset = new Slider("Offset", -1, 1, 0) { IsVertical = true, Style = SliderStyle.Modern(new Color(22, 163, 74)) };
Action update = () =>
{
    for (int i = 0; i < ys.Length; i++)
    {
        double x = i * 0.025, y = 0;
        for (int k = 1; k <= (int)harmonics.Value; k += 2) y += Math.Sin(k * (frequency.Value * x + phase.Value)) / k;
        ys[i] = amplitude.Value * y + offset.Value;
    }
};
Slider[] all = { amplitude, frequency, phase, harmonics, offset };
foreach (Slider slider in all) slider.ValueChanged += (sender, e) => update();
update();

for (int i = 0; i < 4; i++) figure.Add(all[i], new FigureRect(0.06, 0.6 + 0.1 * i, 0.8, 0.09));
figure.Add(offset, new FigureRect(0.88, 0.02, 0.1, 0.54));

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
float y0 = (frequency.LastRect.Top + frequency.LastRect.Bottom) / 2;
input.Process(new LeftMouseDown(new Pixel(frequency.LastRect.Left + 0.45f * frequency.LastRect.Width, y0)));
input.Process(new MouseMove(new Pixel(frequency.LastRect.Left + 0.62f * frequency.LastRect.Width, y0)));   // still held: dragging
```

<a id="controls-drawn-context-menu"></a>

## A drawn context menu

The context menu is drawn in the figure (DrawsContextMenus, on by default), so it looks the same in every control and its ContextMenuStyle is yours: here the Accent preset. Items can have check marks (FigureMenuItem.Check), shortcuts, separators and submenus (FigureMenuItem.Submenu). The arrow keys move through it, Enter chooses, Escape or a click outside closes it.

<img src="../images/cookbook/controls-drawn-context-menu.png" alt="A drawn context menu">

<sub>[PNG](../images/cookbook/controls-drawn-context-menu.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.DrawnContextMenu`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
var input = figure.Input;
input.ContextMenuStyle = MenuStyle.Accent();
bool grid = true;
input.ContextMenuRequested += (sender, menu) =>
{
    menu.Items.Add(FigureMenuItem.Separator());
    menu.Items.Add(FigureMenuItem.Check("Show grid", grid, on => { grid = on; axes.Plot.Grid.IsVisible = on; }));
    menu.Items.Add(FigureMenuItem.Submenu("Line color",
        new FigureMenuItem("Blue", () => line.Color = new Color(37, 99, 235)),
        new FigureMenuItem("Red", () => line.Color = new Color(220, 38, 38)),
        new FigureMenuItem("Green", () => line.Color = new Color(22, 163, 74))));
    menu.Items.Add(FigureMenuItem.Separator());
    menu.Items.Add(new FigureMenuItem("Copy image", null) { Shortcut = "Ctrl+C" });
    menu.Items.Add(new FigureMenuItem("Delete", null) { Shortcut = "Del", IsEnabled = false });
};

Simulate.RightClick(input, new Pixel(200, 140));
PopupMenu popup = figure.Elements.OfType<PopupMenu>().First();
Simulate.Move(input, Center(popup.ItemRect("Line color")));   // opens the submenu
Simulate.Move(input, Center(popup.ItemRect("Red")));
```

<a id="controls-menu-bar-and-dropdown"></a>

## A menu bar and a dropdown

MenuBar draws a bar of menus (File, Edit, View...) whose items are FigureMenuItem.Submenu; with a menu open, moving along the bar switches menus. MenuButton is a button that drops a menu down. Both use a MenuStyle; here the View menu is open and the mouse is on Grid.

<img src="../images/cookbook/controls-menu-bar-and-dropdown.png" alt="A menu bar and a dropdown">

<sub>[PNG](../images/cookbook/controls-menu-bar-and-dropdown.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.MenuBarAndDropdown`</sub>

```cs
var bar = new MenuBar(
    FigureMenuItem.Submenu("File",
        new FigureMenuItem("New", null) { Shortcut = "Ctrl+N" },
        new FigureMenuItem("Open…", null) { Shortcut = "Ctrl+O" },
        FigureMenuItem.Separator(),
        FigureMenuItem.Submenu("Export", new FigureMenuItem("PNG", null), new FigureMenuItem("SVG", null), new FigureMenuItem("PDF", null))),
    FigureMenuItem.Submenu("Edit", new FigureMenuItem("Undo", null) { Shortcut = "Ctrl+Z" }, new FigureMenuItem("Redo", null) { Shortcut = "Ctrl+Y", IsEnabled = false }),
    FigureMenuItem.Submenu("View",
        FigureMenuItem.Check("Grid", true, null),
        FigureMenuItem.Check("Legend", false, null),
        FigureMenuItem.Separator(),
        new FigureMenuItem("Autoscale", null) { Shortcut = "Home" }),
    FigureMenuItem.Submenu("Help", new FigureMenuItem("About", null)));
figure.Add(bar, new FigureRect(0, 0, 1, 0.075));

Axes2D axes = figure.AddAxes2D(new FigureRect(0, 0.08, 1, 0.92));
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
var colormap = new MenuButton("Colormap", new FigureMenuItem("Viridis", null), new FigureMenuItem("Turbo", null), new FigureMenuItem("Gray", null))
{
    Style = ControlStyle.Accent(),
    MenuStyle = MenuStyle.Accent(),
};
figure.Add(colormap, new FigureRect(0.76, 0.12, 0.2, 0.075));

var input = figure.Input;
input.Process(new MouseMove(new Pixel(1, 1)));   // lays the figure out
PopupMenu view = bar.OpenMenu(2);                // what a click on "View" does
Simulate.Move(input, Center(view.ItemRect("Grid")));
```

<a id="controls-settings-panel"></a>

## A settings panel on hover

HoverPanel is a button (a gear here; also Tune, Menu, Dots, Info, Palette, or a picture of your own) that opens a panel of controls when the mouse comes over it. The panel stays open while the mouse is over the button or the panel, and closes shortly after it leaves; on a touch screen a tap opens it and a tap outside closes it. Add any controls: they are stacked one per row.

<img src="../images/cookbook/controls-settings-panel.png" alt="A settings panel on hover">

<sub>[PNG](../images/cookbook/controls-settings-panel.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.SettingsPanel`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
double[] ys = SampleData.Sin(120, amplitude: 2);
var line = axes.Plot.Add.Signal(ys);
line.LineWidth = 2;

var panel = new HoverPanel("Plot settings", PanelIcon.Gear);
figure.Add(panel, new FigureRect(0.92, 0.02, 0.065, 0.085));
panel.Add(new ToggleSwitch("Grid", true)).Toggled += (sender, e) => axes.Plot.Grid.IsVisible = ((ToggleSwitch)sender).IsOn;
panel.Add(new ToggleSwitch("Markers")).Toggled += (sender, e) => line.MarkerSize = ((ToggleSwitch)sender).IsOn ? 6 : 0;
var width = panel.Add(new Slider("Width", 0.5, 6, 2));
width.ValueChanged += (sender, e) => line.LineWidth = (float)width.Value;
var amplitude = panel.Add(new Slider("Amplitude", 0, 4, 2));
amplitude.ValueChanged += (sender, e) =>
{
    double[] fresh = SampleData.Sin(120, amplitude: amplitude.Value);
    Array.Copy(fresh, ys, ys.Length);
};
panel.Add(new MenuButton("Color",
    new FigureMenuItem("Blue", () => line.Color = new Color(37, 99, 235)),
    new FigureMenuItem("Orange", () => line.Color = new Color(234, 88, 12))));
panel.Add(new Button("Autoscale") { Style = ControlStyle.Accent() }).Clicked += (sender, e) => axes.Plot.Axes.AutoScale();

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));                                   // lays the figure out
Simulate.Move(input, Center(panel.LastRect));                            // over the gear: the panel opens
Simulate.Move(input, Center(width.LastRect));                            // into the panel: it stays open
```

<a id="controls-panel-styles"></a>

## Panel styles

PanelStyle presets: Dark (here with dark controls, behind a Tune icon, opening up from the bottom) and Glass, translucent so the plot shows through (behind a Palette icon); any color may have alpha. Side says where the panel opens (Auto: toward the middle of the figure). Both are opened from code with Open.

<img src="../images/cookbook/controls-panel-styles.png" alt="Panel styles">

<sub>[PNG](../images/cookbook/controls-panel-styles.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.PanelStyles`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 2, phase: Math.PI / 2));

var dark = new HoverPanel("Display", PanelIcon.Tune) { Style = PanelStyle.Dark(), ButtonStyle = ControlStyle.Dark() };
figure.Add(dark, new FigureRect(0.03, 0.88, 0.065, 0.09));
ToggleStyle toggle = ToggleStyle.Ios(new Color(96, 165, 250));
toggle.LabelColor = new Color(243, 244, 246);
toggle.TrackOffColor = new Color(75, 85, 99);
dark.Add(new ToggleSwitch("Legend", true) { Style = toggle });
dark.Add(new ToggleSwitch("Crosshair") { Style = toggle });
dark.Add(new Slider("Opacity", 0, 1, 0.8) { Style = SliderStyle.Dark(), ValueFormat = "0%" });

var glass = new HoverPanel("Colors", PanelIcon.Palette) { Style = PanelStyle.Glass(170) };
figure.Add(glass, new FigureRect(0.92, 0.02, 0.065, 0.085));
glass.Add(new ToggleSwitch("Dark theme") { Style = ToggleStyle.Material() });
glass.Add(new Slider("Hue", 0, 360, 220) { Style = SliderStyle.Material(), ValueFormat = "0°" });
glass.Add(new Slider("Saturation", 0, 1, 0.6) { Style = SliderStyle.Minimal(), ValueFormat = "0%" });

Simulate.Move(figure.Input, new Pixel(1, 1));   // lays the figure out
dark.Open();
glass.Open();
```

<a id="controls-frosted-glass"></a>

## Frosted glass

BackdropBlur in a PanelStyle or a MenuStyle blurs what lies below the panel or the menu, under a translucent fill: frosted glass. The presets Frosted and FrostedDark set both. The plot below is drawn again, blurred, only where the glass is; vector output (SVG, PDF) leaves the blur out. Here a dark frosted panel and a light frosted menu over a heatmap.

<img src="../images/cookbook/controls-frosted-glass.png" alt="Frosted glass">

<sub>[PNG](../images/cookbook/controls-frosted-glass.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.FrostedGlass`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
var data = new double[60, 80];
for (int r = 0; r < 60; r++)
    for (int c = 0; c < 80; c++)
        data[r, c] = Math.Sin(c / 9.0) * Math.Cos(r / 7.0) + 0.5 * Math.Sin((r + c) / 5.0);
axes.Plot.Add.Heatmap(data);
axes.Plot.Axes.Margins(0, 0);

var panel = new HoverPanel("Layers", PanelIcon.Tune) { Style = PanelStyle.FrostedDark(), ButtonStyle = ControlStyle.Dark() };
figure.Add(panel, new FigureRect(0.92, 0.02, 0.065, 0.085));
ToggleStyle toggle = ToggleStyle.Ios();
toggle.LabelColor = new Color(243, 244, 246);
toggle.TrackOffColor = new Color(255, 255, 255, 60);
panel.Add(new ToggleSwitch("Contours", true) { Style = toggle });
panel.Add(new ToggleSwitch("Colorbar") { Style = toggle });
panel.Add(new Slider("Opacity", 0, 1, 0.7) { Style = SliderStyle.Dark(), ValueFormat = "0%" });

Simulate.Move(figure.Input, new Pixel(1, 1));   // lays the figure out
panel.Open();
PopupMenu.Show(figure, new[]
{
    new FigureMenuItem("Autoscale", null) { Shortcut = "Home" },
    FigureMenuItem.Check("Interpolate", true, null),
    FigureMenuItem.Separator(),
    new FigureMenuItem("Save image…", null) { Shortcut = "Ctrl+S" },
}, new Pixel(70, 160), MenuStyle.Frosted());
```

<a id="controls-interactive-legend"></a>

## An interactive legend

A ListView of the series: each item has a check box (IsChecked) and a color swatch (Swatch), and its Tag is the plottable. ItemChecked shows and hides the series; ItemHovered makes the series under the mouse thicker. The second series was just unchecked and the mouse is over the fourth.

<img src="../images/cookbook/controls-interactive-legend.png" alt="An interactive legend">

<sub>[PNG](../images/cookbook/controls-interactive-legend.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.InteractiveLegend`</sub>

```cs
Axes2D axes = figure.AddAxes2D(new FigureRect(0, 0, 0.74, 1));
var legend = new ListView { SelectionMode = SelectionMode.None };
for (int k = 0; k < 5; k++)
{
    var signal = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 1 + 0.5 * k, phase: k * 0.6));
    signal.LineWidth = 1.5f;
    ViewItem item = legend.Add("Series " + (k + 1));
    item.IsChecked = true;
    item.Swatch = signal.Color;
    item.Tag = signal;
}
legend.ItemChecked += (sender, e) => ((ScottPlot.IPlottable)e.Item.Tag).IsVisible = e.Item.IsChecked == true;
legend.ItemHovered += (sender, e) =>
{
    foreach (ViewItem item in legend.Items)
        ((ScottPlot.Plottables.Signal)item.Tag).LineWidth = item == e.Item ? 4 : 1.5f;
};
figure.Add(legend, new FigureRect(0.76, 0.03, 0.22, 0.4));

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
ScottPlot.PixelRect second = legend.ItemRect(legend.Items[1]);
Simulate.Click(input, new Pixel(second.Left + 16, (second.Top + second.Bottom) / 2));   // its check box
Simulate.Move(input, Center(legend.ItemRect(legend.Items[3])));
```

<a id="controls-long-list"></a>

## A long list

Only the rows in view are drawn, so a ListView can hold many thousands of items. Columns give it a header (a width of 0 takes the room left; AlignRight for numbers). The wheel, a drag on the rows (a finger) or the scroll bar scroll it; with SelectionMode.Multiple, Ctrl adds an item and Shift a range. Here 10 000 rows in the Dark style, scrolled with the wheel, and a range selected with Shift.

<img src="../images/cookbook/controls-long-list.png" alt="A long list">

<sub>[PNG](../images/cookbook/controls-long-list.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.LongList`</sub>

```cs
var list = new ListView { Style = ListStyle.Dark(), SelectionMode = SelectionMode.Multiple };
list.Columns.Add(new ViewColumn("#", 70, alignRight: true));
list.Columns.Add(new ViewColumn("Name"));
list.Columns.Add(new ViewColumn("Value", 110, alignRight: true));
var random = new Random(3);
for (int i = 0; i < 10000; i++)
    list.Add((i + 1).ToString(), "sample " + (i + 1), (random.NextDouble() * 1000).ToString("0.00"));   // Text, then the Values of the other columns
figure.Add(list, new FigureRect(0.05, 0.04, 0.9, 0.92));
figure.Background = new Color(17, 24, 39);

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
var over = Center(list.LastRect);
for (int k = 0; k < 4; k++) input.Process(new MouseWheelDown(over));   // 4 × 3 rows down
Simulate.Click(input, Center(list.ItemRect(list.Items[14])));
input.Process(new KeyDown(Key.Shift));
Simulate.Click(input, Center(list.ItemRect(list.Items[18])));
input.Process(new KeyUp(Key.Shift));
Simulate.Move(input, Center(list.ItemRect(list.Items[21])));
```

<a id="controls-figure-tree"></a>

## The figure as a tree

A TreeView of the figure: its axes, and in each axes its plottables, with columns for the type and a check box that shows and hides each one. Nodes open and close with their arrow, a double click or the Left and Right keys; ExpandAll opens them all. ListStyle.Frosted is frosted glass over the plot.

<img src="../images/cookbook/controls-figure-tree.png" alt="The figure as a tree">

<sub>[PNG](../images/cookbook/controls-figure-tree.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.FigureTree`</sub>

```cs
Axes2D plane = figure.AddAxes2D(new FigureRect(0, 0, 0.6, 0.5));
plane.Plot.Add.Signal(SampleData.Sin(100, amplitude: 2));
plane.Plot.Add.Signal(SampleData.Sin(100, amplitude: 1, phase: 1));
Axes3D space = figure.AddAxes3D(new FigureRect(0, 0.5, 1, 0.5));
space.Plot.Add.Sphere(new Coordinates3D(0, 0, 0), 1, 32, 20).LegendText = "Ball";
space.Plot.Add.Cylinder(new Coordinates3D(3, 0, -1), 0.6, 2).LegendText = "Post";

var tree = new TreeView { Style = ListStyle.Frosted() };
tree.Columns.Add(new ViewColumn("Element"));
tree.Columns.Add(new ViewColumn("Type", 120));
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
ViewItem post = root.Children[1].Children[1];
ScottPlot.PixelRect r = tree.ItemRect(post);
Simulate.Click(input, Center(r));                                               // selects "Post"
Simulate.Click(input, new Pixel(r.Left + 8 + 2 * 16 + 16 + 8, (r.Top + r.Bottom) / 2));   // its check box: hidden
```

<a id="controls-choices"></a>

## Choices: segmented, combo box, radio

Three ways to choose one option. SegmentedControl is a row of segments with a thumb that slides to the chosen one (SegmentedStyle presets Ios, Accent, Outline, Dark). ComboBox shows the chosen option and drops a menu of the others (here the colormap; the mouse is on Turbo). RadioGroup is a column (or row) of radio buttons (here the interpolation). Each raises SelectionChanged.

<img src="../images/cookbook/controls-choices.png" alt="Choices: segmented, combo box, radio">

<sub>[PNG](../images/cookbook/controls-choices.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.Choices`</sub>

```cs
Axes2D axes = figure.AddAxes2D(new FigureRect(0, 0.14, 0.66, 0.86));
var data = new double[30, 40];
for (int r = 0; r < 30; r++)
    for (int c = 0; c < 40; c++)
        data[r, c] = Math.Sin(c / 5.0) * Math.Cos(r / 4.0);
var heatmap = axes.Plot.Add.Heatmap(data);
axes.Plot.Axes.Margins(0, 0);

var tool = new SegmentedControl("Pan", "Zoom", "Select");
tool.SelectionChanged += (sender, e) => figure.Title = "Tool: " + tool.SelectedSegment;
figure.Add(tool, new FigureRect(0.02, 0.01, 0.42, 0.08));
figure.Add(new SegmentedControl("2D", "3D") { Style = SegmentedStyle.Accent() }, new FigureRect(0.47, 0.01, 0.2, 0.08));
figure.Add(new SegmentedControl("Day", "Week", "Month") { Style = SegmentedStyle.Outline(), SelectedIndex = 1 }, new FigureRect(0.7, 0.01, 0.28, 0.08));

var colormap = new ComboBox("Viridis", "Turbo", "Inferno", "Balance");
colormap.SelectionChanged += (sender, e) =>
{
    switch (colormap.SelectedOption)
    {
        case "Turbo": heatmap.Colormap = new ScottPlot.Colormaps.Turbo(); break;
        case "Inferno": heatmap.Colormap = new ScottPlot.Colormaps.Inferno(); break;
        case "Balance": heatmap.Colormap = new ScottPlot.Colormaps.Balance(); break;
        default: heatmap.Colormap = new ScottPlot.Colormaps.Viridis(); break;
    }
};
figure.Add(colormap, new FigureRect(0.7, 0.18, 0.28, 0.075));

var interpolation = new RadioGroup("Nearest", "Smooth");
interpolation.SelectionChanged += (sender, e) => heatmap.Smooth = interpolation.SelectedIndex == 1;
figure.Add(interpolation, new FigureRect(0.7, 0.62, 0.28, 0.2));

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
ScottPlot.PixelRect t = tool.LastRect;
Simulate.Click(input, new Pixel(t.Left + 3 + 1.5f * (t.Width - 6) / 3, (t.Top + t.Bottom) / 2));   // "Zoom"
ScottPlot.PixelRect i = interpolation.LastRect;
Simulate.Click(input, new Pixel(i.Left + 12, i.Top + 28 + 14));                                    // "Smooth"
Simulate.Click(input, Center(colormap.LastRect));                                                  // opens the combo box
PopupMenu menu = figure.Elements.OfType<PopupMenu>().First();
Simulate.Move(input, Center(menu.ItemRect("Turbo")));
```

<a id="controls-tooltips-range-number"></a>

## Tooltips, a range and a number

figure.Tooltips() shows a short text where the mouse rests: Set gives one to an element, and Providers give one anywhere (here the coordinates under the mouse in the plot). RangeSlider sets a range with two thumbs (here the X limits; drag between the thumbs to move it). NumericBox steps a number with − and +, the wheel or the arrow keys, or a sideways drag (here the frequency). The mouse rests on the frequency box.

<img src="../images/cookbook/controls-tooltips-range-number.png" alt="Tooltips, a range and a number">

<sub>[PNG](../images/cookbook/controls-tooltips-range-number.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.TooltipsRangeNumber`</sub>

```cs
Axes2D axes = figure.AddAxes2D(new FigureRect(0, 0, 1, 0.74));
double[] ys = new double[500];
axes.Plot.Add.Signal(ys, 0.2);
var frequency = new NumericBox("Frequency", 2, 0.5, 10, 0.5) { Unit = " Hz" };
Action fill = () => { for (int i = 0; i < ys.Length; i++) ys[i] = Math.Sin(i * 0.2 * frequency.Value * 0.1); };
frequency.ValueChanged += (sender, e) => fill();
fill();

var range = new RangeSlider("X", 0, 100) { Step = 1, MinimumRange = 5, ValueFormat = "0" };
range.RangeChanged += (sender, e) => axes.Plot.Axes.SetLimitsX(range.LowerValue, range.UpperValue);
range.SetRange(20, 70);
figure.Add(range, new FigureRect(0.04, 0.78, 0.92, 0.09));
figure.Add(frequency, new FigureRect(0.04, 0.89, 0.42, 0.09));

Tooltips tips = figure.Tooltips();
tips.Delay = 0;   // at once in the picture; half a second by default
tips.Set(range, "The X limits: drag a thumb, or the part between them");
tips.Set(frequency, "Frequency of the wave: −/+, the wheel, the arrow keys, or drag sideways");
tips.Providers.Add(p =>
{
    if (!axes.LastRect.Contains(p)) return null;
    ScottPlot.Coordinates c = axes.GetCoordinates(p);
    return string.Format("x = {0:0.0}\ny = {1:0.00}", c.X, c.Y);
});

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
ScottPlot.PixelRect box = frequency.LastRect;
Simulate.Click(input, new Pixel(box.Right - 10, (box.Top + box.Bottom) / 2));   // + : 2.5 Hz
Simulate.Move(input, new Pixel((box.Left + box.Right) / 2 + 40, (box.Top + box.Bottom) / 2));
```

<a id="controls-panel-tabs"></a>

## Tabs in a panel

AddTab splits a HoverPanel into tabs: the controls added after it go in that tab, a click on a tab shows them, and the panel takes their height. Here the Axes tab is shown.

<img src="../images/cookbook/controls-panel-tabs.png" alt="Tabs in a panel">

<sub>[PNG](../images/cookbook/controls-panel-tabs.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.PanelTabs`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

var panel = new HoverPanel("Settings");
figure.Add(panel, new FigureRect(0.92, 0.02, 0.065, 0.085));
panel.AddTab("Line");
var width = panel.Add(new Slider("Width", 0.5, 6, 2));
width.ValueChanged += (sender, e) => line.LineWidth = (float)width.Value;
panel.Add(new ToggleSwitch("Markers"));
panel.AddTab("Axes");
panel.Add(new ToggleSwitch("Grid", true)).Toggled += (sender, e) => axes.Plot.Grid.IsVisible = ((ToggleSwitch)sender).IsOn;
panel.Add(new SegmentedControl("Linear", "Log"));
panel.Add(new NumericBox("Ticks", 5, 2, 12, 1));
panel.AddTab("Colors");
panel.Add(new ColorPicker("Line", line.Color)).ColorChanged += (sender, e) => line.Color = ((ColorPicker)sender).Color;

Simulate.Move(figure.Input, new Pixel(1, 1));   // lays the figure out
panel.Open();
panel.SelectedTab = 1;                            // what a click on "Axes" does
```

<a id="controls-color-picker-recipe"></a>

## A color picker

ColorPicker shows a color and its hex code; a click opens a panel with a saturation and brightness square, a hue bar, an opacity bar (ShowAlpha) and Swatches. Dragging changes the color live (ColorChanged): here the line follows it. PanelStyle sets the panel's look (Frosted here).

<img src="../images/cookbook/controls-color-picker-recipe.png" alt="A color picker">

<sub>[PNG](../images/cookbook/controls-color-picker-recipe.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.ColorPickerRecipe`</sub>

```cs
Axes2D axes = figure.AddAxes2D(new FigureRect(0, 0, 1, 0.86));
var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
line.LineWidth = 3;
var picker = new ColorPicker("Line color", new Color(234, 88, 12, 220)) { PanelStyle = PanelStyle.Frosted() };
picker.ColorChanged += (sender, e) => line.Color = picker.Color;
line.Color = picker.Color;
figure.Add(picker, new FigureRect(0.03, 0.89, 0.4, 0.09));

Simulate.Move(figure.Input, new Pixel(1, 1));   // lays the figure out
Simulate.Click(figure.Input, Center(picker.LastRect));   // opens the panel above the box
```

<a id="controls-text-fields"></a>

## Text fields

TextField is a one-line text field: a click puts the caret in it (it takes the keyboard), a click elsewhere or Escape leaves it. Typing, Backspace, Delete, the arrows, Home, End, Shift to select and Ctrl+A work; TextChanged and Submitted (Enter) tell what happened. Here the first box filters a list as it is typed into, and the second sets the title on Enter.

<img src="../images/cookbook/controls-text-fields.png" alt="Text fields">

<sub>[PNG](../images/cookbook/controls-text-fields.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.TextFields`</sub>

```cs
Axes2D axes = figure.AddAxes2D(new FigureRect(0.42, 0, 0.58, 1));
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 2));
string[] names = { "Pressure", "Temperature", "Tension", "Torque", "Thrust", "Velocity", "Vorticity", "Volume" };
var list = new ListView();
Action filter = null;
var search = new TextField(null) { Placeholder = "Filter…" };
filter = () =>
{
    list.Items.Clear();
    foreach (string name in names)
        if (name.IndexOf(search.Text, StringComparison.OrdinalIgnoreCase) >= 0) list.Add(name);
};
search.TextChanged += (sender, e) => filter();
filter();
var title = new TextField("Title") { Placeholder = "Type and press Enter" };
title.Submitted += (sender, e) => axes.Plot.Title(title.Text);
figure.Add(search, new FigureRect(0.02, 0.02, 0.38, 0.08));
figure.Add(list, new FigureRect(0.02, 0.12, 0.38, 0.5));
figure.Add(title, new FigureRect(0.02, 0.66, 0.38, 0.08));

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
Simulate.Click(input, Center(title.LastRect));
input.Process(new TextInput("Sensor data"));
Simulate.Key(input, Key.Enter, Center(title.LastRect));                // the title
Simulate.Click(input, Center(search.LastRect));
foreach (char c in "te") input.Process(new TextInput(c.ToString()));   // filters as it is typed
```

<a id="controls-progress"></a>

## Progress

ProgressBar shows how much of a task is done (Value, 0 to 1) as a bar or a ring (ProgressStyle.Ring), with a label and the percentage; FillEndColor fades the fill to a second color. IsIndeterminate, for a task whose end is not known, runs a segment along the bar or spins the ring while a control shows the figure.

<img src="../images/cookbook/controls-progress.png" alt="Progress">

<sub>[PNG](../images/cookbook/controls-progress.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.Progress`</sub>

```cs
figure.Title = "Progress";
figure.Add(new ProgressBar("Download", 0.35), new FigureRect(0.05, 0.05, 0.9, 0.08));
figure.Add(new ProgressBar("Export", 0.8) { Style = new ProgressStyle { FillColor = new Color(124, 58, 237), FillEndColor = new Color(236, 72, 153), Thickness = 10 } }, new FigureRect(0.05, 0.17, 0.9, 0.08));
figure.Add(new ProgressBar("Waiting") { IsIndeterminate = true, Style = ProgressStyle.Light(new Color(22, 163, 74)) }, new FigureRect(0.05, 0.29, 0.9, 0.08));
figure.Add(new ProgressBar("Upload", 0.62) { Style = ProgressStyle.Ring() }, new FigureRect(0.08, 0.45, 0.25, 0.45));
figure.Add(new ProgressBar("Render", 0.9) { Style = new ProgressStyle { Kind = ProgressKind.Ring, Thickness = 9, FillColor = new Color(234, 88, 12), FillEndColor = new Color(250, 204, 21) } }, new FigureRect(0.38, 0.45, 0.25, 0.45));
figure.Add(new ProgressBar("Loading") { IsIndeterminate = true, Style = ProgressStyle.Ring(null, 4) }, new FigureRect(0.68, 0.45, 0.25, 0.45));
```

<a id="controls-color-panel-recipe"></a>

## A color panel

ColorPanel is the color chooser itself, as an element that stays in place: the ColorPicker opens one, and a figure holding only a panel makes a color chooser for any application (the WinForms and Blazor property inspectors use one). PreferredSize gives the size it wants; ColorChanged tells each change, live.

<img src="../images/cookbook/controls-color-panel-recipe.png" alt="A color panel">

<sub>[PNG](../images/cookbook/controls-color-panel-recipe.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.ColorPanelRecipe`</sub>

```cs
ScottPlot.PixelSize size = ColorPanel.PreferredSize();
Axes2D axes = figure.AddAxes2D(new FigureRect(0, 0, 0.6, 1));
var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
line.LineWidth = 3;
var panel = new ColorPanel(new Color(22, 163, 74));
panel.ColorChanged += (sender, e) => line.Color = panel.Color;
line.Color = panel.Color;
figure.Add(panel, new PixelPlacement(new ScottPlot.PixelRect(390, 390 + size.Width, 40 + size.Height, 40)));
```

---

← [Animations](animations.md) · [Cookbook index](README.md) · [3D: Quickstart](3d-quickstart.md) →
