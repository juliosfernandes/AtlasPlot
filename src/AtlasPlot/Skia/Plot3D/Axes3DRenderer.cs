using SkiaSharp;

namespace AtlasPlot.Skia.Plot3D
{
    /// <summary>Draws an <see cref="Axes3D"/> with the Plot3D Skia renderer, inside its rectangle of the figure.</summary>
    internal static class Axes3DRenderer
    {
        public static void Render(Axes3D axes, SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            int width = (int)System.Math.Round(rect.Width), height = (int)System.Math.Round(rect.Height);
            if (width < 1 || height < 1) return;

            var backend = new SkiaBackend3D { VectorOutput = options.Vector };
            axes.Plot.RenderScreen(backend, width, height);
            if (axes.AutoZoomOnRender)
            {
                // the camera fit needs the size of the last frame (the figure is what is on screen, so LastRender follows it): fit, then draw again
                axes.Plot.AutoZoom();
                backend = new SkiaBackend3D { VectorOutput = options.Vector };
                axes.Plot.RenderScreen(backend, width, height);
            }

            canvas.Save();
            canvas.Translate(rect.Left, rect.Top);
            canvas.ClipRect(SKRect.Create(width, height));
            backend.Paint(canvas);
            canvas.Restore();
        }
    }
}
