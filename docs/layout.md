[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · **Layout** · [Plottables](plottables.md) · [Interaction](interaction.md) · [Controls](controls.md) · [Designer](designer.md) · [Designer code](writing-designer-code.md) · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · [Architecture](architecture.md)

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
- **docking**: a `DockPlacement` (`Top`, `Bottom`, `Left`, `Right`, with a thickness or the element's desired size)
  keeps an element along one side of the figure and takes that strip from it, as WinForms' `Dock` and WPF's
  `DockPanel`: the title, the axes and every other placement share what is left, so a ribbon, a toolbar or a status
  line never covers a plot. Docked elements take their strips in the order they were added. Panels (a
  `FloatingWindow`, a `Dialog`, a `ScrollViewer`, a `GroupBox`) dock their children the same way:
  `window.Add(child, Dock.Top)` gives it a strip between the title and the footer, and the other children stack in
  what is left. A ribbon and a menu bar follow the side they are docked on.
- **tables**: a `TableLayout` has columns and rows sized each its own way: `TableSize.Pixels(n)`,
  `Fraction(f)` of its region, `Star(weight)` (a share of what is left) or `Auto` (as large as its elements want).
  `table.Cell(row, column, rowSpan, columnSpan, horizontal, vertical)` is a placement: the element fills the cell
  (`CellAlignment.Stretch`) or sits in it at its desired size (`Start`, `Center`, `End`). `Region` places the whole
  table (any placement, an anchor too); `ColumnSpacing`, `RowSpacing` and `Padding` set the gaps. `TextBlock` is a
  line of text for the labels of a form.
- **panels**: a tree of panels, as in WPF and Avalonia. `figure.Content` is its root and fills the figure. `DockPanel` puts its
  children along its sides (`DockPanel.SetDock(child, Dock.Top)`) and gives the last one the rest; `Grid` has rows and
  columns (`new RowDefinitions("Auto,*,2*,120")`, `Grid.SetRow(child, 1)`, spans); `StackPanel` puts one after another;
  `WrapPanel` too, going on to a new line where the room ends (its height is that of the lines it makes in the width it
  gets: the figure lays itself out once more when that width changes); `Border` frames one (`Child`). A row or a column has a least and a most size (`MinHeight`, `MaxWidth`...) and says the size
  it got (`ActualWidth`); a `GridSplitter` in a row or column of its own lets the mouse resize the two beside it (its `Style` is the line, its thickness and its grip). Children are controls, axes and other panels (`panel.Children.Add(axes)`). In the room it
  gets, every element sits by its `Margin`, its `Width` and `Height` (`NaN`: what it wants), their `Min` and `Max`, and its
  `HorizontalAlignment` and `VerticalAlignment`; an axes wants 320 × 240 where a panel asks. A panel of your own derives from
  `Panel` and overrides `Measure` and `Arrange`.
- **containers**: a `ContainerElement` holds other elements (`container.Add(child, height)`, or its `Children`): they are placed by it
  (`ContainerSlot`), clipped to its viewport, drawn above it, and hidden with it or while it is collapsed. Children
  added before the container is in a figure join it with the container. `ScrollViewer` stacks its children and
  scrolls them; `GroupBox` is a titled card; `Expander` folds its children away (same `Group`: an accordion); `TabControl`
  shows one of its pages at a time;
  `FloatingWindow` is a window with a title bar that drags it; `Dialog` is modal. Each stacks its children, or has one
  `Content`, such as a panel, that fills it. Placed by their desired size
  (an anchor without a height, an Auto table row, another stack) they grow and shrink with their children.
- **z-order**: an axes with a higher `ZIndex` is drawn over the ones below and receives input first. A 2D inset over a
  3D view, or a 3D view inside a 2D plot, is an axes with a higher z-order and its own axis lines.
- **linked axes**: `axes.ShareX(other)` / `ShareY(other)` (or `Subplots(rows, columns, shareX: true)`) share the limits
  of 2D axes, like matplotlib's `sharex`; `axes3d.ShareView(other)` shares the view direction of 3D axes. Moving
  one moves all.

Recipes: [Layout](cookbook/layout.md), [Panels and docking](cookbook/panels.md).

| matplotlib | AtlasPlot |
|---|---|
| `plt.subplots(2, 2)` | grid of subplots |
| `fig.add_axes(rect)`, `ax.inset_axes(rect)` | axes in a free rectangle, higher z-order |
| `sharex=True`, `ax.sharex(other)` | `Subplots(..., shareX: true)`, `axes.ShareX(other)` |
