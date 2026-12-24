using System;
using System.IO;
using System.Linq;
using AtlasPlot.Cookbook;
using AtlasPlot.Animations;
using AtlasPlot.OpenGL;
using AtlasPlot.Skia;

namespace AtlasPlot.GLTests
{
    /// <summary>
    /// Renders the cookbook recipes with the OpenGL path (GlFigureRenderer) in a headless Mesa
    /// context (EGL, llvmpipe), writes &lt;output&gt;/&lt;slug&gt;.png, and compares each with the same recipe drawn by
    /// Skia on this machine (or, without native Skia, with the figure of the docs, &lt;reference&gt;/&lt;slug&gt;.png): the
    /// two renderers differ in anti-aliasing and 3D text, so only a large difference fails. Recipes that also need Skia (2D layers, title) are skipped where native Skia is missing.
    /// Usage: AtlasPlot.GLTests [output] [reference]. Exit code: the number of failed recipes.
    /// </summary>
    internal static class Program
    {
        private const int Width = 640, Height = 480;
        private const double MaxMeanDifference = 12;   // mean |difference| per channel, 0-255

        private static int Main(string[] args)
        {
            string output = args.Length > 0 ? args[0] : "gl-output";
            string reference = args.Length > 1 ? args[1] : null;
            Directory.CreateDirectory(output);
            bool skia = SkiaAvailable();
            int failed = 0, rendered = 0, skipped = 0;
            using (var context = new EglContext())
            {
                GL.Load(context.GetProcAddress);
                Console.WriteLine("OpenGL " + GL.GetString(0x1F02) + ", " + GL.GetString(0x1F01) + (skia ? ", with Skia" : ", without Skia"));
                using (var renderer = new GlFigureRenderer())
                using (var target = new GlFramebuffer(0))
                {
                    var rgba = new byte[Width * Height * 4];
                    foreach (Recipe recipe in Recipes.All)
                    {
                        Figure figure;
                        try { figure = recipe.CreateFigure(); }
                        catch (Exception ex) { Console.WriteLine("skip  " + recipe.Slug + ": " + ex.GetType().Name); skipped++; continue; }
                        bool needsSkia = !string.IsNullOrEmpty(figure.Title) || figure.Elements.Any(e => e.IsVisible && !(e is Axes3D));
                        if (needsSkia && !skia) { Console.WriteLine("skip  " + recipe.Slug + ": needs Skia"); skipped++; continue; }
                        try
                        {
                            target.Begin(Width, Height);
                            renderer.Render(figure, Width, Height, target.Id);
                            target.Read(rgba);
                            int error = GL.GetError();
                            if (error != 0) throw new InvalidOperationException("GL error 0x" + error.ToString("X"));
                            PngWriter.Write(Path.Combine(output, recipe.Slug + ".png"), rgba, Width, Height);
                            rendered++;
                            string line = "ok    " + recipe.Slug;
                            // the reference: the same recipe drawn by Skia on this machine (same fonts), else the docs' figure
                            byte[] expected = skia ? SkiaImage(recipe) : null;
                            string png = reference == null ? null : Path.Combine(reference, recipe.Slug + ".png");
                            if (expected == null && png != null && File.Exists(png))
                            {
                                int w, h;
                                expected = PngReader.Read(png, out w, out h);
                                if (w != Width || h != Height) expected = null;
                            }
                            if (expected != null)
                            {
                                double difference = MeanDifference(rgba, expected);
                                line += string.Format(System.Globalization.CultureInfo.InvariantCulture, "  (differs from Skia by {0:0.0})", difference);
                                if (difference > MaxMeanDifference) { line = "FAIL" + line.Substring(4) + " > " + MaxMeanDifference; failed++; }
                            }
                            Console.WriteLine(line);
                        }
                        catch (Exception ex)
                        {
                            failed++;
                            Console.WriteLine("FAIL  " + recipe.Slug + ": " + ex);
                        }
                    }
                }
                if (skia) failed += PartialFrames.Run(output) + ExportTests(output);
            }
            Console.WriteLine(rendered + " recipes drawn with OpenGL, " + skipped + " skipped, " + failed + " failed");
            return failed;
        }

        // a video export drawn by OpenGL (GlExportRenderer): one frame against Skia's, then the whole export timed both ways
        private static int ExportTests(string output)
        {
            int failed = 0;
            foreach (string slug in new[] { "animations-part-of-the-data", "animations-interlagos" })
            {
                Recipe recipe = Recipes.All.FirstOrDefault(r => r.Slug == slug);
                if (recipe == null) continue;
                try
                {
                    var rgba = new byte[Width * Height * 4];
                    var expected = new byte[Width * Height * 4];
                    Figure gpu = recipe.CreateFigure(), cpu = recipe.CreateFigure();
                    foreach (Figure f in new[] { gpu, cpu })
                    {
                        AnimationPlayer p = f.Elements.OfType<PlayerOverlay>().First().Player;
                        p.Pause();
                        p.Seek(p.Duration * 0.6);
                    }
                    using (IExportFrameRenderer gl = new GlExportRenderer(gpu, Width, Height, null, null, null))
                        gl.Render(rgba, SkiaSharp.SKColorType.Rgba8888);
                    using (IExportFrameRenderer sk = new FigureExport.FrameRenderer(cpu, Width, Height, 1))
                        sk.Render(expected, SkiaSharp.SKColorType.Rgba8888);
                    PngWriter.Write(Path.Combine(output, slug + "-export-frame.png"), rgba, Width, Height);
                    double difference = MeanDifference(rgba, expected);
                    bool ok = difference <= MaxMeanDifference;
                    if (!ok) failed++;
                    Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "{0}  export frame {1} (differs from Skia by {2:0.0})", ok ? "ok  " : "FAIL", slug, difference));

                    foreach (bool useGl in new[] { true, false })
                    {
                        Figure figure = recipe.CreateFigure();
                        AnimationPlayer player = figure.Elements.OfType<PlayerOverlay>().First().Player;
                        var stats = new ExportStats();
                        Func<Figure, int, int, IExportFrameRenderer> factory = null;
                        if (useGl) factory = (f, w, h) => new GlExportRenderer(f, w, h, null, null, null);
                        player.Export(Path.Combine(Path.GetTempPath(), slug + (useGl ? "-gl" : "-skia") + ".gif"), 1280, 720, null, false, stats, factory);
                        Console.WriteLine("export " + slug + ": " + stats);
                    }
                }
                catch (Exception ex)
                {
                    failed++;
                    Console.WriteLine("FAIL  export " + slug + ": " + ex);
                }
            }
            return failed;
        }

        private static byte[] SkiaImage(Recipe recipe)
        {
            using (SkiaSharp.SKImage image = recipe.CreateFigure().GetImage(Width, Height, new ExportOptions { IncludeAllElements = true }))
            using (SkiaSharp.SKBitmap bitmap = SkiaSharp.SKBitmap.FromImage(image))
            {
                var rgba = new byte[Width * Height * 4];
                for (int y = 0; y < Height; y++)
                    for (int x = 0; x < Width; x++)
                    {
                        SkiaSharp.SKColor c = bitmap.GetPixel(x, y);
                        int i = (y * Width + x) * 4;
                        rgba[i] = c.Red; rgba[i + 1] = c.Green; rgba[i + 2] = c.Blue; rgba[i + 3] = c.Alpha;
                    }
                return rgba;
            }
        }

        private static double MeanDifference(byte[] rgba, byte[] other)
        {
            long sum = 0;
            for (int i = 0; i < rgba.Length; i++) if ((i & 3) != 3) sum += Math.Abs(rgba[i] - other[i]);
            return sum / (Width * Height * 3.0);
        }

        private static bool SkiaAvailable()
        {
            try
            {
                Skia.SkiaBackend.EnsureNativeLibraries();
                if (SkiaSharp.SkiaSharpVersion.Native == null) return false;   // checked first: SKObjects need the library
                using (SkiaSharp.SKSurface surface = SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(1, 1)))
                    return surface != null;
            }
            catch (Exception) { return false; }
        }
    }
}
