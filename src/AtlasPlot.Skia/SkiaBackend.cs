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

        /// <summary>Renders an empty figure (background only) to a PNG file; checks that the native library loads.</summary>
        public static void SavePng(Figure figure, string path, int width, int height)
        {
            NativeSkia.EnsureLoaded();
            using (var surface = SKSurface.Create(new SKImageInfo(width, height)))
            {
                surface.Canvas.Clear(SKColors.White);
                using (SKImage image = surface.Snapshot())
                using (SKData data = image.Encode(SKEncodedImageFormat.Png, 100))
                using (var stream = System.IO.File.OpenWrite(path))
                    data.SaveTo(stream);
            }
        }
    }
}
