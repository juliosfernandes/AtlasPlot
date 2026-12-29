[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: Custom plottables and games

How to create a new plottable by deriving from Plottable3DBase (the full Quiver3D source is in src/tests/AtlasPlot.Cookbook/Examples3D/Quiver3D.cs), and a small game made of plottables: a response for the mouse and touch, and a frame update for what moves between frames.

Recipes on this page:

- [Quiver3D: magnetic field of a wire](#3d-custom-wire-field)
- [5D bubbles: x, y, z, color and size](#3d-custom-bubbles)
- [Golf on a surface](#3d-games-golf)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="3d-custom-wire-field"></a>

## Quiver3D: magnetic field of a wire

A user plottable (arrows colored by |B|) with hit testing, hover and a colorbar, added with plot.Add.Plottable. Its arrows are as long as the vectors, in data units; SizeMode = ArrowSizeMode.Pixels gives them a length on screen instead, the same at any zoom.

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

<a id="3d-games-golf"></a>

## Golf on a surface

Press on the ball, pull back and let go: the ball rolls on the peaks surface, pulled by its slopes and slowed by friction, until it drops in the hole. Three holes. SurfaceGolf (in the cookbook's examples) is both the response that aims and the frame update that moves the ball. Left or one-finger drags elsewhere turn the view.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-games-golf.png" alt="Golf on a surface">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-games-golf.png) · source: [`Games.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Games.cs) → `Games.Golf`</sub>

```cs
Axes3D axes = figure.AddAxes3D();
var golf = new SurfaceGolf(axes, SampleData.Peaks);   // the course, the ball, the hole and the rules

var input = figure.Input;
input.Bindings.Unbind(Gesture.Drag(MouseButton.Left));                  // the left button aims at the ball...
input.Bindings.BindFirst(Gesture.Drag(MouseButton.Left), FigureIntent.Rotate);   // ...and turns the view elsewhere
input.Responses.Insert(0, golf);
figure.FrameUpdates.Add(golf);                         // the ball rolls between frames
```

---

← [3D: Moving and rotating](3d-transform.md) · [Cookbook index](README.md) · [Layout](layout.md) →
