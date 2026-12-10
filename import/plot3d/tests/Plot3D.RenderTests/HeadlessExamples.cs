using System;
using System.IO;
using Plot3D.Examples;
using Plot3D.Skia;

namespace Plot3D.RenderTests
{
    /// <summary>
    /// Figures without Windows Forms, OpenGL or any window: the code shown in docs/headless.md and in the README.
    /// The render tests run these methods on the CI (a console app on a machine without a display context).
    /// </summary>
    public static class HeadlessExamples
    {
        /// <summary>One figure in three formats.</summary>
        public static void SaveFigure(string folder)
        {
            var plot = new Plot();
            var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 49, 49);
            surface.ShowEdges = true;
            plot.Add.Colorbar(surface, "z");
            plot.Axes.ApplyStyle(AxesStyle.Matlab);
            plot.Axes.SetLabels("x", "y", "z");
            plot.Title("peaks(49)");

            plot.SaveSvg(Path.Combine(folder, "peaks.svg"), 1000, 750);   // Plot3D only
            plot.SavePng(Path.Combine(folder, "peaks.png"), 1000, 750);   // Plot3D.Skia
            plot.SavePdf(Path.Combine(folder, "peaks.pdf"), 1000, 750);   // Plot3D.Skia
        }

        /// <summary>Turntable: the MATLAB-style peaks plot from 72 azimuths, 5 degrees apart (frames for a video or GIF).</summary>
        public static void Turntable(string folder)
        {
            var plot = new Plot();
            var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 49, 49);
            surface.ShowEdges = true;
            plot.Add.Colorbar(surface, "z");
            plot.Axes.ApplyStyle(AxesStyle.Matlab);
            plot.Axes.SetLabels("x", "y", "z");
            plot.Axes.FillMode = AxesFillMode.Cube;   // same framing in every frame
            plot.Camera.Elevation = 30;
            plot.AutoZoom();

            for (int frame = 0; frame < 72; frame++)
            {
                plot.Camera.Azimuth = -60 + 5 * frame;
                plot.SavePng(Path.Combine(folder, string.Format("turntable_{0:00}.png", frame)), 800, 600);
            }
        }

        /// <summary>Parameter sweep: one figure per value, same axes limits so they can be compared.</summary>
        public static void ParameterSweep(string folder)
        {
            foreach (double k in new[] { 0.5, 1.0, 2.0 })
            {
                var plot = new Plot();
                plot.Add.Function((x, y) => Math.Sin(k * x) * Math.Cos(k * y), -3, 3, -3, 3, 60, 60);
                plot.Axes.SetLimitsZ(-1, 1);
                plot.Title(string.Format("sin({0}x)·cos({0}y)", k));
                plot.SavePng(Path.Combine(folder, string.Format("sweep_k{0:0.0}.png", k)), 480, 360);
            }
        }

        /// <summary>In memory, e.g. the body of a web response: SVG text and PNG bytes.</summary>
        public static void InMemory(out string svg, out byte[] png)
        {
            var plot = new Plot();
            plot.Add.Sphere(new Coordinates3D(0, 0, 0), 1, 36, 24);
            plot.Axes.EqualScale = true;

            svg = plot.GetSvgXml(600, 450);       // "image/svg+xml"
            png = plot.GetPngBytes(600, 450);     // "image/png"
        }
    }
}
