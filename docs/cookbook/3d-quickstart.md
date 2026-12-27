[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: Quickstart

The simplest plots: a surface, a line, a point cloud, and several things together.

Recipes on this page:

- [Surface from a function](#3d-quickstart-surface-from-function)
- [3D line](#3d-quickstart-line)
- [Point cloud](#3d-quickstart-point-cloud)
- [Several plottables, labels and a legend](#3d-quickstart-combined)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="3d-quickstart-surface-from-function"></a>

## Surface from a function

plot.Add.Function samples z = f(x, y) on a regular grid and colors it by height.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-quickstart-surface-from-function.png" alt="Surface from a function">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-quickstart-surface-from-function.png) · source: [`Quickstart.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Quickstart.cs) → `Quickstart3D.SurfaceFromFunction`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Function(SampleData.Sinc, -10, 10, -10, 10, 60, 60);
```

<a id="3d-quickstart-line"></a>

## 3D line

plot.Add.ScatterLine connects the points in the given order.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-quickstart-line.png" alt="3D line">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-quickstart-line.png) · [SVG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-quickstart-line.svg) · source: [`Quickstart.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Quickstart.cs) → `Quickstart3D.Line`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
int n = 400;
var xs = new double[n];
var ys = new double[n];
var zs = new double[n];
for (int i = 0; i < n; i++)
{
    double t = i * 6 * Math.PI / (n - 1);
    xs[i] = Math.Cos(t);
    ys[i] = Math.Sin(t);
    zs[i] = t / (2 * Math.PI);
}
var helix = plot.Add.ScatterLine(xs, ys, zs);
helix.LineWidth = 2;
```

<a id="3d-quickstart-point-cloud"></a>

## Point cloud

plot.Add.ScatterPoints draws markers only; their size is in screen pixels.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-quickstart-point-cloud.png" alt="Point cloud">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-quickstart-point-cloud.png) · [SVG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-quickstart-point-cloud.svg) · source: [`Quickstart.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Quickstart.cs) → `Quickstart3D.PointCloud`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var random = new Random(0);
double[] xs = SampleData.RandomNormal(random, 500);
double[] ys = SampleData.RandomNormal(random, 500);
double[] zs = SampleData.RandomNormal(random, 500);
var cloud = plot.Add.ScatterPoints(xs, ys, zs);
cloud.MarkerSize = 5;
```

<a id="3d-quickstart-combined"></a>

## Several plottables, labels and a legend

Each plot.Add.* call creates a plottable; the legend lists those with a LegendText.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-quickstart-combined.png" alt="Several plottables, labels and a legend">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-quickstart-combined.png) · source: [`Quickstart.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Quickstart.cs) → `Quickstart3D.Combined`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var surface = plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3, 40, 40);
surface.Colormap = new Viridis();
surface.LegendText = "sin(x)·cos(y)";

var xs = new double[100];
var ys = new double[100];
var zs = new double[100];
for (int i = 0; i < 100; i++)
{
    xs[i] = -3 + 6.0 * i / 99;
    ys[i] = 0;
    zs[i] = Math.Sin(xs[i]) + 0.05;
}
var cut = plot.Add.ScatterLine(xs, ys, zs, Colors.Red);
cut.LineWidth = 3;
cut.LegendText = "Slice y = 0";

plot.Axes.SetLabels("x", "y", "z");
plot.Title("Surface and slice");
plot.Legend.IsVisible = true;
```

---

← [Containers](containers.md) · [Cookbook index](README.md) · [3D: Surfaces z = f(x, y)](3d-surfaces.md) →
