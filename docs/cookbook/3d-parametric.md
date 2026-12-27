[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: Parametric surfaces

ParametricSurface3D: a (u, v) grid mapped to (x, y, z) that can fold and close. Spheres, tori, surfaces of revolution, and real-world objects.

Recipes on this page:

- [Sphere](#3d-parametric-sphere)
- [Torus](#3d-parametric-torus)
- [Möbius strip](#3d-parametric-mobius)
- [Color by a scalar](#3d-parametric-color-values)
- [Utah teapot](#3d-parametric-teapot)
- [Vase (surface of revolution with Shapes.Revolve)](#3d-parametric-vase)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="3d-parametric-sphere"></a>

## Sphere

plot.Add.Sphere builds a sphere of longitudes × latitudes quads.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-sphere.png" alt="Sphere">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-sphere.png) · source: [`Parametric.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Parametric.cs) → `Parametric.Sphere`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var sphere = plot.Add.Sphere(new Coordinates3D(0, 0, 0), 1, 36, 24);
sphere.ShowEdges = true;
plot.Axes.EqualScale = true;
```

<a id="3d-parametric-torus"></a>

## Torus

Any function (u, v) → Coordinates3D.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-torus.png" alt="Torus">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-torus.png) · source: [`Parametric.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Parametric.cs) → `Parametric.Torus`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var torus = plot.Add.ParametricSurface((u, v) => new Coordinates3D(
    (2 + 0.7 * Math.Cos(v)) * Math.Cos(u),
    (2 + 0.7 * Math.Cos(v)) * Math.Sin(u),
    0.7 * Math.Sin(v)),
    0, 2 * Math.PI, 0, 2 * Math.PI, 60, 30);
torus.EdgeLineStyle.Color = new Color(0, 0, 0, 50);
plot.Axes.EqualScale = true;
```

<a id="3d-parametric-mobius"></a>

## Möbius strip

A non-orientable surface: lighting uses both sides.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-mobius.png" alt="Möbius strip">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-mobius.png) · source: [`Parametric.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Parametric.cs) → `Parametric.Mobius`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var strip = plot.Add.ParametricSurface((u, v) => new Coordinates3D(
    (1 + v / 2 * Math.Cos(u / 2)) * Math.Cos(u),
    (1 + v / 2 * Math.Cos(u / 2)) * Math.Sin(u),
    v / 2 * Math.Sin(u / 2)),
    0, 2 * Math.PI, -0.6, 0.6, 80, 10);
strip.SolidColor = new Color(255, 127, 14);
strip.EdgeLineStyle.Color = new Color(90, 40, 0, 120);
plot.Axes.EqualScale = true;
```

<a id="3d-parametric-color-values"></a>

## Color by a scalar

ColorValues colors by any per-node value (here a spherical harmonic) instead of Z.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-color-values.png" alt="Color by a scalar">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-color-values.png) · source: [`Parametric.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Parametric.cs) → `Parametric.ColorValues`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
const int nu = 73, nv = 37;
var xs = new double[nu, nv];
var ys = new double[nu, nv];
var zs = new double[nu, nv];
var values = new double[nu, nv];
for (int i = 0; i < nu; i++)
    for (int j = 0; j < nv; j++)
    {
        double phi = 2 * Math.PI * i / (nu - 1), theta = Math.PI * j / (nv - 1);
        xs[i, j] = Math.Sin(theta) * Math.Cos(phi);
        ys[i, j] = Math.Sin(theta) * Math.Sin(phi);
        zs[i, j] = Math.Cos(theta);
        values[i, j] = Math.Pow(Math.Sin(theta), 3) * Math.Cos(3 * phi);   // Y(3,3)
    }

var sphere = plot.Add.ParametricSurface(xs, ys, zs);
sphere.ColorValues = values;
sphere.Colormap = new Jet();
sphere.ShowEdges = false;
plot.Add.Colorbar(sphere, "Re Y₃³");
plot.Axes.EqualScale = true;
```

<a id="3d-parametric-teapot"></a>

## Utah teapot

The computer-graphics classic (Martin Newell, 1975): 32 bicubic Bézier patches in one mesh, with exact normals.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-teapot.png" alt="Utah teapot">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-teapot.png) · source: [`Parametric.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Parametric.cs) → `Parametric.Teapot`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
TriSurface3D teapot = UtahTeapot.Add(plot, segments: 12);
teapot.SolidColor = new Color(84, 132, 186);
teapot.ShowEdges = false;

plot.Axes.Frameless();
plot.Axes.EqualScale = true;
plot.Axes.FillMode = AxesFillMode.Cube;
plot.Camera.Azimuth = -60;
plot.Camera.Elevation = 25;
```

<a id="3d-parametric-vase"></a>

## Vase (surface of revolution with Shapes.Revolve)

A (radius, height) profile revolved around Z; the helper lives in Shapes.cs.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-vase.png" alt="Vase (surface of revolution with Shapes.Revolve)">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-parametric-vase.png) · source: [`Parametric.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Parametric.cs) → `Parametric.Vase`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var profile = new List<double[]>();
for (int k = 0; k <= 60; k++)
{
    double z = 2.0 * k / 60;
    profile.Add(new[] { 0.45 + 0.25 * Math.Sin(2.4 * z + 0.6) + 0.1 * z, z });
}
ParametricSurface3D vase = Shapes.Revolve(plot, profile, 64);
vase.Colormap = new Viridis();
vase.ShowEdges = true;
vase.EdgeLineStyle.Color = new Color(0, 0, 0, 40);
plot.Axes.EqualScale = true;
plot.Axes.Frameless();
```

---

← [3D: Surfaces z = f(x, y)](3d-surfaces.md) · [Cookbook index](README.md) · [3D: Triangle meshes](3d-trisurface.md) →
