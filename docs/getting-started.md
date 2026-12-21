[Home](README.md) · **Getting started** · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · [Layout](layout.md) · [Plottables](plottables.md) · [Interaction](interaction.md) · [Controls](controls.md) · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · [Architecture](architecture.md)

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
```cs
// A complete program: a window with a FigureControl showing a 2D and a 3D axes side by side, both interactive.
// Shown in docs/getting-started.md (tools/make_docs.py copies this file there).
using System;
using System.Windows.Forms;
using AtlasPlot;
using AtlasPlot.WinForms;

namespace AtlasPlot.Examples.WinForms
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            var form = new Form { Text = "Hello, AtlasPlot", Width = 1000, Height = 500 };

            // OpenGL when the machine has OpenGL 3.3, otherwise Skia
            var control = new FigureControl { Dock = DockStyle.Fill };
            form.Controls.Add(control);

            Figure figure = control.Figure;
            GridSpec grid = figure.Grid(1, 2);
            Axes2D signal = figure.AddAxes2D(grid[0, 0]);
            signal.Plot.Add.Signal(ScottPlot.Generate.Sin(100));
            Axes3D surface = figure.AddAxes3D(grid[0, 1]);
            surface.Plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3);

            Application.Run(form);
        }
    }
}
```
<sub>source: [`src/examples/AtlasPlot.Examples.WinForms/Program.cs`](../src/examples/AtlasPlot.Examples.WinForms/Program.cs)</sub>
<!-- /include -->

The demo ([`src/tests/AtlasPlot.Demo`](../src/tests/AtlasPlot.Demo/Program.cs)) shows every cookbook recipe this way.

## In a native window, without Windows Forms (Windows)

`FigureForm` (namespace `AtlasPlot.Native`) is a window made with the Win32 API alone: no Windows Forms, no OpenTK.
It draws like `FigureControl` (OpenGL 3.3 through WGL, otherwise Skia), sharp on scaled screens, with touch, the
figure's context menu, players and text fields edited in Windows' RichEdit; `NativeApplication.Run` runs its message
loop. `AtlasPlot.Native.csproj` builds it for .NET Framework 4.6.1 (VS2017), `AtlasPlot.Native.Standard.csproj` as
netstandard2.0 for .NET 8, as this example does.

<!-- include: src/examples/AtlasPlot.Examples.Native/Program.cs -->
```cs
// A complete program: a native Win32 window (no Windows Forms) with a FigureForm showing a 2D and a 3D axes side by
// side, both interactive, with the figure's own title bar. Shown in docs/getting-started.md (tools/make_docs.py copies
// this file there).
using System;
using AtlasPlot;
using AtlasPlot.Native;

namespace AtlasPlot.Examples.NativeApp
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            // OpenGL when the machine has OpenGL 3.3, otherwise Skia; sharp on scaled screens; the title bar is the
            // figure's own (form.UseNativeTitleBar() for Windows')
            var form = new FigureForm("Hello, AtlasPlot", 1000, 500);

            Figure figure = form.Figure;
            GridSpec grid = figure.Grid(1, 2);
            Axes2D signal = figure.AddAxes2D(grid[0, 0]);
            signal.Plot.Add.Signal(ScottPlot.Generate.Sin(100));
            Axes3D surface = figure.AddAxes3D(grid[0, 1]);
            surface.Plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3);

            NativeApplication.Run(form);
        }
    }
}
```
<sub>source: [`src/examples/AtlasPlot.Examples.Native/Program.cs`](../src/examples/AtlasPlot.Examples.Native/Program.cs)</sub>
<!-- /include -->

## In an Avalonia window (Windows, Linux, macOS)

`FigureView` (namespace `AtlasPlot.Avalonia`) is the same control for Avalonia 11: OpenGL where the platform has it,
Skia otherwise. `AtlasPlot.Avalonia` is an SDK-style project for .NET 8.

<!-- include: src/examples/AtlasPlot.Examples.Avalonia/Program.cs -->
```cs
// A complete program: an Avalonia window with a FigureView showing a 2D and a 3D axes side by side, both interactive.
// Shown in docs/getting-started.md (tools/make_docs.py copies this file there).
using System;
using AtlasPlot;
using AtlasPlot.Avalonia;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;

namespace AtlasPlot.Examples.AvaloniaApp
{
    internal sealed class App : Application
    {
        public override void Initialize() => Styles.Add(new FluentTheme());

        public override void OnFrameworkInitializationCompleted()
        {
            // OpenGL when the platform has it, otherwise Skia
            var view = new FigureView();
            Figure figure = view.Figure;
            GridSpec grid = figure.Grid(1, 2);
            Axes2D signal = figure.AddAxes2D(grid[0, 0]);
            signal.Plot.Add.Signal(ScottPlot.Generate.Sin(100));
            Axes3D surface = figure.AddAxes3D(grid[0, 1]);
            surface.Plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3);

            var window = new Window { Title = "Hello, AtlasPlot", Width = 1000, Height = 500, Content = view };
            ((IClassicDesktopStyleApplicationLifetime)ApplicationLifetime).MainWindow = window;
            base.OnFrameworkInitializationCompleted();
        }
    }

    internal static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            AppBuilder.Configure<App>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
        }
    }
}
```
<sub>source: [`src/examples/AtlasPlot.Examples.Avalonia/Program.cs`](../src/examples/AtlasPlot.Examples.Avalonia/Program.cs)</sub>
<!-- /include -->

## In a web page (Blazor WebAssembly)

The `FigureView` component (namespace `AtlasPlot.Blazor`) draws the figure with Skia inside the browser. The app needs
the `wasm-tools-net8` workload (`dotnet workload install wasm-tools-net8`), which links Skia's WebAssembly build into
it, and a call to `EmbeddedFonts.UseForScottPlot()` at startup: a browser has no fonts for the 2D axes.

<!-- include: src/examples/AtlasPlot.Examples.Blazor/Program.cs -->
```cs
// A complete program: a web page (Blazor WebAssembly) with a FigureView showing a 2D and a 3D axes, both interactive
// (mouse and touch), and a FigureInspector under it to edit their properties.
// Shown in docs/getting-started.md (tools/make_docs.py copies this file there).
using System;
using System.Threading.Tasks;
using AtlasPlot;
using AtlasPlot.Blazor;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

namespace AtlasPlot.Examples.BlazorApp
{
    public sealed class Page : ComponentBase
    {
        private Figure figure;
        private FigureView view;

        protected override void OnInitialized()
        {
            figure = new Figure();
            GridSpec grid = figure.Grid(1, 2);
            Axes2D signal = figure.AddAxes2D(grid[0, 0]);
            signal.Plot.Add.Signal(ScottPlot.Generate.Sin(100));
            Axes3D surface = figure.AddAxes3D(grid[0, 1]);
            surface.Plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3);
        }

        // in a .razor file:
        //   <FigureView @ref="view" Figure="figure" Style="width:100%;height:60vh" />
        //   <FigureInspector Figure="figure" OnChanged="o => view.Redraw()" Style="height:35vh" />
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<FigureView>(0);
            builder.AddAttribute(1, "Figure", figure);
            builder.AddAttribute(2, "Style", "width:100%;height:60vh");
            builder.AddComponentReferenceCapture(3, r => view = (FigureView)r);
            builder.CloseComponent();

            builder.OpenComponent<FigureInspector>(4);
            builder.AddAttribute(5, "Figure", figure);
            builder.AddAttribute(6, "OnChanged", EventCallback.Factory.Create<object>(this, o => view.Redraw()));
            builder.AddAttribute(7, "Style", "height:35vh");
            builder.CloseComponent();
        }
    }

    internal static class Program
    {
        public static async Task Main(string[] args)
        {
            AtlasPlot.Skia.EmbeddedFonts.UseForScottPlot();   // the browser has no fonts for the 2D axes
            WebAssemblyHostBuilder builder = WebAssemblyHostBuilder.CreateDefault(args);
            builder.RootComponents.Add<Page>("#app");
            await builder.Build().RunAsync();
        }
    }
}
```
<sub>source: [`src/examples/AtlasPlot.Examples.Blazor/Program.cs`](../src/examples/AtlasPlot.Examples.Blazor/Program.cs)</sub>
<!-- /include -->

The demos [`src/tests/AtlasPlot.Avalonia.Demo`](../src/tests/AtlasPlot.Avalonia.Demo/Program.cs) and
[`src/tests/AtlasPlot.Blazor.Demo`](../src/tests/AtlasPlot.Blazor.Demo/Program.cs) show every recipe there too.

`FigureInspector` (also in `AtlasPlot.Blazor`) is a property panel for a figure: a tree of its elements, their
plottables and their parts (axes, camera, lighting, legend...), and an editor for the selected one, with check boxes,
lists, numbers, colors and implementations of an interface. Give it the `Figure` and, in `OnChanged`, call the view's
`Redraw()`. The Blazor demo shows it under the figure on a phone and on the right on a wide screen. Touch gestures are
in [Interaction](interaction.md#touch-blazor).

## Next

- The [Cookbook](cookbook/README.md): one recipe per task, each with its figure.
- [Figures](figures.md) and [Axes](axes.md): the two concepts everything else builds on.
