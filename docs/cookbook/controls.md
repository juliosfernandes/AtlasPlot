[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Buttons and inputs

Buttons, switches, check boxes, sliders, numbers, lists of choices, text, dates and colors: the controls that set a value or run a command. A style gives each its look, with colors for each state.

Recipes on this page:

- [Button styles](#controls-button-styles)
- [Toggle styles](#controls-toggle-styles)
- [Check boxes and radio buttons](#controls-check-boxes-and-radio-buttons)
- [Sliders](#controls-sliders)
- [A list with no room below](#controls-list-with-no-room-below)
- [Choices: segmented, combo box, radio](#controls-choices)
- [Tooltips, a range and a number](#controls-tooltips-range-number)
- [A color picker](#controls-color-picker-recipe)
- [Text fields](#controls-text-fields)
- [Progress](#controls-progress)
- [A color panel](#controls-color-panel-recipe)
- [Knobs and gauges](#controls-knobs-and-gauges)
- [A search box](#controls-search-box-recipe)
- [A password field](#controls-password-recipe)
- [A form that checks its values](#controls-validated-form-recipe)
- [Chips](#controls-chips-recipe)
- [A date picker](#controls-date-picker-recipe)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="controls-button-styles"></a>

## Button styles

Four presets of ControlStyle (Light, Dark, Accent, Outline), any of them changed further: here a green pill and a disabled button. Each button lights up under the mouse and sinks a little while pressed; in the image the mouse is over the second one and the third is held down. HyperlinkButton, as in Avalonia, is a link: underlined text in the theme's Link color; a click raises Click and opens its NavigateUri in the browser or the mail program, as the window that shows the figure opens links; once opened, IsVisited draws it toward purple, as the first link. Only http, https and mailto addresses open; any other only raises Click.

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

figure.Add(new HyperlinkButton("Documentation", new Uri("https://github.com/juliosfernandes/AtlasPlot")) { IsVisited = true },
    new FigureRect(0.06, 0.30, 0.25, 0.07));
figure.Add(new HyperlinkButton("Write to us", new Uri("mailto:someone@example.org")), new FigureRect(0.37, 0.30, 0.25, 0.07));

var input = figure.Input;
Simulate.Move(input, new Pixel(318, 50));                    // over "Dark"
input.Process(new LeftMouseDown(new Pixel(518, 50)));        // "Accent" held down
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

<a id="controls-validated-form-recipe"></a>

## A form that checks its values

The errors of a value come from its binding (a text that does not convert, a setter that throws: the field keeps the text, the data keeps its value and the message says so), from the data annotations of the property (Required, Range, RegularExpression, StringLength, your own), or from the INotifyDataErrorInfo of its class; a TextBox checks itself too: Pattern (with PatternMessage) for a text written in a form, IsRequired, and AllowedCharacters, which leaves out the other characters as they are typed. A field shows its error with a red border and the message below it, which takes room; ErrorDisplay.Tip puts it in a tip with an icon instead. The panel's HasErrors keeps OK disabled while there is one; Validate() checks every field and goes to the first wrong one. Here the age broke its Range, and the postal code its pattern.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-validated-form-recipe.png" alt="A form that checks its values">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/controls-validated-form-recipe.png) · source: [`InputControls.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/InputControls.cs) → `Controls.ValidatedFormRecipe`</sub>

```cs
var data = new SignUp();
var name = new TextBox("Name");
name.Bind("Text", new Binding("Name") { Source = data });
var age = new TextBox("Age") { AllowedCharacters = "0-9" };
age.Bind("Text", new Binding("Age") { Source = data });
var postal = new TextBox("Postal code") { Pattern = @"\d{5}-\d{3}", PatternMessage = "Write it as 12345-678", IsRequired = true, AllowedCharacters = "0-9-" };
postal.Bind("Text", new Binding("PostalCode") { Source = data });
var ok = new Button("OK");
var status = new TextBlock("");
var form = new StackPanel { Spacing = 8, Margin = new Thickness(16), Width = 300, HorizontalAlignment = HorizontalAlignment.Left };
form.Add(name);
form.Add(age);
form.Add(postal);
form.Add(ok);
form.Add(status);
// OK waits for a form without errors; a click checks it all once more
form.HasErrorsChanged += (s, e) => ok.IsEnabled = !form.HasErrors;
ok.IsEnabled = !form.HasErrors;
ok.Click += (s, e) => status.Text = form.Validate() ? "Sent: " + data.Name + ", " + data.Age + ", " + data.PostalCode : "Look at the fields in red";
figure.Content = form;

var input = figure.Input;
figure.Layout(640, 480);
Simulate.Click(input, Center(age.LastRect));
age.SelectAll();
foreach (char c in "200") input.Process(new TextInput(c.ToString()));
figure.Layout(640, 480);   // the message of the age took room: the fields below moved
Simulate.Click(input, Center(postal.LastRect));
foreach (char c in "1234-56") input.Process(new TextInput(c.ToString()));
Simulate.Click(input, Center(name.LastRect));   // the postal code was left: its pattern is checked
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

---

← [Containers](containers.md) · [Cookbook index](README.md) · [Lists, trees and grids](lists.md) →
