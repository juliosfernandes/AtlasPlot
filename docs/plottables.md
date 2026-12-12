[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · [Layout](layout.md) · **Plottables** · [Interaction](interaction.md) · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · [Architecture](architecture.md)

# Plottables

A plottable is anything drawn in an axes: a line, a scatter, a heatmap, a surface, a mesh, a colorbar.

- **2D axes** take any ScottPlot plottable (`axes.Plot.Add.Scatter(...)`, `axes.Add(plottable)`), and AtlasPlot's own
  2D plottables such as `Scatter2D` (namespace `AtlasPlot.Plottables`).
- **3D axes** take the 3D plottables (`axes.Plot.Add.Surface(...)`, namespace `AtlasPlot.Plot3D.Plottables`).

## Capabilities

What a plottable can do with the mouse is a set of optional interfaces, the same in 2D and 3D. The axes pass the
intents to the plottables that implement them and ignore the others; each plottable decides how its selected and
highlighted items look. ScottPlot's plottables implement none of them: they work as usual but cannot be selected. To
make your own plottable selectable, implement the interfaces you need.

| Capability | The plottable | Used by |
|---|---|---|
| `IHitTestable` | says which item is under a pixel | click selection and highlight |
| `ISelectable` | keeps its selected items and draws them; raises `SelectionChanged` | left click (Ctrl adds) |
| `ISelectableRegion` | selects or deselects the items inside a rectangle | Ctrl + left drag: → selects, ← deselects |
| `IHighlightable` | draws the item under the mouse highlighted | moving the mouse |
| `IDraggable` | moves one of its items, or all of it, with the mouse | left drag that starts on it |

Pixels are the plottable's drawing pixels: figure pixels in 2D, the axes' viewport pixels in 3D.

Built in: `Scatter2D` implements all five (dragging is off until `DragMode` says what a drag moves); the 3D
plottables are hit-testable, selectable and highlight under the mouse, and `Scatter3D` also selects regions.
Recipes: [Selection and highlight](cookbook/selection.md), [Dragging](cookbook/dragging.md).
