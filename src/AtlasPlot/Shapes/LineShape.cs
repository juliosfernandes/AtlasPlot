using System;
using System.Collections.Generic;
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
        public LineShape(Coordinates start, Coordinates end) : this(start, end, 0) { }

        /// <summary>A line with <paramref name="adjustments"/> yellow handles (for kinds of lines that bend).</summary>
        protected LineShape(Coordinates start, Coordinates end, int adjustments) : base(adjustments)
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
            for (int i = 0; i < Adjustments.Length && i < state.Adjustments.Length; i++) Adjustments[i] = state.Adjustments[i];
            ReadData(state.Data != null ? state.Data.Clone() : new ShapeData());
        }

        /// <inheritdoc/>
        protected internal override ShapeFrame GetFrame(ShapeMap map)
        {
            Pixel a = map.ToPixel(Start, Units), b = map.ToPixel(End, Units);
            float dx = b.X - a.X, dy = b.Y - a.Y;
            return new ShapeFrame(new Pixel((a.X + b.X) / 2, (a.Y + b.Y) / 2), (float)Math.Sqrt(dx * dx + dy * dy), 0,
                                  (float)(Math.Atan2(dy, dx) * 180 / Math.PI), false, false);
        }

        /// <inheritdoc/>
        protected internal override void SetFrame(ShapeFrame frame, ShapeMap map)
        {
            double a = frame.Rotation * Math.PI / 180;
            float hx = (float)(Math.Cos(a) * frame.Width / 2), hy = (float)(Math.Sin(a) * frame.Width / 2);
            Start = map.ToUnits(new Pixel(frame.Center.X - hx, frame.Center.Y - hy), Units);
            End = map.ToUnits(new Pixel(frame.Center.X + hx, frame.Center.Y + hy), Units);
        }

        /// <inheritdoc/>
        protected internal override void MoveBy(Pixel delta, ShapeMap map)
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

        /// <inheritdoc/>
        protected internal override void SetPoints(IReadOnlyList<Pixel> points, bool closed, ShapeMap map)
        {
            Start = map.ToUnits(points[0], Units);
            End = map.ToUnits(points[points.Count - 1], Units);
        }

        /// <summary>The points of the line on screen, from <see cref="Start"/> to <see cref="End"/>.</summary>
        protected internal virtual Pixel[] Points(ShapeMap map)
        {
            return new[] { map.ToPixel(Start, Units), map.ToPixel(End, Units) };
        }

        /// <inheritdoc/>
        protected internal override SKPath OutlineOnScreen(ShapeMap map)
        {
            Pixel[] p = Points(map);
            var path = new SKPath();
            path.MoveTo(p[0].X, p[0].Y);
            for (int i = 1; i < p.Length; i++) path.LineTo(p[i].X, p[i].Y);
            return path;
        }

        /// <inheritdoc/>
        protected internal override void Draw(SKCanvas canvas, ShapeMap map, bool text)
        {
            Pixel[] p = Points(map);
            if (!LineStyle.IsVisible || LineStyle.Width <= 0 || p.Length < 2) return;
            float size = Math.Max(8, LineStyle.Width * 4);
            // the line stops at the base of an arrowhead, so its square end does not poke out of the point
            int n = p.Length;
            Pixel from = Shorten(p[0], p[1], StartCap == LineCap.Arrow ? size * 0.8f : 0);
            Pixel to = Shorten(p[n - 1], p[n - 2], EndCap == LineCap.Arrow ? size * 0.8f : 0);
            using (var path = new SKPath())
            using (var paint = ScottPlot.Paint.NewDisposablePaint())
            {
                path.MoveTo(from.X, from.Y);
                for (int i = 1; i < n - 1; i++) path.LineTo(p[i].X, p[i].Y);
                path.LineTo(to.X, to.Y);
                LineStyle.Render(canvas, path, paint);
            }
            using (var fill = new SKPaint { Color = Sk(LineStyle.Color), IsAntialias = true, Style = SKPaintStyle.Fill })
            {
                DrawCap(canvas, StartCap, p[0], p[1], size, fill);
                DrawCap(canvas, EndCap, p[n - 1], p[n - 2], size, fill);
            }
            DrawDetails(canvas, GetFrame(map));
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

namespace AtlasPlot.Shapes
{
    /// <summary>
    /// An elbow connector: from <see cref="LineShape.Start"/> across, down (or up) and across to
    /// <see cref="LineShape.End"/>. Its yellow handle moves the middle segment (<see cref="Bend"/>).
    /// </summary>
    public class ElbowLineShape : LineShape
    {
        /// <summary>An elbow from <paramref name="start"/> to <paramref name="end"/>, bent halfway.</summary>
        public ElbowLineShape(Coordinates start, Coordinates end) : base(start, end, 1) { Bend = 0.5; }

        /// <summary>An elbow from (0, 0) to (1, 1).</summary>
        public ElbowLineShape() : this(new Coordinates(0, 0), new Coordinates(1, 1)) { }

        /// <inheritdoc/>
        public override string Kind { get { return "Elbow"; } }

        /// <summary>Where the middle segment is, from the start (0) to the end (1); outside that range it goes past them.</summary>
        public double Bend
        {
            get { return Adjustments[0]; }
            set { Adjustments[0] = value; }
        }

        /// <inheritdoc/>
        protected internal override Pixel[] Points(ShapeMap map)
        {
            Pixel a = map.ToPixel(Start, Units), b = map.ToPixel(End, Units);
            float x = (float)(a.X + (b.X - a.X) * Bend);
            return new[] { a, new Pixel(x, a.Y), new Pixel(x, b.Y), b };
        }

        /// <inheritdoc/>
        protected internal override Pixel[] AdjustHandlesOnScreen(ShapeMap map)
        {
            Pixel[] p = Points(map);
            return new[] { new Pixel(p[1].X, (p[1].Y + p[2].Y) / 2) };
        }

        /// <inheritdoc/>
        protected internal override void AdjustOnScreen(int index, Pixel pixel, ShapeMap map)
        {
            Pixel a = map.ToPixel(Start, Units), b = map.ToPixel(End, Units);
            if (Math.Abs(b.X - a.X) >= 1) Bend = (pixel.X - a.X) / (b.X - a.X);
        }
    }
}
