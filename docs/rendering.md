[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · [Layout](layout.md) · [Plottables](plottables.md) · [Interaction](interaction.md) · [Colors & themes](colors-and-themes.md) · **Rendering & export** · [Architecture](architecture.md)

# Rendering & export

*Planned.* A figure is drawn by a backend:

- **Skia** (`AtlasPlot.Skia`): every axes, to the screen or to PNG, PDF and SVG files. 2D axes are always drawn with Skia.
- **OpenGL** (`AtlasPlot.OpenGL`): 3D axes on the GPU, with 2D axes composited over them as textures.

## Image files

| Format | Call | Kind |
|---|---|---|
| PNG | `SkiaBackend.SavePng(figure, path, width, height)` | raster |
| SVG | `SkiaBackend.SaveSvg(figure, path, width, height)`, or `ToSvg(...)` for the text | vector |
| PDF | *planned* | vector |

SVG export goes through the same Skia drawing code as the screen, through Skia's SVG canvas, so the file matches the
figure: lines, markers and text stay vector shapes, and images inside the figure (heatmaps, textures) are embedded.
It works for every axes, 2D (ScottPlot draws on the same Skia canvas) and 3D (the Plot3D Skia renderer), also when the
screen uses OpenGL.

*Planned:* exporting a single axes (`SaveSvg(axes, ...)`), cropped to its rectangle, for papers that need one panel of
a figure.

## Controls

Controls: `FigureControl` for Windows Forms; Avalonia and Blazor later. Without a window, render with
`SkiaBackend.SavePng(figure, path, width, height)` ([Getting started](getting-started.md)).
