using System;
using SkiaSharp;
using Coordinates = ScottPlot.Coordinates;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Shapes
{
    /// <summary>
    /// A straight line from <see cref="Start"/> to <see cref="End"/>, with an optional arrowhead or dot at each end.
    /// Its handles are its two ends; Shift keeps the angle to steps of 15°, as in PowerPoint.
    /// </summary>
    public class LineShape : Shape2D
    {
        /// <summary>A line from <paramref name="start"/> to <paramref name="end"/>.</summary>
        public LineShape(Coordinates start, Coordinates end)
        {
            Start = start; End = end;
            FillStyle.IsVisible = false;
            LineStyle.Color = DefaultFillColor;
            LineStyle.Width = 1.5f;
        }

        /// <summary>A line from (0, 0) to (1, 1).</summary>
        public LineShape() : this(new Coordinates(0, 0), new Coordinates(1, 1)) { }

        /// <inheritdoc/>
        public override string Kind { get { return "Line"; } }

        /// <summary>The first end, in <see cref="Shape2D.Units"/>.</summary>
        public Coordinates Start { get; set; }

        /// <summary>The second end.</summary>
        public Coordinates End { get; set; }

        /// <summary>What is drawn at <see cref="Start"/>.</summary>
        public LineCap StartCap { get; set; }

        /// <summary>What is drawn at <see cref="End"/>.</summary>
        public LineCap EndCap { get; set; }

        /// <inheritdoc/>
        public override bool HasText { get { return false; } }

        /// <summary>The middle of the line; setting it moves both ends.</summary>
        public override Coordinates Center
        {
            get { return new Coordinates((Start.X + End.X) / 2, (Start.Y + End.Y) / 2); }
            set
            {
                Coordinates c = Center;
                double dx = value.X - c.X, dy = value.Y - c.Y;
                Start = new Coordinates(Start.X + dx, Start.Y + dy);
                End = new Coordinates(End.X + dx, End.Y + dy);
            }
        }

        /// <summary>The horizontal extent (read only: move the ends).</summary>
        public override double Width { get { return Math.Abs(End.X - Start.X); } set { } }

        /// <summary>The vertical extent (read only: move the ends).</summary>
        public override double Height { get { return Math.Abs(End.Y - Start.Y); } set { } }

        /// <inheritdoc/>
        public override ShapeState GetState()
        {
            ShapeState s = base.GetState();
            s.Start = Start;
            s.End = End;
            return s;
        }

        /// <inheritdoc/>
        public override void SetState(ShapeState state)
        {
            Start = state.Start;
            End = state.End;
            Text = state.Text ?? "";
        }

        internal override ShapeFrame GetFrame(ShapeMap map)
        {
            Pixel a = map.ToPixel(Start, Units), b = map.ToPixel(End, Units);
            float dx = b.X - a.X, dy = b.Y - a.Y;
            return new ShapeFrame(new Pixel((a.X + b.X) / 2, (a.Y + b.Y) / 2), (float)Math.Sqrt(dx * dx + dy * dy), 0,
                                  (float)(Math.Atan2(dy, dx) * 180 / Math.PI), false, false);
        }

        internal override void SetFrame(ShapeFrame frame, ShapeMap map)
        {
            double a = frame.Rotation * Math.PI / 180;
            float hx = (float)(Math.Cos(a) * frame.Width / 2), hy = (float)(Math.Sin(a) * frame.Width / 2);
            Start = map.ToUnits(new Pixel(frame.Center.X - hx, frame.Center.Y - hy), Units);
            End = map.ToUnits(new Pixel(frame.Center.X + hx, frame.Center.Y + hy), Units);
        }

        internal override void MoveBy(Pixel delta, ShapeMap map)
        {
            Pixel a = map.ToPixel(Start, Units), b = map.ToPixel(End, Units);
            Start = map.ToUnits(new Pixel(a.X + delta.X, a.Y + delta.Y), Units);
            End = map.ToUnits(new Pixel(b.X + delta.X, b.Y + delta.Y), Units);
        }

        /// <inheritdoc/>
        protected internal override void AddOutline(SKPath path, float hw, float hh)
        {
            path.MoveTo(-hw, 0);
            path.LineTo(hw, 0);
        }

        internal override void Draw(SKCanvas canvas, ShapeMap map, bool text)
        {
            Pixel a = map.ToPixel(Start, Units), b = map.ToPixel(End, Units);
            if (!LineStyle.IsVisible || LineStyle.Width <= 0) return;
            float size = Math.Max(8, LineStyle.Width * 4);
            // the line stops at the base of an arrowhead, so its square end does not poke out of the point
            Pixel from = Shorten(a, b, StartCap == LineCap.Arrow ? size * 0.8f : 0);
            Pixel to = Shorten(b, a, EndCap == LineCap.Arrow ? size * 0.8f : 0);
            using (var path = new SKPath())
            using (var paint = ScottPlot.Paint.NewDisposablePaint())
            {
                path.MoveTo(from.X, from.Y);
                path.LineTo(to.X, to.Y);
                LineStyle.Render(canvas, path, paint);
            }
            using (var fill = new SKPaint { Color = Sk(LineStyle.Color), IsAntialias = true, Style = SKPaintStyle.Fill })
            {
                DrawCap(canvas, StartCap, a, b, size, fill);
                DrawCap(canvas, EndCap, b, a, size, fill);
            }
        }

        private static Pixel Shorten(Pixel tip, Pixel other, float by)
        {
            float dx = other.X - tip.X, dy = other.Y - tip.Y, d = (float)Math.Sqrt(dx * dx + dy * dy);
            if (by <= 0 || d < 1e-3f) return tip;
            by = Math.Min(by, d);
            return new Pixel(tip.X + dx / d * by, tip.Y + dy / d * by);
        }

        private static void DrawCap(SKCanvas canvas, LineCap cap, Pixel tip, Pixel other, float size, SKPaint fill)
        {
            if (cap == LineCap.None) return;
            if (cap == LineCap.Oval) { canvas.DrawCircle(tip.X, tip.Y, size * 0.4f, fill); return; }
            float dx = tip.X - other.X, dy = tip.Y - other.Y, d = (float)Math.Sqrt(dx * dx + dy * dy);
            if (d < 1e-3f) return;
            float ux = dx / d, uy = dy / d;
            using (var path = new SKPath())
            {
                path.MoveTo(tip.X, tip.Y);
                path.LineTo(tip.X - ux * size - uy * size * 0.5f, tip.Y - uy * size + ux * size * 0.5f);
                path.LineTo(tip.X - ux * size + uy * size * 0.5f, tip.Y - uy * size - ux * size * 0.5f);
                path.Close();
                canvas.DrawPath(path, fill);
            }
        }
    }
}
