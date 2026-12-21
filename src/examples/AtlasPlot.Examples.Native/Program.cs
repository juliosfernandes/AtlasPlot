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
