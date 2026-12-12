using System.IO;
using SkiaSharp;

namespace AtlasPlot.Skia
{
    /// <summary>
    /// SkiaSharp backend: renders figures to any Skia canvas. The same drawing code produces the screen image, PNG
    /// files (raster) and SVG files (vector), so an exported SVG always matches what the figure shows.
    /// </summary>
    /// <remarks>Skeleton: draws the background and the figure title until the figure model is in place.</remarks>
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

        /// <summary>Draws a figure on a canvas, in a <paramref name="width"/> × <paramref name="height"/> pixel area.</summary>
        public static void Render(Figure figure, SKCanvas canvas, int width, int height)
        {
            canvas.Clear(SKColors.White);
            if (!string.IsNullOrEmpty(figure.Title))
            {
                using (var paint = new SKPaint { IsAntialias = true, Color = SKColors.Black, TextSize = 24, TextAlign = SKTextAlign.Center })
                    canvas.DrawText(figure.Title, width / 2f, 40, paint);
            }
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
