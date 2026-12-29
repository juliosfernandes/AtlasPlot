[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Controls and clickable plottables

Buttons, and plottables that react to the pointer themselves: IClickable (pressed, released, clicked) and IHoverable (the mouse comes and goes). A ControlStyle gives them a modern look: rounded corners, colors for each state, a border and a soft shadow.

Recipes on this page:

- [Button styles](#controls-button-styles)
- [A button on the data](#controls-button-on-data)
- [Clickable 3D objects](#controls-clickable3-d)
- [A 3D push button and switch](#controls-push-button-and-switch)
- [Toggle styles](#controls-toggle-styles)
- [Check boxes and radio buttons](#controls-check-boxes-and-radio-buttons)
- [Sliders](#controls-sliders)
- [A drawn context menu](#controls-drawn-context-menu)
- [A menu of a control](#controls-control-menu)
- [A toolbar for any window](#controls-toolbar-for-any-window)
- [A list with no room below](#controls-list-with-no-room-below)
- [A canvas](#controls-canvas-recipe)
- [A menu bar and a dropdown](#controls-menu-bar-and-dropdown)
- [Menu bars on any side](#controls-menu-bars-on-sides)
- [A settings panel on hover](#controls-settings-panel)
- [Panel styles](#controls-panel-styles)
- [Frosted glass](#controls-frosted-glass)
- [An interactive legend](#controls-interactive-legend)
- [A long list](#controls-long-list)
- [Select several items](#controls-select-several)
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
- [Choices: segmented, combo box, radio](#controls-choices)
- [Tooltips, a range and a number](#controls-tooltips-range-number)
- [Tabs in a panel](#controls-panel-tabs)
- [A color picker](#controls-color-picker-recipe)
- [Text fields](#controls-text-fields)
- [Progress](#controls-progress)
- [A color panel](#controls-color-panel-recipe)
- [A dark theme and tooltips](#controls-dark-theme)
- [A title bar](#controls-title-bar-recipe)
- [Names for a screen reader](#controls-screen-reader)
- [A control of your own](#controls-own-control)
- [A control the designer understands](#controls-designer-attributes)
- [Knobs and gauges](#controls-knobs-and-gauges)
- [A search box](#controls-search-box-recipe)
- [A password field](#controls-password-recipe)
- [Chips](#controls-chips-recipe)
- [A date picker](#controls-date-picker-recipe)
- [An editable grid](#controls-data-grid-recipe)
- [A view cube](#controls-view-cube-recipe)
- [A navigation pad](#controls-navigation-pad-recipe)
- [An overview navigator](#controls-overview-navigator-recipe)
- [A status bar](#controls-status-bar-recipe)
- [Color range and colormaps](#controls-color-range)
- [A legend view](#controls-legend-view-recipe)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="controls-button-styles"></a>

## Button styles

Four presets of ControlStyle (Light, Dark, Accent, Outline), any of them changed further: here a green pill and a disabled button. Each button lights up under the mouse and sinks a little while pressed; in the image the mouse is over the second one and the third is held down.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-button-styles.png" alt="Button styles">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-button-styles.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.ButtonStyles`</sub>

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
foreach (Button button in figure.Elements.OfType<Button>())
    button.Click += (sender, e) => axes.Plot.Title(((Button)sender).Content + " clicked");

var input = figure.Input;
Simulate.Move(input, new Pixel(318, 50));                    // over "Dark"
input.Process(new LeftMouseDown(new Pixel(518, 50)));        // "Accent" held down
```

<a id="controls-button-on-data"></a>

## A button on the data

A Button2D is a plottable: tied to a point of the data, it moves with pan and zoom and keeps its size on screen. Its Alignment says which part of it sits on the point (here LowerCenter, above the peak) and Clicked tells when it is clicked; the mouse is over it in the image.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-button-on-data.png" alt="A button on the data">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-button-on-data.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.ButtonOnData`</sub>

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

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-clickable3-d.png" alt="Clickable 3D objects">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-clickable3-d.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.Clickable3D`</sub>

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

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-push-button-and-switch.png" alt="A 3D push button and switch">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-push-button-and-switch.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.PushButtonAndSwitch`</sub>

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

ToggleSwitch is an on/off control; its ToggleStyle presets are different designs: Ios, Material, Fluent, Square, Labeled and Checkbox, each off (left) and on (right). A click on the switch or its label flips IsChecked and raises IsCheckedChanged; the knob slides. The mouse has just clicked the Fluent switch on (its knob grows under the mouse), and the last row is disabled.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-toggle-styles.png" alt="Toggle styles">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-toggle-styles.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.ToggleStyles`</sub>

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
        toggle.IsCheckedChanged += (sender, e) => figure.Title = ((ToggleSwitch)sender).Content + (((ToggleSwitch)sender).IsChecked == true ? " on" : " off");
        figure.Add(toggle, new FigureRect(0.08 + 0.46 * on, 0.03 + 0.125 * i, 0.4, 0.1));
    }
figure.Add(new ToggleSwitch("Disabled") { IsEnabled = false }, new FigureRect(0.08, 0.03 + 0.125 * 6, 0.4, 0.1));
figure.Add(new ToggleSwitch("Disabled (on)", true) { IsEnabled = false, Style = ToggleStyle.Checkbox() }, new FigureRect(0.54, 0.03 + 0.125 * 6, 0.4, 0.1));

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out: the toggles know where they are
ToggleSwitch fluent = figure.Elements.OfType<ToggleSwitch>().First(t => t.Content == "Fluent");
var onFluent = new Pixel(fluent.LastRect.Left + 20, (fluent.LastRect.Top + fluent.LastRect.Bottom) / 2);
Simulate.Move(input, onFluent);
Simulate.Click(input, onFluent);   // flips it on: the title says so
```

<a id="controls-check-boxes-and-radio-buttons"></a>

## Check boxes and radio buttons

CheckBox is a ToggleSwitch that looks like a check box. RadioButton is one choice of several: checking it unchecks the others in its panel, or the others with its GroupName wherever they are; RadioGroup has all its choices in one control. Both raise IsCheckedChanged, and Button.Command runs a FigureCommand (or any ICommand) and is disabled while it cannot run.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-check-boxes-and-radio-buttons.png" alt="Check boxes and radio buttons">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-check-boxes-and-radio-buttons.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.CheckBoxesAndRadioButtons`</sub>

```cs
var axes = new Axes2D();
var curve = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
var grid = new CheckBox("Grid", true);
grid.IsCheckedChanged += (sender, e) => axes.Plot.Grid.IsVisible = grid.IsChecked == true;
var markers = new CheckBox("Markers");
markers.IsCheckedChanged += (sender, e) => curve.MaximumMarkerSize = markers.IsChecked == true ? 8 : 0;

var choices = new StackPanel { Spacing = 4 };
foreach (var choice in new[] { Tuple.Create("Thin", 1f), Tuple.Create("Medium", 2.5f), Tuple.Create("Thick", 5f) })
{
    var button = new RadioButton(choice.Item1);
    button.IsCheckedChanged += (sender, e) => { if (button.IsChecked == true) curve.LineWidth = choice.Item2; };
    choices.Children.Add(button);
}
((RadioButton)choices.Children[1]).IsChecked = true;

var side = new StackPanel { Width = 170, Margin = 14, Spacing = 8 };
side.Children.Add(new TextBlock("Show") { FontWeight = FontWeight.Bold });
side.Children.Add(grid);
side.Children.Add(markers);
side.Children.Add(new TextBlock("Line") { FontWeight = FontWeight.Bold, Margin = new Thickness(0, 8, 0, 0) });
side.Children.Add(choices);
side.Children.Add(new Button("Fit") { Command = new FigureCommand("Fit", () => axes.Plot.Axes.AutoScale()), Margin = new Thickness(0, 8, 0, 0) });
side.Children.Add(new Button("Undo") { Command = new FigureCommand("Undo") { CanExecute = false } });

var root = new DockPanel();
root.Children.Add(side);   // at the left, the side of a child that says none
root.Children.Add(axes);   // the last one fills
figure.Content = root;
```

<a id="controls-sliders"></a>

## Sliders

A Slider sets a value by dragging its thumb, clicking on its track, the wheel or the arrow keys; ValueChanged tells when it changes. Here they shape the curve: SliderStyle presets Fluent (the default), Modern, Material, Minimal and Bar (with IsSnapToTickEnabled and ticks), and a vertical one. The frequency slider is being dragged.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-sliders.png" alt="Sliders">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-sliders.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.Sliders`</sub>

```cs
Axes2D axes = figure.AddAxes2D(new FigureRect(0, 0, 0.86, 0.56));
double[] ys = new double[400];
ScottPlot.Plottables.Signal signal = axes.Plot.Add.Signal(ys, 0.025);
axes.Plot.Axes.SetLimits(0, 10, -3.2, 3.2);

var amplitude = new Slider("Amplitude", 0, 3, 2) { Style = SliderStyle.Modern() };
var frequency = new Slider("Frequency", 0.1, 3, 1) { Style = SliderStyle.Material() };
var phase = new Slider("Phase", 0, 6.28, 0) { Style = SliderStyle.Minimal() };
var harmonics = new Slider("Harmonics", 1, 7, 1) { TickFrequency = 1, IsSnapToTickEnabled = true, TickPlacement = TickPlacement.BottomRight, Style = SliderStyle.Bar() };
var offset = new Slider("Offset", -1, 1, 0) { Orientation = Orientation.Vertical, Style = SliderStyle.Modern(new Color(22, 163, 74)) };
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

A StackPanel lays out a combo box, a date picker, a color picker and a button in a row, each as large as it wants. Here it is docked at the top of a figure; in a Windows Forms window, form.Controls.Add(new ControlHost(toolbar)) puts the same panel among the other controls of a form, where the lists, the calendar and the colors open past its edges.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-toolbar-for-any-window.png" alt="A toolbar for any window">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-toolbar-for-any-window.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.ToolbarForAnyWindow`</sub>

```cs
var axes = new Axes2D();
var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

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
toolbar.Children.Add(width);
toolbar.Children.Add(date);
toolbar.Children.Add(color);
toolbar.Children.Add(fit);

figure.Add(toolbar, DockPlacement.Top);
figure.Add(axes);
```

<a id="controls-list-with-no-room-below"></a>

## A list with no room below

The list of a ComboBox opens below its box, or above it where there is no room, as here, and scrolls when it is taller than the figure. In a Windows Forms window, figureControl.AllowPopupsOutside = true lets the lists and menus of a figure open past the edges of the window instead, as native ones do.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-list-with-no-room-below.png" alt="A list with no room below">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-list-with-no-room-below.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.ListWithNoRoomBelow`</sub>

```cs
Axes2D axes = figure.Add(new Axes2D(), new FigureRect(0, 0, 1, 0.88));
var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
var width = new ComboBox("Hairline", "Thin", "Medium", "Thick") { SelectedItem = "Medium" };
width.SelectionChanged += (sender, e) => { line.LineWidth = 1 + 2 * width.SelectedIndex; axes.Invalidate(); };
line.LineWidth = 1 + 2 * width.SelectedIndex;
figure.Add(width, AnchorPlacement.BottomLeft(120, 30));

Simulate.Move(figure.Input, new Pixel(300, 200));   // the first action lays the figure out: the box has its place
width.IsDropDownOpen = true;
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

<a id="controls-interactive-legend"></a>

## An interactive legend

A ListBox of the series: each item has a check box (IsChecked) and a color swatch (Swatch), and its Tag is the plottable. ItemChecked shows and hides the series; ItemHovered makes the series under the mouse thicker. The second series was just unchecked and the mouse is over the fourth.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-interactive-legend.png" alt="An interactive legend">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-interactive-legend.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.InteractiveLegend`</sub>

```cs
Axes2D axes = figure.AddAxes2D(new FigureRect(0, 0, 0.74, 1));
var legend = new ListBox { SelectionMode = SelectionMode.None };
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

Only the rows in view are drawn, so a ListBox can hold many thousands of items. Columns give it a header (a width of 0 takes the room left; AlignRight for numbers). The wheel, a drag on the rows (a finger) or the scroll bar scroll it; with SelectionMode.Multiple, Ctrl adds an item and Shift a range. Here 10 000 rows in the Dark style, scrolled with the wheel, and a range selected with Shift.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-long-list.png" alt="A long list">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-long-list.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.LongList`</sub>

```cs
var list = new ListBox { Style = ListStyle.Dark(), SelectionMode = SelectionMode.Multiple };
list.Columns.Add(new DataGridColumn("#", 70, alignRight: true));
list.Columns.Add(new DataGridColumn("Name"));
list.Columns.Add(new DataGridColumn("Value", 110, alignRight: true));
var random = new Random(3);
for (int i = 0; i < 10000; i++)
    list.Add((i + 1).ToString(), "sample " + (i + 1), (random.NextDouble() * 1000).ToString("0.00"));   // Text, then the Values of the other columns
figure.Add(list, new FigureRect(0.05, 0.04, 0.9, 0.92));
figure.Background = Theme.Dark().Background;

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

<a id="controls-choices"></a>

## Choices: segmented, combo box, radio

Three ways to choose one option. SegmentedControl is a row of segments with a thumb that slides to the chosen one (SegmentedStyle presets Ios, Accent, Outline, Dark). ComboBox shows the chosen option and drops a menu of the others (here the colormap; the mouse is on Turbo). RadioGroup is a column (or row) of radio buttons (here the interpolation). Each raises SelectionChanged.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-choices.png" alt="Choices: segmented, combo box, radio">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-choices.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.Choices`</sub>

```cs
Axes2D axes = figure.AddAxes2D(new FigureRect(0, 0.14, 0.66, 0.86));
var data = new double[30, 40];
for (int r = 0; r < 30; r++)
    for (int c = 0; c < 40; c++)
        data[r, c] = Math.Sin(c / 5.0) * Math.Cos(r / 4.0);
var heatmap = axes.Plot.Add.Heatmap(data);
axes.Plot.Axes.Margins(0, 0);

var tool = new SegmentedControl("Zoom", "Pan", "None");   // what a left drag does
FigureIntent[] drags = { FigureIntent.ZoomToRectangle, FigureIntent.Pan, new FigureIntent("Nothing") };
tool.SelectionChanged += (sender, e) => figure.Input.DragMode = drags[tool.SelectedIndex];
figure.Add(tool, new FigureRect(0.02, 0.01, 0.42, 0.08));
var frame = new SegmentedControl("Axes", "Bare") { Style = SegmentedStyle.Accent() };
frame.SelectionChanged += (sender, e) => { foreach (ScottPlot.IAxis axis in axes.Plot.Axes.GetAxes()) axis.IsVisible = frame.SelectedIndex == 0; };
figure.Add(frame, new FigureRect(0.47, 0.01, 0.2, 0.08));
var part = new SegmentedControl("Left", "All", "Right") { Style = SegmentedStyle.Outline(), SelectedIndex = 1 };
part.SelectionChanged += (sender, e) => axes.Plot.Axes.SetLimitsX(part.SelectedIndex == 2 ? 20 : 0, part.SelectedIndex == 0 ? 20 : 40);
figure.Add(part, new FigureRect(0.7, 0.01, 0.28, 0.08));

var colormap = new ComboBox("Viridis", "Turbo", "Inferno", "Balance");
colormap.SelectionChanged += (sender, e) =>
{
    switch (colormap.SelectedItem)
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
Simulate.Click(input, new Pixel(t.Left + 3 + 1.5f * (t.Width - 6) / 3, (t.Top + t.Bottom) / 2));   // "Pan"
ScottPlot.PixelRect i = interpolation.LastRect;
Simulate.Click(input, new Pixel(i.Left + 12, i.Top + 28 + 14));                                    // "Smooth"
Simulate.Click(input, Center(colormap.LastRect));                                                  // opens the combo box
ContextMenu menu = figure.Elements.OfType<ContextMenu>().First();
Simulate.Move(input, Center(menu.ItemRect("Turbo")));
```

<a id="controls-tooltips-range-number"></a>

## Tooltips, a range and a number

figure.Tooltips() shows a short text where the mouse rests: Set gives one to an element, and Providers give one anywhere (here the coordinates under the mouse in the plot). RangeSlider sets a range with two thumbs (here the X limits; drag between the thumbs to move it). NumericUpDown steps a number with − and +, the wheel or the arrow keys, or a sideways drag (here the frequency). The mouse rests on the frequency box.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-tooltips-range-number.png" alt="Tooltips, a range and a number">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-tooltips-range-number.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.TooltipsRangeNumber`</sub>

```cs
Axes2D axes = figure.AddAxes2D(new FigureRect(0, 0, 1, 0.74));
double[] ys = new double[500];
axes.Plot.Add.Signal(ys, 0.2);
var frequency = new NumericUpDown("Frequency", 2, 0.5, 10, 0.5) { Unit = " Hz" };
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
tips.Set(frequency, "Frequency of the wave: the arrows, the wheel, the arrow keys, or drag sideways");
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

<a id="controls-color-picker-recipe"></a>

## A color picker

ColorPicker shows a color and its hex code; a click opens a panel with a saturation and brightness square, a hue bar, an opacity bar (IsAlphaEnabled) and a palette (PaletteColors). Dragging changes the color live (ColorChanged): here the line follows it. PanelStyle sets the panel's look (Frosted here).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-color-picker-recipe.png" alt="A color picker">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-color-picker-recipe.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.ColorPickerRecipe`</sub>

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

TextBox is a one-line text field: a click puts the caret in it (it takes the keyboard), a click elsewhere or Escape leaves it. Typing, Backspace, Delete, the arrows, Home, End, Shift to select and Ctrl+A work; TextChanged and Submitted (Enter) tell what happened. Here the first box filters a list as it is typed into, and the second sets the title on Enter.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-text-fields.png" alt="Text fields">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-text-fields.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.TextFields`</sub>

```cs
Axes2D axes = figure.AddAxes2D(new FigureRect(0.42, 0, 0.58, 1));
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 2));
string[] names = { "Pressure", "Temperature", "Tension", "Torque", "Turbidity", "Velocity", "Voltage", "Volume" };
var list = new ListBox();
Action filter = null;
var search = new TextBox(null) { PlaceholderText = "Filter…" };
filter = () =>
{
    list.Items.Clear();
    foreach (string name in names)
        if (name.IndexOf(search.Text, StringComparison.OrdinalIgnoreCase) >= 0) list.Add(name);
};
search.TextChanged += (sender, e) => filter();
filter();
var title = new TextBox("Title") { PlaceholderText = "Type and press Enter" };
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

ProgressBar shows how much of a task is done (Value, from Minimum to Maximum: 0 to 100) as a bar or a ring (ProgressStyle.Ring), with a label and the percentage; FillEndColor fades the fill to a second color. IsIndeterminate, for a task whose end is not known, runs a segment along the bar or spins the ring while a control shows the figure.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-progress.png" alt="Progress">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-progress.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.Progress`</sub>

```cs
figure.Title = "Progress";
figure.Add(new ProgressBar("Download", 35), new FigureRect(0.05, 0.05, 0.9, 0.08));
figure.Add(new ProgressBar("Export", 80) { Style = new ProgressStyle { FillColor = new Color(124, 58, 237), FillEndColor = new Color(236, 72, 153), Thickness = 10 } }, new FigureRect(0.05, 0.17, 0.9, 0.08));
figure.Add(new ProgressBar("Waiting") { IsIndeterminate = true, Style = ProgressStyle.Light(new Color(22, 163, 74)) }, new FigureRect(0.05, 0.29, 0.9, 0.08));
figure.Add(new ProgressBar("Upload", 62) { Style = ProgressStyle.Ring() }, new FigureRect(0.08, 0.45, 0.25, 0.45));
figure.Add(new ProgressBar("Render", 90) { Style = new ProgressStyle { Kind = ProgressKind.Ring, Thickness = 9, FillColor = new Color(234, 88, 12), FillEndColor = new Color(250, 204, 21) } }, new FigureRect(0.38, 0.45, 0.25, 0.45));
figure.Add(new ProgressBar("Loading") { IsIndeterminate = true, Style = ProgressStyle.Ring(null, 4) }, new FigureRect(0.68, 0.45, 0.25, 0.45));
```

<a id="controls-color-panel-recipe"></a>

## A color panel

ColorView is the color chooser itself, as an element that stays in place: the ColorPicker opens one, and a figure holding only a panel makes a color chooser for any application (the WinForms and Blazor property inspectors use one). PreferredSize gives the size it wants; ColorChanged tells each change, live.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-color-panel-recipe.png" alt="A color panel">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-color-panel-recipe.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.ColorPanelRecipe`</sub>

```cs
ScottPlot.PixelSize size = ColorView.PreferredSize();
Axes2D axes = figure.AddAxes2D(new FigureRect(0, 0, 0.6, 1));
var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
line.LineWidth = 3;
var panel = new ColorView(new Color(22, 163, 74));
panel.ColorChanged += (sender, e) => line.Color = panel.Color;
line.Color = panel.Color;
figure.Add(panel, new PixelPlacement(new ScottPlot.PixelRect(390, 390 + size.Width, 40 + size.Height, 40)));
```

<a id="controls-dark-theme"></a>

## A dark theme and tooltips

figure.ApplyWidgetTheme(WidgetTheme.Dark) gives every control of the figure (and its context menu, toasts and tooltips) the dark preset of its style; WidgetTheme.Light goes back. Every control is a Widget: IsEnabled (a disabled control takes no input) and ToolTip, shown when the mouse rests on it. The mouse rests on the slider.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-dark-theme.png" alt="A dark theme and tooltips">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-dark-theme.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.DarkTheme`</sub>

```cs
figure.Background = Theme.Dark().Background;
var table = new TableLayout(new[] { TableSize.Auto, TableSize.Pixels(240) }, Enumerable.Repeat(TableSize.Auto, 7).ToArray()) { Padding = 16, RowSpacing = 10 };
Axes2D axes = figure.AddAxes2D(new FigureRect(0.54, 0, 0.46, 0.8));
axes.Plot.DataBackground.Color = Theme.Dark().Surface;
axes.Plot.Axes.Color(Theme.Dark().Text);
axes.Plot.Grid.MajorLineColor = Theme.Dark().Border;
axes.Plot.Grid.MinorLineColor = Theme.Dark().Border.WithAlpha((byte)110);
var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
var patterns = new[] { ScottPlot.LinePattern.Solid, ScottPlot.LinePattern.Dashed, ScottPlot.LinePattern.Dotted };
line.LineWidth = 4;
line.Color = Theme.Dark().Accent;

var grid = new ToggleSwitch(null, true);
grid.IsCheckedChanged += (sender, e) => axes.Plot.Grid.IsVisible = grid.IsChecked == true;
var width = new Slider(null, 1, 10, 4) { ToolTip = "The line width, in pixels" };
width.ValueChanged += (sender, e) => line.LineWidth = (float)width.Value;
var pattern = new SegmentedControl("Solid", "Dash", "Dot");
pattern.SelectionChanged += (sender, e) => line.LinePattern = patterns[pattern.SelectedIndex];
var color = new ColorPicker(null, line.Color);
color.ColorChanged += (sender, e) => line.Color = color.Color;
var name = new TextBox(null, "Pressure");
name.TextChanged += (sender, e) => axes.Plot.Title(name.Text);
var unit = new ComboBox("Pascal", "Bar") { SelectedIndex = 0 };
unit.SelectionChanged += (sender, e) => axes.Plot.Axes.Left.Label.Text = unit.SelectedItem;
string[] labels = { "Grid", "Width", "Line", "Color", "Name", "Unit", "Export" };
FigureElement[] controls = { grid, width, pattern, color, name, unit, new Button("Export…") { IsEnabled = false, ToolTip = "Nothing to export yet" } };
for (int r = 0; r < labels.Length; r++)
{
    figure.Add(new TextBlock(labels[r]), table.Cell(r, 0, vertical: CellAlignment.Center));
    CellAlignment across = controls[r] is ToggleSwitch ? CellAlignment.Start : CellAlignment.Stretch;
    figure.Add(controls[r], table.Cell(r, 1, horizontal: across, vertical: CellAlignment.Center));
}
figure.ApplyWidgetTheme(WidgetTheme.Dark);
figure.Tooltips().Delay = 0;   // at once in the picture
Simulate.Move(figure.Input, new Pixel(1, 1));
Simulate.Move(figure.Input, Center(controls[1].LastRect));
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

<a id="controls-screen-reader"></a>

## Names for a screen reader

A screen reader (Narrator, NVDA, the browser's) is told of every control and axes: what it is, its text or label, its value, and for an axes its title, limits and data. AutomationProperties.SetName names what shows only a picture, and SetHelpText adds a sentence, as in Avalonia. An element of your own describes itself with an AutomationPeer (OnCreateAutomationPeer).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-screen-reader.png" alt="Names for a screen reader">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-screen-reader.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.ScreenReader`</sub>

```cs
var play = new Button(IconSource.FromStream(SampleData.Asset("icon-play.svg")));
var speed = new Slider("Speed", 0, 10, 4);
var progress = new ProgressBar("Simulation", 0);
bool playing = false;
double step = speed.Value / 10;
speed.ValueChanged += (sender, e) => step = speed.Value / 10;
play.Click += (sender, e) => { progress.Value = 0; playing = true; };
figure.OnEachFrame(time =>
{
    if (playing) progress.Value = Math.Min(100, progress.Value + step);
    playing = playing && progress.Value < 100;
    return playing;
});
var panel = new StackPanel { Spacing = 12, Margin = 40 };
panel.Children.Add(play);
panel.Children.Add(speed);
panel.Children.Add(progress);
figure.Content = panel;

AutomationProperties.SetName(play, "Play");   // it shows only an icon
AutomationProperties.SetHelpText(play, "Runs the simulation from the start");
```

<a id="controls-own-control"></a>

## A control of your own

A control is a FigureElement that draws itself on the Skia canvas it is given (ISkiaRenderable) and takes the mouse over it (IInputElement). When the mouse changes only its own look, it calls Invalidate() and returns no redraw: the next frame draws this control again, and the plot below (here a million points) is replayed from what was recorded, not drawn again. Return a result that needs a redraw (InputResult.Done) when your code may have changed anything else, or raise your events with RaiseChanged, which asks for the whole figure when someone listens. Its properties set their fields with SetProperty: a change from code shows at once, without a refresh, as with the library's controls (label.Text = \"…\" is enough). Here the mouse is on the cell 2C.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-own-control.png" alt="A control of your own">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-own-control.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.OwnControl`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
double[] walk = SampleData.RandomNormal(1, 1000000);
for (int i = 1; i < walk.Length; i++) walk[i] += walk[i - 1];   // a random walk, the same every time
axes.Plot.Add.Signal(walk);
var grid = figure.Add(new CellGrid(), new FigureRect(0.06, 0.06, 0.3, 0.3));
grid.HoverColor = new SkiaSharp.SKColor(22, 163, 74);   // shown at the next frame, without a refresh

Simulate.Move(figure.Input, new Pixel(1, 1));   // lays the figure out
ScottPlot.PixelRect r = grid.LastRect;
Simulate.Move(figure.Input, new Pixel(r.Left + r.Width * 2.5f / 4, r.Top + r.Height * 1.5f / 3));
```

<a id="controls-designer-attributes"></a>

## A control the designer understands

AtlasPlot.Designer reads attributes on a control of yours, at no cost when the program runs. Those of System.ComponentModel, which Visual Studio knows too: [Browsable(false)] hides a property or an event, [Category] groups the inspector, [Description] is its tip, [DisplayName] the name shown, [DefaultValue] the value never written, [ToolboxItem(false)] keeps a class out of the toolbox. And those of AtlasPlot.Design: [ToolboxGroup] and [ToolboxIcon] (an embedded SVG) place it in the toolbox, [DesignerCaption] says which text takes the name of a control dropped (meter1), [DesignerEditor] asks for an editor of several lines, of a file path or of code. Here two Meter controls; the attributes are on the class Meter below the recipe.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-designer-attributes.png" alt="A control the designer understands">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-designer-attributes.png) · source: [`Controls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Controls.cs) → `Controls.DesignerAttributes`</sub>

```cs
var panel = new StackPanel { Spacing = 12, Margin = new Thickness(24) };
panel.Children.Add(new Meter { Label = "Load", Level = 0.35 });
panel.Children.Add(new Meter { Label = "Memory", Level = 0.8 });
figure.Content = panel;
```

<a id="controls-knobs-and-gauges"></a>

## Knobs and gauges

Knob is a rotary control: drag it up or down, or use the wheel and the arrow keys; a double click goes back to DefaultValue. Gauge shows a value on a dial with colored Zones and a needle (ShowNeedle false fills the arc instead). Here the knobs drive the gauges.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-knobs-and-gauges.png" alt="Knobs and gauges">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-knobs-and-gauges.png) · source: [`InputControls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/InputControls.cs) → `Controls.KnobsAndGauges`</sub>

```cs
var table = new TableLayout(new[] { TableSize.Star(), TableSize.Star(), TableSize.Star() }, new[] { TableSize.Star(), TableSize.Star() });
var speed = new Gauge("speed", 0, 240, 0) { Unit = " km/h" };
speed.Zones.Add(new GaugeZone(0, 160, new Color(34, 197, 94)));
speed.Zones.Add(new GaugeZone(160, 200, new Color(234, 179, 8)));
speed.Zones.Add(new GaugeZone(200, 240, new Color(239, 68, 68)));
var load = new Gauge("load", 0, 100, 0) { Unit = "%", ShowNeedle = false, NeedleColor = new Color(37, 99, 235), TickCount = 5 };
var temperature = new Gauge("temperature", -20, 120, 0) { Unit = " °C" };
temperature.Zones.Add(new GaugeZone(90, 120, new Color(239, 68, 68)));
figure.Add(speed, table.Cell(0, 0));
figure.Add(load, table.Cell(0, 1));
figure.Add(temperature, table.Cell(0, 2));

var throttle = new Knob("Throttle", 0, 240, 150) { Unit = "" };
var cpu = new Knob("CPU", 0, 100, 64) { Step = 1, Unit = "%", FillColor = new Color(124, 58, 237) };
var heat = new Knob("Heat", -20, 120, 72) { Step = 1, Unit = "°", FillColor = new Color(234, 88, 12) };
throttle.ValueChanged += (s, e) => speed.Value = throttle.Value;
cpu.ValueChanged += (s, e) => load.Value = cpu.Value;
heat.ValueChanged += (s, e) => temperature.Value = heat.Value;
speed.Value = throttle.Value; load.Value = cpu.Value; temperature.Value = heat.Value;
figure.Add(throttle, table.Cell(1, 0, horizontal: CellAlignment.Center, vertical: CellAlignment.Center));
figure.Add(cpu, table.Cell(1, 1, horizontal: CellAlignment.Center, vertical: CellAlignment.Center));
figure.Add(heat, table.Cell(1, 2, horizontal: CellAlignment.Center, vertical: CellAlignment.Center));
```

<a id="controls-search-box-recipe"></a>

## A search box

AutoCompleteBox suggests as it is typed in (autocomplete): the texts of ItemsSource that contain the text, matching part in bold, or what SuggestionProvider returns. ↑ and ↓ move through the list, Enter or a click chooses (SelectionChanged), Escape closes it; the × clears the text. Here \"te\" was typed and ↓ pressed twice.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-search-box-recipe.png" alt="A search box">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-search-box-recipe.png) · source: [`InputControls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/InputControls.cs) → `Controls.SearchBoxRecipe`</sub>

```cs
Axes2D axes = figure.AddAxes2D(AnchorPlacement.Fill(0));
((AnchorPlacement)axes.Placement).MarginTop = 48;
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
var search = new AutoCompleteBox("Find a series…");
search.ItemsSource.AddRange(new[] { "Pressure", "Temperature", "Tension", "Torque", "Turbidity", "Velocity", "Voltage", "Volume", "Water content" });
search.SelectionChanged += (s, e) => axes.Plot.Title(e.Suggestion);
figure.Add(search, AnchorPlacement.TopLeft(260, 34, 6));

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));
Simulate.Click(input, Center(search.LastRect));
input.Process(new TextInput("t"));
input.Process(new TextInput("e"));
Simulate.Key(input, Key.Down, Center(search.LastRect));
Simulate.Key(input, Key.Down, Center(search.LastRect));
```

<a id="controls-password-recipe"></a>

## A password field

TextBox.PasswordChar hides what is typed behind that character; RevealPassword shows it as it is, for an eye button. A password field cannot be copied or cut, a screen reader is not told its text, and Ctrl with the arrows jumps to its ends, not to its words. Here two fields; the eye of the second was clicked, so it shows its text.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-password-recipe.png" alt="A password field">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-password-recipe.png) · source: [`InputControls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/InputControls.cs) → `Controls.PasswordRecipe`</sub>

```cs
IconSource eye = IconSource.FromSvg("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='currentColor' stroke-width='2'>"
    + "<path d='M2 12s4-7 10-7 10 7 10 7-4 7-10 7S2 12 2 12z'/><circle cx='12' cy='12' r='3'/></svg>");
var user = new TextBox("User", "ana");
var password = new TextBox("Password") { PasswordChar = '\u25CF' };
var pin = new TextBox("PIN") { PasswordChar = '*' };
var show = new Button(eye) { ToolTip = "Show the PIN" };
show.Click += (s, e) => pin.RevealPassword = !pin.RevealPassword;
var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
row.Add(pin);
row.Add(show);
var signIn = new Button("Sign in") { IsEnabled = false };
var status = new TextBlock("");
signIn.Click += (s, e) => status.Text = "Signed in as " + user.Text;   // the program reads Text: never shown
EventHandler filled = (s, e) => signIn.IsEnabled = user.Text.Length > 0 && password.Text.Length > 0 && pin.Text.Length == 4;
user.TextChanged += filled;
password.TextChanged += filled;
pin.TextChanged += filled;
var form = new StackPanel { Spacing = 8, Margin = new Thickness(16), Width = 300, HorizontalAlignment = HorizontalAlignment.Left };
form.Add(user);
form.Add(password);
form.Add(row);
form.Add(signIn);
form.Add(status);
figure.Content = form;

var input = figure.Input;
figure.Layout(640, 480);
Simulate.Click(input, Center(password.LastRect));
foreach (char c in "s3cret!") input.Process(new TextInput(c.ToString()));
Simulate.Click(input, Center(pin.LastRect));
foreach (char c in "4721") input.Process(new TextInput(c.ToString()));
Simulate.Click(input, Center(show.LastRect));
```

<a id="controls-chips-recipe"></a>

## Chips

ChipGroup shows chips (tags, filters) that flow in rows: a click selects or unselects one (SelectionMode), the × of a removable one removes it; SelectionChanged and ChipRemoved tell what happened. Here filters with colored dots select which series show, and removable tags below.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-chips-recipe.png" alt="Chips">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-chips-recipe.png) · source: [`InputControls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/InputControls.cs) → `Controls.ChipsRecipe`</sub>

```cs
Axes2D axes = figure.AddAxes2D(AnchorPlacement.Fill(0));
((AnchorPlacement)axes.Placement).MarginTop = 92;
var filters = new ChipGroup();
for (int k = 0; k < 4; k++)
{
    var signal = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 1 + k * 0.6, phase: k * 0.7));
    Chip chip = filters.Add("Sensor " + (k + 1));
    chip.Swatch = signal.Color;
    chip.Tag = signal;
    chip.IsSelected = k != 1;
    signal.IsVisible = chip.IsSelected;
}
filters.SelectionChanged += (s, e) => { foreach (Chip c in filters.Chips) ((ScottPlot.IPlottable)c.Tag).IsVisible = c.IsSelected; };
figure.Add(filters, AnchorPlacement.Top(float.NaN, 8));
var tags = new ChipGroup { SelectionMode = SelectionMode.None };
foreach (string t in new[] { "calibrated", "2026", "lab B", "draft" }) tags.Add(t, canRemove: true);
var below = AnchorPlacement.Top(float.NaN, 8);
below.MarginTop = 48;
figure.Add(tags, below);
```

<a id="controls-date-picker-recipe"></a>

## A date picker

CalendarDatePicker shows a date (and with ShowTime a time) and opens a calendar: arrows to the months around, the days of the week of the culture, today ringed, the chosen day filled, and hours and minutes. A click on a day chooses it (SelectedDateChanged); the arrow keys move the day. Calendar is the calendar alone, to keep in a figure.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-date-picker-recipe.png" alt="A date picker">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-date-picker-recipe.png) · source: [`InputControls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/InputControls.cs) → `Controls.DatePickerRecipe`</sub>

```cs
var picker = new CalendarDatePicker(new DateTime(2026, 12, 15, 9, 30, 0)) { ShowTime = true };
figure.Add(picker, AnchorPlacement.TopLeft(margin: 10));
var calendar = new AtlasPlot.Controls.Calendar(new DateTime(2026, 12, 24)) { Culture = CultureInfo.GetCultureInfo("pt-BR") };
figure.Add(calendar, AnchorPlacement.TopRight(margin: 10));
picker.SelectedDateChanged += (s, e) => figure.Title = string.Format("Chosen: {0:yyyy-MM-dd HH:mm}", picker.SelectedDate);
calendar.SelectedDatesChanged += (s, e) => figure.Title = string.Format("Chosen: {0:yyyy-MM-dd}", calendar.SelectedDate);
Simulate.Move(figure.Input, new Pixel(1, 1));
Simulate.Click(figure.Input, Center(picker.LastRect));   // opens the calendar
```

<a id="controls-data-grid-recipe"></a>

## An editable grid

DataGrid is a ListBox whose cells can be edited: a double click on a cell (or Enter on a row) puts a text field over it, Enter or a click elsewhere keeps the text. CellEditEnding can check it first (here a value must be a number) or refuse it; CellEditEnded tells it changed. Columns with IsReadOnly are not edited. The Value of the second row is being edited.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-data-grid-recipe.png" alt="An editable grid">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-data-grid-recipe.png) · source: [`InputControls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/InputControls.cs) → `Controls.DataGridRecipe`</sub>

```cs
var grid = new DataGrid(
    new DataGridColumn("Parameter", 150) { IsReadOnly = true },
    new DataGridColumn("Value", 110, alignRight: true),
    new DataGridColumn("Unit"));
grid.Add("Length", "12.5", "m");
grid.Add("Diameter", "0.3", "m");
grid.Add("Flow speed", "2.4", "m/s");
grid.Add("Density", "998", "kg/m³");
grid.Add("Slope", "4", "°");
grid.CellEditEnding += (s, e) =>
{
    double v;
    if (e.Column == 1 && !double.TryParse(e.NewText, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) e.Cancel = true;
};
figure.Add(grid, AnchorPlacement.Fill(10));
Simulate.Move(figure.Input, new Pixel(1, 1));
grid.BeginEdit(grid.Items[1], 1);
```

<a id="controls-view-cube-recipe"></a>

## A view cube

ViewCube.AddTo(axes) puts the navigation cube of CAD programs in the top right corner of a 3D axes. It turns with the view; a click on a face looks straight at it, on an edge or a corner between its faces, and the house goes back to the default view, with the axes centered and fitted again (GoHome does it from code). The camera turns there smoothly (AnimationSeconds). The mouse is on the top front right corner.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-view-cube-recipe.png" alt="A view cube">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-view-cube-recipe.png) · source: [`PlotControls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/PlotControls.cs) → `Controls.ViewCubeRecipe`</sub>

```cs
Axes3D axes = figure.AddAxes3D();
axes.Plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3);
ViewCube cube = ViewCube.AddTo(axes);
var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
ScottPlot.PixelRect r = cube.LastRect;
Simulate.Move(input, new Pixel(r.Left + r.Width * 0.6f, r.Top + r.Height * 0.36f));
```

<a id="controls-navigation-pad-recipe"></a>

## A navigation pad

NavigationPad.AddTo(axes) puts on-screen navigation in a corner of an axes, for a touch screen: the joystick turns a 3D view (pans a 2D one) while it is held, faster the farther it is pushed; the arrows pan; + and − zoom while pressed; the house resets the view. It works with any axes through IRotatable, IPannable, IZoomable and IAutoScalable.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-navigation-pad-recipe.png" alt="A navigation pad">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-navigation-pad-recipe.png) · source: [`PlotControls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/PlotControls.cs) → `Controls.NavigationPadRecipe`</sub>

```cs
Axes3D space = figure.AddAxes3D(new FigureRect(0, 0, 0.55, 1));
space.Plot.Add.Function((x, y) => Math.Exp(-(x * x + y * y) / 4) * Math.Cos(x * 2), -4, 4, -4, 4);
NavigationPad.AddTo(space);
Axes2D plane = figure.AddAxes2D(new FigureRect(0.57, 0, 0.43, 1));
plane.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
NavigationPad.AddTo(plane);
```

<a id="controls-overview-navigator-recipe"></a>

## An overview navigator

OverviewNavigator.AddTo(main, overview) draws a window over a small overview plot of the whole data that shows and sets the X range of the main plot, as the range selectors of signal and financial charts do: drag the window, drag its edges, or click beside it. Panning or zooming the main plot moves the window.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-overview-navigator-recipe.png" alt="An overview navigator">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-overview-navigator-recipe.png) · source: [`PlotControls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/PlotControls.cs) → `Controls.OverviewNavigatorRecipe`</sub>

```cs
var random = new Random(4);
double[] ys = new double[5000];
double y = 0;
for (int i = 0; i < ys.Length; i++) { y += random.NextDouble() - 0.5; ys[i] = y + 3 * Math.Sin(i / 300.0); }
Axes2D main = figure.AddAxes2D(new FigureRect(0, 0, 1, 0.74));
main.Plot.Add.Signal(ys);
Axes2D overview = figure.AddAxes2D(new FigureRect(0, 0.76, 1, 0.24));
overview.Plot.Add.Signal(ys);
overview.Plot.Axes.Margins(0, 0.1);
main.Plot.Axes.SetLimitsX(1800, 2600);
OverviewNavigator.AddTo(main, overview);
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

<a id="controls-color-range"></a>

## Color range and colormaps

ColorRangeBar is an interactive colorbar: drag its handles to set the range the colors spread over (the colors hold beyond it), drag between them to move it, double click to reset; RangeChanged tells when, here to set the heatmap's ManualRange. ColormapPicker is a combo box of colormaps shown with their gradients.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-color-range.png" alt="Color range and colormaps">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-color-range.png) · source: [`PlotControls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/PlotControls.cs) → `Controls.ColorRange`</sub>

```cs
var data = new double[60, 80];
for (int r = 0; r < 60; r++)
    for (int c = 0; c < 80; c++)
        data[r, c] = Math.Sin(c / 9.0) * Math.Cos(r / 7.0) * 10 + r * 0.1;
Axes2D axes = figure.AddAxes2D(AnchorPlacement.Fill(0));
((AnchorPlacement)axes.Placement).MarginRight = 110;
((AnchorPlacement)axes.Placement).MarginTop = 46;
var heatmap = axes.Plot.Add.Heatmap(data);
axes.Plot.Axes.Margins(0, 0);

var picker = new ColormapPicker();
figure.Add(picker, AnchorPlacement.TopLeft(margin: 6));
heatmap.Colormap = picker.Colormap;
var bar = new ColorRangeBar(picker.Colormap, -10, 16) { Label = "value" };
figure.Add(bar, new AnchorPlacement(AnchorEdges.Top | AnchorEdges.Right | AnchorEdges.Bottom, 96) { MarginTop = 46, MarginRight = 6, MarginBottom = 10 });
picker.SelectionChanged += (sender, e) => { heatmap.Colormap = picker.Colormap; bar.Colormap = picker.Colormap; };
bar.RangeChanged += (sender, e) => heatmap.ManualRange = new ScottPlot.Range(bar.LowerValue, bar.UpperValue);
bar.SetRange(-4, 9);
```

<a id="controls-legend-view-recipe"></a>

## A legend view

LegendView is a legend as a list control for a 2D or 3D axes: a row for each plottable with a legend text, its color, and a check box that shows and hides it; it follows the axes as plottables come and go. PlottableHovered tells which one the mouse is on: here it is drawn thicker. The second series was unchecked; the mouse is on the third.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-legend-view-recipe.png" alt="A legend view">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-legend-view-recipe.png) · source: [`PlotControls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/PlotControls.cs) → `Controls.LegendViewRecipe`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
for (int k = 0; k < 4; k++)
{
    var signal = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 1 + k * 0.6, phase: k * 0.7));
    signal.LegendText = "Sensor " + (k + 1);
    signal.LineWidth = 1.5f;
}
var legend = new LegendView(axes);
legend.PlottableHovered += (sender, e) =>
{
    foreach (var s in axes.Plot.GetPlottables().OfType<ScottPlot.Plottables.Signal>()) s.LineWidth = s == e.Plottable ? 4 : 1.5f;
};
figure.Add(legend, new AnchorPlacement(AnchorEdges.Top | AnchorEdges.Right) { Parent = axes }.WithMargin(10));

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));
ScottPlot.PixelRect second = legend.ItemRect(legend.Items[1]);
Simulate.Click(input, new Pixel(second.Left + 16, (second.Top + second.Bottom) / 2));
Simulate.Move(input, new Pixel(second.Left + 80, (second.Top + second.Bottom) / 2 + 28));
```

---

← [Animations](animations.md) · [Cookbook index](README.md) · [Containers](containers.md) →
