using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Overlays
{
    /// <summary>
    /// A filled, outlined rectangle drawn over the figure, like the one that follows the mouse while dragging a zoom
    /// rectangle. Overlays sit above axes and controls, and the mouse goes through them.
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
        public Color FillColor { get { return fillColor; } set { SetProperty(ref fillColor, value); } }
        private Color fillColor = new Color(0, 160, 0, 50);

        /// <summary>Outline color.</summary>
        public Color LineColor { get { return lineColor; } set { SetProperty(ref lineColor, value); } }
        private Color lineColor = new Color(0, 140, 0, 200);

        /// <summary>Outline width in pixels (0: no outline).</summary>
        public float LineWidth { get { return lineWidthValue; } set { SetProperty(ref lineWidthValue, value); } }
        private float lineWidthValue = 1;

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 1000; } }

        /// <inheritdoc/>
        public override bool IsHitTestVisible { get { return false; } }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            var r = new SKRect(rect.Left, rect.Top, rect.Right, rect.Bottom);
            using (var fill = new SKPaint { Color = new SKColor(FillColor.R, FillColor.G, FillColor.B, FillColor.A), Style = SKPaintStyle.Fill, IsAntialias = true })
                canvas.DrawRect(r, fill);
            if (LineWidth <= 0) return;
            // inset by half the line width, so the outline is not clipped at the rectangle's edge
            float h = LineWidth / 2;
            using (var line = new SKPaint { Color = new SKColor(LineColor.R, LineColor.G, LineColor.B, LineColor.A), Style = SKPaintStyle.Stroke, StrokeWidth = LineWidth, IsAntialias = true })
                canvas.DrawRect(new SKRect(r.Left + h, r.Top + h, r.Right - h, r.Bottom - h), line);
        }
    }

    /// <summary>How a rectangle drawn with the mouse looks: its fill and outline.</summary>
    public sealed class RectangleStyle
    {
        /// <summary>A style with <paramref name="fill"/> inside and a <paramref name="line"/> border <paramref name="lineWidth"/> pixels wide.</summary>
        public RectangleStyle(Color fill, Color line, float lineWidth = 1)
        {
            FillColor = fill; LineColor = line; LineWidth = lineWidth;
        }

        /// <summary>Color inside the rectangle (use a translucent color).</summary>
        public Color FillColor { get; set; }
        /// <summary>Color of the border.</summary>
        public Color LineColor { get; set; }
        /// <summary>Width of the border, in pixels (0: no border).</summary>
        public float LineWidth { get; set; }

        /// <summary>Translucent green: zoom to the rectangle (dragged left to right).</summary>
        public static RectangleStyle Zoom { get { return new RectangleStyle(new Color(0, 170, 0, 45), new Color(0, 140, 0, 200)); } }

        /// <summary>Translucent red: reset the view (dragged right to left).</summary>
        public static RectangleStyle AutoScale { get { return new RectangleStyle(new Color(220, 0, 0, 40), new Color(200, 0, 0, 200)); } }

        /// <summary>Translucent blue: select what is inside (Ctrl, dragged left to right).</summary>
        public static RectangleStyle Select { get { return new RectangleStyle(new Color(0, 110, 230, 40), new Color(0, 90, 210, 200)); } }

        /// <summary>Translucent gray: deselect what is inside (Ctrl, dragged right to left).</summary>
        public static RectangleStyle Deselect { get { return new RectangleStyle(new Color(90, 90, 90, 40), new Color(70, 70, 70, 200)); } }
    }
}
