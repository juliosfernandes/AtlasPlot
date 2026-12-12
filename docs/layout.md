[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · **Layout** · [Plottables](plottables.md) · [Interaction](interaction.md) · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · [Architecture](architecture.md)

# Layout

*Planned.* Where each axes goes in its figure:

- **grids of subplots**: rows and columns, an axes may span several cells;
- **free rectangles**: insets, in figure fractions;
- **z-order**: an axes with a higher z-order is drawn over the ones below and receives input first. A 2D inset over a
  3D view, or a 3D view inside a 2D plot, is an axes with a higher z-order and its own axis lines;
- **linked axes**: shared limits between 2D axes, shared cameras between 3D axes.

| matplotlib | AtlasPlot |
|---|---|
| `plt.subplots(2, 2)` | grid of subplots |
| `fig.add_axes(rect)`, `ax.inset_axes(rect)` | axes in a free rectangle, higher z-order |
| `sharex=True` | linked axes |
