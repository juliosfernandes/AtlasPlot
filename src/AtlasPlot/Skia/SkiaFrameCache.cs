using System;
using System.Collections.Generic;
using AtlasPlot.Interactivity;
using SkiaSharp;

namespace AtlasPlot.Skia
{
    /// <summary>
    /// For the Skia controls: the figure is drawn into a kept raster, which is copied to the screen. A frame draws only
    /// what changed since the last one (<see cref="Figure.TakeDamage"/>):
    /// <list type="bullet">
    /// <item>everything, when anything may have changed (a refresh, a gesture, a new layout);</item>
    /// <item>the regions of the elements that changed (<see cref="FigureElement.Invalidate"/>), where those elements
    /// are drawn and the others replayed from the recordings (<see cref="ElementPictureCache"/>) made as the last full
    /// frame drew them;</item>
    /// <item>nothing, when only an overlay changed (a caret blinking): the kept raster is copied and the overlay drawn on it.</item>
    /// </list>
    /// </summary>
    internal sealed class SkiaFrameCache : IDisposable
    {
        private SKSurface surface;
        private int width, height;
        private float scale;
        private readonly KeptLayout kept = new KeptLayout();
        private bool followed;
        private readonly ElementPictureCache pictures = new ElementPictureCache();

        /// <summary>Frames that drew the whole figure, part of it, or nothing (for tests and measurements).</summary>
        internal int FullFrames, PartialFrames, KeptFrames;

        /// <summary>The recordings of the elements.</summary>
        internal ElementPictureCache Pictures { get { return pictures; } }

        /// <summary>
        /// Draws a frame of <paramref name="host"/>'s figure on <paramref name="canvas"/>, <paramref name="w"/> ×
        /// <paramref name="h"/> figure pixels; <paramref name="scale"/> device pixels each (the kept raster's resolution).
        /// </summary>
        public void Render(FigureHost host, SKCanvas canvas, int w, int h, float scale = 1)
        {
            Render(host.Figure, host.TakeFrameDamage(), canvas, w, h, scale);
        }

        /// <summary>Draws a frame of <paramref name="figure"/> where <paramref name="damage"/> changed.</summary>
        internal void Render(Figure figure, FrameDamage damage, SKCanvas canvas, int w, int h, float scale = 1)
        {
            int pw = Math.Max(1, (int)Math.Ceiling(w * scale)), ph = Math.Max(1, (int)Math.Ceiling(h * scale));
            if (surface == null || pw != width || ph != height || scale != this.scale)
            {
                Dispose();
                surface = SKSurface.Create(new SKImageInfo(pw, ph, SKColorType.Rgba8888, SKAlphaType.Premul));
                if (surface == null) { SkiaBackend.Render(figure, canvas, w, h); return; }
                width = pw;
                height = ph;
                this.scale = scale;
                damage = FrameDamage.All;
            }
            var options = new SkiaRenderOptions { SkipOverlays = true };
            SKCanvas c = surface.Canvas;
            if (damage.IsAll) DrawAll(figure, c, w, h, options);
            else if (!damage.IsEmpty)
            {
                IReadOnlyList<ElementLayout> layout = figure.Layout(w, h);
                var changed = new HashSet<FigureElement>(damage.Elements);
                var left = new Dictionary<FigureElement, SKRect>();
                if (!kept.Matches(layout, changed, left)) DrawAll(figure, c, w, h, options);
                else
                {
                    pictures.AddMoved(changed);
                    pictures.AddUnsettled(changed);
                    KeptLayout.AddFrosted(layout, changed);
                    foreach (FigureElement e in changed) pictures.Forget(e);
                    c.ResetMatrix();
                    c.Scale(scale);
                    foreach (SKRectI r in KeptLayout.Regions(layout, changed, left, scale, scale, width, height))
                        SkiaBackend.RenderRegion(figure, c, w, h, layout, new SKRect(r.Left / scale, r.Top / scale, r.Right / scale, r.Bottom / scale), options, pictures);
                    c.Flush();
                    kept.Keep(layout);
                    PartialFrames++;
                }
            }
            else KeptFrames++;
            DrawKept(canvas);
            SkiaBackend.RenderOverlays(figure, canvas, new SkiaRenderOptions());
            FollowMoved(figure);
        }

        // drawing an axes can move another (code of yours that listens to its limits): one more frame draws it
        private void FollowMoved(Figure figure)
        {
            var moved = new HashSet<FigureElement>();
            bool any = figure.PartialRedraws && pictures.AddMoved(moved);
            bool ask = any && !followed;   // once: two axes that move each other would draw forever
            followed = ask;
            if (ask) foreach (FigureElement e in moved) figure.Invalidate(e);
        }

        /// <summary>Draws the last frame again, without the figure (it is being exported on another thread).</summary>
        public void RenderKept(SKCanvas canvas)
        {
            if (surface == null) return;
            DrawKept(canvas);
        }

        // the kept frame replaces what the canvas had (BlendMode.Src): drawn over the last one, the translucent pixels of
        // a figure with a transparent background (a shadow) would get darker at each frame
        private void DrawKept(SKCanvas canvas)
        {
            canvas.Save();
            canvas.Scale(1 / scale);
            using (var paint = new SKPaint { BlendMode = SKBlendMode.Src })
                surface.Draw(canvas, 0, 0, paint);
            canvas.Restore();
        }

        private void DrawAll(Figure figure, SKCanvas c, int w, int h, SkiaRenderOptions options)
        {
            c.ResetMatrix();
            c.Scale(scale);
            pictures.Clear();
            // recorded as drawn: what a partial frame replays is what is on screen, even if drawing again would differ
            // (a plot autoscaled by its first frame)
            if (figure.PartialRedraws) SkiaBackend.RenderRecorded(figure, c, w, h, options, pictures);
            else SkiaBackend.Render(figure, c, w, h, options);
            c.Flush();
            kept.Keep(figure.LastLayout);
            FullFrames++;
        }

        public void Dispose()
        {
            pictures.Clear();
            if (surface != null) surface.Dispose();
            surface = null;
            kept.Clear();
        }
    }
}
