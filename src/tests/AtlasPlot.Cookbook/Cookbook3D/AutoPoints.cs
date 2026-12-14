using System;
using System.Collections.Generic;
using AtlasPlot.Plot3D.Plottables;
using AtlasPlot.Plot3D;
using Alignment = ScottPlot.Alignment;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(16, "3d-auto", "3D: Points: grid, Delaunay or line", "AutoPlot3D takes plain (x, y, z) points and decides how to draw them: a grid surface, a Delaunay surface or a line. Kind says which, Reason says why.")]
    public static class AutoPoints
    {
        [Recipe("Points that form a grid", "The points come in any order (here shuffled), but every (x, y) of a 30 × 25 grid appears once: AutoPlot3D draws a grid surface.")]
        public static void Grid(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var points = new List<double[]>();
            for (int i = 0; i < 30; i++)
                for (int j = 0; j < 25; j++)
                {
                    double x = -3 + 6.0 * i / 29, y = -3 + 6.0 * j / 24;
                    points.Add(new[] { x, y, SampleData.Peaks(x, y) });
                }
            Shuffle(points, 1);

            var auto = plot.Add.Auto(Column(points, 0), Column(points, 1), Column(points, 2));
            plot.Add.Annotation(auto.Kind + ": " + auto.Reason, Alignment.UpperLeft);
        }

        [Recipe("Scattered measurements", "Random (x, y) positions of a surface z = f(x, y): AutoPlot3D triangulates them with Delaunay.")]
        public static void Scattered(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var rand = new Random(4);
            int n = 400;
            var xs = new double[n];
            var ys = new double[n];
            var zs = new double[n];
            for (int i = 0; i < n; i++)
            {
                xs[i] = -3 + 6 * rand.NextDouble();
                ys[i] = -3 + 6 * rand.NextDouble();
                zs[i] = SampleData.Peaks(xs[i], ys[i]);
            }
            var auto = plot.Add.Auto(xs, ys, zs);
            plot.Add.Annotation(auto.Kind + ": " + auto.Reason, Alignment.UpperLeft);
        }

        [Recipe("A grid with missing points", "Remove some points from a grid (here a round patch) and it is no longer complete: AutoPlot3D falls back to Delaunay, whose larger triangles bridge the gap.")]
        public static void IncompleteGrid(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var xs = new List<double>();
            var ys = new List<double>();
            var zs = new List<double>();
            for (int i = 0; i < 25; i++)
                for (int j = 0; j < 25; j++)
                {
                    double x = -3 + 6.0 * i / 24, y = -3 + 6.0 * j / 24;
                    if (x * x + (y - 1) * (y - 1) < 0.8) continue;   // a hole in the data
                    xs.Add(x);
                    ys.Add(y);
                    zs.Add(SampleData.Peaks(x, y));
                }
            var auto = plot.Add.Auto(xs.ToArray(), ys.ToArray(), zs.ToArray());
            plot.Add.Annotation(auto.Kind + ": " + auto.Reason, Alignment.UpperLeft);
        }

        [Recipe("A trajectory", "Points that follow each other along a curve (here a conical spiral) are drawn as a line through them, in order.")]
        public static void Trajectory(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            int n = 600;
            var xs = new double[n];
            var ys = new double[n];
            var zs = new double[n];
            for (int i = 0; i < n; i++)
            {
                double t = 12 * Math.PI * i / (n - 1);
                double r = 0.2 + t / 12;
                xs[i] = r * Math.Cos(t);
                ys[i] = r * Math.Sin(t);
                zs[i] = t / 6;
            }
            var auto = plot.Add.Auto(xs, ys, zs);
            plot.Add.Annotation(auto.Kind + ": " + auto.Reason, Alignment.UpperLeft);
        }

        private static double[] Column(List<double[]> points, int c)
        {
            var result = new double[points.Count];
            for (int i = 0; i < result.Length; i++) result[i] = points[i][c];
            return result;
        }

        private static void Shuffle(List<double[]> points, int seed)
        {
            var rand = new Random(seed);
            for (int i = points.Count - 1; i > 0; i--)
            {
                int k = rand.Next(i + 1);
                double[] t = points[i];
                points[i] = points[k];
                points[k] = t;
            }
        }
    }
}
