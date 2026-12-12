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
        /// Draws a figure on a canvas, in a <paramref name="width"/> × <paramref name="height"/> pixel area: the
        /// background, the title, then every visible axes in z-order, each clipped to its rectangle.
        /// </summary>
        public static void Render(Figure figure, SKCanvas canvas, int width, int height)
        {
            NativeSkia.EnsureLoaded();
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
                if (renderable != null) renderable.Render(canvas, r);
                else DrawPlaceholder(canvas, item.Axes, r);
                canvas.Restore();
            }
        }

        // an axes this backend cannot draw: a frame with its name, so the layout stays visible
        private static void DrawPlaceholder(SKCanvas canvas, Axes axes, PixelRect r)
        {
            using (var frame = new SKPaint { IsAntialias = true, Color = new SKColor(160, 160, 160), Style = SKPaintStyle.Stroke, StrokeWidth = 1 })
                canvas.DrawRect(new SKRect(r.Left + 0.5f, r.Top + 0.5f, r.Right - 0.5f, r.Bottom - 0.5f), frame);
            using (var text = new SKPaint { IsAntialias = true, Color = new SKColor(120, 120, 120), TextSize = 13, TextAlign = SKTextAlign.Center })
                canvas.DrawText(axes.GetType().Name, r.Center.X, r.Center.Y, text);
        }

        /// <summary>Saves a figure as a PNG image of <paramref name="width"/> × <paramref name="height"/> pixels.</summary>
        public static void SavePng(Figure figure, string path, int width, int height)
        {
            NativeSkia.EnsureLoaded();
            using (var surface = SKSurface.Create(new SKImageInfo(width, height)))
            {
                Render(figure, surface.Canvas, width, height);
                using (SKImage image = surface.Snapshot())
                using (SKData data = image.Encode(SKEncodedImageFormat.Png, 100))
                using (var stream = File.Create(path))
                    data.SaveTo(stream);
            }
        }

        /// <summary>
        /// Saves a figure as an SVG (vector) file, <paramref name="width"/> × <paramref name="height"/> units in size.
        /// Lines, markers and text stay vector shapes; images inside the figure (heatmaps, textures) are embedded.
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
                    Render(figure, canvas, width, height);
                return System.Text.Encoding.UTF8.GetString(stream.ToArray());
            }
        }
    }
}
