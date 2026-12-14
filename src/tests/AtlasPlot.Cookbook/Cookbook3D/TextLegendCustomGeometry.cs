using System;
using System.Collections.Generic;
using ScottPlot.Colormaps;
using AtlasPlot.Plot3D;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Alignment = ScottPlot.Alignment;
using Colormap = ScottPlot.Colormap;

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
        [Recipe("Quiver3D: magnetic field of a wire", "A user plottable (arrows colored by |B|) with hit testing, hover and a colorbar, added with plot.Add.Plottable.")]
        public static void WireField(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            // straight wire along z carrying a current (smoothed inside its radius) in a uniform field along x
            const double current = 2 * Math.PI, uniform = 0.25, radius = 0.3;
            var origins = new List<Coordinates3D>();
            var vectors = new List<Coordinates3D>();
            for (double x = -2; x <= 2.001; x += 0.5)
                for (double y = -2; y <= 2.001; y += 0.5)
                    for (double z = 0; z <= 2.001; z += 1)
                    {
                        double k = current / (2 * Math.PI * (x * x + y * y + radius * radius));
                        origins.Add(new Coordinates3D(x, y, z));
                        vectors.Add(new Coordinates3D(-k * y + uniform, k * x, 0));
                    }

            var quiver = plot.Add.Plottable(new Quiver3D(origins.ToArray(), vectors.ToArray()) { Scale = 0.35 });
            quiver.LegendText = "Magnetic field";
            quiver.IsHighlightEnabled = true;

            var wire = plot.Add.ScatterLine(new[] { 0.0, 0.0 }, new[] { 0.0, 0.0 }, new[] { -0.2, 2.2 }, Colors.Red);
            wire.LineWidth = 4;
            wire.LegendText = "Wire";

            plot.Add.Colorbar(quiver, "|B|");
            plot.Axes.ApplyStyle(AxesStyle.Matlab);
            plot.Axes.EqualScale = true;
            plot.Legend.IsVisible = true;
            plot.Legend.Alignment = Alignment.UpperLeft;
            plot.Camera.Azimuth = -35;
            plot.Camera.Elevation = 40;
        }

        /// <summary>
        /// Magnetic field of a long straight wire along z carrying <paramref name="current"/>, on the plane z = 0 (in units
        /// where μ₀ = 1): B = I / (2π r²) (−y, x), |B| = I / (2π r). Points closer than <paramref name="minRadius"/> to the
        /// wire are left out: the field is singular at r = 0.
        /// </summary>
        private static Quiver3D WireField(Plot plot, double current, double minRadius)
        {
            var origins = new List<Coordinates3D>();
            var vectors = new List<Coordinates3D>();
            for (double x = -2; x <= 2.001; x += 0.25)
                for (double y = -2; y <= 2.001; y += 0.25)
                {
                    double r2 = x * x + y * y;
                    if (r2 < minRadius * minRadius) continue;   // no arrows inside the minimum radius
                    double k = current / (2 * Math.PI * r2);
                    origins.Add(new Coordinates3D(x, y, 0));
                    vectors.Add(new Coordinates3D(-k * y, k * x, 0));
                }
            var quiver = plot.Add.Plottable(new Quiver3D(origins.ToArray(), vectors.ToArray()));
            quiver.LegendText = "B";
            quiver.IsHighlightEnabled = true;

            // the excluded core, and the wire
            var circle = new List<double[]>();
            for (int k = 0; k <= 72; k++) { double a = 2 * Math.PI * k / 72; circle.Add(new[] { minRadius * Math.Cos(a), minRadius * Math.Sin(a) }); }
            var core = plot.Add.ScatterLine(circle.ConvertAll(p => p[0]).ToArray(), circle.ConvertAll(p => p[1]).ToArray(), new double[circle.Count], new Color(200, 40, 40));
            core.LineWidth = 1.5f;
            core.LegendText = "min r = " + minRadius.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            var wire = plot.Add.ScatterLine(new[] { 0.0, 0.0 }, new[] { 0.0, 0.0 }, new[] { -0.6, 0.6 }, Colors.Red);
            wire.LineWidth = 4;
            wire.LegendText = "Wire (I = " + current.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ")";

            plot.Add.Colorbar(quiver, "|B|");
            plot.Axes.ApplyStyle(AxesStyle.Matlab);
            plot.Axes.EqualScale = true;
            plot.Axes.SetLimitsZ(-0.6, 0.6);
            plot.Legend.IsVisible = true;
            plot.Legend.Alignment = Alignment.UpperLeft;
            plot.Camera.Azimuth = -30;
            plot.Camera.Elevation = 60;
            return quiver;
        }

        [Recipe("Field of a wire: arrows in pixels", "Quiver3D with SizeMode = Pixels: every arrow is 18 px on screen at any zoom; color shows |B| = I/(2πr). No arrows inside the minimum radius.")]
        public static void FieldPixels(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            Quiver3D quiver = WireField(plot, current: 1.0, minRadius: 0.3);
            quiver.SizeMode = ArrowSizeMode.Pixels;
            quiver.ArrowLengthPx = 18;
        }

        [Recipe("Field of a wire: arrows in model units", "Quiver3D with SizeMode = Data: length = |B| × Scale in plot units (grows with zoom, falls off as 1/r); the minimum radius caps the longest arrow.")]
        public static void FieldData(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            Quiver3D quiver = WireField(plot, current: 1.0, minRadius: 0.3);
            quiver.SizeMode = ArrowSizeMode.Data;
            quiver.Scale = 0.6;   // the longest arrow (at the minimum radius) is |B|max × 0.6 ≈ 0.32 units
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

        [Recipe("Field of a wire: pixels proportional to |B|", "Quiver3D with SizeMode = Pixels and PixelLengthByMagnitude: the strongest arrow is 28 px and the others |B|/|B|max of that, at any zoom.")]
        public static void FieldPixelsByMagnitude(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            Quiver3D quiver = WireField(plot, current: 1.0, minRadius: 0.3);
            quiver.SizeMode = ArrowSizeMode.Pixels;
            quiver.ArrowLengthPx = 28;
            quiver.PixelLengthByMagnitude = true;
        }
    }

    [CookbookCategory(25, "3d-geometry", "3D: Geometry", "Geometry with preserved scale (EqualScale + Cube), without axes: models read from STL files, meshes, and surfaces colored by a scalar field.")]
    public static class Geometry
    {
        [Recipe("Models from STL files", "plot.Add.Stl reads an STL file (binary or text) into a TriSurface3D: flat-shaded faces of one color. Here the body and the wheels of a race car (Kenney's Car Kit, CC0) are two files.")]
        public static void StlModel(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            plot.Add.Stl(SampleData.AssetFile("race-car-body.stl"), new Color(214, 39, 40));
            plot.Add.Stl(SampleData.AssetFile("race-car-wheels.stl"), new Color(45, 45, 50));

            plot.Axes.Frameless();
            plot.Axes.EqualScale = true;
            plot.Axes.FillMode = AxesFillMode.Cube;
            plot.Camera.Azimuth = -130;
            plot.Camera.Elevation = 22;
        }

        [Recipe("Ground colored by its slope", "A ParametricSurface grid with ColorValues: the hill under Interlagos colored by the steepness of its slope, with the track in black, height stretched four times (AxisScale).")]
        public static void SlopeColors(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            double[] xs = SampleData.Linspace(RaceCircuit.XMin, RaceCircuit.XMax, 60);
            double[] ys = SampleData.Linspace(RaceCircuit.YMin, RaceCircuit.YMax, 80);
            var gx = new double[xs.Length, ys.Length];
            var gy = new double[xs.Length, ys.Length];
            var zs = new double[xs.Length, ys.Length];
            var slope = new double[xs.Length, ys.Length];
            for (int i = 0; i < xs.Length; i++)
                for (int j = 0; j < ys.Length; j++)
                {
                    double x = xs[i], y = ys[j], h = 1;
                    gx[i, j] = x;
                    gy[i, j] = y;
                    zs[i, j] = RaceCircuit.Elevation(x, y);
                    double dx = (RaceCircuit.Elevation(x + h, y) - RaceCircuit.Elevation(x - h, y)) / (2 * h);
                    double dy = (RaceCircuit.Elevation(x, y + h) - RaceCircuit.Elevation(x, y - h)) / (2 * h);
                    slope[i, j] = 100 * Math.Sqrt(dx * dx + dy * dy);   // percent
                }
            var ground = plot.Add.ParametricSurface(gx, gy, zs);
            ground.ColorValues = slope;
            ground.Colormap = new Viridis();
            ground.ShowEdges = false;
            plot.Add.Colorbar(ground, "Slope (%)");

            RaceCircuit circuit = RaceCircuit.Interlagos();
            var track = plot.Add.Scatter(circuit.X, circuit.Y, circuit.Z, Colors.Black);
            track.MarkerSize = 0;
            track.LineWidth = 2;

            plot.Axes.Frameless();
            plot.Axes.EqualScale = true;
            plot.Axes.FillMode = AxesFillMode.Cube;
            plot.Axes.AxisScale = new System.Numerics.Vector3(1, 1, 4);
            plot.Camera.Azimuth = -20;
            plot.Camera.Elevation = 35;
        }

        [Recipe("Body with its mesh", "A 4 × 1 × 0.5 ellipsoid with the edges of its mesh and a reference sphere: scale is preserved.")]
        public static void MeshBody(Figure figure)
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
