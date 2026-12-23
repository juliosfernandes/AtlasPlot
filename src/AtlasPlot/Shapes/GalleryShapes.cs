using System;
using SkiaSharp;
using Coordinates = ScottPlot.Coordinates;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Shapes
{
    /// <summary>A shape of the gallery: a box with a fixed number of yellow handles.</summary>
    public abstract class BoxShape : Shape2D
    {
        /// <summary>A shape of <paramref name="width"/> × <paramref name="height"/> centered on <paramref name="center"/>.</summary>
        protected BoxShape(Coordinates center, double width, double height, params double[] adjustments) : base(adjustments.Length)
        {
            Center = center; Width = width; Height = height;
            for (int i = 0; i < adjustments.Length; i++) Adjustments[i] = adjustments[i];
        }

        internal static float Clamp(float v, float lo, float hi) { return Math.Max(lo, Math.Min(hi, v)); }

        internal static void Polygon(SKPath path, params SKPoint[] points)
        {
            path.MoveTo(points[0]);
            for (int i = 1; i < points.Length; i++) path.LineTo(points[i]);
            path.Close();
        }
    }

    /// <summary>A triangle: isosceles, its apex moved by the yellow handle, or right-angled (<see cref="IsRight"/>).</summary>
    public class TriangleShape : BoxShape
    {
        /// <summary>A triangle in the box of <paramref name="width"/> × <paramref name="height"/> centered on <paramref name="center"/>.</summary>
        public TriangleShape(Coordinates center, double width, double height) : base(center, width, height, 0.5) { }

        /// <summary>A triangle centered on (0, 0), 1 × 1.</summary>
        public TriangleShape() : this(new Coordinates(0, 0), 1, 1) { }

        /// <inheritdoc/>
        public override string Kind { get { return "Triangle"; } }

        /// <summary>A right triangle: the apex over the left corner, no yellow handle.</summary>
        public bool IsRight { get; set; }

        /// <summary>Where the apex is across the top, from 0 (left) to 1 (right).</summary>
        public double Apex { get { return Adjustments[0]; } set { Adjustments[0] = Math.Max(0, Math.Min(1, value)); } }

        /// <inheritdoc/>
        protected internal override void AddOutline(SKPath path, float hw, float hh)
        {
            float x = IsRight ? -hw : (float)(-hw + 2 * hw * Apex);
            Polygon(path, new SKPoint(x, -hh), new SKPoint(hw, hh), new SKPoint(-hw, hh));
        }

        /// <inheritdoc/>
        protected internal override Pixel[] GetAdjustHandles(float hw, float hh)
        {
            return IsRight ? new Pixel[0] : new[] { new Pixel((float)(-hw + 2 * hw * Apex), -hh) };
        }

        /// <inheritdoc/>
        protected internal override void SetAdjustment(int index, Pixel local, float hw, float hh)
        {
            if (hw > 0) Apex = (local.X + hw) / (2 * hw);
        }

        /// <inheritdoc/>
        protected internal override SKRect GetTextRect(float hw, float hh)
        {
            float p = TextPadding;
            return new SKRect(-hw / 2 + p, 0 + p, hw / 2 - p, hh - p);
        }
    }

    /// <summary>A parallelogram, its slant set by the yellow handle.</summary>
    public class ParallelogramShape : BoxShape
    {
        /// <summary>A parallelogram in the box of <paramref name="width"/> × <paramref name="height"/>.</summary>
        public ParallelogramShape(Coordinates center, double width, double height) : base(center, width, height, 0.25) { }

        /// <summary>A parallelogram centered on (0, 0), 1 × 1.</summary>
        public ParallelogramShape() : this(new Coordinates(0, 0), 1, 1) { }

        /// <inheritdoc/>
        public override string Kind { get { return "Parallelogram"; } }

        /// <summary>The slant: how far the top is shifted right, as a fraction of the width (0 to 1).</summary>
        public double Slant { get { return Adjustments[0]; } set { Adjustments[0] = Math.Max(0, Math.Min(1, value)); } }

        /// <inheritdoc/>
        protected internal override void AddOutline(SKPath path, float hw, float hh)
        {
            float s = (float)(2 * hw * Slant);
            Polygon(path, new SKPoint(-hw + s, -hh), new SKPoint(hw, -hh), new SKPoint(hw - s, hh), new SKPoint(-hw, hh));
        }

        /// <inheritdoc/>
        protected internal override Pixel[] GetAdjustHandles(float hw, float hh) { return new[] { new Pixel((float)(-hw + 2 * hw * Slant), -hh) }; }

        /// <inheritdoc/>
        protected internal override void SetAdjustment(int index, Pixel local, float hw, float hh)
        {
            if (hw > 0) Slant = (local.X + hw) / (2 * hw);
        }
    }

    /// <summary>A trapezoid, narrower at the top by the yellow handle.</summary>
    public class TrapezoidShape : BoxShape
    {
        /// <summary>A trapezoid in the box of <paramref name="width"/> × <paramref name="height"/>.</summary>
        public TrapezoidShape(Coordinates center, double width, double height) : base(center, width, height, 0.25) { }

        /// <summary>A trapezoid centered on (0, 0), 1 × 1.</summary>
        public TrapezoidShape() : this(new Coordinates(0, 0), 1, 1) { }

        /// <inheritdoc/>
        public override string Kind { get { return "Trapezoid"; } }

        /// <summary>How far each top corner comes in, as a fraction of the width (0 to 0.5).</summary>
        public double Inset { get { return Adjustments[0]; } set { Adjustments[0] = Math.Max(0, Math.Min(0.5, value)); } }

        /// <inheritdoc/>
        protected internal override void AddOutline(SKPath path, float hw, float hh)
        {
            float s = (float)(2 * hw * Inset);
            Polygon(path, new SKPoint(-hw + s, -hh), new SKPoint(hw - s, -hh), new SKPoint(hw, hh), new SKPoint(-hw, hh));
        }

        /// <inheritdoc/>
        protected internal override Pixel[] GetAdjustHandles(float hw, float hh) { return new[] { new Pixel((float)(-hw + 2 * hw * Inset), -hh) }; }

        /// <inheritdoc/>
        protected internal override void SetAdjustment(int index, Pixel local, float hw, float hh)
        {
            if (hw > 0) Inset = (local.X + hw) / (2 * hw);
        }
    }

    /// <summary>
    /// A polygon of <see cref="Sides"/> sides in its box: a pentagon with its point up, a hexagon with its points left
    /// and right and an octagon with cut corners (both with a yellow handle for the cut), or any regular polygon.
    /// </summary>
    public class RegularPolygonShape : BoxShape
    {
        /// <summary>A polygon of <paramref name="sides"/> sides in the box of <paramref name="width"/> × <paramref name="height"/>.</summary>
        public RegularPolygonShape(Coordinates center, double width, double height, int sides = 6)
            : base(center, width, height, sides == 8 ? 0.2929 : 0.25)
        {
            Sides = sides;
        }

        /// <summary>A hexagon centered on (0, 0), 1 × 1.</summary>
        public RegularPolygonShape() : this(new Coordinates(0, 0), 1, 1) { }

        /// <inheritdoc/>
        public override string Kind { get { return "Polygon"; } }

        /// <summary>The number of sides (3 or more).</summary>
        public int Sides
        {
            get { return sides; }
            set { sides = Math.Max(3, value); }
        }

        private int sides = 6;

        /// <summary>For a hexagon or an octagon, the cut of the corners as a fraction of the box.</summary>
        public double Cut { get { return Adjustments[0]; } set { Adjustments[0] = Math.Max(0, Math.Min(0.5, value)); } }

        /// <inheritdoc/>
        protected internal override void AddOutline(SKPath path, float hw, float hh)
        {
            if (Sides == 6)
            {
                float c = (float)(2 * hw * Cut);
                Polygon(path, new SKPoint(-hw, 0), new SKPoint(-hw + c, -hh), new SKPoint(hw - c, -hh), new SKPoint(hw, 0), new SKPoint(hw - c, hh), new SKPoint(-hw + c, hh));
                return;
            }
            if (Sides == 8)
            {
                float cx = (float)(2 * hw * Cut), cy = (float)(2 * hh * Cut);
                Polygon(path, new SKPoint(-hw + cx, -hh), new SKPoint(hw - cx, -hh), new SKPoint(hw, -hh + cy), new SKPoint(hw, hh - cy),
                        new SKPoint(hw - cx, hh), new SKPoint(-hw + cx, hh), new SKPoint(-hw, hh - cy), new SKPoint(-hw, -hh + cy));
                return;
            }
            // a regular polygon with a point up, stretched to fill the box
            var points = new SKPoint[Sides];
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < Sides; i++)
            {
                double a = -Math.PI / 2 + 2 * Math.PI * i / Sides;
                points[i] = new SKPoint((float)Math.Cos(a), (float)Math.Sin(a));
                minX = Math.Min(minX, points[i].X); maxX = Math.Max(maxX, points[i].X);
                minY = Math.Min(minY, points[i].Y); maxY = Math.Max(maxY, points[i].Y);
            }
            for (int i = 0; i < Sides; i++)
                points[i] = new SKPoint(-hw + (points[i].X - minX) / (maxX - minX) * 2 * hw, -hh + (points[i].Y - minY) / (maxY - minY) * 2 * hh);
            Polygon(path, points);
        }

        /// <inheritdoc/>
        protected internal override Pixel[] GetAdjustHandles(float hw, float hh)
        {
            if (Sides != 6 && Sides != 8) return new Pixel[0];
            return new[] { new Pixel((float)(-hw + 2 * hw * Cut), -hh) };
        }

        /// <inheritdoc/>
        protected internal override void SetAdjustment(int index, Pixel local, float hw, float hh)
        {
            if (hw > 0) Cut = (local.X + hw) / (2 * hw);
        }
    }

    /// <summary>A star of <see cref="Points"/> points; the yellow handle sets the depth between them.</summary>
    public class StarShape : BoxShape
    {
        /// <summary>A star of <paramref name="points"/> points in the box of <paramref name="width"/> × <paramref name="height"/>.</summary>
        public StarShape(Coordinates center, double width, double height, int points = 5) : base(center, width, height, 0.38)
        {
            Points = points;
        }

        /// <summary>A five-pointed star centered on (0, 0), 1 × 1.</summary>
        public StarShape() : this(new Coordinates(0, 0), 1, 1) { }

        /// <inheritdoc/>
        public override string Kind { get { return "Star"; } }

        /// <summary>The number of points (3 or more).</summary>
        public int Points
        {
            get { return points; }
            set { points = Math.Max(3, value); }
        }

        private int points = 5;

        /// <summary>The inner radius, as a fraction of the outer one (0 to 1).</summary>
        public double InnerRadius { get { return Adjustments[0]; } set { Adjustments[0] = Math.Max(0, Math.Min(1, value)); } }

        /// <inheritdoc/>
        protected internal override void AddOutline(SKPath path, float hw, float hh)
        {
            var p = new SKPoint[2 * Points];
            for (int i = 0; i < p.Length; i++)
            {
                double a = -Math.PI / 2 + Math.PI * i / Points;
                double r = i % 2 == 0 ? 1 : InnerRadius;
                p[i] = new SKPoint((float)(hw * r * Math.Cos(a)), (float)(hh * r * Math.Sin(a)));
            }
            Polygon(path, p);
        }

        /// <inheritdoc/>
        protected internal override Pixel[] GetAdjustHandles(float hw, float hh)
        {
            // on the inner point after the top one
            double a = -Math.PI / 2 + Math.PI / Points;
            return new[] { new Pixel((float)(hw * InnerRadius * Math.Cos(a)), (float)(hh * InnerRadius * Math.Sin(a))) };
        }

        /// <inheritdoc/>
        protected internal override void SetAdjustment(int index, Pixel local, float hw, float hh)
        {
            if (hw <= 0 || hh <= 0) return;
            double x = local.X / hw, y = local.Y / hh;
            InnerRadius = Math.Sqrt(x * x + y * y);
        }

        /// <inheritdoc/>
        protected internal override SKRect GetTextRect(float hw, float hh)
        {
            float k = (float)InnerRadius * 0.8f, p = TextPadding;
            return new SKRect(-hw * k + p, -hh * k + p, hw * k - p, hh * k - p);
        }
    }

    /// <summary>
    /// A piece of the ellipse in its box between two angles: an open arc (<see cref="ArcShape"/>) or a pie slice
    /// (<see cref="PieShape"/>). The two yellow handles move its ends.
    /// </summary>
    public abstract class EllipseSegmentShape : BoxShape
    {
        /// <summary>A piece of the ellipse of <paramref name="width"/> × <paramref name="height"/> from <paramref name="start"/> to <paramref name="end"/> degrees.</summary>
        protected EllipseSegmentShape(Coordinates center, double width, double height, double start, double end)
            : base(center, width, height, start / 360, end / 360) { }

        /// <summary>The first end, in degrees clockwise from the right (0 to 360).</summary>
        public double StartAngle { get { return Adjustments[0] * 360; } set { Adjustments[0] = Normal(value) / 360; } }

        /// <summary>The second end, in degrees clockwise from the right.</summary>
        public double EndAngle { get { return Adjustments[1] * 360; } set { Adjustments[1] = Normal(value) / 360; } }

        private static double Normal(double degrees) { return ((degrees % 360) + 360) % 360; }

        internal float Sweep { get { float s = (float)(EndAngle - StartAngle); return s <= 0 ? s + 360 : s; } }

        internal static Pixel OnEllipse(double degrees, float hw, float hh)
        {
            double a = degrees * Math.PI / 180;
            return new Pixel((float)(hw * Math.Cos(a)), (float)(hh * Math.Sin(a)));
        }

        /// <inheritdoc/>
        protected internal override Pixel[] GetAdjustHandles(float hw, float hh)
        {
            return new[] { OnEllipse(StartAngle, hw, hh), OnEllipse(EndAngle, hw, hh) };
        }

        /// <inheritdoc/>
        protected internal override void SetAdjustment(int index, Pixel local, float hw, float hh)
        {
            if (hw <= 0 || hh <= 0) return;
            double a = Math.Atan2(local.Y / hh, local.X / hw) * 180 / Math.PI;
            if (index == 0) StartAngle = a; else EndAngle = a;
        }
    }

    /// <summary>An open arc of an ellipse (no fill), from <see cref="EllipseSegmentShape.StartAngle"/> to <see cref="EllipseSegmentShape.EndAngle"/>.</summary>
    public class ArcShape : EllipseSegmentShape
    {
        /// <summary>A quarter arc of the ellipse of <paramref name="width"/> × <paramref name="height"/>, from the top to the right.</summary>
        public ArcShape(Coordinates center, double width, double height) : base(center, width, height, 270, 0)
        {
            FillStyle.IsVisible = false;
            LineStyle.Color = DefaultFillColor;
            LineStyle.Width = 1.5f;
        }

        /// <summary>An arc centered on (0, 0), 1 × 1.</summary>
        public ArcShape() : this(new Coordinates(0, 0), 1, 1) { }

        /// <inheritdoc/>
        public override string Kind { get { return "Arc"; } }

        /// <inheritdoc/>
        public override bool HasText { get { return false; } }

        /// <inheritdoc/>
        protected internal override void AddOutline(SKPath path, float hw, float hh)
        {
            path.AddArc(new SKRect(-hw, -hh, hw, hh), (float)StartAngle, Sweep);
        }
    }

    /// <summary>A pie slice of an ellipse, from <see cref="EllipseSegmentShape.StartAngle"/> to <see cref="EllipseSegmentShape.EndAngle"/> through the center.</summary>
    public class PieShape : EllipseSegmentShape
    {
        /// <summary>Three quarters of the ellipse of <paramref name="width"/> × <paramref name="height"/>.</summary>
        public PieShape(Coordinates center, double width, double height) : base(center, width, height, 0, 270) { }

        /// <summary>A pie centered on (0, 0), 1 × 1.</summary>
        public PieShape() : this(new Coordinates(0, 0), 1, 1) { }

        /// <inheritdoc/>
        public override string Kind { get { return "Pie"; } }

        /// <inheritdoc/>
        protected internal override void AddOutline(SKPath path, float hw, float hh)
        {
            path.MoveTo(0, 0);
            path.ArcTo(new SKRect(-hw, -hh, hw, hh), (float)StartAngle, Sweep, false);
            path.Close();
        }

        /// <inheritdoc/>
        protected internal override SKRect GetTextRect(float hw, float hh)
        {
            float k = 0.5f, p = TextPadding;
            return new SKRect(-hw * k + p, -hh * k + p, hw * k - p, hh * k - p);
        }
    }

    /// <summary>A block arrow pointing right: one yellow handle sets the thickness of the shaft, the other the length of the head.</summary>
    public class BlockArrowShape : BoxShape
    {
        /// <summary>A block arrow in the box of <paramref name="width"/> × <paramref name="height"/>.</summary>
        public BlockArrowShape(Coordinates center, double width, double height) : base(center, width, height, 0.5, 0.35) { }

        /// <summary>A block arrow centered on (0, 0), 1 × 1.</summary>
        public BlockArrowShape() : this(new Coordinates(0, 0), 1, 1) { }

        /// <inheritdoc/>
        public override string Kind { get { return "BlockArrow"; } }

        /// <summary>The thickness of the shaft, as a fraction of the height (0 to 1).</summary>
        public double Shaft { get { return Adjustments[0]; } set { Adjustments[0] = Math.Max(0, Math.Min(1, value)); } }

        /// <summary>The length of the head, as a fraction of the width (0 to 1): resized, the arrow keeps its proportions.</summary>
        public double Head { get { return Adjustments[1]; } set { Adjustments[1] = Math.Max(0, Math.Min(1, value)); HeadOfHeight = false; } }

        /// <summary>
        /// True for an arrow of an older file, whose head is a fraction of the height: how long that is needs the size on
        /// screen, so it becomes a fraction of the width when it is first drawn.
        /// </summary>
        internal bool HeadOfHeight { get; set; }

        private float HeadLength(float hw, float hh)
        {
            if (HeadOfHeight && hw > 0) Head = Adjustments[1] * hh / hw;
            return (float)(Head * 2 * hw);
        }

        /// <inheritdoc/>
        protected internal override void AddOutline(SKPath path, float hw, float hh)
        {
            float s = (float)(Shaft * hh), x = hw - HeadLength(hw, hh);
            Polygon(path, new SKPoint(-hw, -s), new SKPoint(x, -s), new SKPoint(x, -hh), new SKPoint(hw, 0),
                    new SKPoint(x, hh), new SKPoint(x, s), new SKPoint(-hw, s));
        }

        /// <inheritdoc/>
        protected internal override Pixel[] GetAdjustHandles(float hw, float hh)
        {
            float x = hw - HeadLength(hw, hh);
            return new[] { new Pixel(-hw, (float)(-Shaft * hh)), new Pixel(x, -hh) };
        }

        /// <inheritdoc/>
        protected internal override void SetAdjustment(int index, Pixel local, float hw, float hh)
        {
            if (hw <= 0 || hh <= 0) return;
            if (index == 0) Shaft = -local.Y / hh;
            else Head = (hw - local.X) / (2 * hw);
        }

        /// <inheritdoc/>
        protected internal override SKRect GetTextRect(float hw, float hh)
        {
            float s = (float)(Shaft * hh), p = TextPadding;
            return new SKRect(-hw + p, -s + p / 2, hw - HeadLength(hw, hh) / 2 - p, s - p / 2);
        }
    }

    /// <summary>A speech bubble: a rectangle with a tail whose tip the yellow handle moves anywhere.</summary>
    public class CalloutShape : BoxShape
    {
        /// <summary>A callout of <paramref name="width"/> × <paramref name="height"/>, its tail below its left half.</summary>
        public CalloutShape(Coordinates center, double width, double height) : base(center, width, height, -0.25, 0.85) { }

        /// <summary>A callout centered on (0, 0), 1 × 1.</summary>
        public CalloutShape() : this(new Coordinates(0, 0), 1, 1) { }

        /// <inheritdoc/>
        public override string Kind { get { return "Callout"; } }

        /// <summary>The tip of the tail across the box, from its center (−0.5 is the left edge; beyond it, outside).</summary>
        public double TipX { get { return Adjustments[0]; } set { Adjustments[0] = value; } }

        /// <summary>The tip of the tail down the box, from its center (0.5 is the bottom edge).</summary>
        public double TipY { get { return Adjustments[1]; } set { Adjustments[1] = value; } }

        /// <inheritdoc/>
        protected internal override void AddOutline(SKPath path, float hw, float hh)
        {
            var tip = new SKPoint((float)(TipX * 2 * hw), (float)(TipY * 2 * hh));
            bool inside = Math.Abs(tip.X) <= hw && Math.Abs(tip.Y) <= hh;
            // the tail leaves from the edge the tip is beyond, a fifth of that edge wide, toward the tip
            bool vertical = !inside && Math.Abs(tip.Y) / Math.Max(hh, 1e-3f) >= Math.Abs(tip.X) / Math.Max(hw, 1e-3f);
            var corners = new[] { new SKPoint(-hw, -hh), new SKPoint(hw, -hh), new SKPoint(hw, hh), new SKPoint(-hw, hh) };
            int edge = inside ? -1 : vertical ? (tip.Y < 0 ? 0 : 2) : (tip.X > 0 ? 1 : 3);
            path.MoveTo(corners[0]);
            for (int i = 0; i < 4; i++)
            {
                SKPoint a = corners[i], b = corners[(i + 1) % 4];
                if (i == edge)
                {
                    bool across = edge == 0 || edge == 2;
                    float length = across ? 2 * hw : 2 * hh, half = length / 10;
                    float along = across ? Clamp(tip.X * 0.5f, -hw + half, hw - half) : Clamp(tip.Y * 0.5f, -hh + half, hh - half);
                    // the base, in the direction the edge is drawn
                    float dir = (edge == 0 || edge == 1) ? 1 : -1;
                    SKPoint b1 = across ? new SKPoint(along - dir * half, a.Y) : new SKPoint(a.X, along - dir * half);
                    SKPoint b2 = across ? new SKPoint(along + dir * half, a.Y) : new SKPoint(a.X, along + dir * half);
                    path.LineTo(b1);
                    path.LineTo(tip);
                    path.LineTo(b2);
                }
                if (i < 3) path.LineTo(b);
            }
            path.Close();
        }

        /// <inheritdoc/>
        protected internal override Pixel[] GetAdjustHandles(float hw, float hh)
        {
            return new[] { new Pixel((float)(TipX * 2 * hw), (float)(TipY * 2 * hh)) };
        }

        /// <inheritdoc/>
        protected internal override void SetAdjustment(int index, Pixel local, float hw, float hh)
        {
            if (hw > 0) TipX = local.X / (2 * hw);
            if (hh > 0) TipY = local.Y / (2 * hh);
        }
    }

    /// <summary>
    /// A picture: an image stretched to its box. Its corner handles keep its proportions unless
    /// <see cref="LockAspect"/> is false; Shift does the opposite.
    /// </summary>
    public class ImageShape : BoxShape
    {
        /// <summary>A picture of <paramref name="image"/> in the box of <paramref name="width"/> × <paramref name="height"/>.</summary>
        public ImageShape(Coordinates center, double width, double height, SKImage image) : base(center, width, height)
        {
            Image = image;
            FillStyle.IsVisible = false;
            LineStyle.IsVisible = false;
        }

        /// <summary>An empty picture centered on (0, 0), 1 × 1.</summary>
        public ImageShape() : this(new Coordinates(0, 0), 1, 1, null) { }

        /// <summary>A picture of the image file at <paramref name="path"/> (PNG, JPEG...).</summary>
        public static ImageShape FromFile(string path, Coordinates center, double width, double height)
        {
            return new ImageShape(center, width, height, SKImage.FromEncodedData(path));
        }

        /// <inheritdoc/>
        public override string Kind { get { return "Image"; } }

        /// <summary>The image (owned by the caller).</summary>
        public SKImage Image { get; set; }

        /// <inheritdoc/>
        public override bool KeepsProportions { get { return LockAspect; } }

        /// <summary>The corner handles keep the proportions (true by default, as for pictures in PowerPoint).</summary>
        public bool LockAspect { get; set; } = true;

        /// <inheritdoc/>
        public override bool HasText { get { return false; } }

        /// <inheritdoc/>
        protected override bool HitsInside { get { return true; } }

        /// <inheritdoc/>
        protected internal override void AddOutline(SKPath path, float hw, float hh)
        {
            path.AddRect(new SKRect(-hw, -hh, hw, hh));
        }

        /// <inheritdoc/>
        protected internal override void Draw(SKCanvas canvas, ShapeMap map, bool text)
        {
            ShapeFrame f = GetFrame(map);
            if (Image != null)
            {
                canvas.Save();
                SKMatrix toWorld = f.LocalToWorld();
                canvas.Concat(ref toWorld);
                using (var paint = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = true })
                    canvas.DrawImage(Image, new SKRect(-f.Width / 2, -f.Height / 2, f.Width / 2, f.Height / 2), paint);
                canvas.Restore();
            }
            base.Draw(canvas, map, false);
        }
    }

    /// <summary>
    /// An icon as a shape (PowerPoint's Insert &gt; Icons): an SVG drawing, an image or a drawing of an
    /// <see cref="Icons.IconSource"/>, in <see cref="Color"/> where the SVG says <c>currentColor</c> (or everywhere when
    /// the icon is <see cref="Icons.IconSource.Monochrome"/>). It moves, turns and resizes like a picture.
    /// </summary>
    public class IconShape : ImageShape
    {
        /// <summary>An icon of <paramref name="icon"/> in the box of <paramref name="width"/> × <paramref name="height"/>.</summary>
        public IconShape(Coordinates center, double width, double height, Icons.IconSource icon) : base(center, width, height, null)
        {
            Icon = icon;
        }

        /// <summary>An empty icon centered on (0, 0), 1 × 1.</summary>
        public IconShape() : this(new Coordinates(0, 0), 1, 1, null) { }

        /// <inheritdoc/>
        public override string Kind { get { return "Icon"; } }

        /// <summary>The icon drawn.</summary>
        public Icons.IconSource Icon { get; set; }

        /// <summary>The icon's color where its SVG says <c>currentColor</c> (Office's dark gray by default).</summary>
        public ScottPlot.Color Color { get; set; } = new ScottPlot.Color(64, 64, 64);

        /// <inheritdoc/>
        protected internal override void Draw(SKCanvas canvas, ShapeMap map, bool text)
        {
            ShapeFrame f = GetFrame(map);
            if (Icon != null)
            {
                canvas.Save();
                SKMatrix toWorld = f.LocalToWorld();
                canvas.Concat(ref toWorld);
                Icon.Draw(canvas, new SKRect(-f.Width / 2, -f.Height / 2, f.Width / 2, f.Height / 2), Color);
                canvas.Restore();
            }
            base.Draw(canvas, map, false);
        }
    }
}
