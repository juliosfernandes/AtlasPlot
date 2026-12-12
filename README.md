# AtlasPlot

Scientific figures for .NET with any number of axes: 2D, 3D, polar and more, side by side, in grids, or drawn over one
another, in a single control.

In mathematics an *atlas* is a set of charts, the coordinate systems that together cover a space. An AtlasPlot figure is
the same idea: one figure, as many coordinate systems as you need.

> **Status: early skeleton.** The projects build and the demo opens, but the figure model is not in place yet.

## The model

AtlasPlot follows matplotlib's structure:

- A **Figure** is what a control shows. It owns the layout, the theme, mouse and keyboard input and the commands
  (autoscale, save image, context menu).
- A figure holds any number of **Axes**. Each has its own rectangle in the figure and z-order, its coordinate system
  (Cartesian 2D, polar, Cartesian 3D, ...), axis scales, limits or camera, and decorations.
- Each axes holds **plottables**: lines, scatters, surfaces, meshes, colorbars.

There is no separate 2D or 3D control: a 2D inset over a 3D view, or a 3D view inside a 2D plot, is just another axes
with a higher z-order.

## Projects

| Project | Contents | Depends on |
|---|---|---|
| `AtlasPlot` | the platform-neutral core | nothing |
| `AtlasPlot.Skia` | SkiaSharp backend: rendering, 2D axes, layer composition | SkiaSharp |
| `AtlasPlot.OpenGL` | OpenGL backend for 3D axes | |
| `AtlasPlot.WinForms` | the Windows Forms control | OpenTK.GLControl |
| `tests/AtlasPlot.Demo` | demo application | |
| `tests/AtlasPlot.Cookbook` | the cookbook recipes (the code shown in the docs) | |
| `tests/AtlasPlot.RenderTests` | renders every recipe for the docs | SkiaSharp |
| `examples/*` | complete example programs shown in the docs | |

## Documentation

Start with the [documentation](docs/README.md): [Getting started](docs/getting-started.md), the
[Cookbook](docs/cookbook/README.md) (every recipe with its figure and code) and the guides.

<!-- cookbook:begin -->
8 recipes in 3 categories. Click a figure to see its code.

**[Quickstart](docs/cookbook/quickstart.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/quickstart.md#quickstart-empty-figure"><img src="docs/images/cookbook/quickstart-empty-figure.png" width="200" alt="An empty figure"><br><sub>An empty figure</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/quickstart.md#quickstart-one-axes"><img src="docs/images/cookbook/quickstart-one-axes.png" width="200" alt="One 2D axes"><br><sub>One 2D axes</sub></a></td></tr>
</table>

**[Layout](docs/cookbook/layout.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/layout.md#layout-subplots"><img src="docs/images/cookbook/layout-subplots.png" width="200" alt="A grid of subplots"><br><sub>A grid of subplots</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/layout.md#layout-spans"><img src="docs/images/cookbook/layout-spans.png" width="200" alt="Cells that span rows or columns"><br><sub>Cells that span rows or columns</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/layout.md#layout-inset"><img src="docs/images/cookbook/layout-inset.png" width="200" alt="An inset"><br><sub>An inset</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/layout.md#layout-free-rectangles"><img src="docs/images/cookbook/layout-free-rectangles.png" width="200" alt="Axes anywhere, in z-order"><br><sub>Axes anywhere, in z-order</sub></a></td></tr>
</table>

**[Polar axes](docs/cookbook/polar.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/polar.md#polar-rose"><img src="docs/images/cookbook/polar-rose.png" width="200" alt="A polar curve"><br><sub>A polar curve</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/polar.md#polar-side-by-side"><img src="docs/images/cookbook/polar-side-by-side.png" width="200" alt="Polar and Cartesian side by side"><br><sub>Polar and Cartesian side by side</sub></a></td></tr>
</table>

<!-- cookbook:end -->

## Building

- **Visual Studio 2017 or later:** open `src/AtlasPlot.sln`. The projects target .NET Framework 4.6.1 with C# 7.3, so
  Visual Studio 2017 (Express included) builds them. NuGet packages are restored on the first build.
- **dotnet SDK:** the platform-neutral libraries also build as netstandard2.0:
  `dotnet build src/AtlasPlot/AtlasPlot.Standard.csproj`.

`libs/ScottPlot` holds ScottPlot 5 compiled for .NET Framework 4.6.1 against SkiaSharp 2.88.9 (ScottPlot is written
in C# 12, which Visual Studio 2017 cannot compile). The `scottplot` workflow rebuilds it from unchanged upstream
sources; see `libs/ScottPlot/README.md`.

The old-style project files list every source file. After adding or removing a `.cs` file, run
`python tools/gen_csproj.py` to regenerate them and the solution.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md), including the rules for documentation and recipes.

## Credits

AtlasPlot grows out of [Plot3D](https://github.com/juliosfernandes/Plot3D), and its design follows
[ScottPlot](https://scottplot.net) 5 and [matplotlib](https://matplotlib.org).

## License

[MIT](LICENSE).
