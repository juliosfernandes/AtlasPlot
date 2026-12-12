using System;
using System.Collections.Generic;
using System.IO;
using AtlasPlot.Overlays;
using SkiaSharp;

namespace AtlasPlot.Skia
{
    /// <summary>
    /// SkiaSharp backend: renders figures to any Skia canvas. The same drawing code produces the screen image, PNG
    /// files (raster) and SVG files (vector), so an exported SVG always matches what the figure shows.
    /// </summary>
    public static class SkiaBackend
    {
        private static readonly Dictionary<Type, Action<Axes, SKCanvas, PixelRect, SkiaRenderOptions>> renderers =
            new Dictionary<Type, Action<Axes, SKCanvas, PixelRect, SkiaRenderOptions>>();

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
        /// Teaches the backend to draw axes of type <typeparamref name="T"/> (and types derived from it) that do not
        /// implement <see cref="ISkiaRenderable"/> themselves, such as your own axes types.
        /// </summary>
        public static void RegisterRenderer<T>(Action<T, SKCanvas, PixelRect, SkiaRenderOptions> render) where T : Axes
        {
            if (render == null) throw new ArgumentNullException(nameof(render));
            lock (renderers) renderers[typeof(T)] = (a, c, r, o) => render((T)a, c, r, o);
        }

        private static Action<Axes, SKCanvas, PixelRect, SkiaRenderOptions> FindRenderer(Type type)
        {
            lock (renderers)
            {
                for (Type t = type; t != null && t != typeof(object); t = t.BaseType)
                {
                    Action<Axes, SKCanvas, PixelRect, SkiaRenderOptions> render;
                    if (renderers.TryGetValue(t, out render)) return render;
                }
            }
            return null;
        }

        /// <summary>
        /// Draws a figure on a canvas, in a <paramref name="width"/> × <paramref name="height"/> pixel area: the
        /// background, the title, then every visible axes in z-order, each clipped to its rectangle.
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

            foreach (AxesLayout item in figure.Layout(width, height))
            {
                PixelRect r = item.Rect;
                if (r.Width < 1 || r.Height < 1) continue;
                canvas.Save();
                canvas.ClipRect(new SKRect(r.Left, r.Top, r.Right, r.Bottom));
                var renderable = item.Axes as ISkiaRenderable;
                Action<Axes, SKCanvas, PixelRect, SkiaRenderOptions> render;
                if (renderable != null) renderable.Render(canvas, r, options);
                else if ((render = FindRenderer(item.Axes.GetType())) != null) render(item.Axes, canvas, r, options);
                else DrawPlaceholder(canvas, item.Axes, r);
                canvas.Restore();
            }

            foreach (IFigureOverlay overlay in figure.Overlays.ToArray())
            {
                if (overlay == null || !overlay.IsVisible) continue;
                var own = overlay as ISkiaOverlay;
                if (own != null) own.Render(canvas, width, height, options);
                var rect = overlay as RectangleOverlay;
                if (rect != null) DrawRectangle(canvas, rect);
            }
        }

        private static void DrawRectangle(SKCanvas canvas, RectangleOverlay o)
        {
            var r = new SKRect(o.Rect.Left, o.Rect.Top, o.Rect.Right, o.Rect.Bottom);
            using (var fill = new SKPaint { Color = ToSk(o.Fill), Style = SKPaintStyle.Fill, IsAntialias = true })
                canvas.DrawRect(r, fill);
            if (o.LineWidth > 0)
                using (var line = new SKPaint { Color = ToSk(o.Line), Style = SKPaintStyle.Stroke, StrokeWidth = o.LineWidth, IsAntialias = true })
                    canvas.DrawRect(r, line);
        }

        private static SKColor ToSk(Color c) { return new SKColor(c.R, c.G, c.B, c.A); }

        // an axes this backend cannot draw: a frame with its name, so the layout stays visible
        private static void DrawPlaceholder(SKCanvas canvas, Axes axes, PixelRect r)
        {
            using (var frame = new SKPaint { IsAntialias = true, Color = new SKColor(160, 160, 160), Style = SKPaintStyle.Stroke, StrokeWidth = 1 })
                canvas.DrawRect(new SKRect(r.Left + 0.5f, r.Top + 0.5f, r.Right - 0.5f, r.Bottom - 0.5f), frame);
            using (var text = new SKPaint { IsAntialias = true, Color = new SKColor(120, 120, 120), TextSize = 13, TextAlign = SKTextAlign.Center })
                canvas.DrawText(axes.GetType().Name, r.Center.X, r.Center.Y, text);
        }

        /// <summary>
        /// Renders a figure into a new raster image. With <paramref name="supersampling"/> &gt; 1 it is drawn at that
        /// many times the resolution and scaled down: smooth edges on 3D surfaces, which are drawn without per-triangle
        /// antialiasing to avoid seams. Sizes of text, lines and markers are unchanged.
        /// </summary>
        public static SKImage GetImage(Figure figure, int width, int height, int supersampling = 2)
        {
            NativeSkia.EnsureLoaded();
            int k = Math.Max(1, supersampling);
            using (var big = SKSurface.Create(new SKImageInfo(width * k, height * k, SKColorType.Rgba8888, SKAlphaType.Premul)))
            {
                big.Canvas.Scale(k, k);
                Render(figure, big.Canvas, width, height);
                big.Canvas.Flush();
                if (k == 1) return big.Snapshot();
                using (SKImage hi = big.Snapshot())
                using (var small = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul)))
                using (var paint = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = true })
                {
                    small.Canvas.DrawImage(hi, new SKRect(0, 0, width, height), paint);
                    small.Canvas.Flush();
                    return small.Snapshot();
                }
            }
        }

        /// <summary>Saves a figure as a PNG image of <paramref name="width"/> × <paramref name="height"/> pixels.</summary>
        public static void SavePng(Figure figure, string path, int width, int height)
        {
            using (SKImage image = GetImage(figure, width, height))
            using (SKData data = image.Encode(SKEncodedImageFormat.Png, 100))
            using (var stream = File.Create(path))
                data.SaveTo(stream);
        }

        /// <summary>
        /// Saves a figure as an SVG (vector) file, <paramref name="width"/> × <paramref name="height"/> units in size.
        /// Lines, markers, surfaces and text stay vector shapes; images inside the figure (heatmaps, textures) are embedded.
        /// </summary>
        public static void SaveSvg(Figure figure, string path, int width, int height)
        {
            File.WriteAllText(path, ToSvg(figure, width, height));
        }

        /// <summary>Returns a figure as SVG text.</summary>
        public static string ToSvg(Figure figure, int width, int height)
        {
            NativeSkia.EnsureLoaded();
            using (var stream = new MemoryStream())
            {
                // the SVG is written when the canvas is disposed, so it is disposed before the stream is read
                using (SKCanvas canvas = SKSvgCanvas.Create(SKRect.Create(width, height), stream))
                    Render(figure, canvas, width, height, new SkiaRenderOptions { Vector = true });
                return System.Text.Encoding.UTF8.GetString(stream.ToArray());
            }
        }
    }
}
