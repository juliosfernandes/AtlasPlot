using System;
using System.Collections.Generic;
using System.Numerics;
using AtlasPlot.Plot3D.Extensibility;
using AtlasPlot.Plot3D.Rendering;
using AtlasPlot.Plot3D.TickGenerators;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;
using CoordinateRange = ScottPlot.CoordinateRange;
using IColormap = ScottPlot.IColormap;
using LineStyle = ScottPlot.LineStyle;
using LegendItem = ScottPlot.LegendItem;

namespace AtlasPlot.Plot3D.Plottables
{
    /// <summary>
    /// The surface where a field on a grid has one value: values[i, j, k] at (xs[i], ys[j], zs[k]). A mesh of triangles with
    /// the look of any surface: a color, lighting, <see cref="SurfaceBase3D.Opacity"/>. Change <see cref="Level"/> to see another
    /// value. The axes keep the limits of the whole grid. NaN values leave holes.
    /// </summary>
    public class Isosurface3D : TriSurface3D
    {
        private double[] gridXs, gridYs, gridZs;
        private double[,,] values;
        private double level;

        /// <summary>The surface where <paramref name="values"/> equals <paramref name="level"/>.</summary>
        public Isosurface3D(double[] xs, double[] ys, double[] zs, double[,,] values, double level)
            : base(new double[0], new double[0], new double[0], new int[0])
        {
            this.level = level;
            ShowEdges = false;
            SetVolume(xs, ys, zs, values);
        }

        /// <summary>Replaces the grid and its values (the arrays are used, not copied); after changing them in place, call it again.</summary>
        public void SetVolume(double[] xs, double[] ys, double[] zs, double[,,] values)
        {
            CheckVolume(xs, ys, zs, values);
            gridXs = xs; gridYs = ys; gridZs = zs;
            this.values = values;
            March();
        }

        /// <summary>The value of the field on the surface.</summary>
        public double Level
        {
            get { return level; }
            set { if (level != value) { level = value; March(); } }
        }

        /// <summary>The values of the grid: Values[i, j, k] at the i-th X, the j-th Y and the k-th Z.</summary>
        public double[,,] Values { get { return values; } }

        internal static void CheckVolume(double[] xs, double[] ys, double[] zs, double[,,] values)
        {
            if (xs == null || ys == null || zs == null || values == null) throw new ArgumentNullException();
            if (values.GetLength(0) != xs.Length || values.GetLength(1) != ys.Length || values.GetLength(2) != zs.Length)
                throw new ArgumentException("values must be [xs.Length, ys.Length, zs.Length]");
            if (xs.Length < 2 || ys.Length < 2 || zs.Length < 2) throw new ArgumentException("At least a 2x2x2 grid is required");
        }

        internal static AxisLimits3D LimitsOf(double[] xs, double[] ys, double[] zs)
        {
            var limits = AxisLimits3D.NoLimits;
            int n = Math.Max(xs.Length, Math.Max(ys.Length, zs.Length));
            for (int i = 0; i < n; i++) limits = limits.Expanded(xs[Math.Min(i, xs.Length - 1)], ys[Math.Min(i, ys.Length - 1)], zs[Math.Min(i, zs.Length - 1)]);
            return limits;
        }

        /// <inheritdoc/>
        public override AxisLimits3D GetAxisLimits()
        {
            return gridXs == null ? AxisLimits3D.NoLimits : ToAxes(LimitsOf(gridXs, gridYs, gridZs));
        }

        // Each cell is cut into six tetrahedra around its diagonal from corner 0 to corner 7 (bits: x, y, z); neighbors cut the face
        // they share the same way, so the surface has no cracks, and a tetrahedron has no ambiguous case.
        private static readonly int[,] Tetrahedra = { { 0, 1, 3, 7 }, { 0, 3, 2, 7 }, { 0, 2, 6, 7 }, { 0, 6, 4, 7 }, { 0, 4, 5, 7 }, { 0, 5, 1, 7 } };

        private void March()
        {
            int nx = gridXs.Length, ny = gridYs.Length, nz = gridZs.Length;
            var vertices = new Dictionary<long, int>();   // by the edge of the grid they are on
            var px = new List<double>(); var py = new List<double>(); var pz = new List<double>();
            var gx = new List<double>(); var gy = new List<double>(); var gz = new List<double>();
            var triangles = new List<int>();
            var corner = new long[8];
            var value = new double[8];

            Func<int, int, int> vertex = (a, b) =>
            {
                long ia = corner[a], ib = corner[b];
                double va = value[a], vb = value[b];
                if (ia > ib) { long s = ia; ia = ib; ib = s; double sv = va; va = vb; vb = sv; }
                int index;
                long key = ia * 8 + (ib - ia == 1 ? 1 : ib - ia == nz ? 2 : ib - ia == nz + 1 ? 3 : ib - ia == (long)ny * nz ? 4
                                   : ib - ia == (long)ny * nz + 1 ? 5 : ib - ia == (long)(ny + 1) * nz ? 6 : 7);
                if (vertices.TryGetValue(key, out index)) return index;
                int i0 = (int)(ia / nz / ny), j0 = (int)(ia / nz % ny), k0 = (int)(ia % nz);
                int i1 = (int)(ib / nz / ny), j1 = (int)(ib / nz % ny), k1 = (int)(ib % nz);
                double t = (level - va) / (vb - va);
                Vector3d g0 = Gradient(i0, j0, k0), g1 = Gradient(i1, j1, k1);
                px.Add(gridXs[i0] + t * (gridXs[i1] - gridXs[i0]));
                py.Add(gridYs[j0] + t * (gridYs[j1] - gridYs[j0]));
                pz.Add(gridZs[k0] + t * (gridZs[k1] - gridZs[k0]));
                Vector3d g = g0 + (g1 - g0) * t;
                gx.Add(g.X); gy.Add(g.Y); gz.Add(g.Z);
                return vertices[key] = px.Count - 1;
            };

            for (int i = 0; i + 1 < nx; i++)
                for (int j = 0; j + 1 < ny; j++)
                    for (int k = 0; k + 1 < nz; k++)
                    {
                        double low = double.PositiveInfinity, high = double.NegativeInfinity, sum = 0;
                        for (int c = 0; c < 8; c++)
                        {
                            double v = values[i + (c & 1), j + ((c >> 1) & 1), k + (c >> 2)];
                            value[c] = v;
                            sum += v;
                            if (v < low) low = v;
                            if (v > high) high = v;
                        }
                        if (!(low < level && high >= level) || double.IsNaN(sum) || double.IsInfinity(sum)) continue;
                        for (int c = 0; c < 8; c++) corner[c] = ((long)(i + (c & 1)) * ny + j + ((c >> 1) & 1)) * nz + k + (c >> 2);
                        for (int t = 0; t < 6; t++)
                        {
                            int a = Tetrahedra[t, 0], b = Tetrahedra[t, 1], c = Tetrahedra[t, 2], d = Tetrahedra[t, 3];
                            int above = (value[a] >= level ? 1 : 0) | (value[b] >= level ? 2 : 0) | (value[c] >= level ? 4 : 0) | (value[d] >= level ? 8 : 0);
                            if (above > 7) above = 15 - above;   // the same cut seen from the other side
                            switch (above)
                            {
                                case 1: Triangle(triangles, vertex(a, b), vertex(a, c), vertex(a, d)); break;
                                case 2: Triangle(triangles, vertex(b, a), vertex(b, c), vertex(b, d)); break;
                                case 4: Triangle(triangles, vertex(c, a), vertex(c, b), vertex(c, d)); break;
                                case 7: Triangle(triangles, vertex(d, a), vertex(d, b), vertex(d, c)); break;
                                case 3: Quad(triangles, vertex(a, c), vertex(a, d), vertex(b, d), vertex(b, c)); break;
                                case 5: Quad(triangles, vertex(a, b), vertex(a, d), vertex(c, d), vertex(c, b)); break;
                                case 6: Quad(triangles, vertex(b, a), vertex(b, d), vertex(c, d), vertex(c, a)); break;
                            }
                        }
                    }

            SetData(px.ToArray(), py.ToArray(), pz.ToArray(), triangles.ToArray());
            SetVertexNormals(gx.ToArray(), gy.ToArray(), gz.ToArray());
        }

        private static void Triangle(List<int> triangles, int a, int b, int c)
        {
            if (a == b || b == c || c == a) return;
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
        }

        private static void Quad(List<int> triangles, int a, int b, int c, int d)
        {
            Triangle(triangles, a, b, c);
            Triangle(triangles, a, c, d);
        }

        private Vector3d Gradient(int i, int j, int k)
        {
            int i0 = Math.Max(i - 1, 0), i1 = Math.Min(i + 1, gridXs.Length - 1), j0 = Math.Max(j - 1, 0), j1 = Math.Min(j + 1, gridYs.Length - 1);
            int k0 = Math.Max(k - 1, 0), k1 = Math.Min(k + 1, gridZs.Length - 1);
            return new Vector3d(Slope(values[i0, j, k], values[i1, j, k], values[i, j, k], gridXs[i0], gridXs[i1], gridXs[i]),
                                Slope(values[i, j0, k], values[i, j1, k], values[i, j, k], gridYs[j0], gridYs[j1], gridYs[j]),
                                Slope(values[i, j, k0], values[i, j, k1], values[i, j, k], gridZs[k0], gridZs[k1], gridZs[k]));
        }

        // central differences, one-sided beside a hole
        private static double Slope(double v0, double v1, double v, double x0, double x1, double x)
        {
            if (double.IsNaN(v0) || double.IsInfinity(v0)) { v0 = v; x0 = x; }
            if (double.IsNaN(v1) || double.IsInfinity(v1)) { v1 = v; x1 = x; }
            return x1 != x0 ? (v1 - v0) / (x1 - x0) : 0;
        }
    }

    /// <summary>
    /// A plane cut through a field on a grid, values[i, j, k] at (xs[i], ys[j], zs[k]), perpendicular to one axis and colored by
    /// the value there. Move it with <see cref="Position"/>. Several slices of a field share their colors, whose range is
    /// that of the whole field. NaN values leave holes.
    /// </summary>
    public class Slice3D : ParametricSurface3D
    {
        private readonly double[] gridXs, gridYs, gridZs;
        private readonly double[,,] values;
        private double position;

        /// <summary>The cut perpendicular to <paramref name="normal"/> at <paramref name="position"/> on that axis.</summary>
        public Slice3D(double[] xs, double[] ys, double[] zs, double[,,] values, AxisDimension normal, double position)
            : base(new double[2, 2], new double[2, 2], new double[2, 2])
        {
            Isosurface3D.CheckVolume(xs, ys, zs, values);
            gridXs = xs; gridYs = ys; gridZs = zs;
            this.values = values;
            Normal = normal;
            ShowEdges = false;
            IsLit = false;   // colors to be read against a colorbar
            var range = CoordinateRange.NoLimits;
            foreach (double v in values) range = range.Including(v);
            ColormapRange = range;
            this.position = position;
            Cut();
        }

        /// <summary>The axis the cut is perpendicular to.</summary>
        public AxisDimension Normal { get; private set; }

        /// <summary>Where the cut is on that axis; positions outside the grid give the cut at its nearest end.</summary>
        public double Position
        {
            get { return position; }
            set { if (position != value) { position = value; Cut(); } }
        }

        /// <summary>Cuts the field again: call it after changing its values in place.</summary>
        public void Update() { Cut(); }

        /// <inheritdoc/>
        public override AxisLimits3D GetAxisLimits()
        {
            return gridXs == null ? AxisLimits3D.NoLimits : ToAxes(Isosurface3D.LimitsOf(gridXs, gridYs, gridZs));
        }

        private void Cut()
        {
            double[] along = Normal == AxisDimension.X ? gridXs : Normal == AxisDimension.Y ? gridYs : gridZs;
            double[] us = Normal == AxisDimension.X ? gridYs : gridXs, ws = Normal == AxisDimension.Z ? gridYs : gridZs;
            bool rising = along[along.Length - 1] >= along[0];
            int cell = 0;
            while (cell < along.Length - 2 && (rising ? position > along[cell + 1] : position < along[cell + 1])) cell++;
            double t = along[cell + 1] != along[cell] ? (position - along[cell]) / (along[cell + 1] - along[cell]) : 0;
            t = Math.Max(0, Math.Min(1, t));
            double at = along[cell] + t * (along[cell + 1] - along[cell]);

            var xs = new double[us.Length, ws.Length];
            var ys = new double[us.Length, ws.Length];
            var zs = new double[us.Length, ws.Length];
            var colors = new double[us.Length, ws.Length];
            for (int i = 0; i < us.Length; i++)
                for (int j = 0; j < ws.Length; j++)
                {
                    double v0 = At(cell, i, j), v = t == 0 ? v0 : t == 1 ? At(cell + 1, i, j) : v0 + t * (At(cell + 1, i, j) - v0);
                    xs[i, j] = Normal == AxisDimension.X ? at : us[i];
                    ys[i, j] = Normal == AxisDimension.Y ? at : Normal == AxisDimension.X ? us[i] : ws[j];
                    zs[i, j] = double.IsNaN(v) || double.IsInfinity(v) ? double.NaN : Normal == AxisDimension.Z ? at : ws[j];
                    colors[i, j] = v;
                }
            SetData(xs, ys, zs);
            ColorValues = colors;
        }

        private double At(int n, int i, int j)
        {
            return Normal == AxisDimension.X ? values[n, i, j] : Normal == AxisDimension.Y ? values[i, n, j] : values[i, j, n];
        }
    }
}
