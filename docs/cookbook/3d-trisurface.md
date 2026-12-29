[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: Triangle meshes and loose points

TriSurface3D: scattered points triangulated by Delaunay, or explicit triangles. AutoPlot3D takes plain (x, y, z) points and decides how to draw them: a grid surface, a Delaunay surface or a line. Kind says which, Reason says why.

Recipes on this page:

- [Scattered measurements + Delaunay](#3d-trisurface-scattered-measurements)
- [Explicit triangles](#3d-trisurface-explicit-triangles)
- [Points that form a grid](#3d-auto-grid)
- [Scattered measurements](#3d-auto-scattered)
- [A trajectory](#3d-auto-trajectory)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="3d-trisurface-scattered-measurements"></a>

## Scattered measurements + Delaunay

Without triangles, the (x, y) points are triangulated by Delaunay; markers show the samples.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-trisurface-scattered-measurements.png" alt="Scattered measurements + Delaunay">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-trisurface-scattered-measurements.png) · source: [`TriSurfacesAndScatter.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TriSurfacesAndScatter.cs) → `TriSurfaces.ScatteredMeasurements`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var random = new Random(7);
int n = 400;
var xs = new double[n];
var ys = new double[n];
var zs = new double[n];
for (int i = 0; i < n; i++)
{
    double x = random.NextDouble() * 10, y = random.NextDouble() * 8;
    xs[i] = x;
    ys[i] = y;
    zs[i] = 120 * Math.Exp(-((x - 3) * (x - 3) + (y - 5) * (y - 5)) / 4)
          + 70 * Math.Exp(-((x - 7.5) * (x - 7.5) + (y - 2.5) * (y - 2.5)) / 3)
          + 8 * Math.Sin(1.3 * x) * Math.Cos(1.1 * y) + 20;
}
var terrain = plot.Add.TriSurface(xs, ys, zs);
terrain.ShowMarkers(MarkerShape.FilledCircle, 3);
plot.Add.Colorbar(terrain, "Elevation [m]");
plot.Axes.ApplyStyle(AxesStyle.Matlab);
plot.Axes.SetLabels("East [km]", "North [km]", "Elevation [m]");
plot.Camera.Azimuth = -30;
plot.Camera.Elevation = 35;
```

<a id="3d-trisurface-explicit-triangles"></a>

## Explicit triangles

Pass the indices (3 per triangle) for meshes that are not z = f(x, y): here an octahedron.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-trisurface-explicit-triangles.png" alt="Explicit triangles">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-trisurface-explicit-triangles.png) · [SVG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-trisurface-explicit-triangles.svg) · source: [`TriSurfacesAndScatter.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TriSurfacesAndScatter.cs) → `TriSurfaces.ExplicitTriangles`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
double[] xs = { 1, -1, 0, 0, 0, 0 };
double[] ys = { 0, 0, 1, -1, 0, 0 };
double[] zs = { 0, 0, 0, 0, 1, -1 };
int[] triangles =
{
    0, 2, 4,  2, 1, 4,  1, 3, 4,  3, 0, 4,
    2, 0, 5,  1, 2, 5,  3, 1, 5,  0, 3, 5,
};
var octahedron = plot.Add.TriSurface(xs, ys, zs, triangles);
octahedron.Colormap = new Jet();
octahedron.ShowEdges = true;
octahedron.EdgeLineStyle.Color = Colors.Black;
octahedron.ShowMarkers(MarkerShape.FilledSquare, 8);
plot.Axes.EqualScale = true;
```

<a id="3d-auto-grid"></a>

## Points that form a grid

The points come in any order (here shuffled), but every (x, y) of a 30 × 25 grid appears once: AutoPlot3D draws a grid surface.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-auto-grid.png" alt="Points that form a grid">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-auto-grid.png) · source: [`AutoPoints.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AutoPoints.cs) → `AutoPoints.Grid`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var points = new List<double[]>();
for (int i = 0; i < 30; i++)
    for (int j = 0; j < 25; j++)
    {
        double x = -3 + 6.0 * i / 29, y = -3 + 6.0 * j / 24;
        points.Add(new[] { x, y, SampleData.Peaks(x, y) });
    }
Shuffle(points, 1);

var auto = plot.Add.Auto(Column(points, 0), Column(points, 1), Column(points, 2));
plot.Add.Annotation(auto.Kind + ": " + auto.Reason, Alignment.UpperLeft);
```

<a id="3d-auto-scattered"></a>

## Scattered measurements

Random (x, y) positions of a surface z = f(x, y): AutoPlot3D triangulates them with Delaunay. So does a grid with some points missing: it is no longer complete, and larger triangles bridge the gap.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-auto-scattered.png" alt="Scattered measurements">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-auto-scattered.png) · source: [`AutoPoints.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AutoPoints.cs) → `AutoPoints.Scattered`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var rand = new Random(4);
int n = 400;
var xs = new double[n];
var ys = new double[n];
var zs = new double[n];
for (int i = 0; i < n; i++)
{
    xs[i] = -3 + 6 * rand.NextDouble();
    ys[i] = -3 + 6 * rand.NextDouble();
    zs[i] = SampleData.Peaks(xs[i], ys[i]);
}
var auto = plot.Add.Auto(xs, ys, zs);
plot.Add.Annotation(auto.Kind + ": " + auto.Reason, Alignment.UpperLeft);
```

<a id="3d-auto-trajectory"></a>

## A trajectory

Points that follow each other along a curve (here a conical spiral) are drawn as a line through them, in order.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-auto-trajectory.png" alt="A trajectory">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-auto-trajectory.png) · source: [`AutoPoints.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AutoPoints.cs) → `AutoPoints.Trajectory`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
int n = 600;
var xs = new double[n];
var ys = new double[n];
var zs = new double[n];
for (int i = 0; i < n; i++)
{
    double t = 12 * Math.PI * i / (n - 1);
    double r = 0.2 + t / 12;
    xs[i] = r * Math.Cos(t);
    ys[i] = r * Math.Sin(t);
    zs[i] = t / 6;
}
var auto = plot.Add.Auto(xs, ys, zs);
plot.Add.Annotation(auto.Kind + ": " + auto.Reason, Alignment.UpperLeft);
```

---

← [3D: Parametric surfaces and models](3d-parametric.md) · [Cookbook index](README.md) · [3D: Points and lines](3d-scatter.md) →
