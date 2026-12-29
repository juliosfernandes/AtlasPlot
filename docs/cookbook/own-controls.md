[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Themes and controls of your own

A dark theme for every control, names for a screen reader, a control that draws itself, and the attributes the designer reads.

Recipes on this page:

- [A dark theme and tooltips](#controls-dark-theme)
- [Names for a screen reader](#controls-screen-reader)
- [A control of your own](#controls-own-control)
- [A control the designer understands](#controls-designer-attributes)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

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

---

← [Icons](icons.md) · [Cookbook index](README.md) · [Ribbon](ribbon.md) →
