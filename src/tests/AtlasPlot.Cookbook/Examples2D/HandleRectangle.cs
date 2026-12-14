using System;
using System.Collections.Generic;
using SkiaSharp;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Cookbook.Examples2D
{
    /// <summary>
    /// Example of a user 2D plottable with parts: a rectangle with a handle at each corner. Its hit test says which
    /// part the mouse is on in <see cref="HitTestResult.Tag"/> (a <see cref="Handle"/>), so a drag on a corner resizes
    /// it and a drag on the body moves it, and the highlight lights the part under the mouse.
    /// </summary>
    public class HandleRectangle : ScottPlot.IPlottable, IDraggable, IHighlightable
    {
        /// <summary>The parts of the rectangle, stored in <see cref="HitTestResult.Tag"/>.</summary>
        public enum Handle { Body, BottomLeft, BottomRight, TopRight, TopLeft }

        private Handle grabbed;
        private ScottPlot.Coordinates dragFrom;

        public HandleRectangle(double left, double right, double bottom, double top)
        {
            Left = left; Right = right; Bottom = bottom; Top = top;
        }

        public double Left { get; set; }
        public double Right { get; set; }
        public double Bottom { get; set; }
        public double Top { get; set; }

        public Color FillColor { get; set; } = new Color(31, 119, 180).WithAlpha(60);
        public Color LineColor { get; set; } = new Color(31, 119, 180);

        /// <summary>Side of the corner handles, in pixels.</summary>
        public float HandleSize { get; set; } = 9;

        public HitTestResult Highlight { get; set; }

        public bool IsVisible { get; set; } = true;
        public ScottPlot.IAxes Axes { get; set; } = new ScottPlot.Axes();
        public IEnumerable<ScottPlot.LegendItem> LegendItems { get { return ScottPlot.LegendItem.None; } }
        public ScottPlot.AxisLimits GetAxisLimits() { return new ScottPlot.AxisLimits(Left, Right, Bottom, Top); }

        private Pixel ToPixel(double x, double y)
        {
            ScottPlot.Pixel p = Axes.GetPixel(new ScottPlot.Coordinates(x, y));
            return new Pixel(p.X, p.Y);
        }

        private Pixel Corner(Handle h)
        {
            switch (h)
            {
                case Handle.BottomLeft: return ToPixel(Left, Bottom);
                case Handle.BottomRight: return ToPixel(Right, Bottom);
                case Handle.TopRight: return ToPixel(Right, Top);
                default: return ToPixel(Left, Top);
            }
        }

        public HitTestResult HitTest(Pixel pixel, float tolerance)
        {
            for (Handle h = Handle.BottomLeft; h <= Handle.TopLeft; h++)
            {
                float d = Corner(h).DistanceFrom(pixel);
                if (d <= tolerance) return new HitTestResult(this, (int)h, new Coordinates3D(0, 0, 0), d, 0, HitElementKind.Part) { Tag = h };
            }
            Pixel a = ToPixel(Left, Top), b = ToPixel(Right, Bottom);
            bool inside = pixel.X >= Math.Min(a.X, b.X) && pixel.X <= Math.Max(a.X, b.X) && pixel.Y >= Math.Min(a.Y, b.Y) && pixel.Y <= Math.Max(a.Y, b.Y);
            return inside ? new HitTestResult(this, 0, new Coordinates3D(0, 0, 0), tolerance, 0, HitElementKind.Part) { Tag = Handle.Body } : null;
        }

        public bool BeginDrag(HitTestResult hit)
        {
            grabbed = (Handle)hit.Tag;
            dragFrom = Axes.GetCoordinates(hit.Pixel);
            return true;
        }

        public void DragTo(Pixel pixel)
        {
            ScottPlot.Coordinates c = Axes.GetCoordinates(pixel);
            switch (grabbed)
            {
                case Handle.Body:
                    double dx = c.X - dragFrom.X, dy = c.Y - dragFrom.Y;
                    Left += dx; Right += dx; Bottom += dy; Top += dy;
                    dragFrom = c;
                    break;
                case Handle.BottomLeft: Left = c.X; Bottom = c.Y; break;
                case Handle.BottomRight: Right = c.X; Bottom = c.Y; break;
                case Handle.TopRight: Right = c.X; Top = c.Y; break;
                case Handle.TopLeft: Left = c.X; Top = c.Y; break;
            }
        }

        public void EndDrag() { }

        public void Render(ScottPlot.RenderPack rp)
        {
            Pixel a = ToPixel(Left, Top), b = ToPixel(Right, Bottom);
            SKRect rect = new SKRect(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
            Handle? lit = Highlight == null ? (Handle?)null : (Handle)Highlight.Tag;
            using (var fill = Paint(lit == Handle.Body ? FillColor.WithAlpha(110) : FillColor, SKPaintStyle.Fill, 0))
            using (var line = Paint(LineColor, SKPaintStyle.Stroke, lit == Handle.Body ? 2.5f : 1.5f))
            {
                rp.Canvas.DrawRect(rect, fill);
                rp.Canvas.DrawRect(rect, line);
            }
            for (Handle h = Handle.BottomLeft; h <= Handle.TopLeft; h++)
            {
                Pixel c = Corner(h);
                float s = HandleSize / 2;
                using (var fill = Paint(lit == h ? new Color(255, 190, 0) : Colors.White, SKPaintStyle.Fill, 0))
                using (var line = Paint(LineColor, SKPaintStyle.Stroke, 1.5f))
                {
                    rp.Canvas.DrawRect(c.X - s, c.Y - s, 2 * s, 2 * s, fill);
                    rp.Canvas.DrawRect(c.X - s, c.Y - s, 2 * s, 2 * s, line);
                }
            }
        }

        private static SKPaint Paint(Color c, SKPaintStyle style, float width)
        {
            return new SKPaint { Color = new SKColor(c.R, c.G, c.B, c.A), Style = style, StrokeWidth = width, IsAntialias = true };
        }
    }
}
