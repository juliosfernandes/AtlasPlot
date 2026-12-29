using System;
using ScottPlot.Colormaps;
using AtlasPlot.Plot3D;
using Color = ScottPlot.Color;
using CoordinateRange = ScottPlot.CoordinateRange;
using Colormap = ScottPlot.Colormap;
using MarkerShape = ScottPlot.MarkerShape;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(30, "3d-surfaces", "3D: Surfaces z = f(x, y)", "Surface3D: a regular grid in X and Y, with a colormap or a solid color, edges, markers and holes. ExpressionSurface3D: z = f(x, y) written as text and compiled; the expression, domain and resolution stay editable.", Section = "3D plots")]
    public static class Surfaces
    {
        [Recipe("Jet with edges", "ShowEdges draws the quad edges; the width is in pixels.")]
        public static void JetWithEdges(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 30, 30);
            surface.Colormap = new Jet();
            surface.ShowEdges = true;
            surface.EdgeLineStyle.Color = new Color(0, 0, 0, 120);
        }

        [Recipe("Solid color", "SolidColor ignores the colormap; lighting reveals the shape.")]
        public static void SolidColor(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
            surface.SolidColor = new Color(0, 114, 189);
            surface.ShowEdges = true;
            surface.EdgeLineStyle.Color = new Color(0, 30, 70, 110);
        }

        [Recipe("Explicit grid", "plot.Add.Surface takes the X and Y vectors and the Z[i, j] matrix (non-uniform spacing is allowed).")]
        public static void ExplicitGrid(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            double[] xs = { 0, 0.1, 0.3, 0.6, 1.0, 1.5, 2.1, 2.8, 3.6, 4.5 };
            double[] ys = { 0, 0.5, 1, 1.5, 2, 2.5, 3 };
            var zs = new double[xs.Length, ys.Length];
            for (int i = 0; i < xs.Length; i++)
                for (int j = 0; j < ys.Length; j++)
                    zs[i, j] = Math.Exp(-xs[i] / 2) * Math.Cos(2 * ys[j]);

            var surface = plot.Add.Surface(xs, ys, zs);
            surface.ShowEdges = true;
            plot.Axes.SetLabels("x (non-uniform)", "y", "z");
        }

        [Recipe("Markers on the nodes", "Screen-pixel markers every MarkerEvery nodes, in the colormap color.")]
        public static void Markers(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var surface = plot.Add.Function(SampleData.Sinc, -8, 8, -8, 8, 41, 41);
            surface.ShowEdges = true;
            surface.EdgeLineStyle.Color = new Color(0, 0, 0, 60);
            surface.ShowMarkers(MarkerShape.FilledCircle, 5);
            surface.MarkerEvery = 2;
        }

        [Recipe("Holes with NaN", "NaN nodes produce no faces: cut arbitrary holes in the grid.")]
        public static void Holes(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var surface = plot.Add.Function((x, y) =>
            {
                double r = Math.Sqrt(x * x + y * y);
                return r < 1 || r > 3 ? double.NaN : Math.Cos(2 * r) / r;
            }, -3, 3, -3, 3, 61, 61);
            surface.Colormap = new Viridis();
        }
    }
}
