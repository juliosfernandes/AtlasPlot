[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: Axes, ticks and grids

MATLAB and matplotlib styles, tick direction and length, minor ticks, major and minor grids, box, limits, equal scale, and hidden axes.

Recipes on this page:

- [MATLAB style](#3d-axes-matlab-style)
- [matplotlib style](#3d-axes-matplotlib-style)
- [Minor ticks and minor grid](#3d-axes-minor-ticks-and-grid)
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

<img src="../images/cookbook/3d-axes-matlab-style.png" alt="MATLAB style">

<sub>[PNG](../images/cookbook/3d-axes-matlab-style.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `AxesRecipes.MatlabStyle`</sub>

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

<img src="../images/cookbook/3d-axes-matplotlib-style.png" alt="matplotlib style">

<sub>[PNG](../images/cookbook/3d-axes-matplotlib-style.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `AxesRecipes.MatplotlibStyle`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
plot.Axes.ApplyStyle(AxesStyle.Matplotlib);
plot.Axes.SetLabels("x", "y", "z");
```

<a id="3d-axes-minor-ticks-and-grid"></a>

## Minor ticks and minor grid

ShowMinorTicks on each axis and a dotted minor grid (MATLAB: XMinorTick, XMinorGrid).

<img src="../images/cookbook/3d-axes-minor-ticks-and-grid.png" alt="Minor ticks and minor grid">

<sub>[PNG](../images/cookbook/3d-axes-minor-ticks-and-grid.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `AxesRecipes.MinorTicksAndGrid`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
plot.Axes.ApplyStyle(AxesStyle.Matlab);
foreach (IAxis3D axis in new[] { plot.Axes.XAxis, plot.Axes.YAxis, plot.Axes.ZAxis })
    axis.ShowMinorTicks = true;
plot.Axes.DefaultGrid.SetMinor(true);
```

<a id="3d-axes-ticks-in-dashed-grid"></a>

## Long inward ticks, dashed grid

TickDirection.In, TickLength (a fraction of the longest on-screen axis) and LinePattern.Dashed.

<img src="../images/cookbook/3d-axes-ticks-in-dashed-grid.png" alt="Long inward ticks, dashed grid">

<sub>[PNG](../images/cookbook/3d-axes-ticks-in-dashed-grid.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `AxesRecipes.TicksInDashedGrid`</sub>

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

<img src="../images/cookbook/3d-axes-full-box.png" alt="Full box, ticks on both sides">

<sub>[PNG](../images/cookbook/3d-axes-full-box.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `AxesRecipes.FullBox`</sub>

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

<img src="../images/cookbook/3d-axes-selective-grid.png" alt="Grid on some axes only">

<sub>[PNG](../images/cookbook/3d-axes-selective-grid.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `AxesRecipes.SelectiveGrid`</sub>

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

<img src="../images/cookbook/3d-axes-limits-and-labels.png" alt="Limits and labels">

<sub>[PNG](../images/cookbook/3d-axes-limits-and-labels.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `AxesRecipes.LimitsAndLabels`</sub>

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

<img src="../images/cookbook/3d-axes-equal-scale.png" alt="Equal scale">

<sub>[PNG](../images/cookbook/3d-axes-equal-scale.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `AxesRecipes.EqualScale`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Function((x, y) => 0.3 * Math.Sin(x) * Math.Cos(y), 0, 12, 0, 4, 80, 30);
plot.Axes.ApplyStyle(AxesStyle.Matlab);
plot.Axes.EqualScale = true;
```

<a id="3d-axes-frameless"></a>

## No axes

Frameless hides axes and grids and trims the margins: just the plottables.

<img src="../images/cookbook/3d-axes-frameless.png" alt="No axes">

<sub>[PNG](../images/cookbook/3d-axes-frameless.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `AxesRecipes.Frameless`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 50, 50);
plot.Axes.Frameless();
```

---

← [3D: Points: grid, Delaunay or line](3d-auto.md) · [Cookbook index](README.md) · [3D: Camera and views](3d-camera.md) →
