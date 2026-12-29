using System.Linq;
using System;
using ScottPlot.Colormaps;
using AtlasPlot.Plot3D;
using Colors = ScottPlot.Colors;
using Colormap = ScottPlot.Colormap;
using MarkerShape = ScottPlot.MarkerShape;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(32, "3d-trisurface", "3D: Triangle meshes and loose points", "TriSurface3D: scattered points triangulated by Delaunay, or explicit triangles. AutoPlot3D takes plain (x, y, z) points and decides how to draw them: a grid surface, a Delaunay surface or a line. Kind says which, Reason says why.", Section = "3D plots")]
    public static class TriSurfaces
    {
        [Recipe("Scattered measurements + Delaunay", "Without triangles, the (x, y) points are triangulated by Delaunay; markers show the samples.")]
        public static void ScatteredMeasurements(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var random = new Random(7);
            int n = 400;
            var xs = new double[n];
            var ys = new double[n];
            var zs = new double[n];
            for (int i = 0; i < n; i++)
            {
                double x = random.NextDouble() * 10, y = random.NextDouble() * 8;
                xs[i] = x;
                ys[i] = y;
                zs[i] = 120 * Math.Exp(-((x - 3) * (x - 3) + (y - 5) * (y - 5)) / 4)
                      + 70 * Math.Exp(-((x - 7.5) * (x - 7.5) + (y - 2.5) * (y - 2.5)) / 3)
                      + 8 * Math.Sin(1.3 * x) * Math.Cos(1.1 * y) + 20;
            }
            var terrain = plot.Add.TriSurface(xs, ys, zs);
            terrain.ShowMarkers(MarkerShape.FilledCircle, 3);
            plot.Add.Colorbar(terrain, "Elevation [m]");
            plot.Axes.ApplyStyle(AxesStyle.Matlab);
            plot.Axes.SetLabels("East [km]", "North [km]", "Elevation [m]");
            plot.Camera.Azimuth = -30;
            plot.Camera.Elevation = 35;
        }

        [Recipe("Explicit triangles", "Pass the indices (3 per triangle) for meshes that are not z = f(x, y): here an octahedron.", Svg = true)]
        public static void ExplicitTriangles(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            double[] xs = { 1, -1, 0, 0, 0, 0 };
            double[] ys = { 0, 0, 1, -1, 0, 0 };
            double[] zs = { 0, 0, 0, 0, 1, -1 };
            int[] triangles =
            {
                0, 2, 4,  2, 1, 4,  1, 3, 4,  3, 0, 4,
                2, 0, 5,  1, 2, 5,  3, 1, 5,  0, 3, 5,
            };
            var octahedron = plot.Add.TriSurface(xs, ys, zs, triangles);
            octahedron.Colormap = new Jet();
            octahedron.ShowEdges = true;
            octahedron.EdgeLineStyle.Color = Colors.Black;
            octahedron.ShowMarkers(MarkerShape.FilledSquare, 8);
            plot.Axes.EqualScale = true;
        }
    }

    [CookbookCategory(33, "3d-scatter", "3D: Points and lines", "Scatter3D: screen-pixel markers (ScottPlot shapes), lines, and colormap colors.", Section = "3D plots")]
    public static class Scatter
    {
        [Recipe("Marker shapes", "Every MarkerShape; the size is always in pixels, whatever the zoom.", Svg = true)]
        public static void MarkerShapes(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            MarkerShape[] shapes = (MarkerShape[])Enum.GetValues(typeof(MarkerShape));
            for (int s = 1; s < shapes.Length; s++)
            {
                var xs = new double[6];
                var ys = new double[6];
                var zs = new double[6];
                for (int i = 0; i < 6; i++) { xs[i] = i; ys[i] = 0; zs[i] = -s; }
                var row = plot.Add.Scatter(xs, ys, zs);
                row.MarkerShape = shapes[s];
                row.MarkerSize = 12;
                row.LineWidth = 1;
                row.LegendText = shapes[s].ToString();
            }
            plot.Legend.IsVisible = true;
            plot.SetView(ViewPreset.XZ);
        }

        [Recipe("Line colored by time: the Lorenz attractor", "ColorValues gives the colormap a value per point, here its order in time; without it the color is that of Z.")]
        public static void Lorenz(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            double[] xs, ys, zs;
            SampleData.Lorenz(8000, 0.005, out xs, out ys, out zs);
            var line = plot.Add.ScatterLine(xs, ys, zs);
            line.Colormap = new Viridis();
            line.ColorValues = ScottPlot.Generate.Consecutive(xs.Length);
            line.LineWidth = 1.2f;
            plot.Axes.ApplyStyle(AxesStyle.Matlab);
            plot.Axes.SetLabels("x", "y", "z");
            plot.Title("Lorenz attractor (RK4, dt = 0.005)");
            plot.Camera.Azimuth = -45;
            plot.Camera.Elevation = 20;
        }

        [Recipe("Five variables: position, color and size", "ColorValues colors each point through the colormap and PointSizes gives its diameter in pixels; PointColors sets the colors one by one instead.")]
        public static void ColorAndSize(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var random = new Random(5);
            double[] xs = SampleData.RandomUniform(random, 250, 0, 10), ys = SampleData.RandomUniform(random, 250, 0, 10);
            var points = plot.Add.ScatterPoints(xs, ys, SampleData.RandomUniform(random, 250, 0, 5));

            points.ColorValues = SampleData.RandomUniform(random, 250, 15, 40);   // a temperature
            points.PointSizes = Array.ConvertAll(xs, x => (float)(3 + 1.6 * x));
            plot.Add.Colorbar(points, "temperature [°C]");
        }

        [Recipe("Two clouds with a legend", "One color per series, from the default palette, open and filled markers.", Svg = true)]
        public static void TwoClusters(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var random = new Random(3);
            var a = plot.Add.ScatterPoints(SampleData.RandomNormal(random, 150, 0, 0.6), SampleData.RandomNormal(random, 150, 0, 0.6), SampleData.RandomNormal(random, 150, 0, 0.6));
            a.MarkerShape = MarkerShape.FilledCircle;
            a.MarkerSize = 6;
            a.LegendText = "Class A";
            var b = plot.Add.ScatterPoints(SampleData.RandomNormal(random, 150, 2, 0.5), SampleData.RandomNormal(random, 150, 1.5, 0.5), SampleData.RandomNormal(random, 150, 1, 0.5));
            b.MarkerShape = MarkerShape.OpenTriangleUp;
            b.MarkerSize = 8;
            b.LegendText = "Class B";
            plot.Legend.IsVisible = true;
        }

        [Recipe("Markers always visible: ZOrder", "The same samples on a surface twice. Left, at the default ZOrder 0, the peaks hide the markers behind them; right, with ZOrder 1, the markers are drawn over the surface (ZOrder 0) whatever their depth.")]
        public static void MarkersOnTop(Figure figure)
        {
            GridSpec grid = figure.Grid(1, 2);
            for (int k = 0; k < 2; k++)
            {
                Plot plot = figure.AddAxes3D(grid[0, k]).Plot;
                var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
                surface.ShowEdges = false;

                var random = new Random(5);
                double[] xs = SampleData.RandomUniform(random, 60, -3, 3), ys = SampleData.RandomUniform(random, 60, -3, 3);
                var samples = plot.Add.ScatterPoints(xs, ys, xs.Select((x, i) => SampleData.Peaks(x, ys[i])).ToArray(), Colors.Red);
                samples.MarkerShape = MarkerShape.FilledCircle;
                samples.MarkerSize = 7;
                samples.ZOrder = k;   // 0: hidden by depth like the surface; 1: over the surface
                plot.Title(k == 0 ? "ZOrder 0" : "ZOrder 1");
                plot.Camera.Elevation = 15;
            }
        }
    }
}
