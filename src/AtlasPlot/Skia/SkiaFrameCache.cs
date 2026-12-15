using System;
using AtlasPlot.Interactivity;
using SkiaSharp;

namespace AtlasPlot.Skia
{
    /// <summary>
    /// For the Skia controls: while an element blinks a caret, the figure is drawn into a kept raster and copied to the
    /// screen; a frame that only blinks the caret copies the kept raster and draws the caret on it, without drawing the
    /// figure again. Without a caret the figure is drawn straight on the screen, as always.
    /// </summary>
    internal sealed class SkiaFrameCache : IDisposable
    {
        private SKSurface surface;
        private SKImage last;
        private int width, height;
        private float scale;

        /// <summary>
        /// Draws a frame of <paramref name="host"/>'s figure on <paramref name="canvas"/>, <paramref name="w"/> ×
        /// <paramref name="h"/> figure pixels; <paramref name="scale"/> device pixels each (the kept raster's resolution).
        /// </summary>
        public void Render(FigureHost host, SKCanvas canvas, int w, int h, float scale = 1)
        {
            Figure figure = host.Figure;
            bool full = host.TakeFullFrame();
            if (!(host.Input.KeyboardFocus is IFrameOverlay))
            {
                Dispose();
                SkiaBackend.Render(figure, canvas, w, h);
                return;
            }
            int pw = Math.Max(1, (int)Math.Ceiling(w * scale)), ph = Math.Max(1, (int)Math.Ceiling(h * scale));
            if (last == null || pw != width || ph != height || scale != this.scale)
            {
                Dispose();
                surface = SKSurface.Create(new SKImageInfo(pw, ph, SKColorType.Rgba8888, SKAlphaType.Premul));
                if (surface == null) { SkiaBackend.Render(figure, canvas, w, h); return; }
                width = pw;
                height = ph;
                this.scale = scale;
                full = true;
            }
            var options = new SkiaRenderOptions { SkipOverlays = true };
            if (full)
            {
                SKCanvas c = surface.Canvas;
                c.ResetMatrix();
                c.Scale(scale);
                SkiaBackend.Render(figure, c, w, h, options);
                c.Flush();
                if (last != null) last.Dispose();
                last = surface.Snapshot();
            }
            canvas.Save();
            canvas.Scale(1 / scale);
            canvas.DrawImage(last, 0, 0);
            canvas.Restore();
            SkiaBackend.RenderOverlays(figure, canvas, new SkiaRenderOptions());
        }

        public void Dispose()
        {
            if (last != null) last.Dispose();
            if (surface != null) surface.Dispose();
            last = null;
            surface = null;
        }
    }
}
