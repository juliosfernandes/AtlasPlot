using Plot3D.Rendering;

namespace Plot3D.Grids
{
    /// <summary>
    /// Back panes, their outlines and grid lines at the ticks of the given axes (like ScottPlot's DefaultGrid).
    /// Drawn by the RenderGridsBelowPlottables action. Geometry is cached and rebuilt only when the limits,
    /// the ticks or the camera octant change, so pan/rotate/zoom just redraw it with a new matrix.
    /// </summary>
    public class DefaultGrid3D : IGrid3D, IGpuResource
    {
        private readonly CachedGeometry panes = new CachedGeometry();
        private readonly CachedGeometry lines = new CachedGeometry();
        private readonly CachedGeometry edges = new CachedGeometry();

        public DefaultGrid3D(IAxes3D axes)
        {
            Axes = axes;
        }

        /// <summary>Axes whose ticks and limits define the grid.</summary>
        public IAxes3D Axes { get; set; }

        public bool IsVisible { get; set; } = true;
        public bool IsBeneathPlottables { get; set; } = true;

        public bool ShowPanes { get; set; } = true;
        public Color PaneFillColor { get; set; } = new Color(242, 242, 242);

        public LineStyle MajorLineStyle { get; private set; } = new LineStyle { Color = new Color(0, 0, 0, 45) };
        public LineStyle PaneEdgeLineStyle { get; private set; } = new LineStyle { Color = new Color(0, 0, 0, 160) };

        /// <summary>Times the grid geometry was rebuilt (stays constant while only the camera moves within an octant).</summary>
        public int GeometryBuildCount { get { return lines.BuildCount; } }

        public void Render(RenderPack rp)
        {
            if (!IsVisible || Axes == null || Axes.Scene == null) return;
            AxisLimits3D l = Axes.GetLimits();
            if (!l.IsReal) return;

            // the frame's layout already reflects the camera position; recompute only for other axes
            AxesLayout lay = Axes == rp.Plot.Axes.Primary && rp.AxesLayout != null
                ? rp.AxesLayout
                : AxesLayout.Compute(Axes);

            Tick[] xt = Axes.XAxis.TickGenerator.Ticks;
            Tick[] yt = Axes.YAxis.TickGenerator.Ticks;
            Tick[] zt = Axes.ZAxis.TickGenerator.Ticks;

            long key = new GeometryKey()
                .Add(l.XMin).Add(l.XMax).Add(l.YMin).Add(l.YMax).Add(l.ZMin).Add(l.ZMax)
                .Add(lay.BackX).Add(lay.BackY).Add(lay.BackZ)
                .Add(xt).Add(yt).Add(zt)
                .Value;

            if (!lines.IsValidFor(key)) Rebuild(rp.Primitives, key, l, lay, xt, yt, zt);

            var mvp = Axes.DataToClip;
            var g = rp.Graphics;

            if (ShowPanes)
                g.Draw(panes.Mesh, PrimitiveKind.Triangles, mvp, new DrawStyle { Color = PaneFillColor, PushBack = true, Background = true });

            if (MajorLineStyle.CanBeRendered)
                g.Draw(lines.Mesh, PrimitiveKind.Lines, mvp, new DrawStyle { Color = MajorLineStyle.Color, LineWidth = MajorLineStyle.Width, Background = true });

            if (PaneEdgeLineStyle.CanBeRendered)
                g.Draw(edges.Mesh, PrimitiveKind.Lines, mvp, new DrawStyle { Color = PaneEdgeLineStyle.Color, LineWidth = PaneEdgeLineStyle.Width, Background = true });
        }

        private void Rebuild(PrimitiveRenderer prim, long key, AxisLimits3D l, AxesLayout lay, Tick[] xt, Tick[] yt, Tick[] zt)
        {
            prim.Clear();
            prim.Quad(lay.BackX, l.YMin, l.ZMin, lay.BackX, l.YMax, l.ZMin, lay.BackX, l.YMax, l.ZMax, lay.BackX, l.YMin, l.ZMax);
            prim.Quad(l.XMin, lay.BackY, l.ZMin, l.XMax, lay.BackY, l.ZMin, l.XMax, lay.BackY, l.ZMax, l.XMin, lay.BackY, l.ZMax);
            prim.Quad(l.XMin, l.YMin, lay.BackZ, l.XMax, l.YMin, lay.BackZ, l.XMax, l.YMax, lay.BackZ, l.XMin, l.YMax, lay.BackZ);
            panes.Update(key, prim.TakeVertices());

            foreach (Tick t in yt) prim.Line(lay.BackX, t.Position, l.ZMin, lay.BackX, t.Position, l.ZMax);
            foreach (Tick t in zt) prim.Line(lay.BackX, l.YMin, t.Position, lay.BackX, l.YMax, t.Position);
            foreach (Tick t in xt) prim.Line(t.Position, lay.BackY, l.ZMin, t.Position, lay.BackY, l.ZMax);
            foreach (Tick t in zt) prim.Line(l.XMin, lay.BackY, t.Position, l.XMax, lay.BackY, t.Position);
            foreach (Tick t in xt) prim.Line(t.Position, l.YMin, lay.BackZ, t.Position, l.YMax, lay.BackZ);
            foreach (Tick t in yt) prim.Line(l.XMin, t.Position, lay.BackZ, l.XMax, t.Position, lay.BackZ);
            lines.Update(key, prim.TakeVertices());

            // the three edges where the back panes meet
            prim.Line(lay.BackX, l.YMin, lay.BackZ, lay.BackX, l.YMax, lay.BackZ);
            prim.Line(l.XMin, lay.BackY, lay.BackZ, l.XMax, lay.BackY, lay.BackZ);
            prim.Line(lay.BackX, lay.BackY, l.ZMin, lay.BackX, lay.BackY, l.ZMax);
            edges.Update(key, prim.TakeVertices());
        }

        public void ReleaseGpuResources()
        {
            panes.Release();
            lines.Release();
            edges.Release();
        }
    }
}
