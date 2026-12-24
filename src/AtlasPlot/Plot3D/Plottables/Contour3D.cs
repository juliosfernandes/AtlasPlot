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
    /// <summary>Lines of equal height on a grid, found triangle by triangle: the triangles a surface on the same grid is drawn with, so they lie on it.</summary>
    internal static class ContourLines
    {
        /// <summary>
        /// Calls <paramref name="add"/>(level index, x0, y0, x1, y1) for every piece of line of zs[i, j] over (xs[i], ys[j]).
        /// Cells with a corner that is not finite, or that <paramref name="cell"/> (null: none) refuses, have none.
        /// </summary>
        public static void Find(double[] xs, double[] ys, double[,] zs, double[] levels, Func<int, int, bool> cell, Action<int, double, double, double, double> add)
        {
            for (int i = 0; i + 1 < xs.Length; i++)
                for (int j = 0; j + 1 < ys.Length; j++)
                {
                    double a = zs[i, j], b = zs[i + 1, j], c = zs[i + 1, j + 1], d = zs[i, j + 1];
                    double sum = a + b + c + d + xs[i] + xs[i + 1] + ys[j] + ys[j + 1];
                    if (double.IsNaN(sum) || double.IsInfinity(sum) || (cell != null && !cell(i, j))) continue;
                    double low = Math.Min(Math.Min(a, b), Math.Min(c, d)), high = Math.Max(Math.Max(a, b), Math.Max(c, d));
                    for (int k = 0; k < levels.Length; k++)
                    {
                        double z = levels[k];
                        if (!(z >= low && z <= high) || low == high) continue;
                        Cross(k, z, xs[i], ys[j], a, xs[i + 1], ys[j], b, xs[i + 1], ys[j + 1], c, add);
                        Cross(k, z, xs[i], ys[j], a, xs[i + 1], ys[j + 1], c, xs[i], ys[j + 1], d, add);
                    }
                }
        }

        private static void Cross(int level, double z, double ax, double ay, double a, double bx, double by, double b,
                                  double cx, double cy, double c, Action<int, double, double, double, double> add)
        {
            // a corner on the level counts as above it, so a line through a node is found once
            bool ua = a >= z, ub = b >= z, uc = c >= z;
            if (ua == ub && ub == uc) return;
            // the corner alone on its side
            if (ua == ub) { Swap(ref ax, ref cx); Swap(ref ay, ref cy); Swap(ref a, ref c); }
            else if (ua == uc) { Swap(ref ax, ref bx); Swap(ref ay, ref by); Swap(ref a, ref b); }
            double s = (z - a) / (b - a), t = (z - a) / (c - a);
            double x0 = ax + s * (bx - ax), y0 = ay + s * (by - ay), x1 = ax + t * (cx - ax), y1 = ay + t * (cy - ay);
            if (x0 != x1 || y0 != y1) add(level, x0, y0, x1, y1);
        }

        private static void Swap(ref double a, ref double b) { double t = a; a = b; b = t; }

        /// <summary>About <paramref name="count"/> round values inside a range.</summary>
        public static double[] Levels(CoordinateRange range, int count)
        {
            var levels = new List<double>();
            foreach (ScottPlot.Tick t in NumericAutomatic.Generate(range, count, v => string.Empty))
                if (t.Position > range.Min && t.Position < range.Max) levels.Add(t.Position);
            return levels.ToArray();
        }
    }

    /// <summary>
    /// Contour lines of heights on a grid, zs[i, j] at (xs[i], ys[j]): each at its own height, on a plane
    /// (<see cref="Z"/>) or on the floor of the axes (<see cref="OnFloor"/>), as a map under a surface. NaN heights leave
    /// gaps. To draw them on a surface, see <see cref="Surface3D.ContourLevels"/>.
    /// </summary>
    public class Contour3D : Plottable3DBase, IHasLegendText, IHasColormap, IHasColorAxis
    {
        private readonly MeshData mesh = new MeshData();
        private IColormap colormap = new ScottPlot.Colormaps.Viridis();
        private double[] levels;
        private int levelCount = 10;
        private double? z;
        private bool onFloor;

        /// <summary>The contours of zs[i, j] over (xs[i], ys[j]), at the given <paramref name="levels"/> or, without them, at round values.</summary>
        public Contour3D(double[] xs, double[] ys, double[,] zs, double[] levels = null)
        {
            this.levels = levels;
            SetData(xs, ys, zs);
        }

        /// <summary>The X values of the grid.</summary>
        public double[] Xs { get; private set; }
        /// <summary>The Y values of the grid.</summary>
        public double[] Ys { get; private set; }
        /// <summary>The heights: Zs[i, j] at (Xs[i], Ys[j]).</summary>
        public double[,] Zs { get; private set; }

        /// <summary>Replaces the grid (the arrays are used, not copied).</summary>
        public void SetData(double[] xs, double[] ys, double[,] zs)
        {
            if (xs == null || ys == null || zs == null) throw new ArgumentNullException();
            if (zs.GetLength(0) != xs.Length || zs.GetLength(1) != ys.Length) throw new ArgumentException("zs must be [xs.Length, ys.Length]");
            Xs = xs; Ys = ys; Zs = zs;
            Invalidate();
        }

        /// <summary>The heights of the lines; null for about <see cref="LevelCount"/> round values.</summary>
        public double[] Levels { get { return levels; } set { levels = value; Invalidate(); } }

        /// <summary>About how many lines to draw while <see cref="Levels"/> is null. Default 10.</summary>
        public int LevelCount { get { return levelCount; } set { levelCount = Math.Max(1, value); Invalidate(); } }

        /// <summary>The height of the plane all the lines are drawn on; null (the default) draws each at its own.</summary>
        public double? Z { get { return z; } set { z = value; Invalidate(); } }

        /// <summary>Draws all the lines on the floor of the axes, wherever the limits put it. False by default.</summary>
        public bool OnFloor { get { return onFloor; } set { onFloor = value; Invalidate(); } }

        /// <summary>The lines: their width, in pixels, and their color when <see cref="Colormap"/> is null.</summary>
        public LineStyle LineStyle { get; } = new LineStyle { Width = 1.5f, Color = new Color(40, 40, 40) };

        /// <summary>Colors each line by its height (Viridis by default); null draws all in the color of <see cref="LineStyle"/>.</summary>
        public IColormap Colormap { get { return colormap; } set { colormap = value; Invalidate(); } }

        /// <inheritdoc/>
        public CoordinateRange GetColorRange()
        {
            CoordinateRange range = CoordinateRange.NoLimits;
            foreach (double v in Zs) range = range.Including(v);
            return range;
        }

        /// <inheritdoc/>
        public override AxisLimits3D GetAxisLimits()
        {
            var limits = AxisLimits3D.NoLimits;
            CoordinateRange heights = GetColorRange();
            foreach (double x in Xs)
                foreach (double y in new[] { Ys[0], Ys[Ys.Length - 1] })
                    if (z.HasValue) limits = Include(limits, x, y, z.Value);
                    else { limits = Include(limits, x, y, heights.Min); limits = Include(limits, x, y, heights.Max); }
            foreach (double y in Ys) limits = Include(limits, Xs[0], y, z ?? heights.Max);
            return ToAxes(limits);
        }

        /// <inheritdoc/>
        protected override void BuildGeometry()
        {
            CoordinateRange range = GetColorRange();
            double[] at = levels ?? ContourLines.Levels(range, levelCount);
            double[] mapped = ToMesh(Axes.ZAxis, at);
            double plane = onFloor ? 0 : z.HasValue ? ToMesh(Axes.ZAxis, new[] { z.Value })[0] : 0;
            var positions = new List<float>();
            List<float> colors = colormap != null ? new List<float>() : null;
            ContourLines.Find(ToMesh(Axes.XAxis, Xs), ToMesh(Axes.YAxis, Ys), ToMesh(Axes.ZAxis, Zs), mapped, null, (k, x0, y0, x1, y1) =>
            {
                float height = (float)(onFloor || z.HasValue ? plane : mapped[k]);
                positions.Add((float)x0); positions.Add((float)y0); positions.Add(height);
                positions.Add((float)x1); positions.Add((float)y1); positions.Add(height);
                if (colors == null) return;
                Color c = colormap.ColorAt(range.Normalize(at[k]));
                for (int e = 0; e < 2; e++) { colors.Add(c.R / 255f); colors.Add(c.G / 255f); colors.Add(c.B / 255f); colors.Add(c.A / 255f); }
            });
            mesh.Set(positions.ToArray(), colors != null ? colors.ToArray() : null);
        }

        /// <inheritdoc/>
        public override void Render(RenderPack rp)
        {
            Prepare(rp);
            if (!LineStyle.CanBeRendered || mesh.IsEmpty) return;
            Matrix4x4 toClip = MeshToClip;
            if (onFloor) toClip = Matrix4x4.CreateTranslation(0, 0, (float)Axes.ZAxis.ToMesh(Axes.ZAxis.Min)) * toClip;
            rp.Graphics.Draw(mesh, PrimitiveKind.Lines, toClip, new DrawStyle
            {
                Color = colormap != null ? (Color?)null : LineStyle.Color, LineWidth = LineStyle.Width, Depth = DepthMode.Normal,
            });
        }

        /// <inheritdoc/>
        protected override Coordinates3D GetElementCoordinates(int index) { return new Coordinates3D(double.NaN, double.NaN, double.NaN); }

        /// <inheritdoc/>
        protected override LegendItem CreateLegendItem()
        {
            return new LegendItem { LabelText = LegendText, LineColor = colormap != null ? colormap.ColorAt(0.5) : LineStyle.Color, LineWidth = LineStyle.Width };
        }

        /// <inheritdoc/>
        public override void ReleaseGpuResources()
        {
            base.ReleaseGpuResources();
            mesh.Release();
        }
    }
}
