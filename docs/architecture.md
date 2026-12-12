[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · [Layout](layout.md) · [Plottables](plottables.md) · [Interaction](interaction.md) · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · **Architecture**

# Architecture

## Projects

| Project | Contents | Depends on |
|---|---|---|
| `AtlasPlot` | figures, axes, layout, input, capabilities, colors; 2D axes (ScottPlot) and 3D axes (the Plot3D engine); the Skia renderer that draws them in z-order to the screen, PNG and SVG | SkiaSharp, ScottPlot (`libs/`); net461 and netstandard2.0, C# 7.3 |
| `AtlasPlot.OpenGL` | OpenGL rendering of 3D axes | |
| `AtlasPlot.WinForms` | `FigureControl` | OpenTK.GLControl |
| `tests/AtlasPlot.Cookbook` | the cookbook recipes: the code shown in the docs | |
| `tests/AtlasPlot.RenderTests` | renders every recipe for the docs | |
| `tests/AtlasPlot.Demo` | demo application | |
| `examples/*` | complete example programs shown in the docs | |

## ScottPlot

2D axes are built on [ScottPlot](https://scottplot.net) 5. ScottPlot is written in C# 12, which Visual Studio 2017
cannot compile, so `libs/ScottPlot` holds binaries compiled for .NET Framework 4.6.1 against SkiaSharp 2.88.9, the
SkiaSharp of `AtlasPlot`: one SkiaSharp for 2D and 3D in the same application. The `scottplot` workflow builds
them from unchanged upstream sources (`tools/scottplot`), tests them from a C# 7.3 program and commits them.

## How the documentation is built

- Recipes are C# methods in `src/tests/AtlasPlot.Cookbook/Cookbook`; `AtlasPlot.RenderTests` renders each one to a PNG.
- `tools/make_docs.py` copies each recipe body and its figure into `docs/cookbook`, builds the galleries, copies the
  example programs into the guide pages and rewrites the navigation.
- The CI does both on every push to main and commits the result, so the docs always show code that compiles and runs.
