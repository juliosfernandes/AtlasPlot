using Plot3D.Rendering;

namespace Plot3D.AxisPanels
{
    /// <summary>
    /// Common implementation of <see cref="IAxis3D"/>. Like a ScottPlot axis panel, it renders itself
    /// (axis line, tick labels and title) when called by the RenderPanels action; it is not a plottable.
    /// </summary>
    public abstract class Axis3DBase : IAxis3D
    {
        protected Axis3DBase(AxisDimension dimension)
        {
            Dimension = dimension;
            Range = CoordinateRange.NotSet;
            Label = new LabelStyle { Text = dimension.ToString(), FontSize = 15f };
            TickLabelStyle = new LabelStyle { FontSize = 12f };
            TickGenerator = new TickGenerators.NumericAutomatic();
            FrameLineStyle = new LineStyle { Color = new Color(0, 0, 0, 160) };
        }

        public AxisDimension Dimension { get; private set; }
        public bool IsVisible { get; set; } = true;

        public CoordinateRange Range { get; set; }

        public double Min
        {
            get { return Range.Min; }
            set { Range = new CoordinateRange(value, Range.Max); }
        }

        public double Max
        {
            get { return Range.Max; }
            set { Range = new CoordinateRange(Range.Min, value); }
        }

        public LabelStyle Label { get; private set; }
        public LabelStyle TickLabelStyle { get; private set; }
        public ITickGenerator TickGenerator { get; set; }
        public LineStyle FrameLineStyle { get; private set; }

        public float TickLabelOffset { get; set; } = 18f;
        public float LabelOffset { get; set; } = 44f;

        /// <summary>Rotation of the axis title in degrees, counter-clockwise on screen (the Z title is vertical, like MATLAB).</summary>
        public float LabelRotation { get; set; }

        /// <summary>
        /// Labels are hidden when the projected axis is shorter than this fraction of the smaller canvas side
        /// (the axis points almost at the camera, e.g. Z in the XY view).
        /// </summary>
        public float MinVisibleFraction { get; set; } = 0.12f;

        private float MinVisibleLengthPx(RenderPack rp)
        {
            return MinVisibleFraction * System.Math.Min(rp.Size.Width, rp.Size.Height);
        }

        public void RegenerateTicks()
        {
            TickGenerator.Regenerate(Range);
        }

        /// <summary>Data coordinates of the point at <paramref name="value"/> along the labeled box edge.</summary>
        protected abstract Coordinates3D PointOnEdge(double value, AxesLayout layout);

        public virtual void Render(RenderPack rp, IAxes3D axes, AxesLayout layout)
        {
            if (!IsVisible || !Range.IsReal) return;

            // axis line along the box edge
            Coordinates3D a = PointOnEdge(Range.Min, layout);
            Coordinates3D b = PointOnEdge(Range.Max, layout);
            rp.Primitives.Line(a.X, a.Y, a.Z, b.X, b.Y, b.Z);
            rp.Primitives.DrawLines(rp, axes.DataToClip, FrameLineStyle, DepthMode.Disabled);

            if (!TickLabelStyle.IsVisible && !Label.IsVisible) return;

            Pixel pMin, pMax, center;
            if (!axes.TryGetPixel(a, out pMin) || !axes.TryGetPixel(b, out pMax)) return;
            if (!axes.TryGetPixel(layout.Limits.CenterCoordinates, out center)) return;

            // axis seen (nearly) end-on: its labels would pile up, so hide them
            if (pMin.DistanceTo(pMax) < MinVisibleLengthPx(rp)) return;

            Pixel mid = (pMin + pMax) * 0.5f;
            Pixel outward = (mid - center).Normalized();
            if (outward.Length < 0.5f) outward = new Pixel(0, 1);

            if (TickLabelStyle.IsVisible)
            {
                foreach (Tick tick in TickGenerator.Ticks)
                {
                    Pixel p;
                    if (!axes.TryGetPixel(PointOnEdge(tick.Position, layout), out p)) continue;
                    rp.DrawText(tick.Label, p + outward * TickLabelOffset,
                        TickLabelStyle.FontSize, TickLabelStyle.ForeColor, Alignment.MiddleCenter);
                }
            }

            if (Label.IsVisible && LabelRotation != 0)
            {
                double angle = LabelRotation * System.Math.PI / 180;
                float size = Label.FontSize, cos = (float)System.Math.Cos(angle), sin = (float)System.Math.Sin(angle);
                var frame = new TextFrame(mid + outward * LabelOffset, new Pixel(size * cos, -size * sin), new Pixel(size * sin, size * cos), -1);
                rp.Graphics.DrawTextInFrame(Label.Text, frame, Label.ForeColor, Alignment.MiddleCenter, DepthMode.Disabled);
            }
            else if (Label.IsVisible)
            {
                rp.DrawText(Label.Text, mid + outward * LabelOffset,
                    Label.FontSize, Label.ForeColor, Alignment.MiddleCenter);
            }
        }

        public override string ToString() { return GetType().Name + " " + Range; }
    }

    /// <summary>X axis, drawn along the front-bottom edge parallel to X.</summary>
    public class XAxis3D : Axis3DBase
    {
        public XAxis3D() : base(AxisDimension.X) { }

        protected override Coordinates3D PointOnEdge(double value, AxesLayout l)
        {
            return new Coordinates3D(value, l.FrontY, l.BackZ);
        }
    }

    /// <summary>Y axis, drawn along the front-bottom edge parallel to Y.</summary>
    public class YAxis3D : Axis3DBase
    {
        public YAxis3D() : base(AxisDimension.Y) { }

        protected override Coordinates3D PointOnEdge(double value, AxesLayout l)
        {
            return new Coordinates3D(l.FrontX, value, l.BackZ);
        }
    }

    /// <summary>Z axis, drawn along the vertical side edge furthest left on screen.</summary>
    public class ZAxis3D : Axis3DBase
    {
        public ZAxis3D() : base(AxisDimension.Z) { LabelRotation = 90f; }

        protected override Coordinates3D PointOnEdge(double value, AxesLayout l)
        {
            return new Coordinates3D(l.ZEdgeX, l.ZEdgeY, value);
        }
    }
}
