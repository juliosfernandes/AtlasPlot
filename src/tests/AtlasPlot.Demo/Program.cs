using System;
using System.Windows.Forms;
using AtlasPlot.WinForms;

namespace AtlasPlot.Demo
{
    internal static class Program
    {
        /// <summary>
        /// Opens the demo window. With a file name as argument it renders a PNG with the Skia backend and exits instead
        /// (used by the CI to check that every assembly and the native Skia library load).
        /// </summary>
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length > 0)
            {
                var figure = new Figure { Title = "AtlasPlot" };
                Skia.SkiaBackend.SavePng(figure, args[0], 640, 480);

                // libs/ScottPlot loads and draws (the 2D axes will be built on it)
                Skia.SkiaBackend.EnsureNativeLibraries();
                var plot = new ScottPlot.Plot();
                plot.Add.Signal(ScottPlot.Generate.Sin(51));
                plot.Title("ScottPlot " + typeof(ScottPlot.Plot).Assembly.GetName().Version);
                plot.SavePng(System.IO.Path.ChangeExtension(args[0], ".scottplot.png"), 640, 480);
                Console.WriteLine("SkiaSharp " + Skia.SkiaBackend.SkiaSharpVersion + ", OpenGL profiles: "
                    + string.Join(", ", OpenGL.OpenGLBackend.Profiles) + ", wrote " + args[0]);
                return 0;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var form = new Form { Text = "AtlasPlot Demo", Width = 900, Height = 650 };
            var control = new FigureControl { Dock = DockStyle.Fill };
            control.Figure.Title = "AtlasPlot: skeleton (the figure model comes next)";
            form.Controls.Add(control);
            Application.Run(form);
            return 0;
        }
    }
}
