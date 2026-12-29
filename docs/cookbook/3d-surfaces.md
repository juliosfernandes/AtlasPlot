[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: Surfaces z = f(x, y)

Surface3D: a regular grid in X and Y, with a colormap or a solid color, edges, markers and holes. ExpressionSurface3D: z = f(x, y) written as text and compiled; the expression, domain and resolution stay editable.

Recipes on this page:

- [Jet with edges](#3d-surfaces-jet-with-edges)
- [Solid color](#3d-surfaces-solid-color)
- [Explicit grid](#3d-surfaces-explicit-grid)
- [Markers on the nodes](#3d-surfaces-markers)
- [Holes with NaN](#3d-surfaces-holes)
- [A function typed as text](#3d-expression-sombrero)
- [The valleys of a typed function](#3d-expression-himmelblau)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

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

<a id="3d-expression-sombrero"></a>

## A function typed as text

plot.Add.Expression compiles z = f(x, y) from text (+ - * / ^, sin, exp, abs, sqrt, atan2, sinc, pi...) and samples it over a domain. Expression, the domain and the resolution can be changed later, as from a text box. Here the sombrero, a central peak with decaying rings.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-expression-sombrero.png" alt="A function typed as text">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-expression-sombrero.png) · source: [`Expressions.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Expressions.cs) → `Expressions.Sombrero`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
ExpressionSurface3D surface = plot.Add.Expression("sinc(sqrt(x^2 + y^2))", -15, 15, -15, 15, 120);
surface.ShowEdges = false;
plot.Title(surface.Expression);
```

<a id="3d-expression-himmelblau"></a>

## The valleys of a typed function

Himmelblau's function, a test of optimizers, has four equal minima. ColormapRange clamps the colors to the low values, where they are.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-expression-himmelblau.png" alt="The valleys of a typed function">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-expression-himmelblau.png) · source: [`Expressions.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Expressions.cs) → `Expressions.Himmelblau`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
ExpressionSurface3D surface = plot.Add.Expression("(x^2 + y - 11)^2 + (x + y^2 - 7)^2", -5, 5, -5, 5, 80);
surface.Colormap = new Viridis();
surface.ColormapRange = new CoordinateRange(0, 200);
surface.ShowEdges = false;
plot.Title(surface.Expression);
plot.Camera.Elevation = 35;
```

---

← [Polar axes](polar.md) · [Cookbook index](README.md) · [3D: Parametric surfaces and models](3d-parametric.md) →
