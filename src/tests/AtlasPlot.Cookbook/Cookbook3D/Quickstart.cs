using System;
using ScottPlot.Colormaps;
using AtlasPlot.Plot3D;
using Colors = ScottPlot.Colors;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(11, "3d-quickstart", "3D: Quickstart", "The simplest plots: a surface, a line, a point cloud, and several things together.")]
    public static class Quickstart3D
    {
        [Recipe("Surface from a function", "plot.Add.Function samples z = f(x, y) on a regular grid and colors it by height.")]
        public static void SurfaceFromFunction(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            plot.Add.Function(SampleData.Sinc, -10, 10, -10, 10, 60, 60);
        }

        [Recipe("3D line", "plot.Add.ScatterLine connects the points in the given order.", Svg = true)]
        public static void Line(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            int n = 400;
            var xs = new double[n];
            var ys = new double[n];
            var zs = new double[n];
            for (int i = 0; i < n; i++)
            {
                double t = i * 6 * Math.PI / (n - 1);
                xs[i] = Math.Cos(t);
                ys[i] = Math.Sin(t);
                zs[i] = t / (2 * Math.PI);
            }
            var helix = plot.Add.ScatterLine(xs, ys, zs);
            helix.LineWidth = 2;
        }

        [Recipe("Point cloud", "plot.Add.ScatterPoints draws markers only; their size is in screen pixels.", Svg = true)]
        public static void PointCloud(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var random = new Random(0);
            double[] xs = SampleData.RandomNormal(random, 500);
            double[] ys = SampleData.RandomNormal(random, 500);
            double[] zs = SampleData.RandomNormal(random, 500);
            var cloud = plot.Add.ScatterPoints(xs, ys, zs);
            cloud.MarkerSize = 5;
        }

        [Recipe("Several plottables, labels and a legend", "Each plot.Add.* call creates a plottable; the legend lists those with a LegendText.")]
        public static void Combined(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var surface = plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3, 40, 40);
            surface.Colormap = new Viridis();
            surface.LegendText = "sin(x)·cos(y)";

            var xs = new double[100];
            var ys = new double[100];
            var zs = new double[100];
            for (int i = 0; i < 100; i++)
            {
                xs[i] = -3 + 6.0 * i / 99;
                ys[i] = 0;
                zs[i] = Math.Sin(xs[i]) + 0.05;
            }
            var cut = plot.Add.ScatterLine(xs, ys, zs, Colors.Red);
            cut.LineWidth = 3;
            cut.LegendText = "Slice y = 0";

            plot.Axes.SetLabels("x", "y", "z");
            plot.Title("Surface and slice");
            plot.Legend.IsVisible = true;
        }
    }
}
