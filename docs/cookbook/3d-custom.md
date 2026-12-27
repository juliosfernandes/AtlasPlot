[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: Custom plottables

How to create a new plottable by deriving from Plottable3DBase. The full Quiver3D source is in src/tests/AtlasPlot.Cookbook/Examples3D/Quiver3D.cs.

Recipes on this page:

- [Quiver3D: magnetic field of a wire](#3d-custom-wire-field)
- [Field of a wire: arrows in pixels](#3d-custom-field-pixels)
- [Field of a wire: arrows in model units](#3d-custom-field-data)
- [5D bubbles: x, y, z, color and size](#3d-custom-bubbles)
- [Field of a wire: pixels proportional to |B|](#3d-custom-field-pixels-by-magnitude)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="3d-custom-wire-field"></a>

## Quiver3D: magnetic field of a wire

A user plottable (arrows colored by |B|) with hit testing, hover and a colorbar, added with plot.Add.Plottable.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-custom-wire-field.png" alt="Quiver3D: magnetic field of a wire">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-custom-wire-field.png) · source: [`TextLegendCustomGeometry.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TextLegendCustomGeometry.cs) → `CustomPlottables.WireField`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
// straight wire along z carrying a current (smoothed inside its radius) in a uniform field along x
const double current = 2 * Math.PI, uniform = 0.25, radius = 0.3;
var origins = new List<Coordinates3D>();
var vectors = new List<Coordinates3D>();
for (double x = -2; x <= 2.001; x += 0.5)
    for (double y = -2; y <= 2.001; y += 0.5)
        for (double z = 0; z <= 2.001; z += 1)
        {
            double k = current / (2 * Math.PI * (x * x + y * y + radius * radius));
            origins.Add(new Coordinates3D(x, y, z));
            vectors.Add(new Coordinates3D(-k * y + uniform, k * x, 0));
        }

var quiver = plot.Add.Plottable(new Quiver3D(origins.ToArray(), vectors.ToArray()) { Scale = 0.35 });
quiver.LegendText = "Magnetic field";
quiver.IsHighlightEnabled = true;

var wire = plot.Add.ScatterLine(new[] { 0.0, 0.0 }, new[] { 0.0, 0.0 }, new[] { -0.2, 2.2 }, Colors.Red);
wire.LineWidth = 4;
wire.LegendText = "Wire";

plot.Add.Colorbar(quiver, "|B|");
plot.Axes.ApplyStyle(AxesStyle.Matlab);
plot.Axes.EqualScale = true;
plot.Legend.IsVisible = true;
plot.Legend.Alignment = Alignment.UpperLeft;
plot.Camera.Azimuth = -35;
plot.Camera.Elevation = 40;
```

<a id="3d-custom-field-pixels"></a>

## Field of a wire: arrows in pixels

Quiver3D with SizeMode = Pixels: every arrow is 18 px on screen at any zoom; color shows |B| = I/(2πr). No arrows inside the minimum radius.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-custom-field-pixels.png" alt="Field of a wire: arrows in pixels">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-custom-field-pixels.png) · source: [`TextLegendCustomGeometry.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TextLegendCustomGeometry.cs) → `CustomPlottables.FieldPixels`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
Quiver3D quiver = WireField(plot, current: 1.0, minRadius: 0.3);
quiver.SizeMode = ArrowSizeMode.Pixels;
quiver.ArrowLengthPx = 18;
```

<a id="3d-custom-field-data"></a>

## Field of a wire: arrows in model units

Quiver3D with SizeMode = Data: length = |B| × Scale in plot units (grows with zoom, falls off as 1/r); the minimum radius caps the longest arrow.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-custom-field-data.png" alt="Field of a wire: arrows in model units">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-custom-field-data.png) · source: [`TextLegendCustomGeometry.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TextLegendCustomGeometry.cs) → `CustomPlottables.FieldData`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
Quiver3D quiver = WireField(plot, current: 1.0, minRadius: 0.3);
quiver.SizeMode = ArrowSizeMode.Data;
quiver.Scale = 0.6;   // the longest arrow (at the minimum radius) is |B|max × 0.6 ≈ 0.32 units
```

<a id="3d-custom-bubbles"></a>

## 5D bubbles: x, y, z, color and size

Bubble3D (a user plottable): one lit sphere per sample; color shows one value and volume another. Radii are a fraction of the box, so spheres stay round on axes with different units.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-custom-bubbles.png" alt="5D bubbles: x, y, z, color and size">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-custom-bubbles.png) · source: [`TextLegendCustomGeometry.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TextLegendCustomGeometry.cs) → `CustomPlottables.Bubbles`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
// synthetic "cities": position (km, km, altitude m), temperature (color) and population (size)
var random = new Random(7);
int n = 70;
var centers = new Coordinates3D[n];
var temperature = new double[n];
var population = new double[n];
for (int i = 0; i < n; i++)
{
    double x = random.NextDouble() * 400, y = random.NextDouble() * 300;
    double altitude = 200 + 1400 * Math.Exp(-((x - 260) * (x - 260) + (y - 120) * (y - 120)) / 9000.0) + 120 * random.NextDouble();
    centers[i] = new Coordinates3D(x, y, altitude);
    temperature[i] = 30 - altitude / 160 + 2 * random.NextDouble();       // colder up the mountain
    population[i] = Math.Pow(10, 3 + 3 * random.NextDouble());            // 1 thousand to 1 million
}

var bubbles = plot.Add.Plottable(new Bubble3D(centers, temperature, population) { Colormap = new Jet() });
bubbles.LegendText = "Cities (volume proportional to population)";
bubbles.IsHighlightEnabled = true;
plot.Add.Colorbar(bubbles, "Temperature [°C]");
plot.Axes.ApplyStyle(AxesStyle.Matlab);
plot.Axes.SetLabels("x [km]", "y [km]", "altitude [m]");
plot.Legend.IsVisible = true;
plot.Legend.Alignment = Alignment.UpperLeft;
plot.Camera.Azimuth = -40;
plot.Camera.Elevation = 25;
```

<a id="3d-custom-field-pixels-by-magnitude"></a>

## Field of a wire: pixels proportional to |B|

Quiver3D with SizeMode = Pixels and PixelLengthByMagnitude: the strongest arrow is 28 px and the others |B|/|B|max of that, at any zoom.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-custom-field-pixels-by-magnitude.png" alt="Field of a wire: pixels proportional to |B|">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-custom-field-pixels-by-magnitude.png) · source: [`TextLegendCustomGeometry.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/TextLegendCustomGeometry.cs) → `CustomPlottables.FieldPixelsByMagnitude`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
Quiver3D quiver = WireField(plot, current: 1.0, minRadius: 0.3);
quiver.SizeMode = ArrowSizeMode.Pixels;
quiver.ArrowLengthPx = 28;
quiver.PixelLengthByMagnitude = true;
```

---

← [3D: Colormaps and palettes](3d-colors.md) · [Cookbook index](README.md) · [3D: Mouse and keyboard](3d-interaction.md) →
