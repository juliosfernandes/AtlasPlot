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
