using SkiaSharp;

namespace AtlasPlot.Skia
{
    /// <summary>
    /// SkiaSharp backend: renders figures to Skia canvases (screen, PNG, PDF, SVG).
    /// </summary>
    /// <remarks>Skeleton: rendering comes with the figure model.</remarks>
    public static class SkiaBackend
    {
        /// <summary>The version of the SkiaSharp assembly in use.</summary>
        public static string SkiaSharpVersion
        {
            get { return typeof(SKCanvas).Assembly.GetName().Version.ToString(); }
        }

        /// <summary>Renders a figure to a PNG file. Skeleton: draws the background and the figure title only.</summary>
        public static void SavePng(Figure figure, string path, int width, int height)
        {
            NativeSkia.EnsureLoaded();
            using (var surface = SKSurface.Create(new SKImageInfo(width, height)))
            {
                surface.Canvas.Clear(SKColors.White);
                if (!string.IsNullOrEmpty(figure.Title))
                {
                    using (var paint = new SKPaint { IsAntialias = true, Color = SKColors.Black, TextSize = 24, TextAlign = SKTextAlign.Center })
                        surface.Canvas.DrawText(figure.Title, width / 2f, 40, paint);
                }
                using (SKImage image = surface.Snapshot())
                using (SKData data = image.Encode(SKEncodedImageFormat.Png, 100))
                using (var stream = System.IO.File.Create(path))
                    data.SaveTo(stream);
            }
        }
    }
}
