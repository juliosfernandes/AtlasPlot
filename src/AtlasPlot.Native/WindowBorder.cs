using AtlasPlot.Skia;
using SkiaSharp;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Native
{
    /// <summary>
    /// The 1-pixel border a <see cref="FigureForm"/> with the figure's title bar draws around its figure where Windows
    /// draws none (Windows 10; Windows 11 draws it itself, in <see cref="FigureForm.BorderColor"/>). Above everything,
    /// the mouse goes through it, never exported.
    /// </summary>
    internal sealed class WindowBorder : FigureElement, ISkiaRenderable
    {
        public WindowBorder() { IsExported = false; }

        public ScottPlot.Color Color { get; set; }

        protected override int DefaultZOrder { get { return 2000; } }

        public override bool IsHitTestVisible { get { return false; } }

        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            using (var paint = new SKPaint { Color = new SKColor(Color.R, Color.G, Color.B, Color.A), Style = SKPaintStyle.Stroke, StrokeWidth = 1 })
                canvas.DrawRect(new SKRect(rect.Left + 0.5f, rect.Top + 0.5f, rect.Right - 0.5f, rect.Bottom - 0.5f), paint);
        }
    }
}
