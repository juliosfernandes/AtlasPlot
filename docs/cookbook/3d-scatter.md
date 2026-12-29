[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: Points and lines

Scatter3D: screen-pixel markers (ScottPlot shapes), lines, and colormap colors.

Recipes on this page:

- [Marker shapes](#3d-scatter-marker-shapes)
- [Line colored by time: the Lorenz attractor](#3d-scatter-lorenz)
- [Five variables: position, color and size](#3d-scatter-color-and-size)
- [Two clouds with a legend](#3d-scatter-two-clusters)
- [Markers always visible: ZOrder](#3d-scatter-markers-on-top)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="3d-scatter-marker-shapes"></a>

## Marker shapes

Every MarkerShape; the size is always in pixels, whatever the zoom.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-scatter-marker-shapes.png" alt="Marker shapes">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-scatter-marker-shapes.png) · [SVG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-scatter-marker-shapes.svg) · source: [`TriSurfacesAndScatter.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TriSurfacesAndScatter.cs) → `Scatter.MarkerShapes`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
MarkerShape[] shapes = (MarkerShape[])Enum.GetValues(typeof(MarkerShape));
for (int s = 1; s < shapes.Length; s++)
{
    var xs = new double[6];
    var ys = new double[6];
    var zs = new double[6];
    for (int i = 0; i < 6; i++) { xs[i] = i; ys[i] = 0; zs[i] = -s; }
    var row = plot.Add.Scatter(xs, ys, zs);
    row.MarkerShape = shapes[s];
    row.MarkerSize = 12;
    row.LineWidth = 1;
    row.LegendText = shapes[s].ToString();
}
plot.Legend.IsVisible = true;
plot.SetView(ViewPreset.XZ);
```

<a id="3d-scatter-lorenz"></a>

## Line colored by time: the Lorenz attractor

ColorValues gives the colormap a value per point, here its order in time; without it the color is that of Z.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-scatter-lorenz.png" alt="Line colored by time: the Lorenz attractor">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-scatter-lorenz.png) · source: [`TriSurfacesAndScatter.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TriSurfacesAndScatter.cs) → `Scatter.Lorenz`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
double[] xs, ys, zs;
SampleData.Lorenz(8000, 0.005, out xs, out ys, out zs);
var line = plot.Add.ScatterLine(xs, ys, zs);
line.Colormap = new Viridis();
line.ColorValues = ScottPlot.Generate.Consecutive(xs.Length);
line.LineWidth = 1.2f;
plot.Axes.ApplyStyle(AxesStyle.Matlab);
plot.Axes.SetLabels("x", "y", "z");
plot.Title("Lorenz attractor (RK4, dt = 0.005)");
plot.Camera.Azimuth = -45;
plot.Camera.Elevation = 20;
```

<a id="3d-scatter-color-and-size"></a>

## Five variables: position, color and size

ColorValues colors each point through the colormap and PointSizes gives its diameter in pixels; PointColors sets the colors one by one instead.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-scatter-color-and-size.png" alt="Five variables: position, color and size">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-scatter-color-and-size.png) · source: [`TriSurfacesAndScatter.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TriSurfacesAndScatter.cs) → `Scatter.ColorAndSize`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var random = new Random(5);
double[] xs = SampleData.RandomUniform(random, 250, 0, 10), ys = SampleData.RandomUniform(random, 250, 0, 10);
var points = plot.Add.ScatterPoints(xs, ys, SampleData.RandomUniform(random, 250, 0, 5));

points.ColorValues = SampleData.RandomUniform(random, 250, 15, 40);   // a temperature
points.PointSizes = Array.ConvertAll(xs, x => (float)(3 + 1.6 * x));
plot.Add.Colorbar(points, "temperature [°C]");
```

<a id="3d-scatter-two-clusters"></a>

## Two clouds with a legend

One color per series, from the default palette, open and filled markers.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-scatter-two-clusters.png" alt="Two clouds with a legend">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-scatter-two-clusters.png) · [SVG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-scatter-two-clusters.svg) · source: [`TriSurfacesAndScatter.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TriSurfacesAndScatter.cs) → `Scatter.TwoClusters`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var random = new Random(3);
var a = plot.Add.ScatterPoints(SampleData.RandomNormal(random, 150, 0, 0.6), SampleData.RandomNormal(random, 150, 0, 0.6), SampleData.RandomNormal(random, 150, 0, 0.6));
a.MarkerShape = MarkerShape.FilledCircle;
a.MarkerSize = 6;
a.LegendText = "Class A";
var b = plot.Add.ScatterPoints(SampleData.RandomNormal(random, 150, 2, 0.5), SampleData.RandomNormal(random, 150, 1.5, 0.5), SampleData.RandomNormal(random, 150, 1, 0.5));
b.MarkerShape = MarkerShape.OpenTriangleUp;
b.MarkerSize = 8;
b.LegendText = "Class B";
plot.Legend.IsVisible = true;
```

<a id="3d-scatter-markers-on-top"></a>

## Markers always visible: ZOrder

The same samples on a surface twice. Left, at the default ZOrder 0, the peaks hide the markers behind them; right, with ZOrder 1, the markers are drawn over the surface (ZOrder 0) whatever their depth.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-scatter-markers-on-top.png" alt="Markers always visible: ZOrder">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-scatter-markers-on-top.png) · source: [`TriSurfacesAndScatter.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TriSurfacesAndScatter.cs) → `Scatter.MarkersOnTop`</sub>

```cs
GridSpec grid = figure.Grid(1, 2);
for (int k = 0; k < 2; k++)
{
    Plot plot = figure.AddAxes3D(grid[0, k]).Plot;
    var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
    surface.ShowEdges = false;

    var random = new Random(5);
    double[] xs = SampleData.RandomUniform(random, 60, -3, 3), ys = SampleData.RandomUniform(random, 60, -3, 3);
    var samples = plot.Add.ScatterPoints(xs, ys, xs.Select((x, i) => SampleData.Peaks(x, ys[i])).ToArray(), Colors.Red);
    samples.MarkerShape = MarkerShape.FilledCircle;
    samples.MarkerSize = 7;
    samples.ZOrder = k;   // 0: hidden by depth like the surface; 1: over the surface
    plot.Title(k == 0 ? "ZOrder 0" : "ZOrder 1");
    plot.Camera.Elevation = 15;
}
```

---

← [3D: Triangle meshes and loose points](3d-trisurface.md) · [Cookbook index](README.md) · [3D: Contours, volumes, vectors and bars](3d-fields.md) →
