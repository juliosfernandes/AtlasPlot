[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: Legend and colorbar

A legend of the plottables that have a LegendText; a MATLAB-style colorbar for any IHasColorAxis.

Recipes on this page:

- [Legend](#3d-legend-colorbar-legend)
- [Colorbar with a title](#3d-legend-colorbar-colorbar)
- [Colorbar for a line](#3d-legend-colorbar-colorbar-for-line)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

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

← [3D: Text](3d-text.md) · [Cookbook index](README.md) · [3D: Colormaps and palettes](3d-colors.md) →
