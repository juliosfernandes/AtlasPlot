// A complete program: build a figure and save it as an image, with no window.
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

            SkiaBackend.SavePng(figure, "hello.png", 640, 480);
        }
    }
}
