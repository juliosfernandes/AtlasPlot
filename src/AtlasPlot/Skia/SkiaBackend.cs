using System;
using System.Collections.Generic;
using System.IO;
using SkiaSharp;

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
            options = options ?? new SkiaRenderOptions();
            Color bg = figure.Background;
            using (var paint = new SKPaint { Color = new SKColor(bg.R, bg.G, bg.B, bg.A), Style = SKPaintStyle.Fill })
                canvas.DrawRect(SKRect.Create(width, height), paint);

            if (!string.IsNullOrEmpty(figure.Title))
            {
                using (var paint = new SKPaint { IsAntialias = true, Color = SKColors.Black, TextSize = 22, TextAlign = SKTextAlign.Center })
                    canvas.DrawText(figure.Title, width / 2f, figure.Padding + figure.TitleHeight / 2 + 8, paint);
            }

            foreach (ElementLayout item in figure.Layout(width, height))
            {
                PixelRect r = item.Rect;
                if (r.Width < 1 || r.Height < 1) continue;
                canvas.Save();
                canvas.ClipRect(new SKRect(r.Left, r.Top, r.Right, r.Bottom));
                var renderable = item.Element as ISkiaRenderable;
                Action<FigureElement, SKCanvas, PixelRect, SkiaRenderOptions> render;
                if (renderable != null) renderable.Render(canvas, r, options);
                else if ((render = FindRenderer(item.Element.GetType())) != null) render(item.Element, canvas, r, options);
                else if (item.Element is Axes) DrawPlaceholder(canvas, item.Element, r);
                canvas.Restore();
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
