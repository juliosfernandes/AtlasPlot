using System;
using System.Collections.Generic;
using AtlasPlot.Interactivity;
using SkiaSharp;
using PixelRect = ScottPlot.PixelRect;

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
        private struct Placed
        {
            public FigureElement Element;
            public PixelRect Rect, Clip;
            public float Ink;
        }

        private SKSurface surface;
        private int width, height;
        private float scale;
        private Placed[] kept = new Placed[0];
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
                if (!SameLayout(layout)) DrawAll(figure, c, w, h, options);
                else
                {
                    foreach (FigureElement e in damage.Elements) pictures.Forget(e);
                    c.ResetMatrix();
                    c.Scale(scale);
                    foreach (SKRect region in Regions(layout, damage.Elements, w, h))
                        SkiaBackend.RenderRegion(figure, c, w, h, layout, region, options, pictures);
                    c.Flush();
                    PartialFrames++;
                }
            }
            else KeptFrames++;
            DrawKept(canvas);
            SkiaBackend.RenderOverlays(figure, canvas, new SkiaRenderOptions());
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
            IReadOnlyList<ElementLayout> layout = figure.LastLayout;
            kept = new Placed[layout.Count];
            for (int i = 0; i < layout.Count; i++) kept[i] = Place(layout[i]);
            FullFrames++;
        }

        private static Placed Place(ElementLayout l)
        {
            return new Placed { Element = l.Element, Rect = l.Rect, Clip = l.Clip, Ink = l.Element.InkOverflow };
        }

        // the same elements in the same order and places as in the kept frame: else what moved must be drawn everywhere
        private bool SameLayout(IReadOnlyList<ElementLayout> layout)
        {
            if (layout.Count != kept.Length) return false;
            for (int i = 0; i < kept.Length; i++)
            {
                Placed now = Place(layout[i]);
                if (now.Element != kept[i].Element || now.Ink != kept[i].Ink
                    || !ElementPictureCache.Same(now.Rect, kept[i].Rect) || !ElementPictureCache.Same(now.Clip, kept[i].Clip)) return false;
            }
            return true;
        }

        // where the changed elements draw, grown to whole device pixels; one region for the whole figure when they cover most of it
        private List<SKRect> Regions(IReadOnlyList<ElementLayout> layout, ICollection<FigureElement> changed, int w, int h)
        {
            var regions = new List<SKRect>();
            float area = 0;
            foreach (ElementLayout item in layout)
            {
                if (!changed.Contains(item.Element)) continue;
                SKRect b = SkiaBackend.InkBounds(item);
                if (b.IsEmpty) continue;
                b = new SKRect((float)Math.Floor(b.Left * scale - 1) / scale, (float)Math.Floor(b.Top * scale - 1) / scale,
                               (float)Math.Ceiling(b.Right * scale + 1) / scale, (float)Math.Ceiling(b.Bottom * scale + 1) / scale);
                b.Intersect(SKRect.Create(w, h));
                if (b.IsEmpty) continue;
                regions.Add(b);
                area += b.Width * b.Height;
            }
            if (area > 0.6f * w * h) return new List<SKRect> { SKRect.Create(w, h) };
            return regions;
        }

        public void Dispose()
        {
            pictures.Clear();
            if (surface != null) surface.Dispose();
            surface = null;
            kept = new Placed[0];
        }
    }
}
