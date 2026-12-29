[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: Camera and lighting

Preset views and angles, orthographic (default) or perspective projection, fill the window or a cubic box. One directional light (plot.Lighting) attached to the camera or fixed in the scene, per-surface ambient light, and unlit surfaces.

Recipes on this page:

- [Views from any side](#3d-camera-views)
- [Perspective](#3d-camera-perspective)
- [Snap the rotation to 15° steps](#3d-camera-snap-rotation)
- [Cubic box](#3d-camera-cube-box)
- [Default light and headlight](#3d-lighting-default)
- [Grazing light](#3d-lighting-grazing)
- [Light fixed in the scene](#3d-lighting-fixed-in-scene)
- [Ambient light](#3d-lighting-ambient)
- [Colormap with and without light](#3d-lighting-colormap-lit-vs-unlit)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="3d-camera-views"></a>

## Views from any side

SetView looks along an axis: ViewPreset.XY from above, XZ and YZ from the sides. Camera.Azimuth and Elevation, in degrees, look from anywhere; a negative elevation looks from below.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-camera-views.png" alt="Views from any side">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-camera-views.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `CameraRecipes.Views`</sub>

```cs
GridSpec grid = figure.Grid(2, 2);
string[] titles = { "XY: from above", "XZ: a side", "YZ: the other side", "Elevation -25: from below" };
var plots = new Plot[4];
for (int k = 0; k < 4; k++)
{
    plots[k] = figure.AddAxes3D(grid[k / 2, k % 2]).Plot;
    plots[k].Add.Function(SampleData.Peaks, -3, 3, -3, 3, 50, 50);
    plots[k].Title(titles[k]);
}
plots[0].SetView(ViewPreset.XY);
plots[1].SetView(ViewPreset.XZ);
plots[2].SetView(ViewPreset.YZ);
plots[3].Camera.Azimuth = 135;
plots[3].Camera.Elevation = -25;
```

<a id="3d-camera-perspective"></a>

## Perspective

Camera.Orthographic = false (FieldOfView in degrees).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-camera-perspective.png" alt="Perspective">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-camera-perspective.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `CameraRecipes.Perspective`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 50, 50);
plot.Camera.Orthographic = false;
plot.Camera.FieldOfView = 40;
plot.Axes.FillMode = AxesFillMode.Cube;
```

<a id="3d-camera-snap-rotation"></a>

## Snap the rotation to 15° steps

Camera.Snap makes mouse and touch rotation move in steps of Camera.SnapAngle, so the top view and the XZ and YZ planes are easy to land on. Try it in the demos with the right button.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-camera-snap-rotation.png" alt="Snap the rotation to 15° steps">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-camera-snap-rotation.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `CameraRecipes.SnapRotation`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 50, 50);
plot.Camera.Snap = true;
plot.Camera.SnapAngle = 15;     // degrees; any step that divides 90 reaches the axis-aligned views
plot.Camera.Azimuth = -45;      // the figure shows a snapped view
plot.Camera.Elevation = 30;
```

<a id="3d-camera-cube-box"></a>

## Cubic box

FillMode.Cube keeps the box proportions fixed instead of stretching it to fill the window.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-camera-cube-box.png" alt="Cubic box">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-camera-cube-box.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `CameraRecipes.CubeBox`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 50, 50);
plot.Axes.FillMode = AxesFillMode.Cube;
```

<a id="3d-lighting-default"></a>

## Default light and headlight

The light follows the camera, 30° right of and 30° above the view direction, like MATLAB's camlight right. With AzimuthOffset and ElevationOffset at 0 it shines from the camera, and every face that looks at you is bright.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-lighting-default.png" alt="Default light and headlight">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-lighting-default.png) · source: [`Lighting.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Lighting.cs) → `LightingRecipes.Default`</sub>

```cs
GridSpec grid = figure.Grid(1, 2);
for (int k = 0; k < 2; k++)
{
    Plot plot = figure.AddAxes3D(grid[0, k]).Plot;
    plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 60, 60).SolidColor = new Color(0, 114, 189);
    plot.Camera.Elevation = 20;
    plot.Title(k == 0 ? "Default" : "Headlight");
    if (k == 0) continue;
    plot.Lighting.AzimuthOffset = 0;
    plot.Lighting.ElevationOffset = 0;
}
```

<a id="3d-lighting-grazing"></a>

## Grazing light

Large angles emphasize relief (useful for nearly flat surfaces).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-lighting-grazing.png" alt="Grazing light">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-lighting-grazing.png) · source: [`Lighting.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Lighting.cs) → `LightingRecipes.Grazing`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var surface = plot.Add.Function((x, y) => 0.12 * Math.Sin(2 * x) * Math.Cos(1.5 * y) + 0.04 * Math.Sin(3 * x + 2 * y), -3, 3, -3, 3, 90, 90);
surface.SolidColor = new Color(200, 170, 120);
surface.Ambient = 0.2f;
plot.Lighting.AzimuthOffset = 60;
plot.Lighting.ElevationOffset = 15;
plot.Camera.Elevation = 45;
```

<a id="3d-lighting-fixed-in-scene"></a>

## Light fixed in the scene

Lighting.SetFixed(azimuth, elevation): the light does not follow the camera, so shading changes as you rotate (here the light comes from +x).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-lighting-fixed-in-scene.png" alt="Light fixed in the scene">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-lighting-fixed-in-scene.png) · source: [`Lighting.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Lighting.cs) → `LightingRecipes.FixedInScene`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var sphere = plot.Add.Sphere(new Coordinates3D(-1.3, 0, 0), 1, 48, 32);
sphere.SolidColor = new Color(214, 39, 40);
sphere.ShowEdges = false;
sphere.Ambient = 0.15f;
var torus = plot.Add.ParametricSurface((u, v) => new Coordinates3D(
    1.4 + (0.8 + 0.3 * Math.Cos(v)) * Math.Cos(u), (0.8 + 0.3 * Math.Cos(v)) * Math.Sin(u), 0.3 * Math.Sin(v)),
    0, 2 * Math.PI, 0, 2 * Math.PI, 64, 24);
torus.SolidColor = new Color(44, 160, 44);
torus.ShowEdges = false;
torus.Ambient = 0.15f;
plot.Lighting.SetFixed(0, 20);
plot.Axes.Frameless();
plot.Axes.EqualScale = true;
plot.Axes.FillMode = AxesFillMode.Cube;
```

<a id="3d-lighting-ambient"></a>

## Ambient light

Per-surface Ambient: 0.1 (strong shadows, left) and 0.8 (almost no shading, right).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-lighting-ambient.png" alt="Ambient light">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-lighting-ambient.png) · source: [`Lighting.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Lighting.cs) → `LightingRecipes.Ambient`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var dark = plot.Add.Function((x, y) => SampleData.Peaks(x + 3.5, y), -6.5, -0.5, -3, 3, 50, 50);
dark.SolidColor = new Color(255, 127, 14);
dark.Ambient = 0.1f;
dark.LegendText = "Ambient = 0.1";
var soft = plot.Add.Function((x, y) => SampleData.Peaks(x - 3.5, y), 0.5, 6.5, -3, 3, 50, 50);
soft.SolidColor = new Color(255, 127, 14);
soft.Ambient = 0.8f;
soft.LegendText = "Ambient = 0.8";
plot.Legend.IsVisible = true;
```

<a id="3d-lighting-colormap-lit-vs-unlit"></a>

## Colormap with and without light

Lighting darkens tilted faces and changes how colors read; lit on the left, unlit on the right. With IsLit = false every point matches the colorbar exactly.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-lighting-colormap-lit-vs-unlit.png" alt="Colormap with and without light">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-lighting-colormap-lit-vs-unlit.png) · source: [`Lighting.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Lighting.cs) → `LightingRecipes.ColormapLitVsUnlit`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var lit = plot.Add.Function((x, y) => SampleData.Peaks(x + 3.5, y), -6.5, -0.5, -3, 3, 50, 50);
lit.Colormap = new Viridis();
lit.LegendText = "IsLit = true";
var unlit = plot.Add.Function((x, y) => SampleData.Peaks(x - 3.5, y), 0.5, 6.5, -3, 3, 50, 50);
unlit.Colormap = new Viridis();
unlit.IsLit = false;
unlit.LegendText = "IsLit = false";
plot.Legend.IsVisible = true;
```

---

← [3D: Axes, ticks and grids](3d-axes.md) · [Cookbook index](README.md) · [3D: Text, legend and colorbar](3d-text.md) →
