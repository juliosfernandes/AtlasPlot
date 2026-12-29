[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: Axes, ticks and grids

MATLAB and matplotlib styles, tick direction and length, minor ticks, major and minor grids, box, limits, equal scale, and hidden axes.

Recipes on this page:

- [MATLAB style](#3d-axes-matlab-style)
- [matplotlib style](#3d-axes-matplotlib-style)
- [Minor ticks and minor grid](#3d-axes-minor-ticks-and-grid)
- [Logarithmic axes](#3d-axes-logarithmic-axes)
- [Dates on an axis](#3d-axes-date-axis)
- [Large coordinates](#3d-axes-large-coordinates)
- [Long inward ticks, dashed grid](#3d-axes-ticks-in-dashed-grid)
- [Full box, ticks on both sides](#3d-axes-full-box)
- [Grid on some axes only](#3d-axes-selective-grid)
- [Limits and labels](#3d-axes-limits-and-labels)
- [Equal scale](#3d-axes-equal-scale)
- [No axes](#3d-axes-frameless)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="3d-axes-matlab-style"></a>

## MATLAB style

ApplyStyle(Matlab): outward ticks, a box on the back planes, a light gray grid, no panes.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-matlab-style.png" alt="MATLAB style">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-matlab-style.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `AxesRecipes.MatlabStyle`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var s = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 49, 49);
s.ShowEdges = true;
s.EdgeLineStyle.Color = new Color(0, 0, 0, 90);
plot.Axes.ApplyStyle(AxesStyle.Matlab);
plot.Axes.SetLabels("x", "y", "z");
plot.Add.Colorbar(s);
plot.Title("peaks(49)");
plot.Camera.Azimuth = -37.5f;
plot.Camera.Elevation = 30;
```

<a id="3d-axes-matplotlib-style"></a>

## matplotlib style

ApplyStyle(Matplotlib): gray panes on the back planes.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-matplotlib-style.png" alt="matplotlib style">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-matplotlib-style.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `AxesRecipes.MatplotlibStyle`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
plot.Axes.ApplyStyle(AxesStyle.Matplotlib);
plot.Axes.SetLabels("x", "y", "z");
```

<a id="3d-axes-minor-ticks-and-grid"></a>

## Minor ticks and minor grid

ShowMinorTicks on each axis and a dotted minor grid (MATLAB: XMinorTick, XMinorGrid).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-minor-ticks-and-grid.png" alt="Minor ticks and minor grid">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-minor-ticks-and-grid.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `AxesRecipes.MinorTicksAndGrid`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
plot.Axes.ApplyStyle(AxesStyle.Matlab);
foreach (IAxis3D axis in new[] { plot.Axes.XAxis, plot.Axes.YAxis, plot.Axes.ZAxis })
    axis.ShowMinorTicks = true;
plot.Axes.DefaultGrid.SetMinor(true);
```

<a id="3d-axes-logarithmic-axes"></a>

## Logarithmic axes

Scale = AxisScaleType.Log10 gives each power of ten the same room. The data stays as it is: limits, hit tests and labels are in its units; what is zero or less is not drawn.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-logarithmic-axes.png" alt="Logarithmic axes">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-logarithmic-axes.png) · [SVG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-logarithmic-axes.svg) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `AxesRecipes.LogarithmicAxes`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
double[] f = Array.ConvertAll(SampleData.Linspace(0, 5, 60), e => Math.Pow(10, e)), damping = SampleData.Linspace(0.05, 1, 40);
var gain = new double[f.Length, damping.Length];
for (int i = 0; i < f.Length; i++)
    for (int j = 0; j < damping.Length; j++)
    {
        double r = f[i] / 1000;
        gain[i, j] = 1 / Math.Sqrt((1 - r * r) * (1 - r * r) + 4 * damping[j] * damping[j] * r * r);
    }

plot.Add.Surface(f, damping, gain).ShowEdges = true;
plot.Axes.XAxis.Scale = AxisScaleType.Log10;
plot.Axes.ZAxis.Scale = AxisScaleType.Log10;
plot.Axes.SetLabels("frequency [Hz]", "damping", "gain");
```

<a id="3d-axes-date-axis"></a>

## Dates on an axis

Values that are dates as numbers (DateTime.ToOADate) and a DateTimeAutomatic tick generator: its labels follow the limits, from years to seconds.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-date-axis.png" alt="Dates on an axis">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-date-axis.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `AxesRecipes.DateAxis`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var start = new DateTime(2026, 1, 5);
double[] days = Array.ConvertAll(SampleData.Linspace(0, 180, 90), d => start.AddDays(d).ToOADate()), hours = SampleData.Linspace(0, 24, 49);
var temperature = new double[days.Length, hours.Length];
for (int i = 0; i < days.Length; i++)
    for (int j = 0; j < hours.Length; j++)
        temperature[i, j] = 12 + 8 * Math.Sin(i * Math.PI / 90) - 5 * Math.Cos((hours[j] - 3) * Math.PI / 12);

plot.Add.Surface(days, hours, temperature);
plot.Axes.XAxis.TickGenerator = new AtlasPlot.Plot3D.TickGenerators.DateTimeAutomatic();
plot.Axes.SetLabels("", "hour", "temperature [°C]");
```

<a id="3d-axes-large-coordinates"></a>

## Large coordinates

Coordinates far from zero, as those of a map (here in meters, with details of a few centimeters), are drawn with full precision.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-large-coordinates.png" alt="Large coordinates">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-large-coordinates.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `AxesRecipes.LargeCoordinates`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
const double east = 411250.3, north = 7432108.6;
plot.Add.Function((x, y) => 0.02 * Math.Sin(12 * (x - east)) * Math.Cos(12 * (y - north)), east, east + 1.2, north, north + 1.2);
plot.Axes.XAxis.TickGenerator = new AtlasPlot.Plot3D.TickGenerators.NumericAutomatic { TargetTickCount = 3, LabelFormatter = v => v.ToString("0.0") };
plot.Axes.YAxis.TickGenerator = new AtlasPlot.Plot3D.TickGenerators.NumericAutomatic { TargetTickCount = 3, LabelFormatter = v => v.ToString("0.0") };
plot.Axes.SetLabels("east [m]", "north [m]", "height [m]");
```

<a id="3d-axes-ticks-in-dashed-grid"></a>

## Long inward ticks, dashed grid

TickDirection.In, TickLength (a fraction of the longest on-screen axis) and LinePattern.Dashed.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-ticks-in-dashed-grid.png" alt="Long inward ticks, dashed grid">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-ticks-in-dashed-grid.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `AxesRecipes.TicksInDashedGrid`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
plot.Axes.ApplyStyle(AxesStyle.Matlab);
foreach (IAxis3D axis in new[] { plot.Axes.XAxis, plot.Axes.YAxis, plot.Axes.ZAxis })
{
    axis.TickDirection = TickDirection.In;
    axis.TickLength = 0.04f;
}
plot.Axes.DefaultGrid.MajorLineStyle.Pattern = LinePattern.Dashed;
plot.Axes.DefaultGrid.MajorLineStyle.Color = new Color(0, 0, 0, 90);
```

<a id="3d-axes-full-box"></a>

## Full box, ticks on both sides

BoxStyle.Full closes the box; TickDirection.Both.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-full-box.png" alt="Full box, ticks on both sides">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-full-box.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `AxesRecipes.FullBox`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
plot.Axes.ApplyStyle(AxesStyle.Matlab);
foreach (IAxis3D axis in new[] { plot.Axes.XAxis, plot.Axes.YAxis, plot.Axes.ZAxis })
    axis.TickDirection = TickDirection.Both;
plot.Axes.DefaultGrid.BoxStyle = BoxStyle.Full;
```

<a id="3d-axes-selective-grid"></a>

## Grid on some axes only

Turn each grid on or off (XMajor, ZMajor, XMinor...).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-selective-grid.png" alt="Grid on some axes only">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-selective-grid.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `AxesRecipes.SelectiveGrid`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
plot.Axes.ApplyStyle(AxesStyle.Matlab);
plot.Axes.DefaultGrid.ZMajor = false;
plot.Axes.DefaultGrid.XMinor = true;
plot.Axes.DefaultGrid.YMinor = true;
```

<a id="3d-axes-limits-and-labels"></a>

## Limits and labels

SetLimits pins the box (autoscale no longer changes those axes).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-limits-and-labels.png" alt="Limits and labels">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-limits-and-labels.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `AxesRecipes.LimitsAndLabels`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
plot.Axes.ApplyStyle(AxesStyle.Matlab);
plot.Axes.SetLimitsZ(-10, 10);
plot.Axes.SetLabels("Radius [m]", "Depth [m]", "Intensity [lux]");
```

<a id="3d-axes-equal-scale"></a>

## Equal scale

EqualScale: one data unit has the same length in X, Y and Z (MATLAB: axis equal).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-equal-scale.png" alt="Equal scale">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-equal-scale.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `AxesRecipes.EqualScale`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Function((x, y) => 0.3 * Math.Sin(x) * Math.Cos(y), 0, 12, 0, 4, 80, 30);
plot.Axes.ApplyStyle(AxesStyle.Matlab);
plot.Axes.EqualScale = true;
```

<a id="3d-axes-frameless"></a>

## No axes

Frameless hides axes and grids and trims the margins: just the plottables.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-frameless.png" alt="No axes">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-axes-frameless.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `AxesRecipes.Frameless`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 50, 50);
plot.Axes.Frameless();
```

---

← [3D: Contours, volumes, vectors and bars](3d-fields.md) · [Cookbook index](README.md) · [3D: Camera and lighting](3d-camera.md) →
