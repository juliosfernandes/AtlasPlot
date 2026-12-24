using System.Linq;
using System;
using System.Numerics;
using AtlasPlot.Plot3D.Rendering;
using Color = ScottPlot.Color;
using Tick = ScottPlot.Tick;
using LineStyle = ScottPlot.LineStyle;
using LinePattern = ScottPlot.LinePattern;
using AtlasPlot.Plot3D.Extensibility;

namespace AtlasPlot.Plot3D
{
    /// <summary>Which edges of the axis box are outlined (MATLAB Box/BoxStyle).</summary>
    public enum BoxStyle
    {
        /// <summary>No outline.</summary>
        None,

        /// <summary>Outline of the three back planes (MATLAB 'back', the default).</summary>
        Back,

        /// <summary>All twelve edges (MATLAB 'full'); front edges are depth-tested against the data.</summary>
        Full,
    }
}

namespace AtlasPlot.Plot3D.Grids
{
    /// <summary>
    /// Back panes, major/minor grid lines at the ticks of the given axes and the box outline (like ScottPlot's
    /// DefaultGrid, with MATLAB's options: XGrid/XMinorGrid per axis, GridLineStyle, MinorGridLineStyle, BoxStyle).
    /// Drawn by RenderGridsBelowPlottables. Geometry is cached and rebuilt only when limits, ticks, camera octant or
    /// styles change; dash patterns are generated as geometry so they look the same in every backend.
    /// </summary>
    public class DefaultGrid3D : IGrid3D, IGpuResource
    {
        private readonly CachedGeometry panes = new CachedGeometry();
        private readonly CachedGeometry majorLines = new CachedGeometry();
        private readonly CachedGeometry minorLines = new CachedGeometry();
        private readonly CachedGeometry backEdges = new CachedGeometry();
        private readonly CachedGeometry frontEdges = new CachedGeometry();

        /// <summary>A grid at the ticks of <paramref name="axes"/>.</summary>
        public DefaultGrid3D(IAxes3D axes)
        {
            Axes = axes;
        }

        /// <summary>Axes whose ticks and limits define the grid.</summary>
        public IAxes3D Axes { get; set; }

        /// <inheritdoc/>
        public bool IsVisible { get; set; } = true;
        /// <inheritdoc/>
        public bool IsBeneathPlottables { get; set; } = true;

        /// <summary>Filled back planes (matplotlib look). MATLAB style turns them off.</summary>
        public bool ShowPanes { get; set; } = true;
        /// <summary>Color of the back panes.</summary>
        public Color PaneFillColor { get; set; } = new Color(242, 242, 242);

        /// <summary>Major grid per axis (MATLAB XGrid, YGrid, ZGrid): lines perpendicular to the axis at its major ticks.</summary>
        public bool XMajor { get; set; } = true;
        /// <summary>Major grid lines at the Y ticks.</summary>
        public bool YMajor { get; set; } = true;
        /// <summary>Major grid lines at the Z ticks.</summary>
        public bool ZMajor { get; set; } = true;

        /// <summary>Minor grid per axis (MATLAB XMinorGrid...), at the minor ticks.</summary>
        public bool XMinor { get; set; }
        /// <summary>Minor grid lines along Y.</summary>
        public bool YMinor { get; set; }
        /// <summary>Minor grid lines along Z.</summary>
        public bool ZMinor { get; set; }

        /// <summary>Major grid lines (MATLAB: solid, alpha 0.15, width 0.5).</summary>
        public LineStyle MajorLineStyle { get; private set; } = new LineStyle { Color = new Color(0, 0, 0, 45), Width = 1f };

        /// <summary>Minor grid lines (MATLAB: dotted, alpha 0.25, width 0.5).</summary>
        public LineStyle MinorLineStyle { get; private set; } = new LineStyle { Color = new Color(0, 0, 0, 55), Pattern = LinePattern.Dotted, Width = 1f };

        /// <summary>Which edges of the box are outlined.</summary>
        public BoxStyle BoxStyle { get; set; } = BoxStyle.Back;
        /// <summary>Style of the box outline.</summary>
        public LineStyle BoxLineStyle { get; private set; } = new LineStyle { Color = new Color(0, 0, 0, 140), Width = 1f };

        /// <summary>Same as <see cref="BoxLineStyle"/>.</summary>
        public LineStyle PaneEdgeLineStyle { get { return BoxLineStyle; } }

        /// <summary>Shortcut for the per-axis flags.</summary>
        public void SetMajor(bool visible) { XMajor = YMajor = ZMajor = visible; }
        /// <summary>Shows or hides the minor grid lines of every axis.</summary>
        public void SetMinor(bool visible) { XMinor = YMinor = ZMinor = visible; }

        /// <summary>Times the grid geometry was rebuilt (stays constant while only the camera moves within an octant).</summary>
        public int GeometryBuildCount { get { return majorLines.BuildCount; } }

        /// <inheritdoc/>
        public void Render(RenderPack rp)
        {
            if (!IsVisible || Axes == null || Axes.Scene == null) return;
            AxisLimits3D l = Axes.GetLimits();
            if (!l.IsReal) return;

            AxesLayout3D lay = Axes == rp.Plot.Axes.Primary && rp.AxesLayout3D != null ? rp.AxesLayout3D : AxesLayout3D.Compute(Axes);

            Tick[] xt = Axes.XAxis.TickGenerator.Ticks;
            Tick[] yt = Axes.YAxis.TickGenerator.Ticks;
            Tick[] zt = Axes.ZAxis.TickGenerator.Ticks;
            Vector3 scale = Axes.DataScale;

            long key = new GeometryKey()
                .Add(l.XMin).Add(l.XMax).Add(l.YMin).Add(l.YMax).Add(l.ZMin).Add(l.ZMax)
                .Add(lay.BackX).Add(lay.BackY).Add(lay.BackZ)
                .Add(xt).Add(yt).Add(zt)
                .Add(scale.X).Add(scale.Y).Add(scale.Z)
                .Add(Axes.MeshFrame)
                .Add(XMajor).Add(YMajor).Add(ZMajor).Add(XMinor).Add(YMinor).Add(ZMinor)
                .Add(PatternKey(MajorLineStyle.Pattern)).Add(PatternKey(MinorLineStyle.Pattern)).Add((long)BoxStyle)
                .Value;

            if (!majorLines.IsValidFor(key)) Rebuild(rp.Primitives, key, lay, xt, yt, zt, scale);

            var mvp = Axes.MeshToClip;
            var g = rp.Graphics;

            if (ShowPanes)
                g.Draw(panes.Mesh, PrimitiveKind.Triangles, mvp, new DrawStyle { Color = PaneFillColor, PushBack = true, Background = true });
            if (MinorLineStyle.CanBeRendered)
                g.Draw(minorLines.Mesh, PrimitiveKind.Lines, mvp, Lines(MinorLineStyle, true));
            if (MajorLineStyle.CanBeRendered)
                g.Draw(majorLines.Mesh, PrimitiveKind.Lines, mvp, Lines(MajorLineStyle, true));
            if (BoxStyle != BoxStyle.None && BoxLineStyle.CanBeRendered)
            {
                g.Draw(backEdges.Mesh, PrimitiveKind.Lines, mvp, Lines(BoxLineStyle, true));
                if (BoxStyle == BoxStyle.Full)
                    g.Draw(frontEdges.Mesh, PrimitiveKind.Lines, mvp, Lines(BoxLineStyle, false));
            }
        }

        private static DrawStyle Lines(LineStyle style, bool background)
        {
            // the grid and the back edges are tested against the panes but write no depth: a grid line at a limit lies
            // on a box edge, and the two, rasterized as different quads, fought for the same depth on GPUs (dashed
            // edges). The data drawn after them still covers them
            return new DrawStyle
            {
                Color = style.Color, LineWidth = style.Width, Background = background,
                Depth = background ? DepthMode.ReadOnly : DepthMode.Normal,
            };
        }

        private void Rebuild(PrimitiveRenderer prim, long key, AxesLayout3D layout, Tick[] xt, Tick[] yt, Tick[] zt, Vector3 scale)
        {
            // everything below is in mesh units (the logarithms of a logarithmic axis)
            AxisLimits3D d = layout.Limits;
            Coordinates3D min = Axes.ToMesh(new Coordinates3D(d.XMin, d.YMin, d.ZMin)), max = Axes.ToMesh(new Coordinates3D(d.XMax, d.YMax, d.ZMax));
            if (!min.AreReal || !max.AreReal) return;   // limits that a logarithmic axis cannot show
            var l = new AxisLimits3D(min.X, max.X, min.Y, max.Y, min.Z, max.Z);
            var lay = new Corner(Axes.ToMesh(new Coordinates3D(layout.BackX, layout.BackY, layout.BackZ)),
                                 Axes.ToMesh(new Coordinates3D(layout.FrontX, layout.FrontY, layout.BackZ)));
            xt = ToMesh(Axes.XAxis, xt);
            yt = ToMesh(Axes.YAxis, yt);
            zt = ToMesh(Axes.ZAxis, zt);

            prim.Clear();
            prim.Quad(lay.BackX, l.YMin, l.ZMin, lay.BackX, l.YMax, l.ZMin, lay.BackX, l.YMax, l.ZMax, lay.BackX, l.YMin, l.ZMax);
            prim.Quad(l.XMin, lay.BackY, l.ZMin, l.XMax, lay.BackY, l.ZMin, l.XMax, lay.BackY, l.ZMax, l.XMin, lay.BackY, l.ZMax);
            prim.Quad(l.XMin, l.YMin, lay.BackZ, l.XMax, l.YMin, lay.BackZ, l.XMax, l.YMax, lay.BackZ, l.XMin, l.YMax, lay.BackZ);
            panes.Update(key, prim.TakeVertices());

            var dash = new Dasher(prim, scale);
            AddGridLines(dash, l, lay, xt, yt, zt, true, MajorLineStyle.Pattern);
            majorLines.Update(key, prim.TakeVertices());
            AddGridLines(dash, l, lay, xt, yt, zt, false, MinorLineStyle.Pattern);
            minorLines.Update(key, prim.TakeVertices());

            // outline of the three back planes
            double fx = lay.FrontX, fy = lay.FrontY, bx = lay.BackX, by = lay.BackY, bz = lay.BackZ;
            double fz = bz == l.ZMin ? l.ZMax : l.ZMin;
            prim.Line(bx, l.YMin, l.ZMin, bx, l.YMax, l.ZMin); prim.Line(bx, l.YMin, l.ZMax, bx, l.YMax, l.ZMax);
            prim.Line(bx, l.YMin, l.ZMin, bx, l.YMin, l.ZMax); prim.Line(bx, l.YMax, l.ZMin, bx, l.YMax, l.ZMax);
            prim.Line(l.XMin, by, l.ZMin, l.XMax, by, l.ZMin); prim.Line(l.XMin, by, l.ZMax, l.XMax, by, l.ZMax);
            prim.Line(l.XMin, by, l.ZMin, l.XMin, by, l.ZMax); prim.Line(l.XMax, by, l.ZMin, l.XMax, by, l.ZMax);
            prim.Line(l.XMin, l.YMin, bz, l.XMax, l.YMin, bz); prim.Line(l.XMin, l.YMax, bz, l.XMax, l.YMax, bz);
            prim.Line(l.XMin, l.YMin, bz, l.XMin, l.YMax, bz); prim.Line(l.XMax, l.YMin, bz, l.XMax, l.YMax, bz);
            backEdges.Update(key, prim.TakeVertices());

            // the three edges meeting at the corner nearest to the camera (BoxStyle.Full)
            prim.Line(l.XMin, fy, fz, l.XMax, fy, fz);
            prim.Line(fx, l.YMin, fz, fx, l.YMax, fz);
            prim.Line(fx, fy, l.ZMin, fx, fy, l.ZMax);
            frontEdges.Update(key, prim.TakeVertices());
        }

        private struct Corner
        {
            public readonly double BackX, BackY, BackZ, FrontX, FrontY;

            public Corner(Coordinates3D back, Coordinates3D front)
            {
                BackX = back.X; BackY = back.Y; BackZ = back.Z;
                FrontX = front.X; FrontY = front.Y;
            }
        }

        private static Tick[] ToMesh(IAxis3D axis, Tick[] ticks)
        {
            return ticks.Select(t => new Tick(axis.ToMesh(t.Position), t.Label, t.IsMajor)).Where(t => !double.IsNaN(t.Position)).ToArray();
        }

        private void AddGridLines(Dasher dash, AxisLimits3D l, Corner lay, Tick[] xt, Tick[] yt, Tick[] zt, bool major, LinePattern pattern)
        {
            bool x = major ? XMajor : XMinor, y = major ? YMajor : YMinor, z = major ? ZMajor : ZMinor;
            double bx = lay.BackX, by = lay.BackY, bz = lay.BackZ;
            foreach (Tick t in yt) if (y && t.IsMajor == major) { dash.Line(bx, t.Position, l.ZMin, bx, t.Position, l.ZMax, pattern); dash.Line(l.XMin, t.Position, bz, l.XMax, t.Position, bz, pattern); }
            foreach (Tick t in zt) if (z && t.IsMajor == major) { dash.Line(bx, l.YMin, t.Position, bx, l.YMax, t.Position, pattern); dash.Line(l.XMin, by, t.Position, l.XMax, by, t.Position, pattern); }
            foreach (Tick t in xt) if (x && t.IsMajor == major) { dash.Line(t.Position, by, l.ZMin, t.Position, by, l.ZMax, pattern); dash.Line(t.Position, l.YMin, bz, t.Position, l.YMax, bz, pattern); }
        }

        /// <summary>Splits lines into dashes measured in world units (so patterns look uniform on every axis).</summary>
        private sealed class Dasher
        {
            private readonly PrimitiveRenderer prim;
            private readonly Vector3d scale;
            private const double Unit = 0.012; // world units (the box spans about 2)

            public Dasher(PrimitiveRenderer prim, Vector3 scale)
            {
                this.prim = prim;
                this.scale = new Vector3d(scale.X, scale.Y, scale.Z);
            }

            public void Line(double x0, double y0, double z0, double x1, double y1, double z1, LinePattern pattern)
            {
                double[] p = Pattern(pattern);
                if (p == null) { prim.Line(x0, y0, z0, x1, y1, z1); return; }

                var d = new Vector3d(x1 - x0, y1 - y0, z1 - z0);
                double worldLength = new Vector3d(d.X * scale.X, d.Y * scale.Y, d.Z * scale.Z).Length;
                if (worldLength <= 0) return;

                double t = 0;
                int k = 0;
                while (t < worldLength)
                {
                    double end = Math.Min(worldLength, t + p[k % p.Length] * Unit);
                    if (k % 2 == 0)
                    {
                        double a = t / worldLength, b = end / worldLength;
                        prim.Line(x0 + d.X * a, y0 + d.Y * a, z0 + d.Z * a, x0 + d.X * b, y0 + d.Y * b, z0 + d.Z * b);
                    }
                    t = end;
                    k++;
                }
            }

            // dash and gap lengths (in multiples of the line width; ScottPlot's patterns are in pixels) by pattern name
            private static double[] Pattern(LinePattern pattern)
            {
                switch (pattern.Name)
                {
                    case "Solid": return null;
                    case "Dashed": return new[] { 4.0, 2.5 };
                    case "Dotted": return new[] { 0.6, 1.6 };
                    case "DenselyDashed": return new[] { 2.0, 1.5 };
                    default:
                        if (pattern.Intervals == null || pattern.Intervals.Length < 2) return null;
                        return pattern.Intervals.Select(v => Math.Max(0.1, v / 4.0)).ToArray();
                }
            }
        }

        private static long PatternKey(LinePattern pattern) { return (pattern.Name ?? string.Empty).GetHashCode(); }

        /// <inheritdoc/>
        public void ReleaseGpuResources()
        {
            panes.Release();
            majorLines.Release();
            minorLines.Release();
            backEdges.Release();
            frontEdges.Release();
        }
    }
}
