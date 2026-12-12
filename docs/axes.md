[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · **Axes** · [Layout](layout.md) · [Plottables](plottables.md) · [Interaction](interaction.md) · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · [Architecture](architecture.md)

# Axes

An axes is one coordinate system in a figure, with its own:

- **coordinate system**: Cartesian 2D, polar, Cartesian 3D, and later cylindrical and spherical;
- **scale** per axis: linear, logarithmic, categories (bar charts), dates;
- **view**: limits (2D) or a camera (3D);
- **decorations**: ticks, grid, labels, colorbars;
- **plottables**.

Coordinate systems are transformations onto two drawing spaces only, a 2D canvas and a 3D scene: polar maps (r, θ) to
a plane, cylindrical and spherical map to 3D space. A bar chart is a Cartesian 2D axes with a category scale, not a
coordinate system of its own.

## Available axes

| Axes | Coordinate system | Status |
|---|---|---|
| `Axes2D` | Cartesian 2D, drawn by [ScottPlot](https://scottplot.net) 5: build its content on `axes.Plot` | available |
| `AxesPolar` | polar, drawn by ScottPlot's polar axis: `AddLine(radii, degrees)`, `ToCoordinates(...)` | available |
| `Axes3D` | Cartesian 3D, the Plot3D engine: build its content on `axes.Plot` (`axes.Plot.Add.Surface(...)`) | available |
| cylindrical, spherical | 3D transformations | planned |

Every axes derives from `Axes`: `Placement`, `ZOrder`, `IsVisible` and `CoordinateSystem` work the same for all of them.
See the [Quickstart](cookbook/quickstart.md), [Polar axes](cookbook/polar.md) and 3D recipes ([3D: Quickstart](cookbook/3d-quickstart.md) and the pages after it).

## ScottPlot and AtlasPlot names

Some basic types exist in both libraries: `Color`, `Pixel`, `PixelRect`, `Alignment`, `LineStyle`, `MarkerShape` and
a few more. `Color`, `Pixel` and `PixelRect` convert on their own between the two, so an AtlasPlot color can be given
to a ScottPlot plottable and a ScottPlot pixel to an AtlasPlot method. When a file uses both namespaces, say which
one a name means with an alias:

```csharp
using AtlasPlot;
using ScottPlot;
using Color = AtlasPlot.Color;
using Colors = AtlasPlot.Colors;
```

| matplotlib | AtlasPlot |
|---|---|
| `add_subplot(projection='polar')` | 2D axes, polar coordinate system |
| `add_subplot(projection='3d')` | 3D axes |
| `ax.set_xscale('log')` | axis scale |
| `ax.sharex(other)`, `ax.twinx()` | linked axes ([Layout](layout.md)) |
