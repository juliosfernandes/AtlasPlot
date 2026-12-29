[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: Text, legend and colorbar

A title, annotations in screen coordinates, labels pinned to 3D points, and text lying on planes. A legend of the plottables that have a LegendText, and a MATLAB-style colorbar for any IHasColorAxis.

Recipes on this page:

- [Title and corner annotations](#3d-text-annotations)
- [Labels on 3D points](#3d-text-point-labels)
- [Text on 3D planes](#3d-text-plane-text)
- [Multi-line text](#3d-text-multi-line)
- [Legend](#3d-legend-colorbar-legend)
- [Colorbar with a title](#3d-legend-colorbar-colorbar)
- [Colorbar for a line](#3d-legend-colorbar-colorbar-for-line)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="3d-text-annotations"></a>

## Title and corner annotations

plot.Title and plot.Add.Annotation: positioned in pixels, aligned to a corner or an edge.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-text-annotations.png" alt="Title and corner annotations">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-text-annotations.png) · source: [`TextLegendCustomGeometry.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TextLegendCustomGeometry.cs) → `TextRecipes.Annotations`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
plot.Title("Plot title");
plot.Add.Annotation("Upper left corner", Alignment.UpperLeft);
var note = plot.Add.Annotation("max = 8.1 at (0, 1.6)", Alignment.LowerRight);
note.FontColor = Colors.Red;
```

<a id="3d-text-point-labels"></a>

## Labels on 3D points

plot.Add.Text: the text follows the point on screen, with an optional marker.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-text-point-labels.png" alt="Labels on 3D points">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-text-point-labels.png) · source: [`TextLegendCustomGeometry.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TextLegendCustomGeometry.cs) → `TextRecipes.PointLabels`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
plot.Add.Text("Peak", 0, 1.58, 8.1);
plot.Add.Text("Valley", 0.23, -1.63, -6.5);
var saddle = plot.Add.Text("Saddle", -0.46, -0.63, 1.0);
saddle.FontColor = new Color(214, 39, 40);
```

<a id="3d-text-plane-text"></a>

## Text on 3D planes

plot.Add.PlaneText: the text is drawn on the given plane (right and up directions) and rotates with the scene.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-text-plane-text.png" alt="Text on 3D planes">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-text-plane-text.png) · source: [`TextLegendCustomGeometry.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TextLegendCustomGeometry.cs) → `TextRecipes.PlaneText`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
plot.Add.PlaneText("XY plane (z = -7)", new Coordinates3D(-2.8, -2.5, -7), new Vector3d(1, 0, 0), new Vector3d(0, 1, 0), 0.5);
plot.Add.PlaneText("YZ plane (x = -3)", new Coordinates3D(-3, -2.5, 3), new Vector3d(0, 1, 0), new Vector3d(0, 0, 1), 1.2);
```

<a id="3d-text-multi-line"></a>

## Multi-line text

Line breaks (\\n) work in every text: annotations, point labels and text on planes. Lines are aligned like the block (left, centered or right); TextLayout.LineSpacing sets the distance between them.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-text-multi-line.png" alt="Multi-line text">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-text-multi-line.png) · source: [`TextLegendCustomGeometry.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TextLegendCustomGeometry.cs) → `TextRecipes.MultiLine`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
plot.Title("MATLAB peaks\nz = 3(1 - x)² e^(-x² - (y+1)²) - ...");
plot.Add.Annotation("Grid: 40 × 40\nRange: x, y in [-3, 3]\nColormap: Viridis", Alignment.UpperLeft);
var stats = plot.Add.Annotation("max = 8.1\nmin = -6.5", Alignment.LowerRight);
stats.FontColor = new Color(214, 39, 40);
plot.Add.Text("Peak\n(0, 1.58, 8.1)", 0, 1.58, 8.1);
plot.Add.PlaneText("floor\nz = -7", new Coordinates3D(-2.8, -2.5, -7), new Vector3d(1, 0, 0), new Vector3d(0, 1, 0), 0.5);
```

<a id="3d-legend-colorbar-legend"></a>

## Legend

Legend.IsVisible and Legend.Alignment; the entries come from LegendText.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-legend-colorbar-legend.png" alt="Legend">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-legend-colorbar-legend.png) · source: [`TextLegendCustomGeometry.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TextLegendCustomGeometry.cs) → `LegendAndColorbar.Legend`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var a = plot.Add.Function((x, y) => 0.1 * (x * x + y * y), -3, 3, -3, 3, 25, 25);
a.SolidColor = new Color(31, 119, 180);
a.LegendText = "Paraboloid";
var b = plot.Add.Function((x, y) => 2 + 0.5 * Math.Sin(2 * x), -3, 3, -3, 3, 25, 25);
b.SolidColor = new Color(255, 127, 14);
b.Opacity = 0.6f;
b.LegendText = "Wave (60%)";
plot.Legend.IsVisible = true;
plot.Legend.Alignment = Alignment.UpperLeft;
```

<a id="3d-legend-colorbar-colorbar"></a>

## Colorbar with a title

plot.Add.Colorbar(source, title): as tall as the plot area; reserves room on the right.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-legend-colorbar-colorbar.png" alt="Colorbar with a title">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-legend-colorbar-colorbar.png) · source: [`TextLegendCustomGeometry.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TextLegendCustomGeometry.cs) → `LegendAndColorbar.Colorbar`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 50, 50);
surface.Colormap = new Jet();
plot.Add.Colorbar(surface, "Pressure [kPa]");
plot.Axes.ApplyStyle(AxesStyle.Matlab);
```

<a id="3d-legend-colorbar-colorbar-for-line"></a>

## Colorbar for a line

A Scatter3D with a colormap can also feed a colorbar.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-legend-colorbar-colorbar-for-line.png" alt="Colorbar for a line">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-legend-colorbar-colorbar-for-line.png) · source: [`TextLegendCustomGeometry.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TextLegendCustomGeometry.cs) → `LegendAndColorbar.ColorbarForLine`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
double[] xs, ys, zs;
SampleData.Lorenz(6000, 0.005, out xs, out ys, out zs);
var line = plot.Add.ScatterLine(xs, ys, zs);
line.Colormap = new Jet();
plot.Add.Colorbar(line, "z");
```

---

← [3D: Camera and lighting](3d-camera.md) · [Cookbook index](README.md) · [3D: Colormaps and palettes](3d-colors.md) →
