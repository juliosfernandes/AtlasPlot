// A complete program: build a figure with one 2D axes and save it as PNG and SVG images, with no window.
// Shown in docs/getting-started.md (tools/make_docs.py copies this file there).
using AtlasPlot;
using AtlasPlot.Skia;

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

            SkiaBackend.SavePng(figure, "hello.png", 640, 480);   // raster
            SkiaBackend.SaveSvg(figure, "hello.svg", 640, 480);   // vector
        }
    }
}
