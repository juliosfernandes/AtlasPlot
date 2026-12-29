[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 2D axes

Dates, logarithmic scales and two Y axes: what the axes of a 2D plot can show.

Recipes on this page:

- [Dates on the X axis](#2d-plots-dates)
- [Logarithmic axes](#2d-plots-logarithmic)
- [A linear and a logarithmic Y axis](#2d-plots-linear-and-logarithmic)
- [Two Y axes with aligned grids](#layout-two-yaxes)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="2d-plots-dates"></a>

## Dates on the X axis

The X values are dates as numbers (DateTime.ToOADate); DateTimeTicksBottom labels the axis with dates that follow the zoom.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-dates.png" alt="Dates on the X axis">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-dates.png) · source: [`Plots2D.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Plots2D.cs) → `Plots2D.Dates`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
var start = new DateTime(2026, 3, 1);
var days = new double[120];
for (int i = 0; i < days.Length; i++) days[i] = start.AddDays(i).ToOADate();

axes.Plot.Add.ScatterLine(days, SampleData.Sin(120, amplitude: 4));
axes.Plot.Axes.DateTimeTicksBottom();
```

<a id="2d-plots-logarithmic"></a>

## Logarithmic axes

XScale and YScale = AxisScaleType.Log10 give each power of ten the same room, as Scale does in 3D. The data stays as it is: limits, mouse and labels are in its units, and what is zero or less is not drawn.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-logarithmic.png" alt="Logarithmic axes">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-logarithmic.png) · [SVG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-logarithmic.svg) · source: [`Plots2D.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Plots2D.cs) → `Plots2D.Logarithmic`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
double[] f = Array.ConvertAll(SampleData.Linspace(-1, 4, 200), e => Math.Pow(10, e));
axes.Plot.Add.ScatterLine(f, Array.ConvertAll(f, x => 100 / Math.Sqrt(1 + x * x / 1600))).LineWidth = 2;

axes.XScale = AxisScaleType.Log10;
axes.YScale = AxisScaleType.Log10;
axes.Plot.XLabel("frequency [Hz]");
axes.Plot.YLabel("gain");
```

<a id="2d-plots-linear-and-logarithmic"></a>

## A linear and a logarithmic Y axis

SetScale gives any of the four axes of a plot its own scale: here a right axis beside a linear left one.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-linear-and-logarithmic.png" alt="A linear and a logarithmic Y axis">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-linear-and-logarithmic.png) · source: [`Plots2D.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Plots2D.cs) → `Plots2D.LinearAndLogarithmic`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
double[] t = SampleData.Linspace(0, 10, 100);
ScottPlot.Plottables.Scatter temperature = axes.Plot.Add.ScatterLine(t, Array.ConvertAll(t, x => 80 - 60 * Math.Exp(-x / 3)));
ScottPlot.Plottables.Scatter count = axes.Plot.Add.ScatterLine(t, Array.ConvertAll(t, x => 10 * Math.Exp(x)));

count.Axes.YAxis = axes.Plot.Axes.Right;
axes.SetScale(axes.Plot.Axes.Right, AxisScaleType.Log10);
axes.Plot.XLabel("time [h]");
axes.Plot.Axes.Left.Label.Text = "temperature [°C]";
axes.Plot.Axes.Right.Label.Text = "cells per ml";
```

<a id="layout-two-yaxes"></a>

## Two Y axes with aligned grids

A right axis (plot.Axes.Right, or an added one) for a second scale gets the same look as the left one: ticks inside, the same fonts and the minor grid. AlignYAxes keeps the grid lines of both Y axes on the same lines, as MATLAB's plotyy: when the axes scale to their data, each gets nice limits (1, 2, 2.5 or 5 × a power of ten per step) with the same number of intervals, wasting the least room. A zoom to a rectangle, as here, or with the wheel changes both axes alike: their lines stay together, with round labels on both.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-two-yaxes.png" alt="Two Y axes with aligned grids">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/layout-two-yaxes.png) · source: [`Layout.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Layout.cs) → `Layout.TwoYAxes`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
var temperature = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 12).Select(v => v + 21).ToArray());
var pressure = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 35, phase: 1.3).Select(v => v + 1013).ToArray());
pressure.Axes.YAxis = axes.Plot.Axes.Right;
axes.Plot.Axes.Left.Label.Text = "temperature (°C)";
axes.Plot.Axes.Right.Label.Text = "pressure (hPa)";
axes.AlignYAxes = true;

// a zoom keeps them aligned
var input = figure.Input;
Simulate.Move(input, new ScottPlot.Pixel(1, 1));   // lays the figure out
Simulate.Drag(input, axes.GetPixel(60, 28), axes.GetPixel(140, 14));
```

---

← [2D plots](2d-plots.md) · [Cookbook index](README.md) · [Polar axes](polar.md) →
