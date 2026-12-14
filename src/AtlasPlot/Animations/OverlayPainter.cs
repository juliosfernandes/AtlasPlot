using System;
using System.Collections.Generic;
using System.Numerics;
using AtlasPlot.Skia.Plot3D;
using SkiaSharp;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;
using PixelSize = ScottPlot.PixelSize;
using Alignment = ScottPlot.Alignment;
using LineStyle = ScottPlot.LineStyle;

namespace AtlasPlot.Animations
{
    // Draws the player bar on a Skia canvas, in the element's pixels. It offers the few drawing calls the bar uses
    // (filled triangles and rectangles, line segments, text), shaped like the 3D engine's so the bar's code reads the same.
    internal sealed class OverlayPainter
    {
        private readonly SKCanvas canvas;
        private readonly SKTypeface typeface;

        public OverlayPainter(SKCanvas canvas, PixelSize size)
        {
            this.canvas = canvas;
            Size = size;
            Primitives = new Collector();
            typeface = SkiaBackend3D.EmbeddedTypeface ?? SKTypeface.Default;
        }

        public PixelSize Size { get; private set; }

        public Collector Primitives { get; private set; }

        public OverlayPainter Graphics { get { return this; } }

        public PixelSize MeasureText(string text, float fontSize)
        {
            using (var paint = TextPaint(fontSize, Colors.White))
            {
                string[] lines = (text ?? string.Empty).Split('\n');
                float width = 0;
                foreach (string line in lines) width = Math.Max(width, paint.MeasureText(line));
                return new PixelSize((int)Math.Ceiling(width), (int)Math.Ceiling(lines.Length * fontSize * 1.25f));
            }
        }

        public void DrawText(string text, Pixel anchor, float fontSize, Color color, Alignment alignment)
        {
            string[] lines = (text ?? string.Empty).Split('\n');
            PixelSize size = MeasureText(text, fontSize);
            float lineHeight = fontSize * 1.25f;
            float left = anchor.X, top = anchor.Y;
            switch (alignment)
            {
                case Alignment.UpperCenter: case Alignment.MiddleCenter: case Alignment.LowerCenter: left -= size.Width / 2f; break;
                case Alignment.UpperRight: case Alignment.MiddleRight: case Alignment.LowerRight: left -= size.Width; break;
            }
            switch (alignment)
            {
                case Alignment.MiddleLeft: case Alignment.MiddleCenter: case Alignment.MiddleRight: top -= size.Height / 2f; break;
                case Alignment.LowerLeft: case Alignment.LowerCenter: case Alignment.LowerRight: top -= size.Height; break;
            }
            using (var paint = TextPaint(fontSize, color))
            {
                SKFontMetrics metrics = paint.FontMetrics;
                for (int i = 0; i < lines.Length; i++)
                {
                    float width = paint.MeasureText(lines[i]);
                    float x = left;
                    if (alignment == Alignment.UpperCenter || alignment == Alignment.MiddleCenter || alignment == Alignment.LowerCenter) x = left + (size.Width - width) / 2;
                    float baseline = top + i * lineHeight + (lineHeight - (metrics.Descent - metrics.Ascent)) / 2 - metrics.Ascent;
                    canvas.DrawText(lines[i], x, baseline, paint);
                }
            }
        }

        // a text in a box (the progress bar's tooltip)
        public void TextBox(string text, Pixel anchor, Alignment alignment, PixelSize size, float fontSize, Color fontColor,
            Color background, LineStyle border, float padding)
        {
            float w = size.Width + 2 * padding, h = size.Height + 2 * padding;
            float left = anchor.X - w / 2, top = alignment == Alignment.LowerCenter ? anchor.Y - h : anchor.Y;
            using (var fill = new SKPaint { Color = Sk(background), IsAntialias = true })
                canvas.DrawRoundRect(new SKRect(left, top, left + w, top + h), 3, 3, fill);
            DrawText(text, new Pixel(left + w / 2, top + h / 2), fontSize, fontColor, Alignment.MiddleCenter);
        }

        private SKPaint TextPaint(float fontSize, Color color)
        {
            return new SKPaint { Typeface = typeface, TextSize = fontSize, Color = Sk(color), IsAntialias = true };
        }

        internal static SKColor Sk(Color c) { return new SKColor(c.R, c.G, c.B, c.A); }

        // collects vertices, then draws them as triangles or segments, like the 3D engine's PrimitiveRenderer
        internal sealed class Collector
        {
            private readonly List<SKPoint> points = new List<SKPoint>();

            public void Vertex(double x, double y, double z) { points.Add(new SKPoint((float)x, (float)y)); }

            public void Line(double x0, double y0, double z0, double x1, double y1, double z1)
            {
                Vertex(x0, y0, z0);
                Vertex(x1, y1, z1);
            }

            public void Rect(float x0, float y0, float x1, float y1)
            {
                Vertex(x0, y0, 0); Vertex(x1, y0, 0); Vertex(x1, y1, 0);
                Vertex(x0, y0, 0); Vertex(x1, y1, 0); Vertex(x0, y1, 0);
            }

            public void DrawTriangles(OverlayPainter painter, Matrix4x4 unused, Color color, Plot3D.Rendering.DepthMode depth = Plot3D.Rendering.DepthMode.Disabled, bool pushBack = false)
            {
                using (var path = new SKPath())
                using (var paint = new SKPaint { Color = Sk(color), IsAntialias = true, Style = SKPaintStyle.Fill })
                {
                    for (int i = 0; i + 2 < points.Count; i += 3)
                    {
                        path.MoveTo(points[i]);
                        path.LineTo(points[i + 1]);
                        path.LineTo(points[i + 2]);
                        path.Close();
                    }
                    painter.canvas.DrawPath(path, paint);
                }
                points.Clear();
            }

            public void DrawLines(OverlayPainter painter, Matrix4x4 unused, LineStyle style, Plot3D.Rendering.DepthMode depth = Plot3D.Rendering.DepthMode.Disabled)
            {
                using (var paint = new SKPaint { Color = Sk(style.Color), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = style.Width, StrokeCap = SKStrokeCap.Round })
                    for (int i = 0; i + 1 < points.Count; i += 2)
                        painter.canvas.DrawLine(points[i], points[i + 1], paint);
                points.Clear();
            }
        }
    }
}
