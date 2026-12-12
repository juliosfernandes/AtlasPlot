[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · [Layout](layout.md) · [Plottables](plottables.md) · [Interaction](interaction.md) · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · **Architecture**

# Architecture

## Projects

| Project | Contents | Depends on |
|---|---|---|
| `AtlasPlot` | figures, axes, layout, input, capabilities, colors | nothing (net461 and netstandard2.0, C# 7.3) |
| `AtlasPlot.Skia` | Skia rendering, 2D axes (ScottPlot), composition of axes | SkiaSharp |
| `AtlasPlot.OpenGL` | OpenGL rendering of 3D axes | |
| `AtlasPlot.WinForms` | `FigureControl` | OpenTK.GLControl |
| `tests/AtlasPlot.Cookbook` | the cookbook recipes: the code shown in the docs | |
| `tests/AtlasPlot.RenderTests` | renders every recipe for the docs | |
| `tests/AtlasPlot.Demo` | demo application | |
| `examples/*` | complete example programs shown in the docs | |

## How the documentation is built

- Recipes are C# methods in `src/tests/AtlasPlot.Cookbook/Cookbook`; `AtlasPlot.RenderTests` renders each one to a PNG.
- `tools/make_docs.py` copies each recipe body and its figure into `docs/cookbook`, builds the galleries, copies the
  example programs into the guide pages and rewrites the navigation.
- The CI does both on every push to main and commits the result, so the docs always show code that compiles and runs.
