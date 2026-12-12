using AtlasPlot.Skia;
using SkiaSharp;

namespace AtlasPlot.Overlays
{
    /// <summary>
    /// A filled, outlined rectangle drawn over the figure, like the one that follows the mouse while dragging a zoom
    /// rectangle. Overlays sit above axes and widgets, and the mouse goes through them.
    /// </summary>
    public class RectangleOverlay : FigureElement, ISkiaRenderable
    {
        /// <summary>The rectangle, in figure pixels.</summary>
        public PixelRect Rect
        {
            get { var p = Placement as PixelPlacement; return p != null ? p.Rect : LastRect; }
            set { Placement = new PixelPlacement(value); }
        }

        /// <summary>Fill color (use a translucent color to see the content through it).</summary>
        public Color Fill { get; set; } = Color.FromRgb(0, 160, 0, 50);

        /// <summary>Outline color.</summary>
        public Color Line { get; set; } = Color.FromRgb(0, 140, 0, 200);

        /// <summary>Outline width in pixels (0: no outline).</summary>
        public float LineWidth { get; set; } = 1;

        protected override int DefaultZOrder { get { return 1000; } }

        public override bool IsHitTestVisible { get { return false; } }

        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            var r = new SKRect(rect.Left, rect.Top, rect.Right, rect.Bottom);
            using (var fill = new SKPaint { Color = new SKColor(Fill.R, Fill.G, Fill.B, Fill.A), Style = SKPaintStyle.Fill, IsAntialias = true })
                canvas.DrawRect(r, fill);
            if (LineWidth <= 0) return;
            // inset by half the line width, so the outline is not clipped at the rectangle's edge
            float h = LineWidth / 2;
            using (var line = new SKPaint { Color = new SKColor(Line.R, Line.G, Line.B, Line.A), Style = SKPaintStyle.Stroke, StrokeWidth = LineWidth, IsAntialias = true })
                canvas.DrawRect(new SKRect(r.Left + h, r.Top + h, r.Right - h, r.Bottom - h), line);
        }
    }

    /// <summary>How a rectangle drawn with the mouse looks: its fill and outline.</summary>
    public sealed class RectangleStyle
    {
        public RectangleStyle(Color fill, Color line, float lineWidth = 1)
        {
            Fill = fill; Line = line; LineWidth = lineWidth;
        }

        public Color Fill { get; set; }
        public Color Line { get; set; }
        public float LineWidth { get; set; }

        /// <summary>Translucent green: zoom to the rectangle (dragged left to right).</summary>
        public static RectangleStyle Zoom { get { return new RectangleStyle(Color.FromRgb(0, 170, 0, 45), Color.FromRgb(0, 140, 0, 200)); } }

        /// <summary>Translucent red: reset the view (dragged right to left).</summary>
        public static RectangleStyle Reset { get { return new RectangleStyle(Color.FromRgb(220, 0, 0, 40), Color.FromRgb(200, 0, 0, 200)); } }

        /// <summary>Translucent blue: select what is inside (Ctrl, dragged left to right).</summary>
        public static RectangleStyle Select { get { return new RectangleStyle(Color.FromRgb(0, 110, 230, 40), Color.FromRgb(0, 90, 210, 200)); } }

        /// <summary>Translucent gray: deselect what is inside (Ctrl, dragged right to left).</summary>
        public static RectangleStyle Deselect { get { return new RectangleStyle(Color.FromRgb(90, 90, 90, 40), Color.FromRgb(70, 70, 70, 200)); } }
    }
}
