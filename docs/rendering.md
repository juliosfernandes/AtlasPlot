[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · [Layout](layout.md) · [Plottables](plottables.md) · [Interaction](interaction.md) · [Colors & themes](colors-and-themes.md) · **Rendering & export** · [Architecture](architecture.md)

# Rendering & export

*Planned.* A figure is drawn by a backend:

- **Skia** (`AtlasPlot.Skia`): every axes, to the screen or to PNG, PDF and SVG files. 2D axes are always drawn with Skia.
- **OpenGL** (`AtlasPlot.OpenGL`): 3D axes on the GPU, with 2D axes composited over them as textures.

Controls: `FigureControl` for Windows Forms; Avalonia and Blazor later. Without a window, render with
`SkiaBackend.SavePng(figure, path, width, height)` ([Getting started](getting-started.md)).
