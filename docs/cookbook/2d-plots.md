[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 2D plots

The everyday plots of a 2D axes, added with ScottPlot's axes.Plot.Add: lines, bars, histograms, heatmaps, contour lines, error bars, dates and logarithmic axes.

Recipes on this page:

- [Lines with a legend](#2d-plots-lines)
- [The default colors](#2d-plots-default-colors)
- [The default colors on a dark theme](#2d-plots-default-colors-dark)
- [Bars](#2d-plots-bars)
- [Histogram](#2d-plots-histogram)
- [Heatmap with a colorbar](#2d-plots-heatmap)
- [Contour lines](#2d-plots-contour-lines)
- [Choose the contour lines and their labels](#2d-plots-contour-levels)
- [Contour lines over a heatmap](#2d-plots-contour-over-heatmap)
- [The contour line under the mouse](#2d-plots-contour-highlight)
- [Error bars](#2d-plots-error-bars)
- [Dates on the X axis](#2d-plots-dates)
- [Logarithmic axes](#2d-plots-logarithmic)
- [A linear and a logarithmic Y axis](#2d-plots-linear-and-logarithmic)
- [When a plottable fails](#2d-plots-render-failed)
- [A scatter of many points](#2d-plots-many-points)
- [A third variable as size](#2d-plots-scatter-size)
- [A third variable as color](#2d-plots-scatter-color)
- [Size and color: four variables](#2d-plots-scatter-size-and-color)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="2d-plots-lines"></a>

## Lines with a legend

Add.Scatter draws points and the line through them, Add.ScatterLine the line alone. LegendText names each in the legend.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-lines.png" alt="Lines with a legend">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-lines.png) · source: [`Plots2D.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Plots2D.cs) → `Plots2D.Lines`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
double[] t = SampleData.Linspace(0, 10, 60);
axes.Plot.Add.Scatter(t, Array.ConvertAll(t, x => Math.Exp(-x / 4) * Math.Cos(2 * x))).LegendText = "measured";
var envelope = axes.Plot.Add.ScatterLine(t, Array.ConvertAll(t, x => Math.Exp(-x / 4)));
envelope.LegendText = "envelope";
envelope.LinePattern = ScottPlot.LinePattern.Dashed;
axes.Plot.ShowLegend(ScottPlot.Alignment.UpperRight);
axes.Plot.XLabel("time [s]");
axes.Plot.YLabel("amplitude");
```

<a id="2d-plots-default-colors"></a>

## The default colors

New series take the colors of AtlasPalette in turn: a gray almost black, petrol and raspberry first, then seven more. After ten the colors repeat, and GetLinePattern gives the next ones another line pattern.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-default-colors.png" alt="The default colors">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-default-colors.png) · source: [`Plots2D.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Plots2D.cs) → `Plots2D.DefaultColors`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
var palette = new AtlasPalette();   // what axes.Plot.Add.Palette starts with
double[] t = SampleData.Linspace(0, 10, 200);
for (int i = 0; i < 12; i++)
{
    double damping = 0.08 + 0.06 * i;
    var line = axes.Plot.Add.ScatterLine(t, Array.ConvertAll(t, x => 1 - Math.Exp(-damping * 2 * x) * Math.Cos(2 * x)));
    line.LineWidth = 2;
    line.LinePattern = palette.GetLinePattern(i);
    line.LegendText = "series " + (i + 1);
}
axes.Plot.ShowLegend(ScottPlot.Edge.Right);
```

<a id="2d-plots-default-colors-dark"></a>

## The default colors on a dark theme

A dark theme gives AtlasPalette its dark version, with a gray almost white in place of the one almost black, before or after the series are added. A palette or a color of your own stays as it is. Without a theme, set axes.Plot.Add.Palette = new AtlasPalette(isDark: true).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-default-colors-dark.png" alt="The default colors on a dark theme">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-default-colors-dark.png) · source: [`Plots2D.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Plots2D.cs) → `Plots2D.DefaultColorsDark`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
double[] t = SampleData.Linspace(0, 10, 200);
foreach (double damping in new[] { 0.1, 0.25, 0.6 })
{
    var line = axes.Plot.Add.ScatterLine(t, Array.ConvertAll(t, x => 1 - Math.Exp(-damping * 2 * x) * Math.Cos(2 * x)));
    line.LineWidth = 2;
    line.LegendText = "damping " + damping.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
axes.Plot.ShowLegend(ScottPlot.Alignment.LowerRight);
figure.Theme = Theme.Dark();
```

<a id="2d-plots-bars"></a>

## Bars

Add.Bars takes the heights; a manual tick generator puts names under them. The lower margin of zero stands the bars on the axis.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-bars.png" alt="Bars">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-bars.png) · source: [`Plots2D.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Plots2D.cs) → `Plots2D.Bars`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
string[] names = { "Mon", "Tue", "Wed", "Thu", "Fri" };
axes.Plot.Add.Bars(new double[] { 12, 19, 8, 15, 22 });

axes.Plot.Axes.Bottom.TickGenerator = new ScottPlot.TickGenerators.NumericManual(new double[] { 0, 1, 2, 3, 4 }, names);
axes.Plot.Axes.Margins(bottom: 0);
axes.Plot.YLabel("samples");
```

<a id="2d-plots-histogram"></a>

## Histogram

ScottPlot.Statistics.Histogram counts the values in bins; its counts are drawn as bars as wide as a bin.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-histogram.png" alt="Histogram">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-histogram.png) · source: [`Plots2D.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Plots2D.cs) → `Plots2D.Histogram`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
double[] values = SampleData.RandomNormal(1, 5000, mean: 20, std: 3);
var histogram = ScottPlot.Statistics.Histogram.WithBinCount(40, values);

var bars = axes.Plot.Add.Bars(histogram.Bins, histogram.Counts);
foreach (ScottPlot.Bar bar in bars.Bars) bar.Size = histogram.FirstBinSize;
axes.Plot.Axes.Margins(bottom: 0);
axes.Plot.XLabel("temperature [°C]");
axes.Plot.YLabel("count");
```

<a id="2d-plots-heatmap"></a>

## Heatmap with a colorbar

Add.Heatmap draws a table of values as colors, its first row at the top. Extent places it on the axes, and Add.ColorBar shows the scale.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-heatmap.png" alt="Heatmap with a colorbar">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-heatmap.png) · source: [`Plots2D.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Plots2D.cs) → `Plots2D.Heatmap`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
var values = new double[80, 100];
for (int row = 0; row < 80; row++)
    for (int column = 0; column < 100; column++)
        values[row, column] = SampleData.Peaks(-3 + 6 * column / 99.0, 3 - 6 * row / 79.0);

var heatmap = axes.Plot.Add.Heatmap(values);
heatmap.Extent = new ScottPlot.CoordinateRect(-3, 3, -3, 3);
heatmap.Colormap = new ScottPlot.Colormaps.Turbo();
axes.Plot.Add.ColorBar(heatmap);
axes.Plot.Axes.Margins(0, 0);
```

<a id="2d-plots-contour-lines"></a>

## Contour lines

Add.Contour2D draws the lines of equal value of zs[i, j] at (xs[i], ys[j]), at round values. MinorPerMajor sets how many thin lines go between two thick ones, here five; the thick ones carry their value, and stop to give it room. LevelCount says about how many lines there are in all.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-contour-lines.png" alt="Contour lines">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-contour-lines.png) · [SVG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-contour-lines.svg) · source: [`Plots2D.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Plots2D.cs) → `Plots2D.ContourLines`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
double[] xs = SampleData.Linspace(-3, 3, 121), ys = SampleData.Linspace(-3, 3, 121);
var zs = new double[xs.Length, ys.Length];
for (int i = 0; i < xs.Length; i++)
    for (int j = 0; j < ys.Length; j++) zs[i, j] = SampleData.Peaks(xs[i], ys[j]);

Contour2D contour = axes.Plot.Add.Contour2D(xs, ys, zs);
contour.MinorPerMajor = 5;
contour.LevelCount = 30;
axes.Plot.Add.ColorBar(contour);
axes.Plot.Axes.Margins(0, 0);
```

<a id="2d-plots-contour-levels"></a>

## Choose the contour lines and their labels

LevelStep sets the distance between the lines (Levels lists them one by one), MajorLevels the thick ones and LabelLevels those with a label, thick or thin. LabelFormatter writes the text. Color draws all the lines in one color, without the colormap.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-contour-levels.png" alt="Choose the contour lines and their labels">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-contour-levels.png) · source: [`Plots2D.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Plots2D.cs) → `Plots2D.ContourLevels`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
double[] xs = SampleData.Linspace(0, 10, 101), ys = SampleData.Linspace(0, 6, 61);
var temperature = new double[xs.Length, ys.Length];
for (int i = 0; i < xs.Length; i++)
    for (int j = 0; j < ys.Length; j++) temperature[i, j] = 20 + 60 * Math.Exp(-((xs[i] - 3) * (xs[i] - 3) + (ys[j] - 3) * (ys[j] - 3)) / 8) + 2 * xs[i];

Contour2D contour = axes.Plot.Add.Contour2D(xs, ys, temperature);
contour.Color = ScottPlot.Colors.SteelBlue;
contour.LevelStep = 5;
contour.MajorLevels = new double[] { 60 };        // one thick line...
contour.LabelLevels = new double[] { 40, 50, 60 };   // ...and a label on it and on two thin ones
contour.LabelFormatter = v => v + " °C";
axes.Plot.Axes.Margins(0, 0);
```

<a id="2d-plots-contour-over-heatmap"></a>

## Contour lines over a heatmap

The lines over the colors, on the same place of the axes. A heatmap takes its values by row, the first at the top; the contours take zs[i, j] at (xs[i], ys[j]).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-contour-over-heatmap.png" alt="Contour lines over a heatmap">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-contour-over-heatmap.png) · source: [`Plots2D.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Plots2D.cs) → `Plots2D.ContourOverHeatmap`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
double[] xs = SampleData.Linspace(-3, 3, 100), ys = SampleData.Linspace(-3, 3, 100);
var zs = new double[100, 100];
var rows = new double[100, 100];
for (int i = 0; i < 100; i++)
    for (int j = 0; j < 100; j++) rows[99 - j, i] = zs[i, j] = SampleData.Peaks(xs[i], ys[j]);

var heatmap = axes.Plot.Add.Heatmap(rows);
heatmap.Extent = new ScottPlot.CoordinateRect(-3, 3, -3, 3);
heatmap.Smooth = true;
Contour2D contour = axes.Plot.Add.Contour2D(xs, ys, zs);
contour.Color = ScottPlot.Colors.White;
axes.Plot.Add.ColorBar(heatmap);
axes.Plot.Axes.Margins(0, 0);
```

<a id="2d-plots-contour-highlight"></a>

## The contour line under the mouse

Moving the mouse over the contours highlights the curve under it, all along, and writes its value: HighlightColor, HighlightLineWidth, HighlightLabelStyle and ShowHighlightLabel say how. Another curve of the same value stays as it is. A hit test gives the curve too, by its index in Curves.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-contour-highlight.png" alt="The contour line under the mouse">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-contour-highlight.png) · source: [`Plots2D.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Plots2D.cs) → `Plots2D.ContourHighlight`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
double[] xs = SampleData.Linspace(-3, 3, 121), ys = SampleData.Linspace(-3, 3, 121);
var zs = new double[xs.Length, ys.Length];
for (int i = 0; i < xs.Length; i++)
    for (int j = 0; j < ys.Length; j++) zs[i, j] = SampleData.Peaks(xs[i], ys[j]);
Contour2D contour = axes.Plot.Add.Contour2D(xs, ys, zs);

var input = figure.Input;
Pixel mouse = axes.GetPixel(0.9, 1.0);
Simulate.Move(input, mouse);
HitTestResult hit = axes.HitTest(mouse);
if (hit != null) axes.Plot.Title("on the line of " + contour.Curves[hit.Index].Level);
```

<a id="2d-plots-error-bars"></a>

## Error bars

Add.ErrorBar draws the uncertainty of each point, here over the markers of Add.ScatterPoints.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-error-bars.png" alt="Error bars">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-error-bars.png) · source: [`Plots2D.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Plots2D.cs) → `Plots2D.ErrorBars`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
double[] xs = { 1, 2, 3, 4, 5, 6 };
double[] ys = { 2.1, 3.9, 6.2, 7.8, 10.1, 11.7 };
double[] errors = { 0.4, 0.5, 0.3, 0.8, 0.6, 0.9 };

var points = axes.Plot.Add.ScatterPoints(xs, ys);
axes.Plot.Add.ErrorBar(xs, ys, errors).Color = points.Color;
axes.Plot.Add.Line(1, 2, 6, 11.8).LinePattern = ScottPlot.LinePattern.Dotted;
```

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

<a id="2d-plots-render-failed"></a>

## When a plottable fails

A plottable (or an element) that throws while it is drawn is left out, with a note in its place, and the rest of the figure is drawn. RenderFailed tells which one and why, once for each error. Without a handler, saving the figure throws the error instead, so no file is missing something unnoticed.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-render-failed.png" alt="When a plottable fails">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-render-failed.png) · source: [`Plots2D.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Plots2D.cs) → `Plots2D.RenderFailed`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(100, amplitude: 3));
axes.Plot.Add.Function(x => { throw new InvalidOperationException("the sensor is off"); });
axes.Plot.Axes.SetLimits(0, 100, -4, 4);

figure.RenderFailed += (s, e) => Console.WriteLine(e.Plottable + " not drawn: " + e.Exception.Message);
```

<a id="2d-plots-many-points"></a>

## A scatter of many points

Scatter2D draws only the points that change the picture once there are more than ThinningCount (10,000): here 300,000 points, all of which can still be hit and selected.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-many-points.png" alt="A scatter of many points">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-many-points.png) · source: [`Plots2D.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Plots2D.cs) → `Plots2D.ManyPoints`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
double[] xs = SampleData.RandomNormal(1, 300000), noise = SampleData.RandomNormal(2, 300000);
var ys = new double[xs.Length];
for (int i = 0; i < ys.Length; i++) ys[i] = Math.Sin(2 * xs[i]) + 0.3 * noise[i];

Scatter2D cloud = axes.Plot.Add.Scatter2D(xs, ys);
cloud.MarkerSize = 2;
```

<a id="2d-plots-scatter-size"></a>

## A third variable as size

SizeValues gives each point a marker in proportion to its value, by area: twice the value looks twice as large (SizeScale = MarkerSizeScale.Diameter for the diameter instead). SizeRange sets the diameters in pixels, and Add.SizeLegend shows the scale. The small markers are drawn over the large ones.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-scatter-size.png" alt="A third variable as size">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-scatter-size.png) · [SVG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-scatter-size.svg) · source: [`Plots2D.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Plots2D.cs) → `Plots2D.ScatterSize`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
var random = new Random(4);
double[] area = SampleData.RandomUniform(random, 36, 20, 200), rooms = SampleData.RandomNormal(random, 36, 0, 60);
double[] price = Array.ConvertAll(area, a => 80 + 4 * a);
for (int i = 0; i < price.Length; i++) price[i] += rooms[i];
double[] visits = Array.ConvertAll(SampleData.RandomUniform(random, 36, 0.1, 1), u => 500 * u * u * u);

Scatter2D homes = axes.Plot.Add.Scatter2D(area, price, sizeValues: visits);
homes.MarkerColor = ScottPlot.Colors.Teal.WithAlpha(.5);
homes.SizeRange = new ScottPlot.CoordinateRange(3, 28);
homes.SizeName = "visits";
axes.Plot.Add.SizeLegend(homes).Alignment = ScottPlot.Alignment.UpperLeft;
axes.Plot.XLabel("floor area [m²]");
axes.Plot.YLabel("price [thousands]");
```

<a id="2d-plots-scatter-color"></a>

## A third variable as color

ColorValues gives each point a value for the Colormap (Viridis when none is set), and Add.ColorBar shows the scale. ColormapRange sets the values at its ends; without it they are the least and the greatest.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-scatter-color.png" alt="A third variable as color">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-scatter-color.png) · source: [`Plots2D.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Plots2D.cs) → `Plots2D.ScatterColor`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
double[] xs = SampleData.RandomNormal(1, 200), ys = SampleData.RandomNormal(2, 200);
var distance = new double[xs.Length];
for (int i = 0; i < xs.Length; i++) distance[i] = Math.Sqrt(xs[i] * xs[i] + ys[i] * ys[i]);

Scatter2D points = axes.Plot.Add.Scatter2D(xs, ys, colorValues: distance);
points.Colormap = new ScottPlot.Colormaps.Turbo();
points.ColormapRange = new ScottPlot.CoordinateRange(0, 3);
points.MarkerSize = 8;
axes.Plot.Add.ColorBar(points).Label = "distance to the center";
```

<a id="2d-plots-scatter-size-and-color"></a>

## Size and color: four variables

SizeValues and ColorValues together. The point under the mouse is ringed, over the others, with its values beside it: SizeName and ColorName name them, and HighlightLabelFormatter writes a text of your own.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-scatter-size-and-color.png" alt="Size and color: four variables">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/2d-plots-scatter-size-and-color.png) · source: [`Plots2D.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Plots2D.cs) → `Plots2D.ScatterSizeAndColor`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
var random = new Random(8);
double[] longitude = SampleData.RandomUniform(random, 50, -52, -44), latitude = SampleData.RandomUniform(random, 50, -25, -20);
double[] rain = Array.ConvertAll(SampleData.RandomUniform(random, 50, 0.05, 1), u => 120 * u * u);
double[] temperature = Array.ConvertAll(latitude, y => 45 + y + random.NextDouble() * 3);

Scatter2D stations = axes.Plot.Add.Scatter2D(longitude, latitude, rain, temperature);
stations.MarkerStyle.OutlineWidth = 1;
stations.MarkerStyle.OutlineColor = ScottPlot.Colors.White;
stations.SizeName = "rain [mm]";
stations.ColorName = "temperature [°C]";
axes.Plot.Add.SizeLegend(stations);
axes.Plot.Add.ColorBar(stations).Label = stations.ColorName;

var input = figure.Input;
Simulate.Move(input, axes.GetPixel(-47.8, -21.8));
```

---

← [Quickstart](quickstart.md) · [Cookbook index](README.md) · [Layout](layout.md) →
