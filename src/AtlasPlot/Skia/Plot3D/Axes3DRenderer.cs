using System.Runtime.CompilerServices;
using SkiaSharp;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Skia.Plot3D
{
    /// <summary>Draws an <see cref="Axes3D"/> with the Plot3D Skia renderer, inside its rectangle of the figure.</summary>
    internal static class Axes3DRenderer
    {
        // one backend per axes, kept from frame to frame: it caches what does not change while the camera moves or an
        // animation plays (the triangles of each mesh, the crossings between meshes) and reuses its primitives
        private static readonly ConditionalWeakTable<Axes3D, SkiaBackend3D> backends = new ConditionalWeakTable<Axes3D, SkiaBackend3D>();

        public static void Render(Axes3D axes, SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            int width = (int)System.Math.Round(rect.Width), height = (int)System.Math.Round(rect.Height);
            if (width < 1 || height < 1) return;

            // vector output (SVG, PDF) is rare and draws differently: a backend of its own
            SkiaBackend3D backend = options.Vector ? new SkiaBackend3D { VectorOutput = true } : backends.GetValue(axes, a => new SkiaBackend3D());
            lock (backend)
            {
                axes.Plot.RenderScreen(backend, width, height);
                if (axes.AutoZoomOnRender)
                {
                    // the camera fit needs the size of the last frame (the figure is what is on screen, so LastRender follows it): fit, then draw again
                    axes.Plot.AutoZoom();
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
}
