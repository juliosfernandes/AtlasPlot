using System;
using System.Collections.Generic;
using AtlasPlot.Plot3D;
using AtlasPlot.Plot3D.Plottables;
using Color = ScottPlot.Color;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(34, "3d-fields", "3D: Contours, volumes, vectors and bars", "Lines of equal height, fields given on a 3D grid (isosurfaces and slices), arrows of a vector field, and upright bars.", Section = "3D plots")]
    public static class Fields
    {
        [Recipe("Contours on a surface", "ShowContours draws lines of equal height on the surface, at round values; ContourLevels sets the heights one by one.", Svg = true)]
        public static void SurfaceContours(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            Surface3D surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 80, 80);
            surface.ShowContours(12);
            plot.Add.Colorbar(surface);
        }

        [Recipe("Contours as a map under a surface", "Contour3D draws the lines by themselves: OnFloor puts them all on the floor of the axes.")]
        public static void FloorContours(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            Surface3D surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 70, 70);
            surface.Opacity = 0.85f;

            Contour3D map = plot.Add.Contour(surface.Xs, surface.Ys, surface.Zs);
            map.OnFloor = true;
            map.LevelCount = 14;
            plot.Axes.SetLimitsX(-3, 3);
            plot.Axes.SetLimitsY(-3, 3);
            plot.Axes.SetLimitsZ(-16, 9);
        }

        [Recipe("Contour lines alone", "Without a surface, each line at its own height; the levels are given here.")]
        public static void ContourLines(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            double[] xs = SampleData.Linspace(-3, 3, 90), ys = SampleData.Linspace(-3, 3, 90);
            var zs = new double[xs.Length, ys.Length];
            for (int i = 0; i < xs.Length; i++)
                for (int j = 0; j < ys.Length; j++) zs[i, j] = SampleData.Peaks(xs[i], ys[j]);

            Contour3D contour = plot.Add.Contour(xs, ys, zs, new double[] { -6, -5, -4, -3, -2, -1, -0.2, 0.2, 1, 2, 3, 4, 5, 6, 7, 8 });
            contour.LineStyle.Width = 2;
        }

        // a field on a 3D grid: two charges of the same sign
        private static double[,,] Potential(double[] xs, double[] ys, double[] zs)
        {
            var v = new double[xs.Length, ys.Length, zs.Length];
            for (int i = 0; i < xs.Length; i++)
                for (int j = 0; j < ys.Length; j++)
                    for (int k = 0; k < zs.Length; k++)
                    {
                        double r2 = ys[j] * ys[j] + zs[k] * zs[k];
                        v[i, j, k] = 1 / Math.Sqrt((xs[i] - 1) * (xs[i] - 1) + r2 + 0.01) + 1 / Math.Sqrt((xs[i] + 1) * (xs[i] + 1) + r2 + 0.01);
                    }
            return v;
        }

        [Recipe("Isosurfaces", "Add.Isosurface finds the surface where a field on a 3D grid, values[i, j, k], has one value. Translucent ones show those inside. Level can be changed at any time.")]
        public static void Isosurfaces(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            double[] xs = SampleData.Linspace(-2.5, 2.5, 50), ys = SampleData.Linspace(-1.6, 1.6, 32), zs = SampleData.Linspace(-1.6, 1.6, 32);
            double[,,] potential = Potential(xs, ys, zs);

            Isosurface3D outer = plot.Add.Isosurface(xs, ys, zs, potential, 1.5, new Color(70, 130, 220));
            outer.Opacity = 0.35f;
            plot.Add.Isosurface(xs, ys, zs, potential, 2.6, new Color(230, 90, 60));
            plot.Axes.EqualScale = true;
        }

        [Recipe("Slices of a volume", "Add.Slice cuts the field with a plane perpendicular to an axis and colors it by the value there. Slices of the same field share the color range; Position moves one.")]
        public static void Slices(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            double[] xs = SampleData.Linspace(-2.5, 2.5, 50), ys = SampleData.Linspace(-1.6, 1.6, 32), zs = SampleData.Linspace(-1.6, 1.6, 32);
            double[,,] potential = Potential(xs, ys, zs);

            Slice3D slice = plot.Add.Slice(xs, ys, zs, potential, AxisDimension.Y, 0.2);
            plot.Add.Slice(xs, ys, zs, potential, AxisDimension.Z, -1.6);
            plot.Add.Slice(xs, ys, zs, potential, AxisDimension.X, -1);
            plot.Add.Colorbar(slice, "potential");
            plot.Axes.EqualScale = true;
        }

        [Recipe("Vector field", "Add.VectorField draws an arrow from each point along a vector, colored by its length. Their heads face the camera from every side.")]
        public static void VectorField(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var origins = new List<Coordinates3D>();
            var vectors = new List<Coordinates3D>();
            for (double z = 0; z <= 2; z += 1)
                for (double x = -2; x <= 2; x += 0.5)
                    for (double y = -2; y <= 2; y += 0.5)
                    {
                        double turn = Math.Exp(-(x * x + y * y) / 3);   // a vortex that rises in the middle
                        origins.Add(new Coordinates3D(x, y, z));
                        vectors.Add(new Coordinates3D(-y * turn, x * turn, turn));
                    }

            VectorField3D field = plot.Add.VectorField(origins.ToArray(), vectors.ToArray());
            field.Scale = 0.4;
            plot.Add.Colorbar(field, "speed");
        }

        [Recipe("Arrows of the same size", "With SizeMode = Pixels the arrows keep their length on screen at any zoom, and only the color tells the magnitude.")]
        public static void VectorFieldPixels(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            Surface3D surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 60, 60);
            surface.SolidColor = new Color(225, 228, 235);

            var origins = new List<Coordinates3D>();
            var slopes = new List<Coordinates3D>();
            const double h = 1e-3;
            for (double x = -2.75; x < 3; x += 0.5)
                for (double y = -2.75; y < 3; y += 0.5)
                {
                    double z = SampleData.Peaks(x, y), dx = (SampleData.Peaks(x + h, y) - z) / h, dy = (SampleData.Peaks(x, y + h) - z) / h;
                    origins.Add(new Coordinates3D(x, y, z + 0.1));
                    slopes.Add(new Coordinates3D(dx, dy, dx * dx + dy * dy));   // uphill
                }

            VectorField3D field = plot.Add.VectorField(origins.ToArray(), slopes.ToArray());
            field.SizeMode = ArrowSizing.Pixels;
            field.ArrowLength = 22;
        }

        [Recipe("Bars from a table", "Add.Bars draws a table of heights, one bar per value, colored by height. A bar can be selected and highlighted: here one is.")]
        public static void Bars(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var heights = new double[8, 6];
            for (int i = 0; i < 8; i++)
                for (int j = 0; j < 6; j++) heights[i, j] = 5 + 4 * Math.Sin(i * 0.8) * Math.Cos(j * 0.9);

            Bars3D bars = plot.Add.Bars(heights);
            bars.IsSelectionEnabled = true;
            bars.Select(new HitTestResult(bars, 18, new Coordinates3D(), 0), false);
            plot.Add.Colorbar(bars);
        }

        [Recipe("Bars in series", "Each call of Add.Bars is a series, with its own color, width and legend entry.")]
        public static void BarSeries(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            double[] xs = { 1, 2, 3, 4, 5 };
            string[] names = { "north", "south", "west" };
            for (int s = 0; s < 3; s++)
            {
                double[] ys = Array.ConvertAll(xs, x => (double)s);
                Bars3D series = plot.Add.Bars(xs, ys, Array.ConvertAll(xs, x => 2 + s + Math.Sin(x + s) + x * 0.6));
                series.SolidColor = plot.Add.GetNextSolidColor();
                series.WidthY = 0.5;
                series.LegendText = names[s];
            }
            plot.Legend.IsVisible = true;
        }
    }
}
