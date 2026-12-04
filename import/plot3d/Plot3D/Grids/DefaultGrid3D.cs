using OpenTK.Graphics.OpenGL4;

namespace Plot3D.Grids
{
    /// <summary>
    /// Back panes, their outlines and grid lines at the ticks of the given axes (like ScottPlot's DefaultGrid).
    /// Drawn by the RenderGridsBelowPlottables action.
    /// </summary>
    public class DefaultGrid3D : IGrid3D
    {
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

        public void Render(RenderPack rp)
        {
            if (!IsVisible || Axes == null || Axes.Scene == null) return;
            AxisLimits3D l = Axes.GetLimits();
            if (!l.IsReal) return;

            // the frame's layout already reflects the camera position; recompute only for other axes
            AxesLayout lay = Axes == rp.Plot.Axes.Primary && rp.AxesLayout != null
                ? rp.AxesLayout
                : AxesLayout.Compute(Axes);
            var prim = rp.Primitives;
            var mvp = Axes.DataToClip;

            if (ShowPanes)
            {
                prim.Quad(lay.BackX, l.YMin, l.ZMin, lay.BackX, l.YMax, l.ZMin, lay.BackX, l.YMax, l.ZMax, lay.BackX, l.YMin, l.ZMax);
                prim.Quad(l.XMin, lay.BackY, l.ZMin, l.XMax, lay.BackY, l.ZMin, l.XMax, lay.BackY, l.ZMax, l.XMin, lay.BackY, l.ZMax);
                prim.Quad(l.XMin, l.YMin, lay.BackZ, l.XMax, l.YMin, lay.BackZ, l.XMax, l.YMax, lay.BackZ, l.XMin, l.YMax, lay.BackZ);

                // push panes slightly back so grid lines lying on them always win the depth test
                GL.Enable(EnableCap.PolygonOffsetFill);
                GL.PolygonOffset(1f, 1f);
                prim.DrawTriangles(rp, mvp, PaneFillColor);
                GL.Disable(EnableCap.PolygonOffsetFill);
            }

            foreach (Tick t in Axes.YAxis.TickGenerator.Ticks) prim.Line(lay.BackX, t.Position, l.ZMin, lay.BackX, t.Position, l.ZMax);
            foreach (Tick t in Axes.ZAxis.TickGenerator.Ticks) prim.Line(lay.BackX, l.YMin, t.Position, lay.BackX, l.YMax, t.Position);
            foreach (Tick t in Axes.XAxis.TickGenerator.Ticks) prim.Line(t.Position, lay.BackY, l.ZMin, t.Position, lay.BackY, l.ZMax);
            foreach (Tick t in Axes.ZAxis.TickGenerator.Ticks) prim.Line(l.XMin, lay.BackY, t.Position, l.XMax, lay.BackY, t.Position);
            foreach (Tick t in Axes.XAxis.TickGenerator.Ticks) prim.Line(t.Position, l.YMin, lay.BackZ, t.Position, l.YMax, lay.BackZ);
            foreach (Tick t in Axes.YAxis.TickGenerator.Ticks) prim.Line(l.XMin, t.Position, lay.BackZ, l.XMax, t.Position, lay.BackZ);
            prim.DrawLines(rp, mvp, MajorLineStyle);

            // the three edges where the back panes meet
            prim.Line(lay.BackX, l.YMin, lay.BackZ, lay.BackX, l.YMax, lay.BackZ);
            prim.Line(l.XMin, lay.BackY, lay.BackZ, l.XMax, lay.BackY, lay.BackZ);
            prim.Line(lay.BackX, lay.BackY, l.ZMin, lay.BackX, lay.BackY, l.ZMax);
            prim.DrawLines(rp, mvp, PaneEdgeLineStyle);
        }
    }
}
