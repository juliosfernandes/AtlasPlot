[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: Colormaps and palettes

The 32 colormaps and 25 palettes of ScottPlot 5, AtlasPlot's own palette, reversed and custom colormaps, and choosing the colors new plottables get.

Recipes on this page:

- [Sequential colormaps](#3d-colors-sequential)
- [Diverging, cyclic and rainbow colormaps](#3d-colors-diverging-and-others)
- [Diverging colormap with a centered range](#3d-colors-diverging)
- [Reversed colormap](#3d-colors-reversed-colormap)
- [Custom colormap with hard steps](#3d-colors-custom-stepped)
- [Palettes](#3d-colors-all-palettes)
- [Choosing the palette of new plottables](#3d-colors-using-apalette)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="3d-colors-sequential"></a>

## Sequential colormaps

Low to high in one direction: the right choice for most data. Viridis (the default), Plasma, Inferno and Magma are perceptually uniform; the others come from cmocean.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-colors-sequential.png" alt="Sequential colormaps">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-colors-sequential.png) · source: [`ColorsAndPalettes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/ColorsAndPalettes.cs) → `ColorsAndPalettes.Sequential`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
IColormap[] colormaps =
{
    new Viridis(), new Plasma(), new Inferno(), new Magma(), new Grayscale(), new GrayscaleReversed(),
    new Blues(), new Greens(), new Algae(), new Amp(), new Deep(), new Dense(), new Haline(), new Ice(),
    new Matter(), new Rain(), new Solar(), new Speed(), new Tempo(), new Thermal(), new Turbid(),
};
Swatches.Colormaps(plot, colormaps);
```

<a id="3d-colors-diverging-and-others"></a>

## Diverging, cyclic and rainbow colormaps

Diverging maps (Balance, Curl, Delta, Diff, Tarn) for values around a center; Phase for angles; Topo and Oxy for special ranges; Jet, Turbo and Mellow Rainbow when you need many distinct hues.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-colors-diverging-and-others.png" alt="Diverging, cyclic and rainbow colormaps">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-colors-diverging-and-others.png) · source: [`ColorsAndPalettes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/ColorsAndPalettes.cs) → `ColorsAndPalettes.DivergingAndOthers`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
IColormap[] colormaps =
{
    new Balance(), new Curl(), new Delta(), new Diff(), new Tarn(), new Phase(),
    new Topo(), new Oxy(), new Jet(), new Turbo(), new MellowRainbow(),
};
Swatches.Colormaps(plot, colormaps);
```

<a id="3d-colors-diverging"></a>

## Diverging colormap with a centered range

A diverging colormap on a symmetric ColormapRange puts zero at the neutral middle color: positive and negative values read at a glance.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-colors-diverging.png" alt="Diverging colormap with a centered range">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-colors-diverging.png) · source: [`ColorsAndPalettes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/ColorsAndPalettes.cs) → `ColorsAndPalettes.Diverging`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 49, 49);
surface.Colormap = new Balance();
surface.ColormapRange = new CoordinateRange(-8, 8);
surface.IsLit = false;
plot.Add.Colorbar(surface, "z");
plot.SetView(ViewPreset.XY);
```

<a id="3d-colors-reversed-colormap"></a>

## Reversed colormap

new Reversed(colormap) runs any colormap backwards; here Inferno with bright valleys and dark peaks.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-colors-reversed-colormap.png" alt="Reversed colormap">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-colors-reversed-colormap.png) · source: [`ColorsAndPalettes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/ColorsAndPalettes.cs) → `ColorsAndPalettes.ReversedColormap`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var surface = plot.Add.Function(SampleData.Sinc, -10, 10, -10, 10, 60, 60);
surface.Colormap = new Reversed(new Inferno());
plot.Add.Colorbar(surface, "z");
```

<a id="3d-colors-custom-stepped"></a>

## Custom colormap with hard steps

Colormap.FromColors(colors, smooth: false) makes one band per color, like filled contours; smooth: true interpolates between them.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-colors-custom-stepped.png" alt="Custom colormap with hard steps">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-colors-custom-stepped.png) · source: [`ColorsAndPalettes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/ColorsAndPalettes.cs) → `ColorsAndPalettes.CustomStepped`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 150, 150);
Color[] colors = Color.FromHex(new[] { "#2b83ba", "#abdda4", "#ffffbf", "#fdae61", "#d7191c" });
surface.Colormap = Colormap.FromColors(colors, smooth: false);
plot.Add.Colorbar(surface, "z");
```

<a id="3d-colors-all-palettes"></a>

## Palettes

The two versions of AtlasPalette, which new plots use, and the 25 palettes of ScottPlot. A palette is a list of distinct colors for categorical data: one color per series.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-colors-all-palettes.png" alt="Palettes">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-colors-all-palettes.png) · source: [`ColorsAndPalettes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/ColorsAndPalettes.cs) → `ColorsAndPalettes.AllPalettes`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var palettes = new List<IPalette> { new AtlasPalette(), new AtlasPalette(isDark: true) };
palettes.AddRange(Palette.GetPalettes());
Swatches.Palettes(plot, palettes.ToArray());
```

<a id="3d-colors-using-apalette"></a>

## Choosing the palette of new plottables

plot.Add.Palette sets the colors new plottables get in turn; Palette.Default changes it for every new plot.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-colors-using-apalette.png" alt="Choosing the palette of new plottables">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-colors-using-apalette.png) · source: [`ColorsAndPalettes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/ColorsAndPalettes.cs) → `ColorsAndPalettes.UsingAPalette`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
plot.Add.Palette = new ScottPlot.Palettes.Dark();
for (int k = 0; k < 7; k++)
{
    int n = 200;
    var xs = new double[n];
    var ys = new double[n];
    var zs = new double[n];
    for (int i = 0; i < n; i++)
    {
        double t = 4 * Math.PI * i / (n - 1);
        double r = 1 + 0.35 * k;
        xs[i] = r * Math.Cos(t + k);
        ys[i] = r * Math.Sin(t + k);
        zs[i] = t / (2 * Math.PI);
    }
    var helix = plot.Add.ScatterLine(xs, ys, zs);   // color: the next one in the palette
    helix.LineWidth = 3;
    helix.LegendText = "series " + (k + 1);
}
plot.Legend.IsVisible = true;
```

---

← [3D: Legend and colorbar](3d-legend-colorbar.md) · [Cookbook index](README.md) · [3D: Custom plottables](3d-custom.md) →
