[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Quickstart

The smallest figures, in 2D and in 3D: what every AtlasPlot program starts with, and how a figure is saved.

Recipes on this page:

- [One 2D axes](#quickstart-one-axes)
- [Save to a file](#quickstart-save-to-file)
- [Save one axes](#quickstart-save-one-axes)
- [Leave elements out of the file](#quickstart-leave-elements-out)
- [SVG text as outlines](#quickstart-svg-text-as-paths)
- [Surface from a function](#3d-quickstart-surface-from-function)
- [3D line](#3d-quickstart-line)
- [Point cloud](#3d-quickstart-point-cloud)
- [Several plottables, labels and a legend](#3d-quickstart-combined)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="quickstart-one-axes"></a>

## One 2D axes

AddAxes2D adds a 2D axes that fills the figure. Its content is built with ScottPlot's API on axes.Plot.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/quickstart-one-axes.png" alt="One 2D axes">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/quickstart-one-axes.png) · [SVG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/quickstart-one-axes.svg) · source: [`Quickstart.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Quickstart.cs) → `Quickstart.OneAxes`</sub>

```cs
double[] xs = SampleData.Linspace(0, 10, 51);
double[] ys = SampleData.Sin(51, amplitude: 2);

Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Scatter(xs, ys);
axes.Plot.Title("A sine wave");
axes.Plot.XLabel("time (s)");
axes.Plot.YLabel("signal");
```

<a id="quickstart-save-to-file"></a>

## Save to a file

A figure saves itself as PNG or JPEG (raster) and as SVG or PDF (vector), at the size you give. The image here is the PNG.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/quickstart-save-to-file.png" alt="Save to a file">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/quickstart-save-to-file.png) · source: [`Quickstart.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Quickstart.cs) → `Quickstart.SaveToFile`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(100));

string folder = System.IO.Path.GetTempPath();
figure.SavePng(System.IO.Path.Combine(folder, "figure.png"), 640, 480);
figure.SaveJpeg(System.IO.Path.Combine(folder, "figure.jpg"), 640, 480, quality: 90);
figure.SaveSvg(System.IO.Path.Combine(folder, "figure.svg"), 640, 480);
figure.SavePdf(System.IO.Path.Combine(folder, "figure.pdf"), 640, 480);
```

<a id="quickstart-save-one-axes"></a>

## Save one axes

ExportOptions.Element saves only one element of the figure, for a paper that needs one panel: the figure is laid out at the size given, and the file is that element's rectangle (here the 3D axes, about 400 × 480). Every format takes the options.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/quickstart-save-one-axes.png" alt="Save one axes">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/quickstart-save-one-axes.png) · source: [`Quickstart.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Quickstart.cs) → `Quickstart.SaveOneAxes`</sub>

```cs
GridSpec grid = figure.Grid(1, 2);
Axes2D signal = figure.AddAxes2D(grid[0, 0]);
signal.Plot.Add.Signal(SampleData.Sin(100));
Axes3D surface = figure.AddAxes3D(grid[0, 1]);
surface.Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 30, 30);

var options = new ExportOptions { Element = surface };
string folder = System.IO.Path.GetTempPath();
figure.SaveSvg(System.IO.Path.Combine(folder, "surface.svg"), 800, 480, options);
figure.SavePdf(System.IO.Path.Combine(folder, "surface.pdf"), 800, 480, options);
figure.SavePng(System.IO.Path.Combine(folder, "surface.png"), 800, 480, options);
```

<a id="quickstart-leave-elements-out"></a>

## Leave elements out of the file

An element with IsExported = false is drawn on screen but left out of saved images, of the image copied to the clipboard and of exported videos; the rest of the figure keeps its place. Here the two buttons are not exported, and the picture is the saved PNG: on screen they are over the top right corner. The animation player bar, tooltips, toasts and open menus are not exported by default; ExportOptions.IncludeAllElements draws them too.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/quickstart-leave-elements-out.png" alt="Leave elements out of the file">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/quickstart-leave-elements-out.png) · source: [`Quickstart.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Quickstart.cs) → `Quickstart.LeaveElementsOut`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(100));
axes.Plot.Title("Saved without the buttons");

var reset = new Button("Reset") { IsExported = false };
reset.Click += (sender, e) => axes.Plot.Axes.AutoScale();
figure.Add(reset, AnchorPlacement.TopRight(margin: 6));
var save = new Button("Save") { IsExported = false, Style = ControlStyle.Accent() };
save.Click += (sender, e) => figure.SavePng(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "figure.png"), 640, 480);
var beside = AnchorPlacement.TopRight(margin: 6);
beside.MarginRight = 80;   // left of Reset
figure.Add(save, beside);
```

<a id="quickstart-svg-text-as-paths"></a>

## SVG text as outlines

With ExportOptions.TextAsPaths every text of the SVG is written as the outlines of its glyphs: the file looks the same on every machine, with or without its fonts, but the text can no longer be edited or searched. PDF files always embed their fonts. The SVG link below is such a file.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/quickstart-svg-text-as-paths.png" alt="SVG text as outlines">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/quickstart-svg-text-as-paths.png) · [SVG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/quickstart-svg-text-as-paths.svg) · source: [`Quickstart.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Quickstart.cs) → `Quickstart.SvgTextAsPaths`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(100));
axes.Plot.Title("Text as outlines");
axes.Plot.XLabel("sample");
axes.Plot.YLabel("signal");

string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "outlined.svg");
figure.SaveSvg(path, 640, 480, new ExportOptions { TextAsPaths = true });
```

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

[Cookbook index](README.md) · [2D plots](2d-plots.md) →
