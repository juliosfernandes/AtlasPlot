[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: Geometry

Geometry with preserved scale (EqualScale + Cube), without axes: models read from STL files, meshes, and surfaces colored by a scalar field.

Recipes on this page:

- [Models from STL files](#3d-geometry-stl-model)
- [Ground colored by its slope](#3d-geometry-slope-colors)
- [Body with its mesh](#3d-geometry-mesh-body)
- [Transparent layers](#3d-geometry-transparent-layers)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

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

← [3D: Mouse and keyboard](3d-interaction.md) · [Cookbook index](README.md) · [3D: Moving and rotating](3d-transform.md) →
