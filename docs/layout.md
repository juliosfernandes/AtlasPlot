[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · **Layout** · [Plottables](plottables.md) · [Interaction](interaction.md) · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · [Architecture](architecture.md)

# Layout

Where each axes goes in its figure is its `Placement`:

- **grids of subplots**: `figure.Subplots(rows, columns)`, or a `GridSpec` from `figure.Grid(rows, columns)` whose
  cells (`grid[row, column]`, `grid.Cell(row, column, rowSpan, columnSpan)`) are placements. `Spacing` sets the gap.
- **free rectangles**: `new FigureRect(x, y, width, height)`, fractions of the figure's axes area from its top-left.
- **insets**: `figure.AddInset2D(parent, x, y, width, height)` or an `InsetRect`, fractions of the parent's rectangle.
  An inset follows its parent and is one z-order above it.
- **anchors**: an `AnchorPlacement` holds an element at given distances from edges of the area (or of a `Parent`
  element), as WinForms anchors do: held at one edge of a direction it keeps its size, at both it stretches, at
  neither it is centered. `TopRight(width, height, margin)`, `Bottom(height)`, `Fill(margin)` and the others are
  shortcuts. Without a size it takes the element's `IDesiredSize` (every control knows the size it would like), so
  a button keeps its size in its corner whatever the figure's size.
- **tables**: a `TableLayout` has columns and rows sized each its own way: `TableSize.Pixels(n)`,
  `Fraction(f)` of its region, `Star(weight)` (a share of what is left) or `Auto` (as large as its elements want).
  `table.Cell(row, column, rowSpan, columnSpan, horizontal, vertical)` is a placement: the element fills the cell
  (`CellAlignment.Stretch`) or sits in it at its desired size (`Start`, `Center`, `End`). `Region` places the whole
  table (any placement, an anchor too); `ColumnSpacing`, `RowSpacing` and `Padding` set the gaps. `TextLabel` is a
  line of text for the labels of a form.
- **z-order**: an axes with a higher `ZOrder` is drawn over the ones below and receives input first. A 2D inset over a
  3D view, or a 3D view inside a 2D plot, is an axes with a higher z-order and its own axis lines.
- **linked axes**: `axes.ShareX(other)` / `ShareY(other)` (or `Subplots(rows, columns, shareX: true)`) share the limits
  of 2D axes, like matplotlib's `sharex`; `axes3d.ShareView(other)` shares the view direction of 3D axes. Moving
  one moves all.

Recipes: [Layout](cookbook/layout.md).

| matplotlib | AtlasPlot |
|---|---|
| `plt.subplots(2, 2)` | grid of subplots |
| `fig.add_axes(rect)`, `ax.inset_axes(rect)` | axes in a free rectangle, higher z-order |
| `sharex=True`, `ax.sharex(other)` | `Subplots(..., shareX: true)`, `axes.ShareX(other)` |
