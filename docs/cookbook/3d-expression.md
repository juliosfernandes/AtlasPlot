[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: Typed functions

ExpressionSurface3D: z = f(x, y) written as text ('sinc(sqrt(x^2 + y^2))') and compiled by AlgebraicParser; the expression, domain and resolution stay editable.

Recipes on this page:

- [Sombrero](#3d-expression-sombrero)
- [Two-source interference](#3d-expression-interference)
- [Three-armed spiral](#3d-expression-spiral)
- [Ackley function](#3d-expression-ackley)
- [Rastrigin function](#3d-expression-rastrigin)
- [Himmelblau function](#3d-expression-himmelblau)
- [Monkey saddle](#3d-expression-monkey-saddle)
- [Polar rose](#3d-expression-rose)
- [Dunes (creases with abs)](#3d-expression-dunes)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="3d-expression-sombrero"></a>

## Sombrero

plot.Add.Expression('sinc(sqrt(x^2 + y^2))', -15, 15, -15, 15, 120): a central peak with decaying rings.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-expression-sombrero.png" alt="Sombrero">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-expression-sombrero.png) · source: [`Expressions.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Expressions.cs) → `Expressions.Sombrero`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
Show(plot, "Sombrero (water drop)", new Viridis());
```

<a id="3d-expression-interference"></a>

## Two-source interference

The sum of two radial sincs: constructive ridges and destructive valleys between the sources.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-expression-interference.png" alt="Two-source interference">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-expression-interference.png) · source: [`Expressions.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Expressions.cs) → `Expressions.Interference`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
Show(plot, "Two-source interference", new Jet(), 40);
```

<a id="3d-expression-spiral"></a>

## Three-armed spiral

atan2(y, x) gives the angle around the origin; the exponential fades the arms out toward the edges.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-expression-spiral.png" alt="Three-armed spiral">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-expression-spiral.png) · source: [`Expressions.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Expressions.cs) → `Expressions.Spiral`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
Show(plot, "Three-armed spiral", new Viridis(), 50);
```

<a id="3d-expression-ackley"></a>

## Ackley function

An optimization benchmark: a rippled plane with a deep funnel at the global minimum (0, 0).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-expression-ackley.png" alt="Ackley function">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-expression-ackley.png) · source: [`Expressions.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Expressions.cs) → `Expressions.Ackley`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
Show(plot, "Ackley", new Jet());
```

<a id="3d-expression-rastrigin"></a>

## Rastrigin function

A parabolic bowl covered with a regular grid of local minima (an 'egg crate').

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-expression-rastrigin.png" alt="Rastrigin function">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-expression-rastrigin.png) · source: [`Expressions.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Expressions.cs) → `Expressions.Rastrigin`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
Show(plot, "Rastrigin", new Viridis(), 45);
```

<a id="3d-expression-himmelblau"></a>

## Himmelblau function

Four identical local minima; a clamped colormap range highlights the valleys.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-expression-himmelblau.png" alt="Himmelblau function">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-expression-himmelblau.png) · source: [`Expressions.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Expressions.cs) → `Expressions.Himmelblau`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
ExpressionSurface3D surface = Show(plot, "Himmelblau", new Viridis(), 35);
surface.ColormapRange = new CoordinateRange(0, 200);
```

<a id="3d-expression-monkey-saddle"></a>

## Monkey saddle

x^3 - 3xy^2: three alternating rises and dips.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-expression-monkey-saddle.png" alt="Monkey saddle">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-expression-monkey-saddle.png) · source: [`Expressions.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Expressions.cs) → `Expressions.MonkeySaddle`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
ExpressionSurface3D surface = Show(plot, "Monkey saddle", new Grayscale());
surface.ShowEdges = true;
surface.EdgeLineStyle.Color = new Color(0, 0, 0, 60);
```

<a id="3d-expression-rose"></a>

## Polar rose

cos(5θ)·sin(r)·e^(-0.1r²): five petals growing from the center.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-expression-rose.png" alt="Polar rose">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-expression-rose.png) · source: [`Expressions.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Expressions.cs) → `Expressions.Rose`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
Show(plot, "Polar rose", new Jet(), 45);
```

<a id="3d-expression-dunes"></a>

## Dunes (creases with abs)

abs creates creases along x = 0 and y = 0; diamond-shaped waves.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-expression-dunes.png" alt="Dunes (creases with abs)">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-expression-dunes.png) · source: [`Expressions.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Expressions.cs) → `Expressions.Dunes`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
Show(plot, "Dunes (ridges with abs)", new Viridis(), 40);
```

---

← [3D: Moving and rotating](3d-transform.md) · [Cookbook index](README.md) · [3D: Games](3d-games.md) →
