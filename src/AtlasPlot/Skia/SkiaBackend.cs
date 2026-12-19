using System;
using System.Collections.Generic;
using System.IO;
using SkiaSharp;
using Color = ScottPlot.Color;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Skia
{
    /// <summary>
    /// SkiaSharp backend: renders figures to any Skia canvas. The same drawing code produces the screen image, PNG
    /// files (raster) and SVG files (vector), so an exported SVG always matches what the figure shows.
    /// </summary>
    public static class SkiaBackend
    {
        private static readonly Dictionary<Type, Action<FigureElement, SKCanvas, PixelRect, SkiaRenderOptions>> renderers =
            new Dictionary<Type, Action<FigureElement, SKCanvas, PixelRect, SkiaRenderOptions>>();

        static SkiaBackend()
        {
            RegisterRenderer<Axes3D>(Plot3D.Axes3DRenderer.Render);
        }

        /// <summary>The version of the SkiaSharp assembly in use.</summary>
        public static string SkiaSharpVersion
        {
            get { return typeof(SKCanvas).Assembly.GetName().Version.ToString(); }
        }

        /// <summary>
        /// Loads the native Skia and HarfBuzz libraries that match the process (x86\, x64\ or arm64\ next to the
        /// executable) on .NET Framework. AtlasPlot calls it itself; call it before using SkiaSharp or ScottPlot directly.
        /// </summary>
        public static void EnsureNativeLibraries()
        {
            NativeSkia.EnsureLoaded();
        }

        /// <summary>
        /// Teaches the backend to draw figure elements of type <typeparamref name="T"/> (and types derived from it) that
        /// do not implement <see cref="ISkiaRenderable"/> themselves, such as your own axes or widget types.
        /// </summary>
        public static void RegisterRenderer<T>(Action<T, SKCanvas, PixelRect, SkiaRenderOptions> render) where T : FigureElement
        {
            if (render == null) throw new ArgumentNullException(nameof(render));
            lock (renderers) renderers[typeof(T)] = (a, c, r, o) => render((T)a, c, r, o);
        }

        private static Action<FigureElement, SKCanvas, PixelRect, SkiaRenderOptions> FindRenderer(Type type)
        {
            lock (renderers)
            {
                for (Type t = type; t != null && t != typeof(object); t = t.BaseType)
                {
                    Action<FigureElement, SKCanvas, PixelRect, SkiaRenderOptions> render;
                    if (renderers.TryGetValue(t, out render)) return render;
                }
            }
            return null;
        }

        /// <summary>
        /// Draws a figure on a canvas, in a <paramref name="width"/> × <paramref name="height"/> pixel area: the
        /// background, the title, then every visible element (axes, widgets, overlays) in z-order, each clipped to its
        /// rectangle.
        /// </summary>
        public static void Render(Figure figure, SKCanvas canvas, int width, int height, SkiaRenderOptions options = null)
        {
            NativeSkia.EnsureLoaded();
            DrawBackground(figure, canvas, width, height, true);
            DrawElements(canvas, figure.Layout(width, height), options);
        }

        /// <summary>
        /// Draws part of a figure laid out by <see cref="Figure.Layout"/>, for hosts that compose the figure from layers
        /// (an OpenGL control draws its 3D axes on the GPU and the rest with Skia): the title when
        /// <paramref name="title"/> is true, then <paramref name="elements"/> in the order given. The figure's
        /// background is not drawn: the canvas keeps what it has (transparent for a layer).
        /// </summary>
        public static void RenderElements(Figure figure, SKCanvas canvas, int width, int height, IEnumerable<ElementLayout> elements,
                                          bool title, SkiaRenderOptions options = null)
        {
            NativeSkia.EnsureLoaded();
            DrawBackground(figure, canvas, width, height, false, title);
            DrawElements(canvas, elements, options);
        }

        /// <summary>Draws the overlays (<see cref="IFrameOverlay"/>) of the last layout of <paramref name="figure"/>, each clipped to its element.</summary>
        internal static void RenderOverlays(Figure figure, SKCanvas canvas, SkiaRenderOptions options)
        {
            foreach (ElementLayout item in figure.LastLayout)
            {
                var overlay = item.Element as IFrameOverlay;
                if (overlay == null) continue;
                PixelRect r = item.Rect;
                canvas.Save();
                canvas.ClipRect(new SKRect(r.Left, r.Top, r.Right, r.Bottom));
                overlay.RenderOverlay(canvas, r, options);
                canvas.Restore();
            }
        }

        private static void DrawBackground(Figure figure, SKCanvas canvas, int width, int height, bool fill, bool title = true)
        {
            if (fill)
            {
                // replaces what the canvas had (BlendMode.Src): with a translucent background, blending over the last
                // frame would keep its text and lines, smeared, in a view that reuses its surface
                Color bg = figure.Background;
                using (var paint = new SKPaint { Color = new SKColor(bg.R, bg.G, bg.B, bg.A), Style = SKPaintStyle.Fill, BlendMode = SKBlendMode.Src })
                    canvas.DrawRect(SKRect.Create(width, height), paint);
            }
            if (title && !string.IsNullOrEmpty(figure.Title))
            {
                PixelRect content = figure.ContentArea(width, height);
                using (var paint = new SKPaint { IsAntialias = true, Color = SKColors.Black, TextSize = 22, TextAlign = SKTextAlign.Center })
                    canvas.DrawText(figure.Title, (content.Left + content.Right) / 2, content.Top + figure.Padding + figure.TitleHeight / 2 + 8, paint);
            }
        }

        private static void DrawElements(SKCanvas canvas, IEnumerable<ElementLayout> elements, SkiaRenderOptions options)
        {
            options = options ?? new SkiaRenderOptions();
            foreach (ElementLayout item in elements) DrawElement(canvas, item, options, true);
        }

        private static void DrawElement(SKCanvas canvas, ElementLayout item, SkiaRenderOptions options, bool backdrops)
        {
            PixelRect r = item.Rect;
            if (r.Width < 1 || r.Height < 1) return;
            if (options.Export && !item.Element.IsExportedWithContainers) return;
            canvas.Save();
            float ink = Math.Max(0, item.Element.InkOverflow);   // room for a shadow or a focus ring
            canvas.ClipRect(new SKRect(r.Left - ink, r.Top - ink, r.Right + ink, r.Bottom + ink));
            PixelRect c = item.Clip;
            canvas.ClipRect(new SKRect(c.Left, c.Top, c.Right, c.Bottom));   // the viewport of its containers
            var frosted = item.Element as IBackdropBlur;
            if (backdrops && frosted != null && frosted.BackdropBlur > 0 && !options.Vector) DrawBackdrop(canvas, item.Element, frosted, options);
            var renderable = item.Element as ISkiaRenderable;
            Action<FigureElement, SKCanvas, PixelRect, SkiaRenderOptions> render;
            if (renderable != null) renderable.Render(canvas, r, options);
            else if ((render = FindRenderer(item.Element.GetType())) != null) render(item.Element, canvas, r, options);
            else if (item.Element is Axes) DrawPlaceholder(canvas, item.Element, r);
            canvas.Restore();
        }

        /// <summary>
        /// Frosted glass: what lies below <paramref name="element"/> (every element under it in the figure, even the
        /// ones a GPU draws on another layer), drawn again off screen, blurred and clipped to its shapes. Its own
        /// translucent fill then goes on top. Not in vector output, where it would be a picture.
        /// </summary>
        private static void DrawBackdrop(SKCanvas canvas, FigureElement element, IBackdropBlur frosted, SkiaRenderOptions options)
        {
            Figure figure = element.Figure;
            if (figure == null) return;
            var below = new List<ElementLayout>();
            foreach (ElementLayout l in figure.LastLayout)
            {
                if (l.Element == element) break;
                below.Add(l);
            }
            float blur = frosted.BackdropBlur;
            Color bg = figure.Background;
            foreach (SKRoundRect shape in frosted.BackdropShapes)
            {
                SKRect b = shape.Rect;
                // room around the shape, so its edges blur what is beside them and not a transparent border
                var area = SKRectI.Round(new SKRect(b.Left - 2 * blur, b.Top - 2 * blur, b.Right + 2 * blur, b.Bottom + 2 * blur));
                if (area.Width < 1 || area.Height < 1) continue;
                using (SKSurface surface = SKSurface.Create(new SKImageInfo(area.Width, area.Height)))
                {
                    if (surface == null) continue;
                    SKCanvas c = surface.Canvas;
                    c.Clear(new SKColor(bg.R, bg.G, bg.B, 255));
                    c.Translate(-area.Left, -area.Top);
                    foreach (ElementLayout l in below)
                        if (l.Rect.Right > area.Left && l.Rect.Left < area.Right && l.Rect.Bottom > area.Top && l.Rect.Top < area.Bottom)
                            DrawElement(c, l, options, false);
                    using (SKImage image = surface.Snapshot())
                    using (var paint = new SKPaint { IsAntialias = true, ImageFilter = SKImageFilter.CreateBlur(blur, blur) })
                    {
                        canvas.Save();
                        canvas.ClipRoundRect(shape, SKClipOperation.Intersect, true);
                        canvas.DrawImage(image, area.Left, area.Top, paint);
                        canvas.Restore();
                    }
                }
            }
        }

        // an axes this backend cannot draw: a frame with its name, so the layout stays visible
        private static void DrawPlaceholder(SKCanvas canvas, FigureElement axes, PixelRect r)
        {
            using (var frame = new SKPaint { IsAntialias = true, Color = new SKColor(160, 160, 160), Style = SKPaintStyle.Stroke, StrokeWidth = 1 })
                canvas.DrawRect(new SKRect(r.Left + 0.5f, r.Top + 0.5f, r.Right - 0.5f, r.Bottom - 0.5f), frame);
            using (var text = new SKPaint { IsAntialias = true, Color = new SKColor(120, 120, 120), TextSize = 13, TextAlign = SKTextAlign.Center })
                canvas.DrawText(axes.GetType().Name, r.Center.X, r.Center.Y, text);
        }
    }
}
