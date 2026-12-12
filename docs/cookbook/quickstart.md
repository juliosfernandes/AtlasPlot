[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Quickstart

The smallest figures: what every AtlasPlot program starts with.

Recipes on this page:

- [An empty figure](#quickstart-empty-figure)
- [One 2D axes](#quickstart-one-axes)
- [Save to a file](#quickstart-save-to-file)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="quickstart-empty-figure"></a>

## An empty figure

A figure is what a control shows or an image file holds. This one has only a title: the next recipes add axes to it.

<img src="../images/cookbook/quickstart-empty-figure.png" alt="An empty figure">

<sub>[PNG](../images/cookbook/quickstart-empty-figure.png) · [SVG](../images/cookbook/quickstart-empty-figure.svg) · source: [`Quickstart.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Quickstart.cs) → `Quickstart.EmptyFigure`</sub>

```cs
figure.Title = "My first figure";
```

<a id="quickstart-one-axes"></a>

## One 2D axes

AddAxes2D adds a 2D axes that fills the figure. Its content is built with ScottPlot's API on axes.Plot.

<img src="../images/cookbook/quickstart-one-axes.png" alt="One 2D axes">

<sub>[PNG](../images/cookbook/quickstart-one-axes.png) · [SVG](../images/cookbook/quickstart-one-axes.svg) · source: [`Quickstart.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Quickstart.cs) → `Quickstart.OneAxes`</sub>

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

<img src="../images/cookbook/quickstart-save-to-file.png" alt="Save to a file">

<sub>[PNG](../images/cookbook/quickstart-save-to-file.png) · source: [`Quickstart.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Quickstart.cs) → `Quickstart.SaveToFile`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(100));

string folder = System.IO.Path.GetTempPath();
figure.SavePng(System.IO.Path.Combine(folder, "figure.png"), 640, 480);
figure.SaveJpeg(System.IO.Path.Combine(folder, "figure.jpg"), 640, 480, quality: 90);
figure.SaveSvg(System.IO.Path.Combine(folder, "figure.svg"), 640, 480);
figure.SavePdf(System.IO.Path.Combine(folder, "figure.pdf"), 640, 480);
```

---

[Cookbook index](README.md) · [Layout](layout.md) →
