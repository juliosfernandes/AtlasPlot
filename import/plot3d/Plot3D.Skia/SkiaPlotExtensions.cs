using System.IO;
using SkiaSharp;

namespace Plot3D.Skia
{
    /// <summary>Export methods for <see cref="Plot"/> on SkiaSharp (like ScottPlot's SavePng/SaveJpeg).</summary>
    public static class SkiaPlotExtensions
    {
        /// <summary>Renders the plot into a new raster image.</summary>
        public static SKImage GetImage(this Plot plot, int width, int height)
        {
            var backend = new SkiaBackend();
            plot.Render(backend, width, height);
            using (var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul)))
            {
                backend.Paint(surface.Canvas);
                surface.Canvas.Flush();
                return surface.Snapshot();
            }
        }

        public static void SavePng(this Plot plot, string path, int width, int height)
        {
            Save(plot, path, width, height, SKEncodedImageFormat.Png, 100);
        }

        public static void SaveJpeg(this Plot plot, string path, int width, int height, int quality = 90)
        {
            Save(plot, path, width, height, SKEncodedImageFormat.Jpeg, quality);
        }

        /// <summary>Vector PDF (one page of width × height points).</summary>
        public static void SavePdf(this Plot plot, string path, int width, int height)
        {
            var backend = new SkiaBackend();
            plot.Render(backend, width, height);
            using (var stream = new SKFileWStream(path))
            using (var document = SKDocument.CreatePdf(stream))
            {
                SKCanvas canvas = document.BeginPage(width, height);
                backend.Paint(canvas);
                document.EndPage();
                document.Close();
            }
        }

        private static void Save(Plot plot, string path, int width, int height, SKEncodedImageFormat format, int quality)
        {
            using (SKImage image = plot.GetImage(width, height))
            using (SKData data = image.Encode(format, quality))
            {
                File.WriteAllBytes(path, data.ToArray());
            }
        }
    }
}
