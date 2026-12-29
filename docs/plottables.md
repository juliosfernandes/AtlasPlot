[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · [Layout](layout.md) · **Plottables** · [Interaction](interaction.md) · [Controls](controls.md) · [Designer](designer.md) · [Designer code](writing-designer-code.md) · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · [Architecture](architecture.md)

# Plottables

A plottable is anything drawn in an axes: a line, a scatter, a heatmap, a surface, a mesh, a colorbar.

- **2D axes** take any ScottPlot plottable (`axes.Plot.Add.Scatter(...)`, `axes.Add(plottable)`), and AtlasPlot's own
  2D plottables such as `Scatter2D` (namespace `AtlasPlot.Plottables`).
  A `Scatter2D` can show a third and a fourth variable as the size (`SizeValues`, with `Add.SizeLegend`) and the color
  (`ColorValues`, with `Add.ColorBar`) of its markers.
  `Contour2D` draws contour lines as on a map: thin ones between thick ones (`MinorPerMajor`), a label on those you
  choose (`LabelLevels`), and the curve under the mouse highlighted with its value.
- **3D axes** take the 3D plottables (`axes.Plot.Add.Surface(...)`, namespace `AtlasPlot.Plot3D.Plottables`).

## 3D plottables

| To draw | `axes.Plot.Add` | Class |
|---|---|---|
| z = f(x, y) on a grid, with contour lines on it (`ShowContours`) | `Surface`, `Function`, `Expression` | `Surface3D`, `ExpressionSurface3D` |
| a surface that folds or closes | `ParametricSurface`, `Sphere`, `Cylinder` | `ParametricSurface3D` |
| triangles, scattered samples, STL files | `TriSurface`, `Stl` | `TriSurface3D` |
| points and lines; a color and a size per point (`ColorValues`, `PointColors`, `PointSizes`) | `Scatter`, `ScatterPoints`, `ScatterLine` | `Scatter3D` |
| contour lines, in space or on the floor | `Contour` | `Contour3D` |
| where a field on a 3D grid has one value | `Isosurface` | `Isosurface3D` |
| a plane cut through such a field | `Slice` | `Slice3D` |
| arrows | `VectorField` | `VectorField3D` |
| bars | `Bars` | `Bars3D` |
| text, colorbars | `Text`, `PlaneText`, `Annotation`, `Colorbar` | `Text3D`, `PlaneText3D`, `Annotation`, `Colorbar` |

Recipes: [Contours, volumes, vectors and bars](cookbook/3d-fields.md), [Points and lines](cookbook/3d-scatter.md). The
everyday 2D plots are in [2D plots](cookbook/2d-plots.md).

A `Scatter2D` of more than `ThinningCount` points (10,000) draws only those that change the picture; all of them can
still be hit and selected.

## Capabilities

What a plottable can do with the mouse is a set of optional interfaces, the same in 2D and 3D. The axes pass the
intents to the plottables that implement them and ignore the others; each plottable decides how its selected and
highlighted items look. ScottPlot's plottables implement none of them: they work as usual but cannot be selected. To
make your own plottable selectable, implement the interfaces you need.

| Capability | The plottable | Used by |
|---|---|---|
| `IHitTestable` | says what of it is under a pixel: a `HitTestResult` | everything below |
| `ISelectable` | keeps its selected items and draws them; raises `SelectionChanged` | left click (Ctrl adds) |
| `ISelectableRegion` | selects or deselects the items inside a rectangle | Ctrl + left drag: → selects, ← deselects |
| `IHighlightable` | draws the item under the mouse highlighted | moving the mouse |
| `IDraggable` | moves one of its items, or all of it, with the mouse | left drag that starts on it |

Pixels are the plottable's drawing pixels: figure pixels in 2D, the axes' viewport pixels in 3D.

## Hit tests

A hit test returns a `HitTestResult`, the same in 2D and 3D: the plottable, the item (`Index`, `Kind`), the
distance in pixels, the data coordinates, the mouse pixel and a `Tag` for anything only the plottable understands,
such as which handle of a shape was hit. The axes picks the nearest hit (the topmost on a tie) among the plottables
that can take the action and hands that same result to `Select`, `BeginDrag` and `Highlight`, so the plottable never
tests twice. Your code sees it too: `e.Hit` in the interaction events and `menu.Hit` in the context menu, and
`axes.HitTest(pixel)` asks directly. Recipes: [Selection, dragging and hit tests](cookbook/selection.md).

Built in: `Scatter2D` implements all five (dragging is off until `DragMode` says what a drag moves); `Contour2D` is
hit-testable and highlights the curve under the mouse (`Index` is its place in `Curves`); the 3D
plottables are hit-testable, selectable and highlight under the mouse, and `Scatter3D` also selects regions.
Recipes: [Selection, dragging and hit tests](cookbook/selection.md).

## Drawing a part of the data

`Scatter3D` (3D lines and point clouds) draws only the points from `MinRenderIndex` to `MaxRenderIndex`, and the
surfaces (`Surface3D`, `ParametricSurface3D`) only the part of their grid from `MinRenderRow` to `MaxRenderRow` and
`MinRenderColumn` to `MaxRenderColumn` (rows and columns are the indices of `Zs[row, column]`), without changing their
data, as ScottPlot's signal plots do with their render indices. Null means the first or the last. A path grows up to
where it is in an animation, a window slides along a long record; the parts left out are not hit or selected, the
colormap keeps the range of all the data, and so do the axes. Recipe: [Draw a part of the data](cookbook/animations.md).

## From matplotlib

| matplotlib | AtlasPlot |
|---|---|
| `ax.plot_surface(X, Y, Z)` | `axes.Plot.Add.Surface(xs, ys, zs)` |
| `ax.contour(X, Y, Z)`, with `zdir="z", offset=...` | `axes.Plot.Add.Contour(xs, ys, zs)`, with `OnFloor = true` or `Z = ...` |
| `ax.scatter(x, y, s=sizes, c=values)` | `axes.Plot.Add.Scatter2D(xs, ys, sizeValues, colorValues)`; `s` is an area in points², `PointSizes` a diameter in pixels |
| `ax.contour(X, Y, Z)` and `ax.clabel(...)` on 2D axes | `axes.Plot.Add.Contour2D(xs, ys, zs)`, with `ShowLabels` |
| `ax.quiver(x, y, z, u, v, w)` | `axes.Plot.Add.VectorField(origins, vectors)` |
| `ax.bar3d(...)` | `axes.Plot.Add.Bars(xs, ys, heights)` |
| `ax.scatter(x, y, z, c=values, s=sizes)` | `Add.ScatterPoints(xs, ys, zs)` with `ColorValues` and `PointSizes` |
| `ax.imshow`, `ax.hist`, `ax.errorbar` | `axes.Plot.Add.Heatmap`, `ScottPlot.Statistics.Histogram` with `Add.Bars`, `Add.ErrorBar` |
