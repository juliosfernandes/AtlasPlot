using System;
using Plot3D.Plottables;

namespace Plot3D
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

        public Color[] Palette { get; set; } = global::Plot3D.Palette.Category10;

        public Color GetNextColor()
        {
            Color c = Palette[nextColorIndex % Palette.Length];
            nextColorIndex++;
            return c;
        }

        /// <summary>Adds an existing plottable.</summary>
        public T Plottable<T>(T plottable) where T : IPlottable3D
        {
            lock (plot.Sync)
            {
                plot.PlottableList.Add(plottable);
            }
            plot.OnPlottablesChanged();
            return plottable;
        }

        public Scatter3D Scatter(double[] xs, double[] ys, double[] zs, Color? color = null)
        {
            var scatter = new Scatter3D(xs, ys, zs) { Color = color ?? GetNextColor() };
            return Plottable(scatter);
        }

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

        /// <summary>Samples z = f(x, y) on a regular nx × ny grid.</summary>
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
    }
}
