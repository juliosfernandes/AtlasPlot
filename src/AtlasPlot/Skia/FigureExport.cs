using System;
using System.IO;
using AtlasPlot.Skia;
using SkiaSharp;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot
{
    /// <summary>Options for saving a figure: one element only (cropped to it), text as outlines in SVG.</summary>
    public sealed class ExportOptions
    {
        /// <summary>
        /// Saves only the rectangle of this element of the figure (one axes, for a paper that needs one panel): the
        /// figure is laid out at the size given, as always, and the file is that rectangle of it, with whatever is drawn
        /// there (insets over the axes included). The file's size is the element's size. Null (default): the whole figure.
        /// </summary>
        public FigureElement Element { get; set; }

        /// <summary>
        /// SVG only: text is written as the outlines of its glyphs (paths) instead of &lt;text&gt; elements, so the file
        /// looks the same on every machine, whether its fonts are installed or not. The text can no longer be edited or
        /// searched. Default false. (PDF files always embed their fonts.)
        /// </summary>
        public bool TextAsPaths { get; set; }

        /// <summary>Raster files only: drawn at this many times the size and scaled down, for smooth edges. Default 2.</summary>
        public int Supersampling { get; set; } = 2;

        /// <summary>
        /// Draws the elements that are not exported too (<see cref="FigureElement.IsExported"/> false, such as the
        /// animation player bar or an open menu): a picture of the figure as it is on screen, for documentation.
        /// Default false.
        /// </summary>
        public bool IncludeAllElements { get; set; }

        internal static bool Exporting(ExportOptions options) { return options == null || !options.IncludeAllElements; }
    }

    /// <summary>
    /// Saving a figure: PNG and JPEG (raster), SVG and PDF (vector). Sizes are in pixels for raster files and in
    /// points (1/72 inch, the same numbers) for vector files; text, lines and markers keep their sizes.
    /// <see cref="ExportOptions"/> saves one element only, or SVG text as outlines.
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
            return GetImage(figure, width, height, new ExportOptions { Supersampling = supersampling });
        }

        /// <summary>
        /// Renders the figure, laid out at <paramref name="width"/> × <paramref name="height"/>, into a new raster image:
        /// the whole figure, or the rectangle of <see cref="ExportOptions.Element"/>.
        /// </summary>
        public static SKImage GetImage(this Figure figure, int width, int height, ExportOptions options)
        {
            CheckSize(figure, width, height);
            SkiaBackend.EnsureNativeLibraries();
            PixelRect region = Region(figure, width, height, options);
            int w = (int)region.Width, h = (int)region.Height;
            int k = Math.Max(1, options != null ? options.Supersampling : 2);
            using (SKSurface big = Surface(w, h, k))
            {
                big.Canvas.Scale(k, k);
                Draw(figure, big.Canvas, width, height, region, new SkiaRenderOptions { Export = ExportOptions.Exporting(options) });
                big.Canvas.Flush();
                if (k == 1) return big.Snapshot();
                using (SKImage hi = big.Snapshot())
                using (SKSurface small = Surface(w, h, 1))
                using (var paint = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = true })
                {
                    small.Canvas.DrawImage(hi, new SKRect(0, 0, w, h), paint);
                    small.Canvas.Flush();
                    return small.Snapshot();
                }
            }
        }

        /// <summary>Saves the figure as a PNG image of <paramref name="width"/> × <paramref name="height"/> pixels.</summary>
        public static void SavePng(this Figure figure, string path, int width, int height, ExportOptions options = null)
        {
            SaveImage(figure, path, width, height, SKEncodedImageFormat.Png, 100, options);
        }

        /// <summary>Saves the figure as a JPEG image; <paramref name="quality"/> goes from 0 to 100.</summary>
        public static void SaveJpeg(this Figure figure, string path, int width, int height, int quality = 90, ExportOptions options = null)
        {
            SaveImage(figure, path, width, height, SKEncodedImageFormat.Jpeg, quality, options);
        }

        private static void SaveImage(Figure figure, string path, int width, int height, SKEncodedImageFormat format, int quality, ExportOptions options)
        {
            using (SKImage image = GetImage(figure, width, height, options ?? new ExportOptions()))
            using (SKData data = image.Encode(format, quality))
            using (var stream = File.Create(path))
                data.SaveTo(stream);
        }

        /// <summary>
        /// Saves the figure as an SVG file. Lines, markers, surfaces and text stay vector shapes; images inside the
        /// figure (heatmaps, textures) are embedded.
        /// </summary>
        public static void SaveSvg(this Figure figure, string path, int width, int height, ExportOptions options = null)
        {
            File.WriteAllText(path, ToSvg(figure, width, height, options));
        }

        /// <summary>Returns the figure as SVG text.</summary>
        public static string ToSvg(this Figure figure, int width, int height, ExportOptions options = null)
        {
            CheckSize(figure, width, height);
            SkiaBackend.EnsureNativeLibraries();
            PixelRect region = Region(figure, width, height, options);
            string svg;
            using (var stream = new MemoryStream())
            {
                // the SVG is written when the canvas is disposed, so it is disposed before the stream is read
                using (SKCanvas canvas = SKSvgCanvas.Create(SKRect.Create(region.Width, region.Height), stream))
                    Draw(figure, canvas, width, height, region, new SkiaRenderOptions { Vector = true, Export = ExportOptions.Exporting(options) });
                svg = System.Text.Encoding.UTF8.GetString(stream.ToArray());
            }
            return options != null && options.TextAsPaths ? SvgTextOutlines.Convert(svg) : svg;
        }

        /// <summary>Saves the figure as a one-page PDF file, vector like <see cref="SaveSvg"/>, with its fonts embedded.</summary>
        public static void SavePdf(this Figure figure, string path, int width, int height, ExportOptions options = null)
        {
            CheckSize(figure, width, height);
            SkiaBackend.EnsureNativeLibraries();
            PixelRect region = Region(figure, width, height, options);
            using (var stream = new SKFileWStream(path))
            using (SKDocument document = SKDocument.CreatePdf(stream))
            {
                SKCanvas canvas = document.BeginPage(region.Width, region.Height);
                Draw(figure, canvas, width, height, region, new SkiaRenderOptions { Vector = true, Export = ExportOptions.Exporting(options) });
                document.EndPage();
                document.Close();
            }
        }

        private static void CheckSize(Figure figure, int width, int height)
        {
            if (figure == null) throw new ArgumentNullException(nameof(figure));
            if (width < 1) throw new ArgumentOutOfRangeException(nameof(width), width, "the width of the figure must be at least 1");
            if (height < 1) throw new ArgumentOutOfRangeException(nameof(height), height, "the height of the figure must be at least 1");
        }

        // Skia gives none, without a word, for a size it cannot take
        private static SKSurface Surface(int width, int height, int scale)
        {
            long w = (long)width * scale, h = (long)height * scale;
            SKSurface surface = w * h * 4 > int.MaxValue ? null : SKSurface.Create(new SKImageInfo((int)w, (int)h, SKColorType.Rgba8888, SKAlphaType.Premul));
            if (surface == null)
                throw new ArgumentException("an image of " + w + " x " + h + " pixels" + (scale > 1 ? " (" + scale + " times the size, for smooth edges: see Supersampling)" : "") + " is too large for Skia");
            return surface;
        }

        /// <summary>
        /// Draws frame after frame of a figure into the same surfaces (a video export): no new surface per frame, the
        /// pixels read straight into the caller's buffer in the encoder's format.
        /// </summary>
        internal sealed class FrameRenderer : Animations.IExportFrameRenderer
        {
            private readonly Figure figure;
            private readonly int width, height, scale;
            private readonly SKSurface target, big;
            private readonly SKPaint downscale;
            private readonly SkiaRenderOptions renderOptions;
            private readonly ExportOptions options;

            public FrameRenderer(Figure figure, int width, int height, int supersampling)
            {
                CheckSize(figure, width, height);
                SkiaBackend.EnsureNativeLibraries();
                this.figure = figure;
                this.width = width;
                this.height = height;
                scale = Math.Max(1, supersampling);
                options = new ExportOptions { Supersampling = scale };
                renderOptions = new SkiaRenderOptions { Export = ExportOptions.Exporting(options) };
                target = Surface(width, height, 1);
                if (scale > 1)
                {
                    big = Surface(width, height, scale);
                    downscale = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = true };
                }
            }

            public string Name { get { return "Skia"; } }

            /// <summary>Draws the figure as it is now and reads the frame into <paramref name="pixels"/> (opaque, <paramref name="format"/>).</summary>
            public void Render(byte[] pixels, SKColorType format)
            {
                PixelRect region = Region(figure, width, height, options);
                if (big == null)
                {
                    target.Canvas.Clear(SKColors.Transparent);
                    Draw(figure, target.Canvas, width, height, region, renderOptions);
                }
                else
                {
                    SKCanvas canvas = big.Canvas;
                    canvas.Clear(SKColors.Transparent);
                    canvas.Save();
                    canvas.Scale(scale, scale);
                    Draw(figure, canvas, width, height, region, renderOptions);
                    canvas.Restore();
                    canvas.Flush();
                    using (SKImage hi = big.Snapshot())
                    {
                        target.Canvas.Clear(SKColors.Transparent);
                        target.Canvas.DrawImage(hi, new SKRect(0, 0, width, height), downscale);
                    }
                }
                target.Canvas.Flush();
                var info = new SKImageInfo(width, height, format, SKAlphaType.Unpremul);
                var handle = System.Runtime.InteropServices.GCHandle.Alloc(pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
                try { target.ReadPixels(info, handle.AddrOfPinnedObject(), width * 4, 0, 0); }
                finally { handle.Free(); }
            }

            public void Dispose()
            {
                target.Dispose();
                if (big != null) big.Dispose();
                if (downscale != null) downscale.Dispose();
            }
        }

        // the part of the figure saved: all of it, or the element's rectangle in the figure laid out at the full size
        private static PixelRect Region(Figure figure, int width, int height, ExportOptions options)
        {
            FigureElement element = options != null ? options.Element : null;
            if (element == null) return PrimitiveExtensions.Edges(0, 0, width, height);
            if (!System.Linq.Enumerable.Contains(figure.Elements, element)) throw new ArgumentException("the element is not in this figure", nameof(options));
            using (Figure.DrawingForExport()) figure.Layout(width, height);
            PixelRect r = element.LastRect;
            float left = (float)Math.Floor(Math.Max(0, r.Left)), top = (float)Math.Floor(Math.Max(0, r.Top));
            float right = (float)Math.Ceiling(Math.Min(width, r.Right)), bottom = (float)Math.Ceiling(Math.Min(height, r.Bottom));
            if (right - left < 1 || bottom - top < 1) throw new ArgumentException("the element is outside the figure or hidden", nameof(options));
            return PrimitiveExtensions.Edges(left, top, right, bottom);
        }

        private static void Draw(Figure figure, SKCanvas canvas, int width, int height, PixelRect region, SkiaRenderOptions options)
        {
            canvas.Save();
            canvas.ClipRect(SKRect.Create(region.Width, region.Height));
            canvas.Translate(-region.Left, -region.Top);
            System.Threading.Interlocked.Increment(ref figure.Saving);
            try { using (Figure.DrawingForExport()) SkiaBackend.Render(figure, canvas, width, height, options); }
            finally { System.Threading.Interlocked.Decrement(ref figure.Saving); }
            canvas.Restore();
        }
    }
}
