using System.IO;
using AtlasPlot.Plot3D;
using SkiaSharp;

namespace AtlasPlot.Skia.Plot3D
{
    /// <summary>Export methods for <see cref="Plot"/> on SkiaSharp (like ScottPlot's SavePng/SaveJpeg).</summary>
    public static class SkiaPlotExtensions
    {
        static SkiaPlotExtensions() { NativeSkia.EnsureLoaded(); }   // before SkiaSharp's first native call (.NET Framework)

        /// <summary>
        /// Renders the plot into a new raster image. With <paramref name="supersampling"/> &gt; 1 the scene is painted at
        /// that many times the resolution and downsampled: smooth silhouettes for translucent surfaces (drawn without
        /// per-triangle antialiasing to avoid seams). Layout, font sizes and marker sizes are unchanged.
        /// </summary>
        public static SKImage GetImage(this Plot plot, int width, int height, int supersampling = 2)
        {
            var backend = new SkiaBackend3D();
            plot.Render(backend, width, height);
            int k = System.Math.Max(1, supersampling);
            if (k == 1)
            {
                using (var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul)))
                {
                    backend.Paint(surface.Canvas);
                    surface.Canvas.Flush();
                    return surface.Snapshot();
                }
            }

            using (var big = SKSurface.Create(new SKImageInfo(width * k, height * k, SKColorType.Rgba8888, SKAlphaType.Premul)))
            {
                big.Canvas.Scale(k, k);
                backend.Paint(big.Canvas);
                big.Canvas.Flush();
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

        /// <summary>Encoded image in memory (e.g. to return from a web service). No file, no window.</summary>
        public static byte[] GetImageBytes(this Plot plot, int width, int height, SKEncodedImageFormat format = SKEncodedImageFormat.Png, int quality = 100)
        {
            using (SKImage image = plot.GetImage(width, height))
            using (SKData data = image.Encode(format, quality))
            {
                return data.ToArray();
            }
        }

        public static byte[] GetPngBytes(this Plot plot, int width, int height)
        {
            return plot.GetImageBytes(width, height, SKEncodedImageFormat.Png);
        }

        public static void SavePng(this Plot plot, string path, int width, int height)
        {
            Save(plot, path, width, height, SKEncodedImageFormat.Png, 100);
        }

        public static void SaveJpeg(this Plot plot, string path, int width, int height, int quality = 90)
        {
            Save(plot, path, width, height, SKEncodedImageFormat.Jpeg, quality);
        }

        /// <summary>Vector PDF in memory (one page of width × height points), e.g. for a web response.</summary>
        public static byte[] GetPdfBytes(this Plot plot, int width, int height)
        {
            var backend = new SkiaBackend3D { VectorOutput = true };
            plot.Render(backend, width, height);
            using (var stream = new SKDynamicMemoryWStream())
            {
                using (var document = SKDocument.CreatePdf(stream))
                {
                    SKCanvas canvas = document.BeginPage(width, height);
                    backend.Paint(canvas);
                    document.EndPage();
                    document.Close();
                }
                using (SKData data = stream.DetachAsData()) return data.ToArray();
            }
        }

        /// <summary>Vector PDF (one page of width × height points).</summary>
        public static void SavePdf(this Plot plot, string path, int width, int height)
        {
            var backend = new SkiaBackend3D { VectorOutput = true };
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
