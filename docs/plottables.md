[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · [Layout](layout.md) · **Plottables** · [Interaction](interaction.md) · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · [Architecture](architecture.md)

# Plottables

*Planned.* A plottable is anything drawn in an axes: a line, a scatter, a heatmap, a surface, a mesh, a colorbar.
Each plottable says which coordinate systems it works in (a scatter works in Cartesian 2D and polar, a surface needs
3D); adding it to another axes is an error with a clear message.

## Capabilities

What a plottable can do with the mouse is a set of optional capabilities, the same in 2D and 3D. The controls look
for them and ignore plottables without them.

| Capability | The plottable | Triggered by |
|---|---|---|
| `IHitTestable` | says which item or index is under a pixel | the base of the others |
| `IHighlightable` | draws the item under the mouse highlighted | mouse move |
| `ISelectable` | is selected as a whole | left click (Ctrl adds) |
| `ISelectableRegion` | selects or deselects the items inside a rectangle | Ctrl + left drag: → selects, ← deselects |
| `IDraggable` | moves, or moves one of its points | left drag starting on the item |
| `IContextMenuProvider` | adds its own items to the context menu | right click on the item |
| `ITooltipProvider` | gives the tooltip text of the item under the mouse | hovering |
