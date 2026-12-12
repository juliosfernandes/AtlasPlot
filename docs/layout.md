[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · **Layout** · [Plottables](plottables.md) · [Interaction](interaction.md) · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · [Architecture](architecture.md)

# Layout

Where each axes goes in its figure is its `Placement`:

- **grids of subplots**: `figure.Subplots2D(rows, columns)`, or a `GridSpec` from `figure.Grid(rows, columns)` whose
  cells (`grid[row, column]`, `grid.Cell(row, column, rowSpan, columnSpan)`) are placements. `Spacing` sets the gap.
- **free rectangles**: `new FigureRect(x, y, width, height)`, fractions of the figure's axes area from its top-left.
- **insets**: `figure.AddInset2D(parent, x, y, width, height)` or an `InsetRect`, fractions of the parent's rectangle.
  An inset follows its parent and is one z-order above it.
- **z-order**: an axes with a higher `ZOrder` is drawn over the ones below and receives input first. A 2D inset over a
  3D view, or a 3D view inside a 2D plot, is an axes with a higher z-order and its own axis lines.
- **linked axes**: `axes.ShareX(other)` / `ShareY(other)` (or `Subplots2D(rows, columns, shareX: true)`) share the limits
  of 2D axes, like matplotlib's `sharex`; `axes3d.ShareView(other)` shares the view direction of 3D axes. Moving
  one moves all.

Recipes: [Layout](cookbook/layout.md).

| matplotlib | AtlasPlot |
|---|---|
| `plt.subplots(2, 2)` | grid of subplots |
| `fig.add_axes(rect)`, `ax.inset_axes(rect)` | axes in a free rectangle, higher z-order |
| `sharex=True`, `ax.sharex(other)` | `Subplots2D(..., shareX: true)`, `axes.ShareX(other)` |
