[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Selection, dragging and hit tests

Plottables that implement ISelectable, ISelectableRegion and IHighlightable can be selected with a click or a rectangle and highlight the point under the mouse; those that implement IDraggable can be moved with a left drag that starts on them. Each one draws its selection and decides what a drag moves. Scatter2D is such a plottable; ScottPlot's own plottables are not. A hit test says what is under the mouse: a HitTestResult with the plottable, the item, the distance and a Tag, the same in 2D and 3D, also in the interaction events (e.Hit, menu.Hit).

Recipes on this page:

- [Select and deselect with a rectangle](#selection-select-region)
- [Click to select a point](#selection-click-select)
- [Highlight under the mouse](#selection-hover)
- [ScottPlot plottables are not selectable](#selection-only-capable-plottables)
- [Select and highlight in 3D](#selection-select-region3-d)
- [Delete the selected points](#selection-delete-selected)
- [Drag a point](#dragging-drag-point)
- [Drag the whole plottable](#dragging-drag-plottable)
- [Constrain a drag](#dragging-vertical-only)
- [Drag the selection, Ctrl: vertical, Alt: horizontal](#dragging-constrain-with-keys)
- [Drag a ScottPlot object](#dragging-drag-scott-plot-line)
- [Drag the parts of a plottable](#hit-tests-plottable-parts)
- [A context menu for the item under the mouse](#hit-tests-context-menu-for-item)
- [What a click hit, in 2D and 3D](#hit-tests-click-hit)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="selection-select-region"></a>

## Select and deselect with a rectangle

Ctrl + left drag from left to right selects the points inside the rectangle (blue), and from right to left deselects them (gray). Scatter2D rings the selected points and raises SelectionChanged. While the rectangle is dragged the points already look as they will be (ISelectionPreview), and SelectionChanged comes when the button is released: here many were selected, and a second drag, still held, is about to deselect some.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/selection-select-region.png" alt="Select and deselect with a rectangle">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/selection-select-region.png) · [SVG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/selection-select-region.svg) · source: [`Selection.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Selection.cs) → `Selection.SelectRegion`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
Scatter2D points = axes.Plot.Add.Scatter2D(SampleData.RandomNormal(1, 300), SampleData.RandomNormal(2, 300));
points.SelectionChanged += (sender, e) => axes.Plot.Title(points.SelectedIndices.Count + " points selected");

var input = figure.Input;
input.Process(new KeyDown(Key.Control));
input.Process(new LeftMouseDown(new Pixel(150, 100)));
input.Process(new MouseMove(new Pixel(500, 380)));
input.Process(new LeftMouseUp(new Pixel(500, 380)));     // selected

input.Process(new LeftMouseDown(new Pixel(380, 300)));
input.Process(new MouseMove(new Pixel(260, 180)));       // from right to left, still held: a preview
```

<a id="selection-click-select"></a>

## Click to select a point

A left click selects the point under the mouse; Ctrl + click adds another (or removes one already selected). A click on nothing clears the selection.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/selection-click-select.png" alt="Click to select a point">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/selection-click-select.png) · source: [`Selection.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Selection.cs) → `Selection.ClickSelect`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
double[] xs = SampleData.Linspace(0, 10, 21);
Scatter2D points = axes.Plot.Add.Scatter2D(xs, SampleData.Sin(21, amplitude: 2));
points.LineWidth = 1;

var input = figure.Input;
Pixel first = axes.GetPixel(points.Xs[5], points.Ys[5]);
Pixel second = axes.GetPixel(points.Xs[14], points.Ys[14]);
input.Process(new LeftMouseDown(first));
input.Process(new LeftMouseUp(first));
input.Process(new KeyDown(Key.Control));
input.Process(new LeftMouseDown(second));
input.Process(new LeftMouseUp(second));
```

<a id="selection-hover"></a>

## Highlight under the mouse

Moving the mouse highlights the point under it (the Hover intent): Scatter2D draws it larger, in HighlightColor.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/selection-hover.png" alt="Highlight under the mouse">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/selection-hover.png) · source: [`Selection.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Selection.cs) → `Selection.Hover`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
double[] xs = SampleData.Linspace(0, 10, 21);
Scatter2D points = axes.Plot.Add.Scatter2D(xs, SampleData.Sin(21, amplitude: 2));

var input = figure.Input;
input.Process(new MouseMove(axes.GetPixel(points.Xs[8], points.Ys[8])));
```

<a id="selection-only-capable-plottables"></a>

## ScottPlot plottables are not selectable

Any ScottPlot plottable can go in an Axes2D, but only plottables with the selection capabilities react: the rectangle selects the Scatter2D points (blue) and leaves the ScottPlot scatter (gray) alone.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/selection-only-capable-plottables.png" alt="ScottPlot plottables are not selectable">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/selection-only-capable-plottables.png) · source: [`Selection.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Selection.cs) → `Selection.OnlyCapablePlottables`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.ScatterPoints(SampleData.RandomNormal(3, 200), SampleData.RandomNormal(4, 200), ScottPlot.Colors.Gray);
axes.Plot.Add.Scatter2D(SampleData.RandomNormal(1, 200), SampleData.RandomNormal(2, 200));

var input = figure.Input;
input.Process(new KeyDown(Key.Control));
input.Process(new LeftMouseDown(new Pixel(200, 120)));
input.Process(new MouseMove(new Pixel(450, 360)));
input.Process(new LeftMouseUp(new Pixel(450, 360)));
```

<a id="selection-select-region3-d"></a>

## Select and highlight in 3D

The points of a 3D scatter are selected as in 2D, with a click or with Ctrl + drag (those whose projection falls inside the rectangle), and the one under the mouse is highlighted, once IsSelectionEnabled and IsHighlightEnabled are set: 3D plottables do neither by default, so surfaces shown for their shape do not light up. Axes3D.GetPixel gives the figure pixel of a data point.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/selection-select-region3-d.png" alt="Select and highlight in 3D">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/selection-select-region3-d.png) · source: [`Selection.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Selection.cs) → `Selection.SelectRegion3D`</sub>

```cs
Axes3D axes = figure.AddAxes3D();
double[] xs = SampleData.RandomNormal(1, 400), ys = SampleData.RandomNormal(2, 400), zs = SampleData.RandomNormal(3, 400);
var cloud = axes.Plot.Add.ScatterPoints(xs, ys, zs);
cloud.IsSelectionEnabled = true;
cloud.IsHighlightEnabled = true;

var input = figure.Input;
Simulate.Drag(input, new Pixel(260, 170), new Pixel(390, 300), Key.Control);
Simulate.Move(input, axes.GetPixel(new Coordinates3D(xs[7], ys[7], zs[7])));
```

<a id="selection-delete-selected"></a>

## Delete the selected points

The Delete key performs the Delete intent, whose default action does nothing: the application says what it deletes. Here ActionStarting removes the selected points.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/selection-delete-selected.png" alt="Delete the selected points">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/selection-delete-selected.png) · source: [`Selection.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Selection.cs) → `Selection.DeleteSelected`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
Scatter2D points = axes.Plot.Add.Scatter2D(SampleData.RandomNormal(1, 300), SampleData.RandomNormal(2, 300));

var input = figure.Input;
input.ActionStarting += (sender, e) =>
{
    if (e.Intent == FigureIntent.Delete) e.Changed = points.RemoveSelected() > 0;
};

Simulate.Drag(input, new Pixel(250, 150), new Pixel(420, 320), Key.Control);   // select
Simulate.Key(input, Key.Delete, new Pixel(320, 240));                          // delete
```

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

<a id="hit-tests-plottable-parts"></a>

## Drag the parts of a plottable

HandleRectangle (an example plottable in the cookbook) puts the part under the mouse in the hit's Tag: a corner or the body. Dragging a corner resizes the rectangle, dragging the body moves it, and the part under the mouse is highlighted.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/hit-tests-plottable-parts.png" alt="Drag the parts of a plottable">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/hit-tests-plottable-parts.png) · [SVG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/hit-tests-plottable-parts.svg) · source: [`HitTests.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/HitTests.cs) → `HitTests.PlottableParts`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(100, amplitude: 2));
HandleRectangle box = axes.Add(new HandleRectangle(20, 40, -1, 1));

var input = figure.Input;
Simulate.Drag(input, axes.GetPixel(40, 1), axes.GetPixel(65, 1.8));   // the top right corner: resize
Simulate.Drag(input, axes.GetPixel(35, 0), axes.GetPixel(45, -0.5));  // the body: move
Simulate.Move(input, axes.GetPixel(box.Left, box.Bottom));             // light the bottom left corner
```

<a id="hit-tests-context-menu-for-item"></a>

## A context menu for the item under the mouse

The context menu event carries the hit: here a right click on a point adds an item that deletes that point. The title lists the menu a control would show.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/hit-tests-context-menu-for-item.png" alt="A context menu for the item under the mouse">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/hit-tests-context-menu-for-item.png) · source: [`HitTests.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/HitTests.cs) → `HitTests.ContextMenuForItem`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
Scatter2D points = axes.Plot.Add.Scatter2D(SampleData.Linspace(0, 10, 11), SampleData.Sin(11, amplitude: 2));

var input = figure.Input;
input.ContextMenuRequested += (sender, menu) =>
{
    HitTestResult hit = menu.Hit;
    if (hit != null && hit.Plottable == points)
        menu.Items.Insert(0, new MenuItem("Delete point " + hit.Index, () => { points.Select(hit, false); points.RemoveSelected(); }));
    axes.Plot.Title(string.Join("   |   ", menu.Items.Select(item => item.Header)));
};
Simulate.RightClick(input, axes.GetPixel(points.Xs[4], points.Ys[4]));
```

<a id="hit-tests-click-hit"></a>

## What a click hit, in 2D and 3D

e.Hit is filled in before ActionStarting, so a handler sees what the click is about to select: the same HitTestResult in a 2D and a 3D axes.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/hit-tests-click-hit.png" alt="What a click hit, in 2D and 3D">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/hit-tests-click-hit.png) · source: [`HitTests.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/HitTests.cs) → `HitTests.ClickHit`</sub>

```cs
GridSpec grid = figure.Grid(1, 2);
Axes2D axes2D = figure.AddAxes2D(grid[0, 0]);
Scatter2D points = axes2D.Plot.Add.Scatter2D(SampleData.Linspace(0, 10, 11), SampleData.Sin(11, amplitude: 2));
Axes3D axes3D = figure.AddAxes3D(grid[0, 1]);
double[] xs = SampleData.RandomNormal(1, 30), ys = SampleData.RandomNormal(2, 30), zs = SampleData.RandomNormal(3, 30);
axes3D.Plot.Add.ScatterPoints(xs, ys, zs).IsSelectionEnabled = true;

figure.Title = "Hits:";
var input = figure.Input;
input.ActionStarting += (sender, e) =>
{
    if (e.Intent == FigureIntent.SelectItem && e.Hit != null) figure.Title += string.Format("  {0} #{1}", e.Hit.Kind, e.Hit.Index);
};
Simulate.Click(input, axes2D.GetPixel(points.Xs[3], points.Ys[3]));
Simulate.Click(input, axes3D.GetPixel(new Coordinates3D(xs[5], ys[5], zs[5])));
```

---

← [Mouse and keyboard](interaction.md) · [Cookbook index](README.md) · [Drag and drop](drag-and-drop.md) →
