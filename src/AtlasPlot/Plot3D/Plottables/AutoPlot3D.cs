using System;
using System.Collections.Generic;
using System.Linq;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;
using CoordinateRange = ScottPlot.CoordinateRange;
using IColormap = ScottPlot.IColormap;
using Colormap = ScottPlot.Colormap;
using LegendItem = ScottPlot.LegendItem;
using AtlasPlot.Plot3D.Extensibility;

namespace AtlasPlot.Plot3D.Plottables
{
    /// <summary>How <see cref="AutoPlot3D"/> draws its points.</summary>
    public enum AutoPlotKind
    {
        /// <summary>The points form a complete rectangular grid: a <see cref="Surface3D"/>.</summary>
        Grid,

        /// <summary>Scattered samples of a surface z = f(x, y): a Delaunay <see cref="TriSurface3D"/>.</summary>
        Delaunay,

        /// <summary>Anything else (a path, a curve, a cloud that is not a surface): a <see cref="Scatter3D"/> line.</summary>
        ScatterLine,
    }

    /// <summary>
    /// Takes a set of (x, y, z) points and decides how to draw them: a grid surface when the points form a complete
    /// rectangular grid (in any order), a Delaunay surface when they are scattered samples of z = f(x, y), and a line
    /// through the points in their order otherwise. <see cref="Kind"/> tells which was chosen and <see cref="Reason"/>
    /// why; <see cref="RequestedKind"/> forces one. The plottable that actually draws is <see cref="Inner"/>: style it
    /// through <see cref="Surface"/>, <see cref="TriSurface"/> or <see cref="Line"/>, and note that hit tests report
    /// it (not this wrapper) as <see cref="HitTestResult.Plottable"/>.
    /// </summary>
    public class AutoPlot3D : Plottable3DBase, IHitTestable, IOccluder, ITransparent, IHasColorAxis
    {
        private double[] xs, ys, zs;
        private Plottable3DBase inner;
        private bool dirty = true;
        private AutoPlotKind? requested;
        private IColormap colormap = new ScottPlot.Colormaps.Viridis();
        private Color lineColor = Colors.Black;
        private float lineWidth = 2;

        /// <summary>A plot of the points (xs[i], ys[i], zs[i]), drawn as whatever their layout suggests.</summary>
        public AutoPlot3D(double[] xs, double[] ys, double[] zs)
        {
            SetData(xs, ys, zs);
        }

        /// <summary>Replaces the points; the kind is decided again.</summary>
        public void SetData(double[] xs, double[] ys, double[] zs)
        {
            if (xs == null || ys == null || zs == null) throw new ArgumentNullException();
            if (xs.Length != ys.Length || xs.Length != zs.Length) throw new ArgumentException("xs, ys and zs must have the same length");
            this.xs = xs;
            this.ys = ys;
            this.zs = zs;
            Invalidate();
        }

        /// <summary>The X values given.</summary>
        public double[] Xs { get { return xs; } }
        /// <summary>The Y values given.</summary>
        public double[] Ys { get { return ys; } }
        /// <summary>The Z values given.</summary>
        public double[] Zs { get { return zs; } }

        /// <summary>Forces a kind; null (default) decides from the data. A forced Grid that the data cannot form falls back to detection.</summary>
        public AutoPlotKind? RequestedKind
        {
            get { return requested; }
            set { requested = value; Invalidate(); }
        }

        /// <summary>The kind in use.</summary>
        public AutoPlotKind Kind { get { EnsureInner(); return kind; } }
        private AutoPlotKind kind;

        /// <summary>Why <see cref="Kind"/> was chosen, in a short sentence.</summary>
        public string Reason { get { EnsureInner(); return reason; } }
        private string reason = "";

        /// <summary>The plottable that draws: a <see cref="Surface3D"/>, <see cref="TriSurface3D"/> or <see cref="Scatter3D"/>.</summary>
        public Plottable3DBase Inner { get { EnsureInner(); return inner; } }

        /// <summary>The grid surface, when <see cref="Kind"/> is Grid; otherwise null.</summary>
        public Surface3D Surface { get { return Inner as Surface3D; } }

        /// <summary>The Delaunay surface, when <see cref="Kind"/> is Delaunay; otherwise null.</summary>
        public TriSurface3D TriSurface { get { return Inner as TriSurface3D; } }

        /// <summary>The line, when <see cref="Kind"/> is ScatterLine; otherwise null.</summary>
        public Scatter3D Line { get { return Inner as Scatter3D; } }

        /// <summary>Colormap of the surfaces (Grid and Delaunay).</summary>
        public IColormap Colormap
        {
            get { return colormap; }
            set
            {
                colormap = value;
                var surface = inner as Surface3D;
                if (surface != null) surface.Colormap = value;
                var tri = inner as TriSurface3D;
                if (tri != null) tri.Colormap = value;
            }
        }

        /// <summary>Color of the line (ScatterLine).</summary>
        public Color LineColor
        {
            get { return lineColor; }
            set { lineColor = value; var line = inner as Scatter3D; if (line != null) line.LineColor = value; }
        }

        /// <summary>Width of the line in pixels (ScatterLine).</summary>
        public float LineWidth
        {
            get { return lineWidth; }
            set { lineWidth = value; var line = inner as Scatter3D; if (line != null) line.LineWidth = value; }
        }

        /// <inheritdoc/>
        public override void Invalidate()
        {
            dirty = true;
            base.Invalidate();
        }

        /// <inheritdoc/>
        public override IEnumerable<LegendItem> LegendItems
        {
            get
            {
                EnsureInner();
                inner.LegendText = LegendText;
                return inner.LegendItems;
            }
        }

        /// <inheritdoc/>
        public override AxisLimits3D GetAxisLimits()
        {
            EnsureInner();
            Sync();   // the limits depend on the axes: a logarithmic one leaves out what it cannot show
            return inner.GetAxisLimits();
        }

        /// <inheritdoc/>
        protected override void BuildGeometry()
        {
            EnsureInner();
        }

        /// <inheritdoc/>
        public override void Render(RenderPack rp)
        {
            Prepare(rp);
            Sync();
            inner.Render(rp);
        }

        /// <inheritdoc/>
        public HitTestResult HitTest(Pixel pixel, float tolerance)
        {
            EnsureInner();
            Sync();
            var hit = inner as IHitTestable;
            return hit != null ? hit.HitTest(pixel, tolerance) : null;
        }

        /// <inheritdoc/>
        public bool TryGetFrontDepth(Pixel pixel, out double depth)
        {
            EnsureInner();
            Sync();
            var occluder = inner as IOccluder;
            if (occluder != null) return occluder.TryGetFrontDepth(pixel, out depth);
            depth = double.NaN;
            return false;
        }

        /// <inheritdoc/>
        public bool IsTransparent
        {
            get { EnsureInner(); var t = inner as ITransparent; return t != null && t.IsTransparent; }
        }

        /// <inheritdoc/>
        public CoordinateRange GetColorRange()
        {
            EnsureInner();
            var c = inner as IHasColorAxis;
            if (c != null && !(inner is Scatter3D)) return c.GetColorRange();
            double min = double.PositiveInfinity, max = double.NegativeInfinity;
            foreach (double z in zs)
                if (!double.IsNaN(z) && !double.IsInfinity(z)) { min = Math.Min(min, z); max = Math.Max(max, z); }
            return min <= max ? new CoordinateRange(min, max) : new CoordinateRange(0, 1);
        }

        /// <inheritdoc/>
        public override void ReleaseGpuResources()
        {
            if (inner != null) inner.ReleaseGpuResources();
            base.ReleaseGpuResources();
        }

        /// <inheritdoc/>
        protected override Coordinates3D GetElementCoordinates(int index)
        {
            return new Coordinates3D(xs[index], ys[index], zs[index]);
        }

        /// <summary>Passes this wrapper's state (axes, visibility, occlusion, legend) to the inner plottable.</summary>
        private void Sync()
        {
            inner.Axes = Axes;
            inner.Transform = Transform;   // shared: moving this plottable moves what it shows
            inner.IgnoreAxisScale = IgnoreAxisScale;
            inner.IsVisible = IsVisible;
            inner.Occlusion = Occlusion;
            inner.LegendText = LegendText;
            inner.IsHighlightEnabled = IsHighlightEnabled;
        }

        private void EnsureInner()
        {
            if (!dirty && inner != null) return;
            dirty = false;
            Plottable3DBase old = inner;

            Grid grid;
            string why;
            AutoPlotKind detected = Detect(xs, ys, zs, out why, out grid);
            if (requested.HasValue && requested.Value != AutoPlotKind.Grid) { kind = requested.Value; reason = "requested"; }
            else if (requested == AutoPlotKind.Grid && grid != null) { kind = AutoPlotKind.Grid; reason = "requested"; }
            else { kind = detected; reason = why; }

            if (kind == AutoPlotKind.Grid)
                inner = new Surface3D(grid.Xs, grid.Ys, grid.Zs) { Colormap = colormap };
            else if (kind == AutoPlotKind.Delaunay)
            {
                var keep = Enumerable.Range(0, xs.Length).Where(i => IsFinite(zs[i])).ToArray();   // no holes in a triangulation
                inner = new TriSurface3D(keep.Select(i => xs[i]).ToArray(), keep.Select(i => ys[i]).ToArray(),
                    keep.Select(i => zs[i]).ToArray()) { Colormap = colormap };
            }
            else
            {
                var line = new Scatter3D(xs, ys, zs) { LineColor = lineColor, LineWidth = lineWidth, MarkerSize = 0 };
                inner = line;
            }
            if (old != null) old.ReleaseGpuResources();
            if (Axes != null) Sync();
        }

        #region Detection

        /// <summary>A complete rectangular grid: zs[i, j] is the height at (xs[i], ys[j]).</summary>
        internal sealed class Grid
        {
            /// <summary>The grid's X values.</summary>
            public double[] Xs;
            /// <summary>The grid's Y values.</summary>
            public double[] Ys;
            /// <summary>The heights: Zs[i, j] at (Xs[i], Ys[j]).</summary>
            public double[,] Zs;
        }

        /// <summary>Decides how a set of points should be drawn (see <see cref="AutoPlot3D"/>).</summary>
        internal static AutoPlotKind Detect(double[] xs, double[] ys, double[] zs, out string reason, out Grid grid)
        {
            grid = null;
            int n = xs.Length;
            if (n < 3) { reason = "fewer than 3 points"; return AutoPlotKind.ScatterLine; }
            for (int i = 0; i < n; i++)
                if (!IsFinite(xs[i]) || !IsFinite(ys[i])) { reason = "some x or y are not finite"; return AutoPlotKind.ScatterLine; }

            double sx = Span(xs), sy = Span(ys), sz = Span(zs.Where(IsFinite));
            if (sx <= 0 || sy <= 0) { reason = "the points lie on a line in XY"; return AutoPlotKind.ScatterLine; }

            grid = TryGrid(xs, ys, zs, sx, sy);
            if (grid != null) { reason = string.Format("the points form a complete {0} × {1} grid", grid.Xs.Length, grid.Ys.Length); return AutoPlotKind.Grid; }

            // normalized coordinates: every axis spans 1, so distances do not depend on units
            var nx = xs.Select(v => v / sx).ToArray();
            var ny = ys.Select(v => v / sy).ToArray();
            var nz = zs.Select(v => IsFinite(v) ? v / (sz > 0 ? sz : 1) : double.NaN).ToArray();

            if (Collinear(nx, ny)) { reason = "the points lie on a line in XY"; return AutoPlotKind.ScatterLine; }

            var seen = new HashSet<long>();
            for (int i = 0; i < n; i++)
            {
                long key = (long)Math.Round(nx[i] * 1e9) * 2000000011L + (long)Math.Round(ny[i] * 1e9);
                if (!seen.Add(key)) { reason = "some (x, y) positions repeat, so z is not a function of (x, y)"; return AutoPlotKind.ScatterLine; }
            }

            // sample of points for the neighbour statistics (all of them for small sets)
            int samples = Math.Min(n, 300);
            const int K = 8;   // neighbours for the local shape
            var xyRatios = new List<double>();
            var nearest3d = new List<double>();
            var flatness = new List<double>();   // second / first principal variance of the K nearest neighbours
            int adjacent = 0;                    // samples whose nearest neighbour is the previous or next point
            var kd = new double[K];
            var ki = new int[K];
            for (int s = 0; s < samples; s++)
            {
                int i = (int)((long)s * n / samples);
                double bestXY = double.MaxValue, dzAtBestXY = 0;
                int found = 0;
                for (int k = 0; k < n; k++)
                {
                    if (k == i) continue;
                    double dx = nx[k] - nx[i], dy = ny[k] - ny[i];
                    double dxy = dx * dx + dy * dy;
                    double dz = IsFinite(nz[k]) && IsFinite(nz[i]) ? nz[k] - nz[i] : 0;
                    if (dxy < bestXY) { bestXY = dxy; dzAtBestXY = dz; }
                    double d3 = dxy + dz * dz;
                    if (found < K || d3 < kd[found - 1])
                    {
                        int p = found < K ? found++ : K - 1;   // insertion into the sorted K-nearest list
                        while (p > 0 && kd[p - 1] > d3) { kd[p] = kd[p - 1]; ki[p] = ki[p - 1]; p--; }
                        kd[p] = d3;
                        ki[p] = k;
                    }
                }
                if (bestXY > 0) xyRatios.Add(Math.Sqrt(bestXY + dzAtBestXY * dzAtBestXY) / Math.Sqrt(bestXY));
                if (found > 0) nearest3d.Add(Math.Sqrt(kd[0]));
                if (found > 0 && Math.Abs(ki[0] - i) == 1) adjacent++;
                if (found >= 3) flatness.Add(LocalFlatness(nx, ny, nz, i, ki, found));
            }

            // z is a function of (x, y) if points close in XY are also close in 3D (a helix is not: its XY-neighbour
            // is on another turn, far away in z)
            if (Median(xyRatios) > 5) { reason = "z is not a function of (x, y): neighbours in XY are far apart in z"; return AutoPlotKind.ScatterLine; }

            // a path: each point is next to the following one (scattered samples in no particular order are not)
            var consecutive = new List<double>();
            for (int i = 0; i + 1 < n; i++)
            {
                double dx = nx[i + 1] - nx[i], dy = ny[i + 1] - ny[i];
                double dz = IsFinite(nz[i + 1]) && IsFinite(nz[i]) ? nz[i + 1] - nz[i] : 0;
                consecutive.Add(Math.Sqrt(dx * dx + dy * dy + dz * dz));
            }
            // ...and around each point the neighbours line up in one direction (a curve), unlike a surface that is
            // merely listed row by row (a raster: consecutive points are also neighbours, but it spreads in two)
            // A trajectory whose loops pass close to each other (an attractor) may look like a surface locally, but
            // almost every point's nearest neighbour is still the previous or the next one.
            if (adjacent >= 0.8 * samples
                || Median(consecutive) < 2.5 * Median(nearest3d) && Median(flatness) < 0.1)
            {
                reason = "the points follow each other like a path";
                return AutoPlotKind.ScatterLine;
            }

            reason = "scattered samples of a surface z = f(x, y)";
            return AutoPlotKind.Delaunay;
        }

        /// <summary>
        /// λ2 / λ1 of the covariance of point <paramref name="i"/> and its neighbours: near 0 on a curve, around 1 on
        /// a surface.
        /// </summary>
        private static double LocalFlatness(double[] x, double[] y, double[] z, int i, int[] neighbours, int count)
        {
            double mx = x[i], my = y[i], mz = Z(z, i);
            for (int k = 0; k < count; k++) { mx += x[neighbours[k]]; my += y[neighbours[k]]; mz += Z(z, neighbours[k]); }
            int m = count + 1;
            mx /= m; my /= m; mz /= m;
            double cxx = 0, cxy = 0, cxz = 0, cyy = 0, cyz = 0, czz = 0;
            for (int k = -1; k < count; k++)
            {
                int j = k < 0 ? i : neighbours[k];
                double dx = x[j] - mx, dy = y[j] - my, dz = Z(z, j) - mz;
                cxx += dx * dx; cxy += dx * dy; cxz += dx * dz; cyy += dy * dy; cyz += dy * dz; czz += dz * dz;
            }
            // eigenvalues of the symmetric 3×3 matrix (trigonometric method)
            double p1 = cxy * cxy + cxz * cxz + cyz * cyz;
            double q = (cxx + cyy + czz) / 3;
            double p2 = (cxx - q) * (cxx - q) + (cyy - q) * (cyy - q) + (czz - q) * (czz - q) + 2 * p1;
            double p = Math.Sqrt(p2 / 6);
            if (p < 1e-300) return 1;   // isotropic
            double bxx = (cxx - q) / p, byy = (cyy - q) / p, bzz = (czz - q) / p, bxy = cxy / p, bxz = cxz / p, byz = cyz / p;
            double r = (bxx * (byy * bzz - byz * byz) - bxy * (bxy * bzz - byz * bxz) + bxz * (bxy * byz - byy * bxz)) / 2;
            double phi = r <= -1 ? Math.PI / 3 : r >= 1 ? 0 : Math.Acos(r) / 3;
            double l1 = q + 2 * p * Math.Cos(phi);
            double l3 = q + 2 * p * Math.Cos(phi + 2 * Math.PI / 3);
            double l2 = 3 * q - l1 - l3;
            return l1 > 0 ? Math.Max(0, l2) / l1 : 1;
        }

        private static double Z(double[] z, int i) { return IsFinite(z[i]) ? z[i] : 0; }

        private static Grid TryGrid(double[] xs, double[] ys, double[] zs, double sx, double sy)
        {
            double[] ux = Distinct(xs, sx * 1e-6), uy = Distinct(ys, sy * 1e-6);
            int n = xs.Length;
            if (ux.Length < 2 || uy.Length < 2 || ux.Length * (long)uy.Length != n) return null;
            var z = new double[ux.Length, uy.Length];
            var filled = new bool[ux.Length, uy.Length];
            for (int k = 0; k < n; k++)
            {
                int i = Nearest(ux, xs[k]), j = Nearest(uy, ys[k]);
                if (filled[i, j]) return null;
                filled[i, j] = true;
                z[i, j] = zs[k];
            }
            return new Grid { Xs = ux, Ys = uy, Zs = z };
        }

        /// <summary>Sorted distinct values, merging values closer than <paramref name="tolerance"/>.</summary>
        private static double[] Distinct(double[] values, double tolerance)
        {
            var sorted = (double[])values.Clone();
            Array.Sort(sorted);
            var result = new List<double>();
            int start = 0;
            for (int i = 1; i <= sorted.Length; i++)
            {
                if (i < sorted.Length && sorted[i] - sorted[i - 1] <= tolerance) continue;
                double sum = 0;
                for (int k = start; k < i; k++) sum += sorted[k];
                result.Add(sum / (i - start));
                start = i;
            }
            return result.ToArray();
        }

        private static int Nearest(double[] sorted, double v)
        {
            int i = Array.BinarySearch(sorted, v);
            if (i >= 0) return i;
            i = ~i;
            if (i == 0) return 0;
            if (i >= sorted.Length) return sorted.Length - 1;
            return v - sorted[i - 1] <= sorted[i] - v ? i - 1 : i;
        }

        private static bool Collinear(double[] x, double[] y)
        {
            int a = 0, b = 0;
            for (int i = 1; i < x.Length; i++)
            {
                if (x[i] + y[i] < x[a] + y[a]) a = i;
                if (x[i] + y[i] > x[b] + y[b]) b = i;
            }
            if (a == b) { a = 0; b = 1; }
            double ex = x[b] - x[a], ey = y[b] - y[a], len = Math.Sqrt(ex * ex + ey * ey);
            if (len == 0) return true;
            for (int i = 0; i < x.Length; i++)
                if (Math.Abs((x[i] - x[a]) * ey - (y[i] - y[a]) * ex) / len > 1e-9) return false;
            return true;
        }

        private static double Span(IEnumerable<double> values)
        {
            double min = double.PositiveInfinity, max = double.NegativeInfinity;
            foreach (double v in values) { if (v < min) min = v; if (v > max) max = v; }
            return max > min ? max - min : 0;
        }

        private static double Median(List<double> values)
        {
            if (values.Count == 0) return 0;
            values.Sort();
            return values[values.Count / 2];
        }

        private static bool IsFinite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }

        #endregion
    }
}
