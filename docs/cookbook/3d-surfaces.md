[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: Surfaces z = f(x, y)

Surface3D: a regular grid in X and Y, with a colormap or a solid color, edges, markers, transparency and holes.

Recipes on this page:

- [Colormap](#3d-surfaces-colormap)
- [Jet with edges](#3d-surfaces-jet-with-edges)
- [Solid color](#3d-surfaces-solid-color)
- [Explicit grid](#3d-surfaces-explicit-grid)
- [Markers on the nodes](#3d-surfaces-markers)
- [Transparency](#3d-surfaces-transparency)
- [Fixed colormap range](#3d-surfaces-colormap-range)
- [Holes with NaN](#3d-surfaces-holes)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="3d-surfaces-colormap"></a>

## Colormap

Each node is colored by its height through the colormap (Viridis by default).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-surfaces-colormap.png" alt="Colormap">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-surfaces-colormap.png) · source: [`Surfaces.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Surfaces.cs) → `Surfaces.Colormap`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 50, 50);
surface.Colormap = new Viridis();
plot.Add.Colorbar(surface);
```

<a id="3d-surfaces-jet-with-edges"></a>

## Jet with edges

ShowEdges draws the quad edges; the width is in pixels.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-surfaces-jet-with-edges.png" alt="Jet with edges">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-surfaces-jet-with-edges.png) · source: [`Surfaces.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Surfaces.cs) → `Surfaces.JetWithEdges`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 30, 30);
surface.Colormap = new Jet();
surface.ShowEdges = true;
surface.EdgeLineStyle.Color = new Color(0, 0, 0, 120);
```

<a id="3d-surfaces-solid-color"></a>

## Solid color

SolidColor ignores the colormap; lighting reveals the shape.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-surfaces-solid-color.png" alt="Solid color">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-surfaces-solid-color.png) · source: [`Surfaces.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Surfaces.cs) → `Surfaces.SolidColor`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
surface.SolidColor = new Color(0, 114, 189);
surface.ShowEdges = true;
surface.EdgeLineStyle.Color = new Color(0, 30, 70, 110);
```

<a id="3d-surfaces-explicit-grid"></a>

## Explicit grid

plot.Add.Surface takes the X and Y vectors and the Z[i, j] matrix (non-uniform spacing is allowed).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-surfaces-explicit-grid.png" alt="Explicit grid">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-surfaces-explicit-grid.png) · source: [`Surfaces.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Surfaces.cs) → `Surfaces.ExplicitGrid`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
double[] xs = { 0, 0.1, 0.3, 0.6, 1.0, 1.5, 2.1, 2.8, 3.6, 4.5 };
double[] ys = { 0, 0.5, 1, 1.5, 2, 2.5, 3 };
var zs = new double[xs.Length, ys.Length];
for (int i = 0; i < xs.Length; i++)
    for (int j = 0; j < ys.Length; j++)
        zs[i, j] = Math.Exp(-xs[i] / 2) * Math.Cos(2 * ys[j]);

var surface = plot.Add.Surface(xs, ys, zs);
surface.ShowEdges = true;
plot.Axes.SetLabels("x (non-uniform)", "y", "z");
```

<a id="3d-surfaces-markers"></a>

## Markers on the nodes

Screen-pixel markers every MarkerEvery nodes, in the colormap color.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-surfaces-markers.png" alt="Markers on the nodes">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-surfaces-markers.png) · source: [`Surfaces.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Surfaces.cs) → `Surfaces.Markers`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var surface = plot.Add.Function(SampleData.Sinc, -8, 8, -8, 8, 41, 41);
surface.ShowEdges = true;
surface.EdgeLineStyle.Color = new Color(0, 0, 0, 60);
surface.ShowMarkers(MarkerShape.FilledCircle, 5);
surface.MarkerEvery = 2;
```

<a id="3d-surfaces-transparency"></a>

## Transparency

Opacity < 1: triangles are sorted back to front every frame.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-surfaces-transparency.png" alt="Transparency">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-surfaces-transparency.png) · source: [`Surfaces.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Surfaces.cs) → `Surfaces.Transparency`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
surface.Opacity = 0.55f;
surface.ShowEdges = true;
surface.EdgeLineStyle.Color = new Color(0, 0, 0, 90);
```

<a id="3d-surfaces-colormap-range"></a>

## Fixed colormap range

ColormapRange pins the values of the end colors (handy for comparing figures).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-surfaces-colormap-range.png" alt="Fixed colormap range">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-surfaces-colormap-range.png) · source: [`Surfaces.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Surfaces.cs) → `Surfaces.ColormapRange`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
surface.Colormap = new Jet();
surface.ColormapRange = new CoordinateRange(-2, 2);
plot.Add.Colorbar(surface, "z (clamped at ±2)");
```

<a id="3d-surfaces-holes"></a>

## Holes with NaN

NaN nodes produce no faces: cut arbitrary holes in the grid.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-surfaces-holes.png" alt="Holes with NaN">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-surfaces-holes.png) · source: [`Surfaces.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Surfaces.cs) → `Surfaces.Holes`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var surface = plot.Add.Function((x, y) =>
{
    double r = Math.Sqrt(x * x + y * y);
    return r < 1 || r > 3 ? double.NaN : Math.Cos(2 * r) / r;
}, -3, 3, -3, 3, 61, 61);
surface.Colormap = new Viridis();
```

---

← [3D: Quickstart](3d-quickstart.md) · [Cookbook index](README.md) · [3D: Parametric surfaces](3d-parametric.md) →
