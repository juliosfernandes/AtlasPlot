using System;
using System.Collections.Generic;
using AtlasPlot.Plot3D.Colormaps;
using AtlasPlot.Plot3D;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(20, "3d-text", "3D: Text", "A title, annotations in screen coordinates, labels pinned to 3D points, and text lying on planes.")]
    public static class TextRecipes
    {
        [Recipe("Title and corner annotations", "plot.Title and plot.Add.Annotation: positioned in pixels, aligned to a corner or an edge.")]
        public static void Annotations(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
            plot.Title("Plot title");
            plot.Add.Annotation("Upper left corner", Alignment.UpperLeft);
            var note = plot.Add.Annotation("max = 8.1 at (0, 1.6)", Alignment.LowerRight);
            note.FontColor = Colors.Red;
        }

        [Recipe("Labels on 3D points", "plot.Add.Text: the text follows the point on screen, with an optional marker.")]
        public static void PointLabels(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
            plot.Add.Text("Peak", 0, 1.58, 8.1);
            plot.Add.Text("Valley", 0.23, -1.63, -6.5);
            var saddle = plot.Add.Text("Saddle", -0.46, -0.63, 1.0);
            saddle.FontColor = new Color(214, 39, 40);
        }

        [Recipe("Text on 3D planes", "plot.Add.PlaneText: the text is drawn on the given plane (right and up directions) and rotates with the scene.")]
        public static void PlaneText(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
            plot.Add.PlaneText("XY plane (z = -7)", new Coordinates3D(-2.8, -2.5, -7), new Vector3d(1, 0, 0), new Vector3d(0, 1, 0), 0.5);
            plot.Add.PlaneText("YZ plane (x = -3)", new Coordinates3D(-3, -2.5, 3), new Vector3d(0, 1, 0), new Vector3d(0, 0, 1), 1.2);
        }

        [Recipe("Multi-line text", "Line breaks (\\n) work in every text: annotations, point labels and text on planes. Lines are aligned like the block (left, centered or right); TextLayout.LineSpacing sets the distance between them.")]
        public static void MultiLine(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
            plot.Title("MATLAB peaks\nz = 3(1 - x)² e^(-x² - (y+1)²) - ...");
            plot.Add.Annotation("Grid: 40 × 40\nRange: x, y in [-3, 3]\nColormap: Viridis", Alignment.UpperLeft);
            var stats = plot.Add.Annotation("max = 8.1\nmin = -6.5", Alignment.LowerRight);
            stats.FontColor = new Color(214, 39, 40);
            plot.Add.Text("Peak\n(0, 1.58, 8.1)", 0, 1.58, 8.1);
            plot.Add.PlaneText("floor\nz = -7", new Coordinates3D(-2.8, -2.5, -7), new Vector3d(1, 0, 0), new Vector3d(0, 1, 0), 0.5);
        }
    }

    [CookbookCategory(21, "3d-legend-colorbar", "3D: Legend and colorbar", "A legend of the plottables that have a LegendText; a MATLAB-style colorbar for any IHasColorAxis.")]
    public static class LegendAndColorbar
    {
        [Recipe("Legend", "Legend.IsVisible and Legend.Alignment; the entries come from LegendText.")]
        public static void Legend(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var a = plot.Add.Function((x, y) => 0.1 * (x * x + y * y), -3, 3, -3, 3, 25, 25);
            a.SolidColor = new Color(31, 119, 180);
            a.LegendText = "Paraboloid";
            var b = plot.Add.Function((x, y) => 2 + 0.5 * Math.Sin(2 * x), -3, 3, -3, 3, 25, 25);
            b.SolidColor = new Color(255, 127, 14);
            b.Opacity = 0.6f;
            b.LegendText = "Wave (60%)";
            plot.Legend.IsVisible = true;
            plot.Legend.Alignment = Alignment.UpperLeft;
        }

        [Recipe("Colorbar with a title", "plot.Add.Colorbar(source, title): as tall as the plot area; reserves room on the right.")]
        public static void Colorbar(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 50, 50);
            surface.Colormap = new Jet();
            plot.Add.Colorbar(surface, "Pressure [kPa]");
            plot.Axes.ApplyStyle(AxesStyle.Matlab);
        }

        [Recipe("Colorbar for a line", "A Scatter3D with a colormap can also feed a colorbar.")]
        public static void ColorbarForLine(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            double[] xs, ys, zs;
            SampleData.Lorenz(6000, 0.005, out xs, out ys, out zs);
            var line = plot.Add.ScatterLine(xs, ys, zs);
            line.Colormap = new Jet();
            plot.Add.Colorbar(line, "z");
        }
    }

    [CookbookCategory(23, "3d-custom", "3D: Custom plottables", "How to create a new plottable by deriving from Plottable3DBase. The full Quiver3D source is in src/tests/AtlasPlot.Cookbook/Examples3D/Quiver3D.cs.")]
    public static class CustomPlottables
    {
        [Recipe("Quiver3D: velocity field of a vortex", "A user plottable (arrows colored by |u|) with hit testing, hover and a colorbar, added with plot.Add.Plottable.")]
        public static void VortexQuiver(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            // straight vortex filament along z (regularized core) + uniform flow along x
            const double gamma = 2 * Math.PI, uInf = 0.25, core = 0.3;
            var origins = new List<Coordinates3D>();
            var vectors = new List<Coordinates3D>();
            for (double x = -2; x <= 2.001; x += 0.5)
                for (double y = -2; y <= 2.001; y += 0.5)
                    for (double z = 0; z <= 2.001; z += 1)
                    {
                        double k = gamma / (2 * Math.PI * (x * x + y * y + core * core));
                        origins.Add(new Coordinates3D(x, y, z));
                        vectors.Add(new Coordinates3D(-k * y + uInf, k * x, 0));
                    }

            var quiver = plot.Add.Plottable(new Quiver3D(origins.ToArray(), vectors.ToArray()) { Scale = 0.35 });
            quiver.LegendText = "Velocity";
            quiver.IsHighlightEnabled = true;

            var filament = plot.Add.ScatterLine(new[] { 0.0, 0.0 }, new[] { 0.0, 0.0 }, new[] { -0.2, 2.2 }, Colors.Red);
            filament.LineWidth = 4;
            filament.LegendText = "Filament";

            plot.Add.Colorbar(quiver, "|u|");
            plot.Axes.ApplyStyle(AxesStyle.Matlab);
            plot.Axes.EqualScale = true;
            plot.Legend.IsVisible = true;
            plot.Legend.Alignment = Alignment.UpperLeft;
            plot.Camera.Azimuth = -35;
            plot.Camera.Elevation = 40;
        }

        /// <summary>
        /// Velocity of a straight vortex filament along z (circulation Γ) on the plane z = 0, from the Biot–Savart law:
        /// u = Γ / (2π r²) (−y, x), |u| = Γ / (2π r). Points closer than <paramref name="minRadius"/> to the filament are
        /// left out: the field is singular at r = 0.
        /// </summary>
        private static Quiver3D BiotSavartVortex(Plot plot, double gamma, double minRadius)
        {
            var origins = new List<Coordinates3D>();
            var vectors = new List<Coordinates3D>();
            for (double x = -2; x <= 2.001; x += 0.25)
                for (double y = -2; y <= 2.001; y += 0.25)
                {
                    double r2 = x * x + y * y;
                    if (r2 < minRadius * minRadius) continue;   // no arrows inside the minimum radius
                    double k = gamma / (2 * Math.PI * r2);
                    origins.Add(new Coordinates3D(x, y, 0));
                    vectors.Add(new Coordinates3D(-k * y, k * x, 0));
                }
            var quiver = plot.Add.Plottable(new Quiver3D(origins.ToArray(), vectors.ToArray()));
            quiver.LegendText = "u (Biot–Savart)";
            quiver.IsHighlightEnabled = true;

            // the excluded core, and the filament
            var circle = new List<double[]>();
            for (int k = 0; k <= 72; k++) { double a = 2 * Math.PI * k / 72; circle.Add(new[] { minRadius * Math.Cos(a), minRadius * Math.Sin(a) }); }
            var core = plot.Add.ScatterLine(circle.ConvertAll(p => p[0]).ToArray(), circle.ConvertAll(p => p[1]).ToArray(), new double[circle.Count], new Color(200, 40, 40));
            core.LineWidth = 1.5f;
            core.LegendText = "min r = " + minRadius.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            var filament = plot.Add.ScatterLine(new[] { 0.0, 0.0 }, new[] { 0.0, 0.0 }, new[] { -0.6, 0.6 }, Colors.Red);
            filament.LineWidth = 4;
            filament.LegendText = "Filament (Γ = " + gamma.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ")";

            plot.Add.Colorbar(quiver, "|u|");
            plot.Axes.ApplyStyle(AxesStyle.Matlab);
            plot.Axes.EqualScale = true;
            plot.Axes.SetLimitsZ(-0.6, 0.6);
            plot.Legend.IsVisible = true;
            plot.Legend.Alignment = Alignment.UpperLeft;
            plot.Camera.Azimuth = -30;
            plot.Camera.Elevation = 60;
            return quiver;
        }

        [Recipe("Biot–Savart vortex: arrows in pixels", "Quiver3D with SizeMode = Pixels: every arrow is 18 px on screen at any zoom; color shows |u| = Γ/(2πr). No arrows inside the minimum radius.")]
        public static void BiotSavartPixels(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            Quiver3D quiver = BiotSavartVortex(plot, gamma: 1.0, minRadius: 0.3);
            quiver.SizeMode = ArrowSizeMode.Pixels;
            quiver.ArrowLengthPx = 18;
        }

        [Recipe("Biot–Savart vortex: arrows in model units", "Quiver3D with SizeMode = Data: length = |u| × Scale in plot units (grows with zoom, falls off as 1/r); the minimum radius caps the longest arrow.")]
        public static void BiotSavartData(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            Quiver3D quiver = BiotSavartVortex(plot, gamma: 1.0, minRadius: 0.3);
            quiver.SizeMode = ArrowSizeMode.Data;
            quiver.Scale = 0.6;   // the longest arrow (at the minimum radius) is |u|max × 0.6 ≈ 0.32 units
        }

        [Recipe("5D bubbles: x, y, z, color and size", "Bubble3D (a user plottable): one lit sphere per sample; color shows one value and volume another. Radii are a fraction of the box, so spheres stay round on axes with different units.")]
        public static void Bubbles(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            // synthetic "cities": position (km, km, altitude m), temperature (color) and population (size)
            var random = new Random(7);
            int n = 70;
            var centers = new Coordinates3D[n];
            var temperature = new double[n];
            var population = new double[n];
            for (int i = 0; i < n; i++)
            {
                double x = random.NextDouble() * 400, y = random.NextDouble() * 300;
                double altitude = 200 + 1400 * Math.Exp(-((x - 260) * (x - 260) + (y - 120) * (y - 120)) / 9000.0) + 120 * random.NextDouble();
                centers[i] = new Coordinates3D(x, y, altitude);
                temperature[i] = 30 - altitude / 160 + 2 * random.NextDouble();       // colder up the mountain
                population[i] = Math.Pow(10, 3 + 3 * random.NextDouble());            // 1 thousand to 1 million
            }

            var bubbles = plot.Add.Plottable(new Bubble3D(centers, temperature, population) { Colormap = new Jet() });
            bubbles.LegendText = "Cities (volume proportional to population)";
            bubbles.IsHighlightEnabled = true;
            plot.Add.Colorbar(bubbles, "Temperature [°C]");
            plot.Axes.ApplyStyle(AxesStyle.Matlab);
            plot.Axes.SetLabels("x [km]", "y [km]", "altitude [m]");
            plot.Legend.IsVisible = true;
            plot.Legend.Alignment = Alignment.UpperLeft;
            plot.Camera.Azimuth = -40;
            plot.Camera.Elevation = 25;
        }

        [Recipe("Biot–Savart vortex: pixels proportional to |u|", "Quiver3D with SizeMode = Pixels and PixelLengthByMagnitude: the fastest arrow is 28 px and the others |u|/|u|max of that, at any zoom.")]
        public static void BiotSavartPixelsByMagnitude(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            Quiver3D quiver = BiotSavartVortex(plot, gamma: 1.0, minRadius: 0.3);
            quiver.SizeMode = ArrowSizeMode.Pixels;
            quiver.ArrowLengthPx = 28;
            quiver.PixelLengthByMagnitude = true;
        }
    }

    [CookbookCategory(25, "3d-cfd", "3D: CFD and geometry", "Geometry with preserved scale (EqualScale + Cube), without axes, colored by a scalar field.")]
    public static class Cfd
    {
        [Recipe("NACA 0012 wing with Cp", "A chord × span grid (both half-wings) with ColorValues = Cp; the Cp is illustrative (thin airfoil × elliptic loading).")]
        public static void WingPressure(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            const double span = 3, alpha = 6 * Math.PI / 180;
            const int nu = 81, nv = 81;
            var xs = new double[nu, nv];
            var ys = new double[nu, nv];
            var zs = new double[nu, nv];
            var cp = new double[nu, nv];
            for (int i = 0; i < nu; i++)
            {
                double u = 2 * Math.PI * i / (nu - 1);          // cosine spacing: upper TE → LE → lower TE
                double x = 0.5 * (1 + Math.Cos(u));
                bool upper = u <= Math.PI;
                double yt = 0.6 * (0.2969 * Math.Sqrt(x) - 0.1260 * x - 0.3516 * x * x + 0.2843 * x * x * x - 0.1036 * x * x * x * x);
                for (int j = 0; j < nv; j++)
                {
                    double s = 2.0 * j / (nv - 1) - 1, eta = Math.Abs(s);   // -1 (left tip) .. 1 (right tip)
                    double chord = 1 - 0.45 * eta, sweep = 0.35 * eta;
                    double tip = Math.Sqrt(Math.Max(0, 1 - Math.Pow(eta, 8)));   // closes the tip
                    xs[i, j] = sweep + chord * x;
                    ys[i, j] = span * s;
                    zs[i, j] = (upper ? 1 : -1) * yt * chord * tip;

                    double xc = Math.Max(x, 2e-3);
                    double loading = 4 * alpha * Math.Sqrt((1 - xc) / xc) * Math.Sqrt(Math.Max(0, 1 - eta * eta));
                    double value = -0.5 * yt / 0.06 + (upper ? -0.5 : 0.5) * loading;
                    cp[i, j] = Math.Max(-3, Math.Min(1, value));
                }
            }

            var wing = plot.Add.ParametricSurface(xs, ys, zs);
            wing.ColorValues = cp;
            wing.Colormap = new Jet();
            wing.ShowEdges = false;
            wing.IsHighlightEnabled = true;
            plot.Add.Colorbar(wing, "Cp");
            plot.Title("NACA 0012, α = 6° (illustrative Cp)");
            plot.Axes.Frameless();
            plot.Axes.EqualScale = true;
            plot.Axes.FillMode = AxesFillMode.Cube;
            plot.Camera.Azimuth = -140;
            plot.Camera.Elevation = 28;
        }

        [Recipe("Body with a panel mesh", "A 4 × 1 × 0.5 ellipsoid with its panel edges and a reference sphere: scale is preserved.")]
        public static void PanelBody(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var body = plot.Add.ParametricSurface((u, v) => new Coordinates3D(
                4 * Math.Cos(u) * Math.Sin(v), Math.Sin(u) * Math.Sin(v), 0.5 * Math.Cos(v)),
                0, 2 * Math.PI, 0, Math.PI, 48, 24);
            body.SolidColor = new Color(200, 205, 215);
            body.EdgeLineStyle.Color = new Color(0, 0, 0, 140);

            var sphere = plot.Add.Sphere(new Coordinates3D(0, 2.5, 0), 0.5, 32, 16);
            sphere.SolidColor = new Color(214, 39, 40);
            sphere.ShowEdges = false;

            plot.Axes.Frameless();
            plot.Axes.EqualScale = true;
            plot.Axes.FillMode = AxesFillMode.Cube;
            plot.Camera.Azimuth = -50;
            plot.Camera.Elevation = 25;
        }

        [Recipe("Transparent layers", "An opaque surface plus two translucent ones with edges, depth-sorted every frame.")]
        public static void TransparentLayers(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var bottom = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
            bottom.ShowEdges = false;

            var plane = plot.Add.Function((x, y) => 2 + 0.25 * x, -3, 3, -3, 3, 16, 16);
            plane.SolidColor = new Color(214, 39, 40);
            plane.Opacity = 0.35f;
            plane.ShowEdges = true;
            plane.EdgeLineStyle.Color = new Color(120, 0, 0, 120);
            plane.LegendText = "Plane (35%)";

            var cap = plot.Add.Function((x, y) => 6 - 0.15 * (x * x + y * y), -3, 3, -3, 3, 24, 24);
            cap.SolidColor = new Color(31, 119, 180);
            cap.Opacity = 0.3f;
            cap.ShowEdges = true;
            cap.EdgeLineStyle.Color = new Color(0, 40, 90, 110);
            cap.LegendText = "Paraboloid (30%)";

            plot.Axes.ApplyStyle(AxesStyle.Matlab);
            plot.Legend.IsVisible = true;
            plot.Camera.Elevation = 25;
        }
    }
}
