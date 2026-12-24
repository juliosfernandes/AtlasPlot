using System;
using System.Collections.Generic;
using System.Numerics;
using AtlasPlot.Plot3D.Rendering;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelSize = ScottPlot.PixelSize;
using Alignment = ScottPlot.Alignment;
using CoordinateRange = ScottPlot.CoordinateRange;
using Tick = ScottPlot.Tick;
using LineStyle = ScottPlot.LineStyle;
using LabelStyle = ScottPlot.LabelStyle;

namespace AtlasPlot.Plot3D.AxisPanels
{
    /// <summary>
    /// Common implementation of <see cref="IAxis3D"/>. Like a ScottPlot axis panel, it renders itself (axis line,
    /// tick marks, tick labels and title) when called by the RenderPanels action; it is not a plottable.
    /// Layout follows MATLAB: tick marks leave the labeled box edge along the neighbouring axis, pointing away from
    /// the box (<see cref="TickDirection"/>), their length is a fraction of the longest projected axis
    /// (<see cref="TickLength"/>), tick labels sit just past the tick ends, aligned by that direction, and the title
    /// sits past the tick labels.
    /// </summary>
    public abstract class Axis3DBase : IAxis3D
    {
        /// <summary>An axis along <paramref name="dimension"/>.</summary>
        protected Axis3DBase(AxisDimension dimension)
        {
            Dimension = dimension;
            Range = CoordinateRange.NoLimits;
            Label = new LabelStyle { Text = dimension.ToString(), FontSize = 14f, ForeColor = new Color(30, 30, 30) };
            TickLabelStyle = new LabelStyle { FontSize = 12f, ForeColor = new Color(30, 30, 30) };
            TickGenerator = new TickGenerators.NumericAutomatic();
            FrameLineStyle = new LineStyle { Color = new Color(38, 38, 38), Width = 1f };
        }

        /// <inheritdoc/>
        public AxisDimension Dimension { get; private set; }
        /// <inheritdoc/>
        public bool IsVisible { get; set; } = true;

        /// <inheritdoc/>
        public CoordinateRange Range
        {
            get { return range; }
            set { range = value; UpdateOrigin(); }
        }

        private CoordinateRange range;
        private AxisScaleType scale;
        private double origin;

        /// <summary>
        /// How many times farther from zero than they are wide the limits may be before meshes get an origin: single
        /// precision still places a point within 1/100,000 of the axis there.
        /// </summary>
        private const double FarFromZero = 100;

        // the origin of the meshes: zero unless the limits are far from it, and kept while they stay near it, so panning
        // rebuilds nothing
        private void UpdateOrigin()
        {
            if (!range.IsReal()) return;
            double min = ScaleValue(range.Min), max = ScaleValue(range.Max);
            double center = (min + max) / 2, reach = FarFromZero * Math.Abs(max - min);
            if (double.IsNaN(center) || double.IsInfinity(center) || !(reach > 0)) return;
            if (Math.Abs(center) <= reach) origin = 0;
            else if (origin == 0 || Math.Abs(center - origin) > reach) origin = center;
        }

        private double ScaleValue(double value)
        {
            return scale == AxisScaleType.Linear ? value : value > 0 ? Math.Log10(value) : double.NaN;
        }

        /// <inheritdoc/>
        public AxisScaleType Scale
        {
            get { return scale; }
            set
            {
                if (scale == value) return;
                scale = value;
                origin = 0;
                if (value == AxisScaleType.Log10 && TickGenerator is TickGenerators.NumericAutomatic)
                    TickGenerator = new TickGenerators.LogAutomatic { LabelFormatter = ((TickGenerators.NumericAutomatic)TickGenerator).LabelFormatter };
                else if (value == AxisScaleType.Linear && TickGenerator is TickGenerators.LogAutomatic)
                    TickGenerator = new TickGenerators.NumericAutomatic { LabelFormatter = ((TickGenerators.LogAutomatic)TickGenerator).LabelFormatter };
                // limits that a logarithmic axis cannot show, or fitted to the other scale, are found again from the data
                Range = CoordinateRange.NoLimits;
            }
        }

        /// <inheritdoc/>
        public double ToMesh(double value) { return ScaleValue(value) - origin; }

        /// <inheritdoc/>
        public double FromMesh(double position)
        {
            position += origin;
            return scale == AxisScaleType.Linear ? position : Math.Pow(10, position);
        }

        /// <inheritdoc/>
        public double Min
        {
            get { return Range.Min; }
            set { Range = new CoordinateRange(value, Range.Max); }
        }

        /// <inheritdoc/>
        public double Max
        {
            get { return Range.Max; }
            set { Range = new CoordinateRange(Range.Min, value); }
        }

        /// <inheritdoc/>
        public LabelStyle Label { get; private set; }
        /// <inheritdoc/>
        public LabelStyle TickLabelStyle { get; private set; }
        /// <inheritdoc/>
        public ITickGenerator TickGenerator { get; set; }
        /// <inheritdoc/>
        public LineStyle FrameLineStyle { get; private set; }

        /// <inheritdoc/>
        public TickDirection TickDirection { get; set; } = TickDirection.Out;
        /// <inheritdoc/>
        public float TickLength { get; set; } = 0.025f;
        /// <inheritdoc/>
        public bool ShowMinorTicks { get; set; }
        /// <inheritdoc/>
        public float MinorTickLengthRatio { get; set; } = 0.5f;
        /// <inheritdoc/>
        public float TickLabelPadding { get; set; } = 4f;
        /// <inheritdoc/>
        public float LabelPadding { get; set; } = 8f;

        /// <summary>Rotation of the axis title in degrees, counter-clockwise on screen (the Z title is vertical, like MATLAB).</summary>
        public float LabelRotation { get; set; }

        /// <summary>
        /// Ticks and labels are hidden when the projected axis is shorter than this fraction of the smaller canvas side
        /// (the axis points almost at the camera, e.g. Z in the XY view).
        /// </summary>
        public float MinVisibleFraction { get; set; } = 0.12f;

        /// <inheritdoc/>
        public void RegenerateTicks()
        {
            TickGenerator.Regenerate(Range);
        }

        /// <summary>Data coordinates of the point at <paramref name="value"/> along the labeled box edge.</summary>
        protected abstract Coordinates3D PointOnEdge(double value, AxesLayout3D layout);

        /// <summary>
        /// Candidate data-space directions for the tick marks, pointing away from the box. The one that looks most
        /// horizontal on screen is used.
        /// </summary>
        protected abstract IEnumerable<Vector3d> TickDirections(AxesLayout3D layout);

        /// <inheritdoc/>
        public virtual void Render(RenderPack rp, IAxes3D axes, AxesLayout3D layout)
        {
            if (!IsVisible || !Range.IsReal()) return;

            // axis line along the box edge
            Coordinates3D a = PointOnEdge(Range.Min, layout);
            Coordinates3D b = PointOnEdge(Range.Max, layout);
            Coordinates3D ma = axes.ToMesh(a), mb = axes.ToMesh(b);
            rp.Primitives.Line(ma.X, ma.Y, ma.Z, mb.X, mb.Y, mb.Z);
            rp.Primitives.DrawLines(rp, axes.MeshToClip, FrameLineStyle, DepthMode.Disabled);

            Pixel pMin, pMax;
            if (!axes.TryGetPixel(a, out pMin) || !axes.TryGetPixel(b, out pMax)) return;
            if (pMin.DistanceFrom(pMax) < MinVisibleFraction * Math.Min(rp.Size.Width, rp.Size.Height)) return;

            Vector3d worldDir;
            Pixel along = (pMax - pMin).Normalized();
            Pixel dir = AwayFromAxis(TickScreenDirection(axes, layout, out worldDir), along);
            // MATLAB normalizes the tick length by the longest axis; zoomed in, or in a long box with equal scale, that
            // axis runs far past the canvas, so it counts at most as long as the canvas
            float reference = Math.Min(LongestAxisPx(axes, layout), Math.Max(rp.Size.Width, rp.Size.Height));
            float majorLength = TickLength * reference;
            float minorLength = majorLength * MinorTickLengthRatio;
            var pixelSpace = PrimitiveRenderer.PixelProjection(rp.Size);

            // tick marks (screen space, so their length is independent of the data scale)
            if (TickDirection != TickDirection.None && majorLength > 0)
            {
                foreach (Tick tick in TickGenerator.Ticks)
                {
                    if (!tick.IsMajor && !ShowMinorTicks) continue;
                    Pixel p;
                    Coordinates3D at = PointOnEdge(tick.Position, layout);
                    if (!axes.TryGetPixel(at, out p)) continue;
                    float length = tick.IsMajor ? majorLength : minorLength;
                    // in perspective the direction on screen changes along the axis: follow it at each tick
                    Pixel d = AwayFromAxis(ScreenDirectionAt(axes, at, worldDir, layout, dir), along);
                    Pixel from = TickDirection == TickDirection.Out ? p : p - d * length;
                    Pixel to = TickDirection == TickDirection.In ? p : p + d * length;
                    rp.Primitives.Line(from.X, from.Y, 0, to.X, to.Y, 0);
                }
                rp.Primitives.DrawLines(rp, pixelSpace, FrameLineStyle, DepthMode.Disabled);
            }

            // tick labels just past the outer end of the ticks, aligned by the tick direction
            float outer = TickDirection == TickDirection.Out || TickDirection == TickDirection.Both ? majorLength : 0f;
            Alignment alignment = AlignmentFor(dir);
            float labelExtent = 0;
            if (TickLabelStyle.IsVisible)
            {
                foreach (Tick tick in TickGenerator.Ticks)
                {
                    if (!tick.IsMajor || string.IsNullOrEmpty(tick.Label)) continue;
                    Pixel p;
                    Coordinates3D at = PointOnEdge(tick.Position, layout);
                    if (!axes.TryGetPixel(at, out p)) continue;
                    Pixel d = AwayFromAxis(ScreenDirectionAt(axes, at, worldDir, layout, dir), along);
                    rp.DrawText(tick.Label, p + d * (outer + TickLabelPadding), TickLabelStyle.FontSize, TickLabelStyle.ForeColor, alignment);
                    PixelSize size = rp.Graphics.MeasureText(tick.Label, TickLabelStyle.FontSize);
                    labelExtent = Math.Max(labelExtent, Math.Abs(size.Width * dir.X) + Math.Abs(size.Height * dir.Y));
                }
            }

            // title past the tick labels, centered on the axis
            if (!Label.IsVisible || string.IsNullOrEmpty(Label.Text)) return;
            // the middle of the axis as projected (in perspective, not the middle of the projected ends)
            Coordinates3D middle = PointOnEdge(Middle, layout);
            Pixel mid;
            if (!axes.TryGetPixel(middle, out mid)) mid = (pMin + pMax) * 0.5f;
            dir = AwayFromAxis(ScreenDirectionAt(axes, middle, worldDir, layout, dir), along);
            float distance = outer + TickLabelPadding + labelExtent + LabelPadding;
            if (LabelRotation != 0)
            {
                double angle = LabelRotation * Math.PI / 180;
                float s = Label.FontSize, cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
                Pixel center = mid + dir * (distance + s * 0.6f);
                var frame = new TextFrame(center, new Pixel(s * cos, -s * sin), new Pixel(s * sin, s * cos), -1);
                rp.Graphics.DrawTextInFrame(Label.Text, frame, Label.ForeColor, Alignment.MiddleCenter, DepthMode.Disabled);
            }
            else
            {
                rp.DrawText(Label.Text, mid + dir * distance, Label.FontSize, Label.ForeColor, alignment);
            }
        }

        /// <summary>The middle of the axis as it is drawn: between the logarithms of its limits on a logarithmic axis.</summary>
        private double Middle { get { return scale == AxisScaleType.Linear ? Range.Center : FromMesh((ToMesh(Range.Min) + ToMesh(Range.Max)) / 2); } }

        // the point 5% of the box away from another one, along d
        private static Coordinates3D Step(IAxes3D axes, AxisLimits3D l, Coordinates3D point, Vector3d d)
        {
            return new Coordinates3D(Step(axes.XAxis, l.XRange, point.X, d.X), Step(axes.YAxis, l.YRange, point.Y, d.Y),
                                     Step(axes.ZAxis, l.ZRange, point.Z, d.Z));
        }

        private static double Step(IAxis3D axis, CoordinateRange range, double value, double d)
        {
            if (d == 0) return value;
            if (axis == null || axis.Scale == AxisScaleType.Linear) return value + d * (range.Max - range.Min) * 0.05;
            return axis.FromMesh(axis.ToMesh(value) + d * (axis.ToMesh(range.Max) - axis.ToMesh(range.Min)) * 0.05);
        }

        /// <summary>
        /// Screen direction (unit) at <paramref name="point"/> of the world direction <paramref name="d"/> (a step of 5%
        /// of the limits along it); <paramref name="fallback"/> when it cannot be projected. In perspective it differs
        /// from point to point, as lines converge to their vanishing point.
        /// </summary>
        private static Pixel ScreenDirectionAt(IAxes3D axes, Coordinates3D point, Vector3d d, AxesLayout3D layout, Pixel fallback)
        {
            if (d.X == 0 && d.Y == 0 && d.Z == 0) return fallback;
            AxisLimits3D l = layout.Limits;
            Coordinates3D step = Step(axes, l, point, d);
            Pixel p0, p1;
            if (!axes.TryGetPixel(point, out p0) || !axes.TryGetPixel(step, out p1)) return fallback;
            Pixel v = p1 - p0;
            return v.Length() < 1e-3f ? fallback : v.Normalized();
        }

        /// <summary>
        /// <paramref name="d"/>, or, when it runs almost along the axis on screen (a thin box seen at a grazing angle),
        /// the perpendicular to the axis on the same side, so ticks and labels never lie on the axis line.
        /// </summary>
        private static Pixel AwayFromAxis(Pixel d, Pixel along)
        {
            if (along.Length() < 0.5f) return d;
            float dot = d.X * along.X + d.Y * along.Y;
            const float MaxDot = 0.866f;   // within 30° of the axis
            if (Math.Abs(dot) < MaxDot) return d;
            var normal = new Pixel(-along.Y, along.X);
            float side = d.X * normal.X + d.Y * normal.Y;
            if (Math.Abs(side) < 1e-4f) side = normal.Y >= 0 ? 1 : -1;   // exactly along: below or right of the axis
            return side > 0 ? normal : new Pixel(-normal.X, -normal.Y);
        }

        /// <summary>Screen direction (unit) of the tick marks at the middle of the axis: the candidate that looks most horizontal.</summary>
        private Pixel TickScreenDirection(IAxes3D axes, AxesLayout3D layout, out Vector3d worldDirection)
        {
            worldDirection = new Vector3d(0, 0, 0);
            AxisLimits3D l = layout.Limits;
            Coordinates3D anchor = PointOnEdge(Middle, layout);
            Pixel p0;
            axes.TryGetPixel(anchor, out p0);

            Pixel best = new Pixel(0, 0);
            float bestScore = -1;
            foreach (Vector3d d in TickDirections(layout))
            {
                Coordinates3D step = Step(axes, l, anchor, d);
                Pixel p1;
                if (!axes.TryGetPixel(step, out p1)) continue;
                Pixel v = p1 - p0;
                if (v.Length() < 1e-3f) continue;
                Pixel u = v.Normalized();
                float score = Math.Abs(u.X) + 0.25f * v.Length() / (v.Length() + 1); // prefer horizontal, then longer
                if (score > bestScore) { bestScore = score; best = u; worldDirection = d; }
            }

            if (bestScore < 0)
            {
                // degenerate: fall back to "away from the box center"
                Pixel center;
                axes.TryGetPixel(l.Center, out center);
                best = (p0 - center).Normalized();
                if (best.Length() < 0.5f) best = new Pixel(0, 1);
            }
            return best;
        }

        /// <summary>Length in pixels of the longest of the three labeled axis lines (MATLAB normalizes TickLength by it).</summary>
        private static float LongestAxisPx(IAxes3D axes, AxesLayout3D l)
        {
            AxisLimits3D b = l.Limits;
            float longest = 0;
            longest = Math.Max(longest, ProjectedLength(axes, new Coordinates3D(b.XMin, l.FrontY, l.BackZ), new Coordinates3D(b.XMax, l.FrontY, l.BackZ)));
            longest = Math.Max(longest, ProjectedLength(axes, new Coordinates3D(l.FrontX, b.YMin, l.BackZ), new Coordinates3D(l.FrontX, b.YMax, l.BackZ)));
            longest = Math.Max(longest, ProjectedLength(axes, new Coordinates3D(l.ZEdgeX, l.ZEdgeY, b.ZMin), new Coordinates3D(l.ZEdgeX, l.ZEdgeY, b.ZMax)));
            return longest;
        }

        private static float ProjectedLength(IAxes3D axes, Coordinates3D a, Coordinates3D b)
        {
            Pixel pa, pb;
            return axes.TryGetPixel(a, out pa) && axes.TryGetPixel(b, out pb) ? pa.DistanceFrom(pb) : 0f;
        }

        /// <summary>Text alignment so that labels extend away from the axis along <paramref name="dir"/>.</summary>
        protected static Alignment AlignmentFor(Pixel dir)
        {
            const float t = 0.38f;
            int h = dir.X < -t ? 2 : (dir.X > t ? 0 : 1);  // 0 left, 1 center, 2 right (of the anchor)
            int v = dir.Y > t ? 0 : (dir.Y < -t ? 2 : 1);  // 0 upper, 1 middle, 2 lower
            Alignment[,] table =
            {
                { Alignment.UpperLeft, Alignment.UpperCenter, Alignment.UpperRight },
                { Alignment.MiddleLeft, Alignment.MiddleCenter, Alignment.MiddleRight },
                { Alignment.LowerLeft, Alignment.LowerCenter, Alignment.LowerRight },
            };
            return table[v, h];
        }

        /// <summary>1 if <paramref name="value"/> is at or above <paramref name="center"/>, otherwise -1.</summary>
        protected static double Sign(double value, double center) { return value >= center ? 1.0 : -1.0; }

        /// <inheritdoc/>
        public override string ToString() { return GetType().Name + " " + Range; }
    }

    /// <summary>X axis, drawn along the front-bottom edge parallel to X; ticks point along ±Y.</summary>
    public class XAxis3D : Axis3DBase
    {
        /// <summary>An X axis.</summary>
        public XAxis3D() : base(AxisDimension.X) { }

        /// <inheritdoc/>
        protected override Coordinates3D PointOnEdge(double value, AxesLayout3D l)
        {
            return new Coordinates3D(value, l.FrontY, l.BackZ);
        }

        /// <inheritdoc/>
        protected override IEnumerable<Vector3d> TickDirections(AxesLayout3D l)
        {
            yield return new Vector3d(0, Sign(l.FrontY, l.Limits.YRange.Center), 0);
        }
    }

    /// <summary>Y axis, drawn along the front-bottom edge parallel to Y; ticks point along ±X.</summary>
    public class YAxis3D : Axis3DBase
    {
        /// <summary>A Y axis.</summary>
        public YAxis3D() : base(AxisDimension.Y) { }

        /// <inheritdoc/>
        protected override Coordinates3D PointOnEdge(double value, AxesLayout3D l)
        {
            return new Coordinates3D(l.FrontX, value, l.BackZ);
        }

        /// <inheritdoc/>
        protected override IEnumerable<Vector3d> TickDirections(AxesLayout3D l)
        {
            yield return new Vector3d(Sign(l.FrontX, l.Limits.XRange.Center), 0, 0);
        }
    }

    /// <summary>Z axis, drawn along the vertical side edge furthest left on screen; ticks point along ±X or ±Y.</summary>
    public class ZAxis3D : Axis3DBase
    {
        /// <summary>A Z axis, with its label turned 90°.</summary>
        public ZAxis3D() : base(AxisDimension.Z) { LabelRotation = 90f; }

        /// <inheritdoc/>
        protected override Coordinates3D PointOnEdge(double value, AxesLayout3D l)
        {
            return new Coordinates3D(l.ZEdgeX, l.ZEdgeY, value);
        }

        /// <inheritdoc/>
        protected override IEnumerable<Vector3d> TickDirections(AxesLayout3D l)
        {
            yield return new Vector3d(Sign(l.ZEdgeX, l.Limits.XRange.Center), 0, 0);
            yield return new Vector3d(0, Sign(l.ZEdgeY, l.Limits.YRange.Center), 0);
        }
    }
}
