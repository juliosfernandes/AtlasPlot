[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Layout

Several axes in one figure: grids of subplots, cells that span rows or columns, axes in any rectangle, and insets drawn over other axes.

Recipes on this page:

- [A grid of subplots](#layout-subplots)
- [Cells that span rows or columns](#layout-spans)
- [An inset](#layout-inset)
- [Light and heavy plots in one figure](#layout-light-and-heavy)
- [Subplots and insets of every kind](#layout-insets-both-ways)
- [Shared X axes](#layout-shared-x)
- [Shared 3D view](#layout-shared-view)
- [Axes anywhere, in z-order](#layout-free-rectangles)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="layout-subplots"></a>

## A grid of subplots

Subplots(rows, columns) creates one 2D axes per cell, like matplotlib's plt.subplots, and returns them as [row, column].

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-subplots.png" alt="A grid of subplots">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-subplots.png) · [SVG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-subplots.svg) · source: [`Layout.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Layout.cs) → `Layout.Subplots`</sub>

```cs
Axes2D[,] axes = figure.Subplots(2, 2);

axes[0, 0].Plot.Add.Signal(SampleData.Sin(100));
axes[0, 1].Plot.Add.Signal(SampleData.Sin(100, amplitude: 1, phase: 1.5));
axes[1, 0].Plot.Add.ScatterPoints(SampleData.RandomNormal(1, 200), SampleData.RandomNormal(2, 200));
axes[1, 1].Plot.Add.Bars(new double[] { 3, 7, 5, 2 });

axes[0, 0].Plot.Title("sin");
axes[0, 1].Plot.Title("cos");
axes[1, 0].Plot.Title("random");
axes[1, 1].Plot.Title("bars");
```

<a id="layout-spans"></a>

## Cells that span rows or columns

A GridSpec places axes in cells; Cell(row, column, rowSpan, columnSpan) makes one axes cover several of them.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-spans.png" alt="Cells that span rows or columns">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-spans.png) · source: [`Layout.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Layout.cs) → `Layout.Spans`</sub>

```cs
GridSpec grid = figure.Grid(2, 3);

Axes2D wide = figure.AddAxes2D(grid.Cell(0, 0, 1, 2));
Axes2D tall = figure.AddAxes2D(grid.Cell(0, 2, 2, 1));
Axes2D small1 = figure.AddAxes2D(grid[1, 0]);
Axes2D small2 = figure.AddAxes2D(grid[1, 1]);

wide.Plot.Add.Signal(SampleData.Sin(200));
tall.Plot.Add.Bars(new double[] { 4, 9, 6 });
small1.Plot.Add.Signal(SampleData.RandomNormal(3, 50));
small2.Plot.Add.Signal(SampleData.RandomNormal(4, 50));
wide.Plot.Title("two columns");
tall.Plot.Title("two rows");
```

<a id="layout-inset"></a>

## An inset

AddInset2D places an axes inside another one, as fractions of its rectangle. The inset is drawn over its parent and follows it when the figure is resized.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-inset.png" alt="An inset">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-inset.png) · [SVG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-inset.svg) · source: [`Layout.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Layout.cs) → `Layout.Inset`</sub>

```cs
Axes2D main = figure.AddAxes2D();
main.Plot.Add.Signal(SampleData.Sin(500, amplitude: 3));
main.Plot.Title("Signal with a zoomed inset");

Axes2D inset = figure.AddInset2D(main, 0.55, 0.1, 0.4, 0.35);
inset.Plot.Add.Signal(SampleData.Sin(500, amplitude: 3));
inset.Plot.Axes.SetLimits(100, 150, 1.5, 3.2);
```

<a id="layout-light-and-heavy"></a>

## Light and heavy plots in one figure

The controls draw again only what changed: panning one axes, or a button lighting up, leaves the others as they are, so heavy and light plots can share a figure. AtlasPlot does not watch your data: after changing it, call Invalidate() on that axes alone.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-light-and-heavy.png" alt="Light and heavy plots in one figure">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-light-and-heavy.png) · source: [`Layout.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Layout.cs) → `Layout.LightAndHeavy`</sub>

```cs
GridSpec grid = figure.Grid(1, 2);
Axes2D heavy = figure.AddAxes2D(grid[0, 0]);
heavy.Plot.Add.Signal(SampleData.Sin(200000));

double[] levels = { 3, 5, 2, 4 };
Axes2D light = figure.AddAxes2D(grid[0, 1]);
light.Plot.Add.Bars(levels);

var button = figure.Add(new Button("Next"), new AnchorPlacement(AnchorEdges.Top | AnchorEdges.Right) { Parent = light, Width = 60, Height = 26 });
button.Click += (sender, e) =>
{
    light.Plot.Clear();
    System.Array.Reverse(levels);
    light.Plot.Add.Bars(levels);
    light.Invalidate();   // your data changed: draw this axes again
};
```

<a id="layout-insets-both-ways"></a>

## Subplots and insets of every kind

2D and 3D axes in a grid with insets both ways: a 3D inset over a 2D signal, a 2D inset over a 3D surface, and a race car lapping Interlagos with its player bar over that cell. In a FigureControl all of it is interactive at once; the demo opens on this figure.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-insets-both-ways.png" alt="Subplots and insets of every kind">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-insets-both-ways.png) · source: [`Layout.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Layout.cs) → `Layout.InsetsBothWays`</sub>

```cs
GridSpec grid = figure.Grid(2, 2);

Axes2D signal = figure.AddAxes2D(grid[0, 0]);
signal.Plot.Add.Signal(SampleData.Sin(400, amplitude: 2));
signal.Plot.Title("2D signal, 3D inset");
Axes3D sphere = figure.AddAxes3D(new InsetRect(signal, 0.64, 0.14, 0.34, 0.42));
sphere.Plot.Add.Sphere(new Coordinates3D(0, 0, 0), 1, 32, 16).ShowEdges = false;
sphere.Plot.Axes.Frameless();

Axes3D surface = figure.AddAxes3D(grid[0, 1]);
surface.Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40).ShowEdges = false;
surface.Plot.Title("3D surface, 2D inset");
double[] xs = SampleData.Linspace(-3, 3, 121);
Axes2D cut = figure.AddInset2D(surface, 0.66, 0.02, 0.33, 0.3);
cut.Plot.Add.Scatter(xs, xs.Select(x => SampleData.Peaks(x, 0)).ToArray()).MarkerSize = 0;

GridSpecCell bottom = grid.Cell(1, 0, 1, 2);
Axes3D track = figure.AddAxes3D(bottom);
var player = new AnimationPlayer(figure, SampleAnimations.InterlagosLaps(track, RaceCircuit.Interlagos())) { Loop = true };
figure.Add(new PlayerOverlay(player), bottom);   // the bar over the bottom cell only
player.Seek(10);
```

<a id="layout-shared-x"></a>

## Shared X axes

Subplots(rows, columns, shareX: true) gives every axes the same X limits, from the range of all their data, like matplotlib's sharex. Panning or zooming one moves all.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-shared-x.png" alt="Shared X axes">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-shared-x.png) · source: [`Layout.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Layout.cs) → `Layout.SharedX`</sub>

```cs
Axes2D[,] axes = figure.Subplots(2, 1, shareX: true);

double[] xs1 = SampleData.Linspace(0, 6, 61);
double[] xs2 = SampleData.Linspace(2, 10, 81);
axes[0, 0].Plot.Add.Scatter(xs1, SampleData.Sin(61)).MarkerSize = 0;
axes[1, 0].Plot.Add.Scatter(xs2, SampleData.Sin(81, amplitude: 3)).MarkerSize = 0;
axes[0, 0].Plot.Title("x from 0 to 6");
axes[1, 0].Plot.Title("x from 2 to 10, same X limits");
```

<a id="layout-shared-view"></a>

## Shared 3D view

ShareView links the view direction of 3D axes: the second axes turns to the first one's view, and rotating any of them turns all.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-shared-view.png" alt="Shared 3D view">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-shared-view.png) · source: [`Layout.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Layout.cs) → `Layout.SharedView`</sub>

```cs
GridSpec grid = figure.Grid(1, 2);
Axes3D left = figure.AddAxes3D(grid[0, 0]);
Axes3D right = figure.AddAxes3D(grid[0, 1]);
left.Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
right.Plot.Add.Function(SampleData.Sinc, -10, 10, -10, 10, 40, 40);

left.ShareView(right);
left.Rotate(-60, 25);   // turns both
```

<a id="layout-free-rectangles"></a>

## Axes anywhere, in z-order

A FigureRect puts an axes in any rectangle of the figure, as fractions from its top-left corner. ZIndex decides which axes is drawn on top.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-free-rectangles.png" alt="Axes anywhere, in z-order">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-free-rectangles.png) · source: [`Layout.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Layout.cs) → `Layout.FreeRectangles`</sub>

```cs
Axes2D back = figure.AddAxes2D(new FigureRect(0, 0, 0.7, 0.7));
Axes2D front = figure.AddAxes2D(new FigureRect(0.35, 0.35, 0.65, 0.65));
front.ZIndex = 1;
front.Plot.FigureBackground.Color = ScottPlot.Colors.White;   // opaque, so it hides what is behind

back.Plot.Add.Signal(SampleData.Sin(100));
front.Plot.Add.Signal(SampleData.RandomNormal(5, 100));
back.Plot.Title("z-order 0");
front.Plot.Title("z-order 1, drawn on top");
```

---

← [3D: Custom plottables and games](3d-custom.md) · [Cookbook index](README.md) · [Panels and docking](panels.md) →
