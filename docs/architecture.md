[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · [Layout](layout.md) · [Plottables](plottables.md) · [Interaction](interaction.md) · [Controls](controls.md) · [Designer](designer.md) · [Designer code](writing-designer-code.md) · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · **Architecture**

# Architecture

## Projects

| Project | Contents | Depends on |
|---|---|---|
| `AtlasPlot` | figures, axes, layout, input, capabilities, colors; 2D axes (ScottPlot) and 3D axes (the Plot3D engine); the Skia renderer that draws them in z-order to the screen, PNG and SVG | SkiaSharp, ScottPlot (`libs/`); net461 and netstandard2.0, C# 7.3 |
| `AtlasPlot.OpenGL` | OpenGL rendering of 3D axes (`GlBackend3D`) and of whole figures (`GlFigureRenderer`) | |
| `AtlasPlot.WinForms` | `FigureControl` | OpenTK.GLControl |
| `AtlasPlot.Native` | `FigureForm`: a window made with the Win32 API alone, OpenGL through WGL or Skia (`NativeApplication`, `NativeForm`, `NativeDialogs`) | net461, and netstandard2.0 for .NET 8 (`AtlasPlot.Native.Standard.csproj`) |
| `AtlasPlot.Designer` | `AtlasPlot.Designer.exe`: a designer of views made of the controls, which reads and writes their `.Designer.cs` file ([Designer](designer.md)) | Windows Forms |
| `AtlasPlot.Avalonia` | `FigureView` (OpenGL or Skia) | Avalonia 11; SDK-style, netstandard2.0 |
| `AtlasPlot.Blazor` | `FigureView` component (Skia in WebAssembly) | SkiaSharp.Views.Blazor; SDK-style, .NET 8 |
| `tests/AtlasPlot.Cookbook` | the cookbook recipes: the code shown in the docs | |
| `tests/AtlasPlot.Tests` | unit tests of the algorithms (xunit, .NET 8) | |
| `tests/AtlasPlot.RenderTests` | renders every recipe for the docs | |
| `tests/AtlasPlot.Demo` | demo application | |
| `examples/*` | complete example programs shown in the docs | |

## Layout of the code

Inside `src/AtlasPlot`, shared building blocks sit at the top and each engine keeps only what is its own:

| Folder | Namespace | Contents |
|---|---|---|
| `Figure.cs`, `FigureElement.cs`, `Layout/` | `AtlasPlot` | the figure, the base of everything in it, grids, placements, insets |
| `Axes/` | `AtlasPlot` | `Axes` and its kinds (`Axes2D`, `AxesPolar`, `Axes3D`), linked axes, `figure.Add…` helpers |
| `Animations/` | `AtlasPlot.Animations` | animations of a whole figure: tracks, `AnimationPlayer`, the `PlayerOverlay` control bar, video export |
| `Plottables/` | `AtlasPlot.Plottables` | AtlasPlot's own 2D plottables, with the mouse capabilities (`Scatter2D` and its `SizeLegend`, `Contour2D`) |
| `Overlays/`, `Controls/` | `AtlasPlot.Overlays`, `AtlasPlot.Controls` | elements drawn over the axes (drag rectangle); controls (`Button`) and panels (`Grid`), called as in Avalonia |
| `Controls/Documents/` | `AtlasPlot.Controls.Documents` | the pieces of formatted text of a `TextBlock` (`Run`, `Bold`, `Span`, `Hyperlink`…), as Avalonia's `Avalonia.Controls.Documents`, and their layout |
| `Design/` | `AtlasPlot.Design` | attributes that tell AtlasPlot.Designer how to show a control: `ToolboxGroup`, `ToolboxIcon`, `DesignerCaption`, `DesignerEditor` |
| `Automation/` | `AtlasPlot.Automation` | what a screen reader is told: `AutomationPeer` (what an element is, its name and value), `AutomationProperties`; each control passes it to its system |
| `Icons/` | `AtlasPlot.Icons` | `IconSource`: pictures for buttons, menus, toolbars and shapes, from SVG (text, file, embedded resource), images or code; `SvgIcon` draws the shapes of icon sets through Skia (`WithColor`, `WithStyle`: a copy in other colors), `OverlayIcon` puts a badge on an icon (`WithOverlay`) |
| `Shapes/` | `AtlasPlot.Shapes` | shapes the user draws and edits in a 2D axes as in PowerPoint (`axes.Shapes`, a `ShapeLayer`): `Shape2D` and its kinds, handles, undo, `Changing`/`Changed`, JSON; `ShapeRegistry`: kinds and tools of the application's own |
| `Interactivity/` | `AtlasPlot.Interactivity` | mouse and keyboard: `UserInputProcessor` (one per figure), intents, gestures and their bindings (`InputBindings`), `Axes3DResponse` for 3D gestures, `FigureHost` (what every control does: input, context menu, players, export) |
| `Capabilities/` | `AtlasPlot` | what an axes' view can do (pan, zoom, zoom to rectangle, rotate, autoscale), what a plottable can do with the mouse (hit test, select, highlight, drag), `HitTestResult` |
| `Primitives/` | `AtlasPlot` | `Coordinates3D`, `Vector3d`, `AxisLimits3D`, `ViewPreset`, and extension methods for ScottPlot's primitives |
| `Palettes/` | `AtlasPlot` | `AtlasPalette`, the default colors of new series |
| `Interfaces/` | `AtlasPlot` | `IColormap`, `IPalette` |
| `Localization/` | `AtlasPlot` | the texts of the library in other languages (the English ones are in the code) |
| `Expressions/`, `Triangulation/` | `AtlasPlot.Expressions`, `AtlasPlot.Triangulation` | the expression parser, Delaunay triangulation |
| `Skia/` | `AtlasPlot.Skia` | the Skia renderer (`SkiaBackend`); `figure.SavePng/SaveJpeg/SaveSvg/SavePdf` (`FigureExport`, namespace `AtlasPlot`); `Skia/Plot3D` paints 3D scenes |
| `Plot3D/` | `AtlasPlot.Plot3D…` | the 3D engine behind `Axes3D`: plot, camera, plottables, scene rendering |
| `Plot3D/Interfaces/Extensibility.cs` | `AtlasPlot.Plot3D.Extensibility` | what a new 3D plottable implements besides `IPlottable3D`: `IPreparable`, `IRenderLast`, `ITransparent`, `IOccluder`, `IGpuResource`, `IReservesPlotArea`, `IManagesAxisLimits` |

## ScottPlot

2D axes are built on [ScottPlot](https://scottplot.net) 5. ScottPlot is written in C# 12, which Visual Studio 2017
cannot compile, so `libs/ScottPlot` holds binaries compiled for .NET Framework 4.6.1 against SkiaSharp 2.88.9, the
SkiaSharp of `AtlasPlot`: one SkiaSharp for 2D and 3D in the same application. The `scottplot` workflow builds
them from unchanged upstream sources (`tools/scottplot`), tests them from a C# 7.3 program and commits them.

AtlasPlot has no primitives of its own where ScottPlot has them: colors (`Color`, `Colors`), pixels (`Pixel`,
`PixelRect`, `PixelSize`), `Alignment`, `CoordinateRange`, `Tick`, the styles (`LineStyle`, `MarkerStyle`,
`LabelStyle`, `LegendItem`, `MarkerShape`, `LinePattern`), colormaps and palettes are ScottPlot's, in 2D and in 3D,
so code with `using ScottPlot;` and `using AtlasPlot;` has one type for each. `PrimitiveExtensions` adds the few
members AtlasPlot needs. Inside the library, files name these types with `using Color = ScottPlot.Color;` aliases
rather than `using ScottPlot;`, whose `Plot`, `Legend` and `RenderPack` would collide with the 3D engine's.

## How the documentation is built

- Recipes are C# methods in `src/tests/AtlasPlot.Cookbook/Cookbook`; `AtlasPlot.RenderTests` renders each one to a PNG.
- `tools/make_docs.py` copies each recipe body and its figure into `docs/cookbook`, builds the galleries, copies the
  example programs into the guide pages and rewrites the navigation.
- The CI does both on every push to main and commits the result, so the docs always show code that compiles and runs.
