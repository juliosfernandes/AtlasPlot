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

## Building

- **Visual Studio 2017 or later:** open `src/AtlasPlot.sln`. The projects target .NET Framework 4.6.1 with C# 7.3, so
  Visual Studio 2017 (Express included) builds them. NuGet packages are restored on the first build.
- **dotnet SDK:** the platform-neutral libraries also build as netstandard2.0:
  `dotnet build src/AtlasPlot/AtlasPlot.Standard.csproj`.

The old-style project files list every source file. After adding or removing a `.cs` file, run
`python tools/gen_csproj.py` to regenerate them and the solution.

## Credits

AtlasPlot grows out of [Plot3D](https://github.com/juliosfernandes/Plot3D), and its design follows
[ScottPlot](https://scottplot.net) 5 and [matplotlib](https://matplotlib.org).
