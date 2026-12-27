[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: Camera and views

Preset views, octants, orthographic (default) or perspective projection, fill the window or a cubic box.

Recipes on this page:

- [Top view (XY)](#3d-camera-top-view)
- [Side view (XZ)](#3d-camera-side-view)
- [Octant (azimuth and elevation)](#3d-camera-from-below)
- [Perspective](#3d-camera-perspective)
- [Snap the rotation to 15° steps](#3d-camera-snap-rotation)
- [Cubic box](#3d-camera-cube-box)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="3d-camera-top-view"></a>

## Top view (XY)

SetView(ViewPreset.XY): looking along -Z.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-camera-top-view.png" alt="Top view (XY)">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-camera-top-view.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `CameraRecipes.TopView`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 50, 50);
plot.Add.Colorbar(surface);
plot.SetView(ViewPreset.XY);
```

<a id="3d-camera-side-view"></a>

## Side view (XZ)

SetView(ViewPreset.XZ): the surface profile.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-camera-side-view.png" alt="Side view (XZ)">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-camera-side-view.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `CameraRecipes.SideView`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 50, 50);
plot.SetView(ViewPreset.XZ);
```

<a id="3d-camera-from-below"></a>

## Octant (azimuth and elevation)

Camera.Azimuth/Elevation in degrees; a negative elevation looks from below.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-camera-from-below.png" alt="Octant (azimuth and elevation)">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-camera-from-below.png) · source: [`AxesAndCamera.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/AxesAndCamera.cs) → `CameraRecipes.FromBelow`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 50, 50);
plot.Camera.Azimuth = 135;
plot.Camera.Elevation = -25;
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

---

← [3D: Axes, ticks and grids](3d-axes.md) · [Cookbook index](README.md) · [3D: Lighting](3d-lighting.md) →
