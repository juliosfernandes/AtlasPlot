[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · **Axes** · [Layout](layout.md) · [Plottables](plottables.md) · [Interaction](interaction.md) · [Controls](controls.md) · [Designer](designer.md) · [Designer code](writing-designer-code.md) · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · [Architecture](architecture.md)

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
| `AxesPolar` | polar, drawn by ScottPlot's polar axis: `ToCoordinates(radii, degrees)` for `Plot.Add.*` | available |
| `Axes3D` | Cartesian 3D, the Plot3D engine: build its content on `axes.Plot` (`axes.Plot.Add.Surface(...)`) | available |
| cylindrical, spherical | 3D transformations | planned |

Every axes derives from `Axes`: `Placement`, `ZIndex`, `IsVisible` and `CoordinateSystem` work the same for all of them.

Every axis of an `Axes2D` has the same look, the left and bottom ones and the right, top and added ones: a second Y
scale on `plot.Axes.Right` matches the left. `AlignYAxes = true` keeps the grid lines of the two Y axes on the same
lines, as MATLAB's `plotyy`: when the axes scale to their data, both get nice limits with the same number of
intervals.
See the [Quickstart](cookbook/quickstart.md), [Polar axes](cookbook/polar.md) and 3D recipes ([3D: Quickstart](cookbook/3d-quickstart.md) and the pages after it).

## Logarithmic axes and dates

A logarithmic axis gives each power of ten the same room: `axes.XScale = AxisScaleType.Log10` and `axes.YScale` in 2D,
`axes.Plot.Axes.XAxis.Scale` in 3D. The data, the limits, the mouse and the hit tests stay in the units of the data; values of
zero or less are not drawn. Recipes: [2D](cookbook/2d-plots.md#2d-plots-logarithmic),
[a linear and a logarithmic Y axis](cookbook/2d-plots.md#2d-plots-linear-and-logarithmic),
[3D](cookbook/3d-axes.md#3d-axes-logarithmic-axes).

In 2D, the four axes a plot is made with can be logarithmic, not those added to it. What places each of its points follows the scale
(scatters, lines, bars, fills, markers, texts, shapes); a heatmap or an image is stretched evenly between its corners. Do not
take the logarithm of the data yourself as well.

For dates, `axes.Plot.Axes.DateTimeTicksBottom()` in 2D ([recipe](cookbook/2d-plots.md#2d-plots-dates)); in 3D, the numbers of
`DateTime.ToOADate` and a `DateTimeAutomatic` tick generator ([recipe](cookbook/3d-axes.md#3d-axes-date-axis)).

## Coordinates far from zero

Coordinates are `double`. Graphics cards, and the meshes made for them, use single precision, which has steps of half
a meter at the coordinates of a map and of two minutes at a time in seconds since 1970. So the meshes of a 3D axes are
measured from an origin near its limits, and are as precise there as near zero
([recipe](cookbook/3d-axes.md#3d-axes-large-coordinates)). A plottable of your own gets the same, and logarithmic axes
too, by building its meshes with `Axes.ToMesh(coordinates)` and drawing them with `MeshToClip`.

## ScottPlot and AtlasPlot names

Some basic types exist in both libraries: `Color`, `Pixel`, `PixelRect`, `Alignment`, `LineStyle`, `MarkerShape` and
a few more. `Color`, `Pixel` and `PixelRect` convert on their own between the two, so an AtlasPlot color can be given
to a ScottPlot plottable and a ScottPlot pixel to an AtlasPlot method. When a file uses both namespaces, say which
one a name means with an alias, such as `using Color = AtlasPlot.Color;`.

| matplotlib | AtlasPlot |
|---|---|
| `ax.set_xscale("log")` | `axes.XScale = AxisScaleType.Log10`; in 3D `axes.Plot.Axes.XAxis.Scale` |
| `add_subplot(projection='polar')` | 2D axes, polar coordinate system |
| `add_subplot(projection='3d')` | 3D axes |
| `ax.sharex(other)`, `ax.twinx()` | linked axes ([Layout](layout.md)) |
