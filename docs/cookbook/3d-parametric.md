[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: Parametric surfaces and models

ParametricSurface3D: a (u, v) grid mapped to (x, y, z) that can fold and close: spheres, tori, surfaces of revolution. Models read from STL files, meshes, and surfaces colored by a scalar field, with preserved scale.

Recipes on this page:

- [Sphere](#3d-parametric-sphere)
- [Torus](#3d-parametric-torus)
- [Möbius strip](#3d-parametric-mobius)
- [Color by a scalar](#3d-parametric-color-values)
- [Utah teapot](#3d-parametric-teapot)
- [Vase (surface of revolution with Shapes.Revolve)](#3d-parametric-vase)
- [Models from STL files](#3d-geometry-stl-model)
- [Ground colored by its slope](#3d-geometry-slope-colors)
- [Body with its mesh](#3d-geometry-mesh-body)
- [Transparent layers](#3d-geometry-transparent-layers)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="3d-parametric-sphere"></a>

## Sphere

plot.Add.Sphere builds a sphere of longitudes × latitudes quads.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-sphere.png" alt="Sphere">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-sphere.png) · source: [`Parametric.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Parametric.cs) → `Parametric.Sphere`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var sphere = plot.Add.Sphere(new Coordinates3D(0, 0, 0), 1, 36, 24);
sphere.ShowEdges = true;
plot.Axes.EqualScale = true;
```

<a id="3d-parametric-torus"></a>

## Torus

Any function (u, v) → Coordinates3D.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-torus.png" alt="Torus">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-torus.png) · source: [`Parametric.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Parametric.cs) → `Parametric.Torus`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var torus = plot.Add.ParametricSurface((u, v) => new Coordinates3D(
    (2 + 0.7 * Math.Cos(v)) * Math.Cos(u),
    (2 + 0.7 * Math.Cos(v)) * Math.Sin(u),
    0.7 * Math.Sin(v)),
    0, 2 * Math.PI, 0, 2 * Math.PI, 60, 30);
torus.EdgeLineStyle.Color = new Color(0, 0, 0, 50);
plot.Axes.EqualScale = true;
```

<a id="3d-parametric-mobius"></a>

## Möbius strip

A non-orientable surface: lighting uses both sides.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-mobius.png" alt="Möbius strip">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-mobius.png) · source: [`Parametric.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Parametric.cs) → `Parametric.Mobius`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var strip = plot.Add.ParametricSurface((u, v) => new Coordinates3D(
    (1 + v / 2 * Math.Cos(u / 2)) * Math.Cos(u),
    (1 + v / 2 * Math.Cos(u / 2)) * Math.Sin(u),
    v / 2 * Math.Sin(u / 2)),
    0, 2 * Math.PI, -0.6, 0.6, 80, 10);
strip.SolidColor = new Color(255, 127, 14);
strip.EdgeLineStyle.Color = new Color(90, 40, 0, 120);
plot.Axes.EqualScale = true;
```

<a id="3d-parametric-color-values"></a>

## Color by a scalar

ColorValues colors by any per-node value (here a spherical harmonic) instead of Z.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-color-values.png" alt="Color by a scalar">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-color-values.png) · source: [`Parametric.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Parametric.cs) → `Parametric.ColorValues`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
const int nu = 73, nv = 37;
var xs = new double[nu, nv];
var ys = new double[nu, nv];
var zs = new double[nu, nv];
var values = new double[nu, nv];
for (int i = 0; i < nu; i++)
    for (int j = 0; j < nv; j++)
    {
        double phi = 2 * Math.PI * i / (nu - 1), theta = Math.PI * j / (nv - 1);
        xs[i, j] = Math.Sin(theta) * Math.Cos(phi);
        ys[i, j] = Math.Sin(theta) * Math.Sin(phi);
        zs[i, j] = Math.Cos(theta);
        values[i, j] = Math.Pow(Math.Sin(theta), 3) * Math.Cos(3 * phi);   // Y(3,3)
    }

var sphere = plot.Add.ParametricSurface(xs, ys, zs);
sphere.ColorValues = values;
sphere.Colormap = new Jet();
sphere.ShowEdges = false;
plot.Add.Colorbar(sphere, "Re Y₃³");
plot.Axes.EqualScale = true;
```

<a id="3d-parametric-teapot"></a>

## Utah teapot

The computer-graphics classic (Martin Newell, 1975): 32 bicubic Bézier patches in one mesh, with exact normals.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-teapot.png" alt="Utah teapot">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-teapot.png) · source: [`Parametric.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Parametric.cs) → `Parametric.Teapot`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
TriSurface3D teapot = UtahTeapot.Add(plot, segments: 12);
teapot.SolidColor = new Color(84, 132, 186);
teapot.ShowEdges = false;

plot.Axes.Frameless();
plot.Axes.EqualScale = true;
plot.Axes.FillMode = AxesFillMode.Cube;
plot.Camera.Azimuth = -60;
plot.Camera.Elevation = 25;
```

<a id="3d-parametric-vase"></a>

## Vase (surface of revolution with Shapes.Revolve)

A (radius, height) profile revolved around Z; the helper lives in Shapes.cs.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-vase.png" alt="Vase (surface of revolution with Shapes.Revolve)">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-vase.png) · source: [`Parametric.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Parametric.cs) → `Parametric.Vase`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var profile = new List<double[]>();
for (int k = 0; k <= 60; k++)
{
    double z = 2.0 * k / 60;
    profile.Add(new[] { 0.45 + 0.25 * Math.Sin(2.4 * z + 0.6) + 0.1 * z, z });
}
ParametricSurface3D vase = Shapes.Revolve(plot, profile, 64);
vase.Colormap = new Viridis();
vase.ShowEdges = true;
vase.EdgeLineStyle.Color = new Color(0, 0, 0, 40);
plot.Axes.EqualScale = true;
plot.Axes.Frameless();
```

<a id="3d-geometry-stl-model"></a>

## Models from STL files

plot.Add.Stl reads an STL file (binary or text) into a TriSurface3D: flat-shaded faces of one color. Here the body and the wheels of a race car (Kenney's Car Kit, CC0) are two files.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-geometry-stl-model.png" alt="Models from STL files">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-geometry-stl-model.png) · source: [`TextLegendCustomGeometry.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TextLegendCustomGeometry.cs) → `Geometry.StlModel`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Stl(SampleData.AssetFile("race-car-body.stl"), new Color(214, 39, 40));
plot.Add.Stl(SampleData.AssetFile("race-car-wheels.stl"), new Color(45, 45, 50));

plot.Axes.Frameless();
plot.Axes.EqualScale = true;
plot.Axes.FillMode = AxesFillMode.Cube;
plot.Camera.Azimuth = -130;
plot.Camera.Elevation = 22;
```

<a id="3d-geometry-slope-colors"></a>

## Ground colored by its slope

A ParametricSurface grid with ColorValues: the hill under Interlagos colored by the steepness of its slope, with the track in black, height stretched four times (AxisScale).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-geometry-slope-colors.png" alt="Ground colored by its slope">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-geometry-slope-colors.png) · source: [`TextLegendCustomGeometry.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TextLegendCustomGeometry.cs) → `Geometry.SlopeColors`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
double[] xs = SampleData.Linspace(RaceCircuit.XMin, RaceCircuit.XMax, 60);
double[] ys = SampleData.Linspace(RaceCircuit.YMin, RaceCircuit.YMax, 80);
var gx = new double[xs.Length, ys.Length];
var gy = new double[xs.Length, ys.Length];
var zs = new double[xs.Length, ys.Length];
var slope = new double[xs.Length, ys.Length];
for (int i = 0; i < xs.Length; i++)
    for (int j = 0; j < ys.Length; j++)
    {
        double x = xs[i], y = ys[j], h = 1;
        gx[i, j] = x;
        gy[i, j] = y;
        zs[i, j] = RaceCircuit.Elevation(x, y);
        double dx = (RaceCircuit.Elevation(x + h, y) - RaceCircuit.Elevation(x - h, y)) / (2 * h);
        double dy = (RaceCircuit.Elevation(x, y + h) - RaceCircuit.Elevation(x, y - h)) / (2 * h);
        slope[i, j] = 100 * Math.Sqrt(dx * dx + dy * dy);   // percent
    }
var ground = plot.Add.ParametricSurface(gx, gy, zs);
ground.ColorValues = slope;
ground.Colormap = new Viridis();
ground.ShowEdges = false;
plot.Add.Colorbar(ground, "Slope (%)");

RaceCircuit circuit = RaceCircuit.Interlagos();
var track = plot.Add.Scatter(circuit.X, circuit.Y, circuit.Z, Colors.Black);
track.MarkerSize = 0;
track.LineWidth = 2;

plot.Axes.Frameless();
plot.Axes.EqualScale = true;
plot.Axes.FillMode = AxesFillMode.Cube;
plot.Axes.AxisScale = new System.Numerics.Vector3(1, 1, 4);
plot.Camera.Azimuth = -20;
plot.Camera.Elevation = 35;
```

<a id="3d-geometry-mesh-body"></a>

## Body with its mesh

A 4 × 1 × 0.5 ellipsoid with the edges of its mesh and a reference sphere: scale is preserved.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-geometry-mesh-body.png" alt="Body with its mesh">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-geometry-mesh-body.png) · source: [`TextLegendCustomGeometry.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TextLegendCustomGeometry.cs) → `Geometry.MeshBody`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var body = plot.Add.ParametricSurface((u, v) => new Coordinates3D(
    4 * Math.Cos(u) * Math.Sin(v), Math.Sin(u) * Math.Sin(v), 0.5 * Math.Cos(v)),
    0, 2 * Math.PI, 0, Math.PI, 48, 24);
body.SolidColor = new Color(200, 205, 215);
body.EdgeLineStyle.Color = new Color(0, 0, 0, 140);

var sphere = plot.Add.Sphere(new Coordinates3D(0, 2.5, 0), 0.5, 32, 16);
sphere.SolidColor = new Color(214, 39, 40);
sphere.ShowEdges = false;

plot.Axes.Frameless();
plot.Axes.EqualScale = true;
plot.Axes.FillMode = AxesFillMode.Cube;
plot.Camera.Azimuth = -50;
plot.Camera.Elevation = 25;
```

<a id="3d-geometry-transparent-layers"></a>

## Transparent layers

An opaque surface plus two translucent ones with edges, depth-sorted every frame.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-geometry-transparent-layers.png" alt="Transparent layers">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-geometry-transparent-layers.png) · source: [`TextLegendCustomGeometry.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TextLegendCustomGeometry.cs) → `Geometry.TransparentLayers`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var bottom = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
bottom.ShowEdges = false;

var plane = plot.Add.Function((x, y) => 2 + 0.25 * x, -3, 3, -3, 3, 16, 16);
plane.SolidColor = new Color(214, 39, 40);
plane.Opacity = 0.35f;
plane.ShowEdges = true;
plane.EdgeLineStyle.Color = new Color(120, 0, 0, 120);
plane.LegendText = "Plane (35%)";

var cap = plot.Add.Function((x, y) => 6 - 0.15 * (x * x + y * y), -3, 3, -3, 3, 24, 24);
cap.SolidColor = new Color(31, 119, 180);
cap.Opacity = 0.3f;
cap.ShowEdges = true;
cap.EdgeLineStyle.Color = new Color(0, 40, 90, 110);
cap.LegendText = "Paraboloid (30%)";

plot.Axes.ApplyStyle(AxesStyle.Matlab);
plot.Legend.IsVisible = true;
plot.Camera.Elevation = 25;
```

---

← [3D: Surfaces z = f(x, y)](3d-surfaces.md) · [Cookbook index](README.md) · [3D: Triangle meshes and loose points](3d-trisurface.md) →
