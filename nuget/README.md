# AtlasPlot

Scientific figures for .NET with any number of axes: 2D, 3D, polar and more, side by side, in grids, or drawn over one
another, in a single control, together with the buttons, panels and menus of your application.

```cs
using AtlasPlot;

var figure = new Figure();
GridSpec grid = figure.Grid(1, 2);
figure.AddAxes2D(grid[0, 0]).Plot.Add.Signal(ScottPlot.Generate.Sin(100));
figure.AddAxes3D(grid[0, 1]).Plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3);
figure.SavePng("figure.png", 1000, 500);
```

| Package | For |
|---|---|
| `AtlasPlot` | figures, saved as PNG, JPEG, SVG, PDF or video, without a window |
| `AtlasPlot.WinForms` | Windows Forms, .NET Framework 4.6.1 and later |
| `AtlasPlot.Native` | a Win32 window of its own, .NET Framework and .NET 8 |
| `AtlasPlot.Avalonia` | Avalonia 11: Windows, Linux, macOS |
| `AtlasPlot.Blazor` | Blazor WebAssembly, .NET 8 |
| `AtlasPlot.OpenGL` | drawing on the GPU; the controls bring it along |

- **ScottPlot** 5 draws the 2D axes and is inside the `AtlasPlot` package, compiled against SkiaSharp 2.88. Do not
  reference the `ScottPlot` package in the same project.
- **On Linux** add `SkiaSharp.NativeAssets.Linux` 2.88.9 and `HarfBuzzSharp.NativeAssets.Linux` 7.3.0.3 to the program.

[Documentation and cookbook](https://github.com/juliosfernandes/AtlasPlot/tree/main/docs) ·
[Try it in your browser](https://juliosfernandes.github.io/AtlasPlot/)
