[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Dragging

Plottables that implement IDraggable can be moved with a left drag that starts on them; elsewhere the left drag still zooms. Each plottable decides what a drag moves; Scatter2D moves a point or all of its points, as DragMode says.

Recipes on this page:

- [Drag a point](#dragging-drag-point)
- [Drag the whole plottable](#dragging-drag-plottable)
- [Constrain a drag](#dragging-vertical-only)
- [Drag the selection, Ctrl: vertical, Alt: horizontal](#dragging-constrain-with-keys)
- [Drag a ScottPlot object](#dragging-drag-scott-plot-line)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="dragging-drag-point"></a>

## Drag a point

With DragMode.Item a left drag on a point moves that point (its values in Xs and Ys change). The Dragged event follows the drag.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/dragging-drag-point.png" alt="Drag a point">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/dragging-drag-point.png) · [SVG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/dragging-drag-point.svg) · source: [`Dragging.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Dragging.cs) → `Dragging.DragPoint`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
Scatter2D points = axes.Plot.Add.Scatter2D(SampleData.Linspace(0, 10, 11), SampleData.Sin(11, amplitude: 2));
points.LineWidth = 1;
points.DragMode = DragMode.Item;
points.Dragged += (sender, e) => axes.Plot.Title(string.Format("point {0}: y = {1:0.00}", points.DraggedIndex, points.Ys[points.DraggedIndex]));

var input = figure.Input;
Pixel from = axes.GetPixel(points.Xs[5], points.Ys[5]);
input.Process(new LeftMouseDown(from));
input.Process(new MouseMove(new Pixel(from.X, from.Y - 120)));
input.Process(new LeftMouseUp(new Pixel(from.X, from.Y - 120)));
```

<a id="dragging-drag-plottable"></a>

## Drag the whole plottable

With DragMode.Plottable a drag on any point moves all the points of the plottable.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/dragging-drag-plottable.png" alt="Drag the whole plottable">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/dragging-drag-plottable.png) · source: [`Dragging.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Dragging.cs) → `Dragging.DragPlottable`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
Scatter2D fixedPoints = axes.Plot.Add.Scatter2D(SampleData.RandomNormal(1, 40), SampleData.RandomNormal(2, 40));
Scatter2D moved = axes.Plot.Add.Scatter2D(SampleData.RandomNormal(3, 40), SampleData.RandomNormal(4, 40));
moved.MarkerColor = Colors.Red;
moved.DragMode = DragMode.Plottable;

var input = figure.Input;
Pixel from = axes.GetPixel(moved.Xs[0], moved.Ys[0]);
input.Process(new LeftMouseDown(from));
input.Process(new MouseMove(new Pixel(from.X + 150, from.Y)));
input.Process(new LeftMouseUp(new Pixel(from.X + 150, from.Y)));
```

<a id="dragging-vertical-only"></a>

## Constrain a drag

DragItem is an intent like the others: ActionStarting can change its pixel. Here the points only move vertically, however the mouse moves.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/dragging-vertical-only.png" alt="Constrain a drag">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/dragging-vertical-only.png) · source: [`Dragging.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Dragging.cs) → `Dragging.VerticalOnly`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
Scatter2D points = axes.Plot.Add.Scatter2D(SampleData.Linspace(0, 10, 11), new double[11]);
points.DragMode = DragMode.Item;

var input = figure.Input;
input.ActionStarting += (sender, e) =>
{
    if (e.Intent == FigureIntent.DragItem) e.Pixel = new Pixel(e.Start.X, e.Pixel.Y);
};
Pixel from = axes.GetPixel(points.Xs[3], points.Ys[3]);
input.Process(new LeftMouseDown(from));
input.Process(new MouseMove(new Pixel(from.X + 200, from.Y - 100)));
input.Process(new LeftMouseUp(new Pixel(from.X + 200, from.Y - 100)));
```

<a id="dragging-constrain-with-keys"></a>

## Drag the selection, Ctrl: vertical, Alt: horizontal

DragMode.Selection moves the selected points together. By default Ctrl + drag selects and Alt + drag does nothing; here both drag a point first (Ctrl + drag elsewhere still selects), and ActionStarting keeps the move vertical while Ctrl is held and horizontal while Alt is held.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/dragging-constrain-with-keys.png" alt="Drag the selection, Ctrl: vertical, Alt: horizontal">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/dragging-constrain-with-keys.png) · source: [`Dragging.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Dragging.cs) → `Dragging.ConstrainWithKeys`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
Scatter2D points = axes.Plot.Add.Scatter2D(SampleData.Linspace(0, 10, 11), new double[11]);
points.DragMode = DragMode.Selection;

var input = figure.Input;
input.Bindings.BindFirst(Gesture.Drag(MouseButton.Left, Modifiers.Control), FigureIntent.DragItem);   // Ctrl + drag on a point drags it
input.Bindings.Bind(Gesture.Drag(MouseButton.Left, Modifiers.Alt), FigureIntent.DragItem);
input.ActionStarting += (sender, e) =>
{
    if (e.Intent != FigureIntent.DragItem || e.Phase != DragPhase.Move) return;
    if (input.Keys.IsPressed(Key.Control)) e.Pixel = new Pixel(e.Start.X, e.Pixel.Y);
    else if (input.Keys.IsPressed(Key.Alt)) e.Pixel = new Pixel(e.Pixel.X, e.Start.Y);
};

Simulate.Drag(input, axes.GetPixel(2.5, 0.5), axes.GetPixel(6.5, -0.5), Key.Control);  // select 3 to 6
Simulate.Drag(input, axes.GetPixel(4, 0), axes.GetPixel(7, 0.6), Key.Control);         // up only
```

<a id="dragging-drag-scott-plot-line"></a>

## Drag a ScottPlot object

ScottPlot plottables have no AtlasPlot capabilities, but any action can be replaced. Here the DragItem default action is wrapped: a drag that starts on the vertical line moves it, any other drag does what it did before.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/dragging-drag-scott-plot-line.png" alt="Drag a ScottPlot object">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/dragging-drag-scott-plot-line.png) · source: [`Dragging.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Dragging.cs) → `Dragging.DragScottPlotLine`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(100, amplitude: 2));
var line = axes.Plot.Add.VerticalLine(30);

var input = figure.Input;
Action<FigureActionEventArgs> defaultDrag = input.DefaultActions[FigureIntent.DragItem];
bool onLine = false;
input.SetDefaultAction(FigureIntent.DragItem, e =>
{
    if (e.Phase == DragPhase.Begin) onLine = Math.Abs(axes.GetPixel(line.X, 0).X - e.Pixel.X) < 6;
    if (!onLine) { defaultDrag(e); return; }
    if (e.Phase == DragPhase.Move) line.X = axes.GetCoordinates(e.Pixel).X;
    e.Changed = true;
});

Simulate.Drag(input, axes.GetPixel(30, 0), axes.GetPixel(70, 0));
```

---

← [Selection and highlight](selection.md) · [Cookbook index](README.md) · [Hit tests](hit-tests.md) →
