using System;
using System.Numerics;
using AtlasPlot.Plot3D.Plottables;
using Color = ScottPlot.Color;
using Alignment = ScottPlot.Alignment;
using IPalette = ScottPlot.IPalette;
using Palette = ScottPlot.Palette;

namespace AtlasPlot.Plot3D
{
    /// <summary>
    /// <c>plot.Add</c>: factory methods that create plottables, give them the next palette color and
    /// add them to the plot (like ScottPlot's PlottableAdder). Their axes are left null so the
    /// ReplaceNullAxesWithDefaults action assigns the default axes.
    /// </summary>
    public class PlottableAdder
    {
        private readonly Plot plot;
        private int nextColorIndex;

        internal PlottableAdder(Plot plot)
        {
            this.plot = plot;
        }

        /// <summary>Colors given to new plottables in turn (lines, markers, solid surfaces). Default: <see cref="AtlasPalette"/>.</summary>
        public IPalette Palette { get; set; } = AtlasPalette.ForNewPlot();

        /// <summary>The next palette color (each call advances to the following one).</summary>
        public Color GetNextColor()
        {
            Color c = Palette.GetColor(nextColorIndex);
            nextColorIndex++;
            return c;
        }

        /// <summary>
        /// The next palette color for a lit solid (<c>SolidColor</c>). It passes over the first color of
        /// <see cref="AtlasPalette"/>, too dark (or too light) for the light to show the shape.
        /// </summary>
        public Color GetNextSolidColor()
        {
            if (Palette is AtlasPalette && nextColorIndex % Palette.Colors.Length == 0) nextColorIndex++;
            return GetNextColor();
        }

        /// <summary>Adds an existing plottable.</summary>
        public T Plottable<T>(T plottable) where T : IPlottable3D
        {
            lock (plot.Sync)
            {
                plot.PlottableList.Add(plottable);
            }
            plot.OnPlottablesChanged(plottable);
            return plottable;
        }

        /// <summary>Adds a 3D scatter of points and lines through them; <paramref name="color"/> null takes the palette's next color.</summary>
        public Scatter3D Scatter(double[] xs, double[] ys, double[] zs, Color? color = null)
        {
            var scatter = new Scatter3D(xs, ys, zs) { Color = color ?? GetNextColor() };
            return Plottable(scatter);
        }

        /// <summary>Adds a 3D scatter of <paramref name="points"/>, with a line through them.</summary>
        public Scatter3D Scatter(Coordinates3D[] points, Color? color = null)
        {
            var xs = new double[points.Length];
            var ys = new double[points.Length];
            var zs = new double[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                xs[i] = points[i].X; ys[i] = points[i].Y; zs[i] = points[i].Z;
            }
            return Scatter(xs, ys, zs, color);
        }

        /// <summary>Markers only (no connecting line).</summary>
        public Scatter3D ScatterPoints(double[] xs, double[] ys, double[] zs, Color? color = null)
        {
            var scatter = Scatter(xs, ys, zs, color);
            scatter.LineWidth = 0;
            return scatter;
        }

        /// <summary>Connecting line only (no markers).</summary>
        public Scatter3D ScatterLine(double[] xs, double[] ys, double[] zs, Color? color = null)
        {
            var scatter = Scatter(xs, ys, zs, color);
            scatter.MarkerSize = 0;
            return scatter;
        }

        /// <summary>
        /// Points drawn the way their layout calls for: a grid surface if they form a complete rectangular grid (in
        /// any order), a Delaunay surface if they are scattered samples of z = f(x, y), otherwise a line through them
        /// in order. See <see cref="AutoPlot3D.Kind"/> and <see cref="AutoPlot3D.Reason"/>.
        /// </summary>
        public AutoPlot3D Auto(double[] xs, double[] ys, double[] zs)
        {
            return Plottable(new AutoPlot3D(xs, ys, zs) { LineColor = GetNextColor() });
        }

        /// <summary>Surface on a grid: zs[i, j] is the height at (xs[i], ys[j]).</summary>
        public Surface3D Surface(double[] xs, double[] ys, double[,] zs)
        {
            return Plottable(new Surface3D(xs, ys, zs));
        }

        /// <summary>
        /// Surface through scattered samples (irregular grid). Without <paramref name="triangles"/> the XY positions
        /// are triangulated with Delaunay.
        /// </summary>
        public TriSurface3D TriSurface(double[] xs, double[] ys, double[] zs, int[] triangles = null)
        {
            return Plottable(new TriSurface3D(xs, ys, zs, triangles));
        }

        /// <summary>Surface from nu × nv matrices of X, Y and Z (can fold or close, e.g. spheres).</summary>
        public ParametricSurface3D ParametricSurface(double[,] xs, double[,] ys, double[,] zs)
        {
            return Plottable(new ParametricSurface3D(xs, ys, zs));
        }

        /// <summary>Samples a parametric surface p(u, v) on an nu × nv grid.</summary>
        public ParametricSurface3D ParametricSurface(Func<double, double, Coordinates3D> p,
            double uMin, double uMax, double vMin, double vMax, int nu = 40, int nv = 40)
        {
            if (nu < 2 || nv < 2) throw new ArgumentException("nu and nv must be at least 2");
            var xs = new double[nu, nv];
            var ys = new double[nu, nv];
            var zs = new double[nu, nv];
            for (int i = 0; i < nu; i++)
            {
                double u = uMin + (uMax - uMin) * i / (nu - 1);
                for (int j = 0; j < nv; j++)
                {
                    double v = vMin + (vMax - vMin) * j / (nv - 1);
                    Coordinates3D c = p(u, v);
                    xs[i, j] = c.X; ys[i, j] = c.Y; zs[i, j] = c.Z;
                }
            }
            return ParametricSurface(xs, ys, zs);
        }

        /// <summary>Sphere made of <paramref name="longitudes"/> × <paramref name="latitudes"/> quads.</summary>
        public ParametricSurface3D Sphere(Coordinates3D center, double radius, int longitudes = 24, int latitudes = 16)
        {
            return ParametricSurface((u, v) => new Coordinates3D(
                    center.X + radius * Math.Sin(v) * Math.Cos(u),
                    center.Y + radius * Math.Sin(v) * Math.Sin(u),
                    center.Z + radius * Math.Cos(v)),
                0, 2 * Math.PI, 0, Math.PI, longitudes + 1, latitudes + 1);
        }

        /// <summary>
        /// Closed cylinder along Z, standing on <paramref name="baseCenter"/>: the side and both caps in one surface
        /// of <paramref name="segments"/> quads around.
        /// </summary>
        public ParametricSurface3D Cylinder(Coordinates3D baseCenter, double radius, double height, int segments = 32)
        {
            // v runs over the bottom cap (0..1, from the axis out), the side (1..2) and the top cap (2..3, back in)
            return ParametricSurface((u, v) =>
                {
                    double r = v <= 1 ? radius * v : v <= 2 ? radius : radius * (3 - v);
                    double z = v <= 1 ? 0 : v <= 2 ? height * (v - 1) : height;
                    return new Coordinates3D(baseCenter.X + r * Math.Cos(u), baseCenter.Y + r * Math.Sin(u), baseCenter.Z + z);
                },
                0, 2 * Math.PI, 0, 3, segments + 1, 7);
        }

        /// <summary>
        /// Contour lines of zs[i, j] over (xs[i], ys[j]), each at its height, at the given <paramref name="levels"/> or at round
        /// values. Set <see cref="Contour3D.OnFloor"/> to draw them on the floor of the axes, as a map.
        /// </summary>
        public Contour3D Contour(double[] xs, double[] ys, double[,] zs, double[] levels = null)
        {
            return Plottable(new Contour3D(xs, ys, zs, levels));
        }

        /// <summary>The surface where values[i, j, k], at (xs[i], ys[j], zs[k]), equals <paramref name="level"/>.</summary>
        public Isosurface3D Isosurface(double[] xs, double[] ys, double[] zs, double[,,] values, double level, Color? color = null)
        {
            return Plottable(new Isosurface3D(xs, ys, zs, values, level) { SolidColor = color ?? GetNextSolidColor() });
        }

        /// <summary>
        /// A plane cut through values[i, j, k], at (xs[i], ys[j], zs[k]): perpendicular to the axis <paramref name="normal"/>, at
        /// <paramref name="position"/> on it, colored by the value.
        /// </summary>
        public Slice3D Slice(double[] xs, double[] ys, double[] zs, double[,,] values, AxisDimension normal, double position)
        {
            return Plottable(new Slice3D(xs, ys, zs, values, normal, position));
        }

        /// <summary>Upright bars centered at (xs[i], ys[i]), from zero to heights[i], colored by height.</summary>
        public Bars3D Bars(double[] xs, double[] ys, double[] heights)
        {
            return Plottable(new Bars3D(xs, ys, heights));
        }

        /// <summary>Upright bars for a table: heights[i, j] at X = i, Y = j.</summary>
        public Bars3D Bars(double[,] heights)
        {
            int rows = heights.GetLength(0), columns = heights.GetLength(1);
            var xs = new double[rows * columns];
            var ys = new double[rows * columns];
            var hs = new double[rows * columns];
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < columns; j++)
                {
                    int k = i * columns + j;
                    xs[k] = i; ys[k] = j; hs[k] = heights[i, j];
                }
            return Bars(xs, ys, hs);
        }

        /// <summary>An arrow from each of <paramref name="origins"/> along the vector of the same index, colored by its magnitude.</summary>
        public VectorField3D VectorField(Coordinates3D[] origins, Coordinates3D[] vectors)
        {
            return Plottable(new VectorField3D(origins, vectors));
        }

        /// <summary>MATLAB-style colorbar for a plottable with a colormap (surfaces, colormapped scatters).</summary>
        public Plottables.Colorbar Colorbar(IHasColorAxis source, string label = null)
        {
            var colorbar = new Plottables.Colorbar(source);
            if (label != null) colorbar.Label.Text = label;
            return Plottable(colorbar);
        }

        /// <summary>Text in screen coordinates, anchored to a corner or edge of the canvas (like ScottPlot's Annotation).</summary>
        public Plottables.Annotation Annotation(string text, Alignment alignment = Alignment.UpperLeft)
        {
            return Plottable(new Plottables.Annotation(text, alignment));
        }

        /// <summary>Text at a point in data coordinates, always facing the screen, sized in pixels.</summary>
        public Text3D Text(string text, double x, double y, double z)
        {
            return Plottable(new Text3D(text, new Coordinates3D(x, y, z)));
        }

        /// <summary>
        /// Text lying in a 3D plane: starts at <paramref name="origin"/>, reads along <paramref name="right"/>, glyphs
        /// point along <paramref name="up"/>, em height <paramref name="height"/> data units.
        /// </summary>
        public PlaneText3D PlaneText(string text, Coordinates3D origin, Vector3d right, Vector3d up, double height)
        {
            return Plottable(new PlaneText3D(text, origin, right, up, height));
        }

        /// <summary>
        /// Surface z = f(x, y) from a text expression, e.g. <c>Expression("sinc(sqrt(x^2 + y^2))", -15, 15, -15, 15)</c>
        /// (syntax in <see cref="Expressions.AlgebraicParser"/>). The expression and domain stay editable.
        /// </summary>
        public ExpressionSurface3D Expression(string expression, double xMin, double xMax, double yMin, double yMax, int resolution = 80)
        {
            return Plottable(new ExpressionSurface3D(expression, xMin, xMax, yMin, yMax, resolution));
        }

        /// <summary>Adds the surface z = <paramref name="f"/>(x, y) sampled on an <paramref name="nx"/> × <paramref name="ny"/> grid.</summary>
        public Surface3D Function(Func<double, double, double> f, double xMin, double xMax, double yMin, double yMax,
                                  int nx = 60, int ny = 60)
        {
            if (nx < 2 || ny < 2) throw new ArgumentException("nx and ny must be at least 2");
            var xs = new double[nx];
            var ys = new double[ny];
            var zs = new double[nx, ny];
            for (int i = 0; i < nx; i++) xs[i] = xMin + (xMax - xMin) * i / (nx - 1);
            for (int j = 0; j < ny; j++) ys[j] = yMin + (yMax - yMin) * j / (ny - 1);
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < ny; j++)
                    zs[i, j] = f(xs[i], ys[j]);
            return Surface(xs, ys, zs);
        }

        /// <summary>
        /// Adds the triangles of an STL file (binary or text) as a solid mesh: flat-shaded faces of one color (the next
        /// palette color when <paramref name="color"/> is null), no edges. The coordinates are those of the file; place,
        /// turn and scale the model with its <see cref="Plottable3DBase.Transform"/>.
        /// </summary>
        public TriSurface3D Stl(string path, Color? color = null)
        {
            using (var stream = System.IO.File.OpenRead(path))
                return Stl(stream, color);
        }

        /// <summary>Adds the triangles of an STL model read from <paramref name="stream"/> (binary or text): see <see cref="Stl(string, Color?)"/>.</summary>
        public TriSurface3D Stl(System.IO.Stream stream, Color? color = null)
        {
            StlModel model = StlModel.Read(stream);
            var surface = new TriSurface3D(model.Xs, model.Ys, model.Zs, model.Triangles)
            {
                SolidColor = color ?? GetNextSolidColor(),
                ShowEdges = false,
            };
            return Plottable(surface);
        }
    }
}
