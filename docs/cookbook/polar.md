[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Polar axes

Data given as radius and angle: AddPolar adds an axes with circles and spokes and equal scales, so circles stay round.

Recipes on this page:

- [A polar curve](#polar-rose)
- [Polar and Cartesian side by side](#polar-side-by-side)
- [A polar axes in a view](#polar-in-view)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="polar-rose"></a>

## A polar curve

ToCoordinates turns radii and angles in degrees into points for any ScottPlot plottable. Here a rose, r = cos(3θ).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/polar-rose.png" alt="A polar curve">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/polar-rose.png) · [SVG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/polar-rose.svg) · source: [`Polar.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Polar.cs) → `Polar.Rose`</sub>

```cs
double[] degrees = SampleData.Linspace(0, 180, 361);
double[] radii = new double[degrees.Length];
for (int i = 0; i < degrees.Length; i++)
    radii[i] = Math.Cos(3 * degrees[i] * Math.PI / 180);

AxesPolar axes = figure.AddAxesPolar();
axes.Plot.Add.ScatterLine(axes.ToCoordinates(radii, degrees));
```

<a id="polar-side-by-side"></a>

## Polar and Cartesian side by side

Axes of any coordinate system share a figure: the same signal as a function of angle, in a Cartesian and in a polar axes.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/polar-side-by-side.png" alt="Polar and Cartesian side by side">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/polar-side-by-side.png) · source: [`Polar.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Polar.cs) → `Polar.SideBySide`</sub>

```cs
double[] degrees = SampleData.Linspace(0, 360, 361);
double[] radii = new double[degrees.Length];
for (int i = 0; i < degrees.Length; i++)
    radii[i] = 2 + Math.Sin(5 * degrees[i] * Math.PI / 180);

GridSpec grid = figure.Grid(1, 2);
Axes2D cartesian = figure.AddAxes2D(grid[0, 0]);
cartesian.Plot.Add.Scatter(degrees, radii).MarkerSize = 0;
cartesian.Plot.XLabel("angle (degrees)");
cartesian.Plot.YLabel("radius");

AxesPolar polar = figure.AddAxesPolar(grid[0, 1]);
polar.SetRadius(3, circles: 3);
polar.Plot.Add.ScatterLine(polar.ToCoordinates(radii, degrees));
```

<a id="polar-in-view"></a>

## A polar axes in a view

AxesPolar is an element like a button: here in a panel of a view, beside the controls that drive it, as the designer writes it when one is dropped from the Plots group of its toolbox (its title and legend are tasks there). The slider sets the petals of the rose.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/polar-in-view.png" alt="A polar axes in a view">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/polar-in-view.png) · source: [`Polar.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Polar.cs) → `Polar.InView`</sub>

```cs
var polar = new AxesPolar();
polar.SetRadius(1, circles: 4);
polar.Plot.Title("Rose");
polar.Plot.ShowLegend();
ScottPlot.Plottables.Scatter line = null;
Action<int> draw = petals =>
{
    double[] degrees = SampleData.Linspace(0, 360, 721);
    double[] radii = new double[degrees.Length];
    for (int i = 0; i < degrees.Length; i++) radii[i] = Math.Abs(Math.Cos(petals / 2.0 * degrees[i] * Math.PI / 180));
    if (line != null) polar.Plot.Remove(line);
    line = polar.Plot.Add.ScatterLine(polar.ToCoordinates(radii, degrees));
    line.LegendText = petals + " petals";
};
draw(6);

var petalsSlider = new Slider("Petals", 2, 12, 6) { IsSnapToTickEnabled = true, TickFrequency = 1 };
petalsSlider.ValueChanged += (s, e) => draw((int)petalsSlider.Value);
var side = new StackPanel { Width = 180, Margin = new Thickness(12) };
side.Children.Add(petalsSlider);
var root = new DockPanel();
root.Children.Add(side);
root.Children.Add(polar);
figure.Content = root;
```

---

← [2D axes](2d-axes.md) · [Cookbook index](README.md) · [3D: Surfaces z = f(x, y)](3d-surfaces.md) →
