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
