[Home](README.md) · **Getting started** · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · [Layout](layout.md) · [Plottables](plottables.md) · [Interaction](interaction.md) · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · [Architecture](architecture.md)

# Getting started

## Install

AtlasPlot is not on NuGet yet. Clone the repository and open `src/AtlasPlot.sln` in Visual Studio 2017 or later
(.NET Framework 4.6.1, C# 7.3), or build the netstandard2.0 libraries with the dotnet SDK.

## Your first figure, saved as an image

A complete program: it builds a figure and saves it as a PNG, with no window.

<!-- include: src/examples/AtlasPlot.Examples.Headless/Program.cs -->
```cs
// A complete program: build a figure with one 2D axes and save it as PNG and SVG images, with no window.
// Shown in docs/getting-started.md (tools/make_docs.py copies this file there).
using AtlasPlot;

namespace AtlasPlot.Examples.Headless
{
    internal static class Program
    {
        private static void Main()
        {
            var figure = new Figure();
            figure.Title = "Hello, AtlasPlot";

            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(new double[] { 1, 4, 9, 16, 25, 36 });

            figure.SavePng("hello.png", 640, 480);   // raster
            figure.SaveSvg("hello.svg", 640, 480);   // vector
        }
    }
}
```
<sub>source: [`src/examples/AtlasPlot.Examples.Headless/Program.cs`](../src/examples/AtlasPlot.Examples.Headless/Program.cs)</sub>
<!-- /include -->

## Your first figure in a window

Add a `FigureControl` (namespace `AtlasPlot.WinForms`) to a form and build on its `Figure`. Every axes is interactive
right away: pan, zoom, rotate, select, and a right click for the context menu.

<!-- include: src/examples/AtlasPlot.Examples.WinForms/Program.cs -->
<!-- /include -->

The demo ([`src/tests/AtlasPlot.Demo`](../src/tests/AtlasPlot.Demo/Program.cs)) shows every cookbook recipe this way.

## Next

- The [Cookbook](cookbook/README.md): one recipe per task, each with its figure.
- [Figures](figures.md) and [Axes](axes.md): the two concepts everything else builds on.
