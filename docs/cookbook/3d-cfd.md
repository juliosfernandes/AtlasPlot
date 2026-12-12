[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: CFD and geometry

Geometry with preserved scale (EqualScale + Cube), without axes, colored by a scalar field.

Recipes on this page:

- [NACA 0012 wing with Cp](#3d-cfd-wing-pressure)
- [Body with a panel mesh](#3d-cfd-panel-body)
- [Transparent layers](#3d-cfd-transparent-layers)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="3d-cfd-wing-pressure"></a>

## NACA 0012 wing with Cp

A chord × span grid (both half-wings) with ColorValues = Cp; the Cp is illustrative (thin airfoil × elliptic loading).

<img src="../images/cookbook/3d-cfd-wing-pressure.png" alt="NACA 0012 wing with Cp">

<sub>[PNG](../images/cookbook/3d-cfd-wing-pressure.png) · source: [`TextLegendCustomCfd.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TextLegendCustomCfd.cs) → `Cfd.WingPressure`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
const double span = 3, alpha = 6 * Math.PI / 180;
const int nu = 81, nv = 81;
var xs = new double[nu, nv];
var ys = new double[nu, nv];
var zs = new double[nu, nv];
var cp = new double[nu, nv];
for (int i = 0; i < nu; i++)
{
    double u = 2 * Math.PI * i / (nu - 1);          // cosine spacing: upper TE → LE → lower TE
    double x = 0.5 * (1 + Math.Cos(u));
    bool upper = u <= Math.PI;
    double yt = 0.6 * (0.2969 * Math.Sqrt(x) - 0.1260 * x - 0.3516 * x * x + 0.2843 * x * x * x - 0.1036 * x * x * x * x);
    for (int j = 0; j < nv; j++)
    {
        double s = 2.0 * j / (nv - 1) - 1, eta = Math.Abs(s);   // -1 (left tip) .. 1 (right tip)
        double chord = 1 - 0.45 * eta, sweep = 0.35 * eta;
        double tip = Math.Sqrt(Math.Max(0, 1 - Math.Pow(eta, 8)));   // closes the tip
        xs[i, j] = sweep + chord * x;
        ys[i, j] = span * s;
        zs[i, j] = (upper ? 1 : -1) * yt * chord * tip;

        double xc = Math.Max(x, 2e-3);
        double loading = 4 * alpha * Math.Sqrt((1 - xc) / xc) * Math.Sqrt(Math.Max(0, 1 - eta * eta));
        double value = -0.5 * yt / 0.06 + (upper ? -0.5 : 0.5) * loading;
        cp[i, j] = Math.Max(-3, Math.Min(1, value));
    }
}

var wing = plot.Add.ParametricSurface(xs, ys, zs);
wing.ColorValues = cp;
wing.Colormap = new Jet();
wing.ShowEdges = false;
wing.IsHighlightEnabled = true;
plot.Add.Colorbar(wing, "Cp");
plot.Title("NACA 0012, α = 6° (illustrative Cp)");
plot.Axes.Frameless();
plot.Axes.EqualScale = true;
plot.Axes.FillMode = AxesFillMode.Cube;
plot.Camera.Azimuth = -140;
plot.Camera.Elevation = 28;
```

<a id="3d-cfd-panel-body"></a>

## Body with a panel mesh

A 4 × 1 × 0.5 ellipsoid with its panel edges and a reference sphere: scale is preserved.

<img src="../images/cookbook/3d-cfd-panel-body.png" alt="Body with a panel mesh">

<sub>[PNG](../images/cookbook/3d-cfd-panel-body.png) · source: [`TextLegendCustomCfd.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TextLegendCustomCfd.cs) → `Cfd.PanelBody`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var body = plot.Add.ParametricSurface((u, v) => new Coordinates3D(
    4 * Math.Cos(u) * Math.Sin(v), Math.Sin(u) * Math.Sin(v), 0.5 * Math.Cos(v)),
    0, 2 * Math.PI, 0, Math.PI, 48, 24);
body.SolidColor = new Color(200, 205, 215);
body.EdgeLineStyle.Color = new Color(0, 0, 0, 140);

var sphere = plot.Add.Sphere(new Coordinates3D(0, 2.5, 0), 0.5, 32, 16);
sphere.SolidColor = new Color(214, 39, 40);
sphere.ShowEdges = false;

plot.Axes.Frameless();
plot.Axes.EqualScale = true;
plot.Axes.FillMode = AxesFillMode.Cube;
plot.Camera.Azimuth = -50;
plot.Camera.Elevation = 25;
```

<a id="3d-cfd-transparent-layers"></a>

## Transparent layers

An opaque surface plus two translucent ones with edges, depth-sorted every frame.

<img src="../images/cookbook/3d-cfd-transparent-layers.png" alt="Transparent layers">

<sub>[PNG](../images/cookbook/3d-cfd-transparent-layers.png) · source: [`TextLegendCustomCfd.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TextLegendCustomCfd.cs) → `Cfd.TransparentLayers`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var bottom = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
bottom.ShowEdges = false;

var plane = plot.Add.Function((x, y) => 2 + 0.25 * x, -3, 3, -3, 3, 16, 16);
plane.SolidColor = new Color(214, 39, 40);
plane.Opacity = 0.35f;
plane.ShowEdges = true;
plane.EdgeLineStyle.Color = new Color(120, 0, 0, 120);
plane.LegendText = "Plane (35%)";

var cap = plot.Add.Function((x, y) => 6 - 0.15 * (x * x + y * y), -3, 3, -3, 3, 24, 24);
cap.SolidColor = new Color(31, 119, 180);
cap.Opacity = 0.3f;
cap.ShowEdges = true;
cap.EdgeLineStyle.Color = new Color(0, 40, 90, 110);
cap.LegendText = "Paraboloid (30%)";

plot.Axes.ApplyStyle(AxesStyle.Matlab);
plot.Legend.IsVisible = true;
plot.Camera.Elevation = 25;
```

---

← [3D: Mouse and keyboard](3d-interaction.md) · [Cookbook index](README.md) · [3D: Moving and rotating](3d-transform.md) →
