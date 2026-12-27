[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Hit tests

A hit test says what is under the mouse: a HitTestResult with the plottable, the item, the distance and a Tag where the plottable keeps anything else, such as which part was hit. It is the same in 2D and 3D, reaches the plottable when it is selected, dragged or highlighted, and reaches your code in the interaction events (e.Hit, menu.Hit).

Recipes on this page:

- [Drag the parts of a plottable](#hit-tests-plottable-parts)
- [A context menu for the item under the mouse](#hit-tests-context-menu-for-item)
- [What a click hit, in 2D and 3D](#hit-tests-click-hit)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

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

← [Dragging](dragging.md) · [Cookbook index](README.md) · [Animations](animations.md) →
