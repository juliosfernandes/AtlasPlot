[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Controls for a plot

Controls that belong to an axes (a view cube, a navigation pad, an overview, a legend, a color range, a toolbar), and plottables that react to the pointer themselves: IClickable (pressed, released, clicked) and IHoverable (the mouse comes and goes).

Recipes on this page:

- [A button on the data](#controls-button-on-data)
- [Clickable 3D objects](#controls-clickable3-d)
- [A 3D push button and switch](#controls-push-button-and-switch)
- [A view cube](#controls-view-cube-recipe)
- [A navigation pad](#controls-navigation-pad-recipe)
- [An overview navigator](#controls-overview-navigator-recipe)
- [Color range and colormaps](#controls-color-range)
- [A legend view](#controls-legend-view-recipe)
- [Zoom, pan and select buttons, for a phone](#interaction-phone-toolbar)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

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

LegendView is a legend as a list control for a 2D or 3D axes: a row for each plottable with a legend text, its color, and a check box that shows and hides it; it follows the axes as plottables come and go. PlottableHovered tells which one the mouse is on: here it is drawn thicker. The second series was unchecked; the mouse is on the third. A ListBox of your own does the same with the IsChecked and the Swatch of its items, ItemChecked and ItemHovered.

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

<a id="interaction-phone-toolbar"></a>

## Zoom, pan and select buttons, for a phone

An AxesToolbar puts buttons in the corner of the axes, as MATLAB's axes toolbar: select, pan and zoom to a rectangle are modes, what a drag does with the mouse and with one finger (UserInputProcessor.DragMode), shown pressed while on and turned off by a second press; the house fits the view to the data. On a phone a finger alone cannot hold Ctrl or a second button, so the modes give it every drag; two fingers still pinch and pan. ButtonSize 44 makes the buttons as large as a fingertip. Here the select mode is on and a drag selected the points in its rectangle.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-phone-toolbar.png" alt="Zoom, pan and select buttons, for a phone">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-phone-toolbar.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.PhoneToolbar`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
Scatter2D points = axes.Plot.Add.Scatter2D(SampleData.RandomNormal(1, 300), SampleData.RandomNormal(2, 300));
points.SelectionChanged += (s, e) => axes.Plot.Title(points.SelectedIndices.Count + " points selected");
AxesToolbar toolbar = AxesToolbar.AddTo(axes);
toolbar.ButtonSize = 44;

toolbar.Press(AxesToolbarButtons.Select);   // as a tap on the first button
Simulate.Drag(figure.Input, axes.GetPixel(-1.2, 1.5), axes.GetPixel(0.8, -0.5));   // a drag across the cloud
```

---

← [Menus, bars and panels](menus.md) · [Cookbook index](README.md) · [Icons](icons.md) →
