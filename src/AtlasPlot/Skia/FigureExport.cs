using System;
using System.IO;
using AtlasPlot.Skia;
using SkiaSharp;

namespace AtlasPlot
{
    /// <summary>
    /// Saving a figure: PNG and JPEG (raster), SVG and PDF (vector). Sizes are in pixels for raster files and in
    /// points (1/72 inch, the same numbers) for vector files; text, lines and markers keep their sizes.
    /// </summary>
    public static class FigureExport
    {
        /// <summary>
        /// Renders the figure into a new raster image. With <paramref name="supersampling"/> &gt; 1 it is drawn at that
        /// many times the resolution and scaled down: smooth edges on 3D surfaces, which are drawn without per-triangle
        /// antialiasing to avoid seams.
        /// </summary>
        public static SKImage GetImage(this Figure figure, int width, int height, int supersampling = 2)
        {
            SkiaBackend.EnsureNativeLibraries();
            int k = Math.Max(1, supersampling);
            using (var big = SKSurface.Create(new SKImageInfo(width * k, height * k, SKColorType.Rgba8888, SKAlphaType.Premul)))
            {
                big.Canvas.Scale(k, k);
                SkiaBackend.Render(figure, big.Canvas, width, height);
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

        /// <summary>Saves the figure as a PNG image of <paramref name="width"/> × <paramref name="height"/> pixels.</summary>
        public static void SavePng(this Figure figure, string path, int width, int height)
        {
            SaveImage(figure, path, width, height, SKEncodedImageFormat.Png, 100);
        }

        /// <summary>Saves the figure as a JPEG image; <paramref name="quality"/> goes from 0 to 100.</summary>
        public static void SaveJpeg(this Figure figure, string path, int width, int height, int quality = 90)
        {
            SaveImage(figure, path, width, height, SKEncodedImageFormat.Jpeg, quality);
        }

        private static void SaveImage(Figure figure, string path, int width, int height, SKEncodedImageFormat format, int quality)
        {
            using (SKImage image = GetImage(figure, width, height))
            using (SKData data = image.Encode(format, quality))
            using (var stream = File.Create(path))
                data.SaveTo(stream);
        }

        /// <summary>
        /// Saves the figure as an SVG file. Lines, markers, surfaces and text stay vector shapes; images inside the
        /// figure (heatmaps, textures) are embedded.
        /// </summary>
        public static void SaveSvg(this Figure figure, string path, int width, int height)
        {
            File.WriteAllText(path, ToSvg(figure, width, height));
        }

        /// <summary>Returns the figure as SVG text.</summary>
        public static string ToSvg(this Figure figure, int width, int height)
        {
            SkiaBackend.EnsureNativeLibraries();
            using (var stream = new MemoryStream())
            {
                // the SVG is written when the canvas is disposed, so it is disposed before the stream is read
                using (SKCanvas canvas = SKSvgCanvas.Create(SKRect.Create(width, height), stream))
                    SkiaBackend.Render(figure, canvas, width, height, new SkiaRenderOptions { Vector = true });
                return System.Text.Encoding.UTF8.GetString(stream.ToArray());
            }
        }

        /// <summary>Saves the figure as a one-page PDF file, vector like <see cref="SaveSvg"/>.</summary>
        public static void SavePdf(this Figure figure, string path, int width, int height)
        {
            SkiaBackend.EnsureNativeLibraries();
            using (var stream = new SKFileWStream(path))
            using (SKDocument document = SKDocument.CreatePdf(stream))
            {
                SKCanvas canvas = document.BeginPage(width, height);
                SkiaBackend.Render(figure, canvas, width, height, new SkiaRenderOptions { Vector = true });
                document.EndPage();
                document.Close();
            }
        }
    }
}
