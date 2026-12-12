[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Dragging

Plottables that implement IDraggable can be moved with a left drag that starts on them; elsewhere the left drag still zooms. Each plottable decides what a drag moves; Scatter2D moves a point or all of its points, as DragMode says.

Recipes on this page:

- [Drag a point](#dragging-drag-point)
- [Drag the whole plottable](#dragging-drag-plottable)
- [Constrain a drag](#dragging-vertical-only)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="dragging-drag-point"></a>

## Drag a point

With DragMode.Item a left drag on a point moves that point (its values in Xs and Ys change). The Dragged event follows the drag.

<img src="../images/cookbook/dragging-drag-point.png" alt="Drag a point">

<sub>[PNG](../images/cookbook/dragging-drag-point.png) · [SVG](../images/cookbook/dragging-drag-point.svg) · source: [`Dragging.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Dragging.cs) → `Dragging.DragPoint`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
Scatter2D points = axes.Add(new Scatter2D(SampleData.Linspace(0, 10, 11), SampleData.Sin(11, amplitude: 2)));
points.LineWidth = 1;
points.DragMode = DragMode.Item;
points.Dragged += (sender, e) => axes.Plot.Title(string.Format("point {0}: y = {1:0.00}", points.DraggedIndex, points.Ys[points.DraggedIndex]));

var input = new UserInputProcessor(figure);
Pixel from = axes.GetPixel(points.Xs[5], points.Ys[5]);
input.Process(new LeftMouseDown(from));
input.Process(new MouseMove(new Pixel(from.X, from.Y - 120)));
input.Process(new LeftMouseUp(new Pixel(from.X, from.Y - 120)));
```

<a id="dragging-drag-plottable"></a>

## Drag the whole plottable

With DragMode.Plottable a drag on any point moves all the points of the plottable.

<img src="../images/cookbook/dragging-drag-plottable.png" alt="Drag the whole plottable">

<sub>[PNG](../images/cookbook/dragging-drag-plottable.png) · source: [`Dragging.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Dragging.cs) → `Dragging.DragPlottable`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
Scatter2D fixedPoints = axes.Add(new Scatter2D(SampleData.RandomNormal(1, 40), SampleData.RandomNormal(2, 40)));
Scatter2D moved = axes.Add(new Scatter2D(SampleData.RandomNormal(3, 40), SampleData.RandomNormal(4, 40)));
moved.MarkerColor = Colors.Red;
moved.DragMode = DragMode.Plottable;

var input = new UserInputProcessor(figure);
Pixel from = axes.GetPixel(moved.Xs[0], moved.Ys[0]);
input.Process(new LeftMouseDown(from));
input.Process(new MouseMove(new Pixel(from.X + 150, from.Y)));
input.Process(new LeftMouseUp(new Pixel(from.X + 150, from.Y)));
```

<a id="dragging-vertical-only"></a>

## Constrain a drag

DragItem is an intent like the others: ActionStarting can change its pixel. Here the points only move vertically, however the mouse moves.

<img src="../images/cookbook/dragging-vertical-only.png" alt="Constrain a drag">

<sub>[PNG](../images/cookbook/dragging-vertical-only.png) · source: [`Dragging.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Dragging.cs) → `Dragging.VerticalOnly`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
Scatter2D points = axes.Add(new Scatter2D(SampleData.Linspace(0, 10, 11), new double[11]));
points.DragMode = DragMode.Item;

var input = new UserInputProcessor(figure);
input.ActionStarting += (sender, e) =>
{
    if (e.Intent == FigureIntent.DragItem) e.Pixel = new Pixel(e.Start.X, e.Pixel.Y);
};
Pixel from = axes.GetPixel(points.Xs[3], points.Ys[3]);
input.Process(new LeftMouseDown(from));
input.Process(new MouseMove(new Pixel(from.X + 200, from.Y - 100)));
input.Process(new LeftMouseUp(new Pixel(from.X + 200, from.Y - 100)));
```

---

← [Selection and highlight](selection.md) · [Cookbook index](README.md) · [3D: Quickstart](3d-quickstart.md) →
