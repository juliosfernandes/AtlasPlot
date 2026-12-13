using System;
using System.IO;
using System.Linq;
using AtlasPlot.Cookbook;
using AtlasPlot.OpenGL;

namespace AtlasPlot.GLTests
{
    /// <summary>
    /// Renders the cookbook recipes that have 3D axes with the OpenGL path (GlFigureRenderer) in a headless Mesa
    /// context (EGL, llvmpipe), writes &lt;output&gt;/&lt;slug&gt;.png, and compares each with the Skia figure of the
    /// docs (&lt;reference&gt;/&lt;slug&gt;.png): the two renderers differ in anti-aliasing and text, so only a large
    /// difference fails. Recipes that also need Skia (2D layers, title) are skipped where native Skia is missing.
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
                        if (!figure.Elements.OfType<Axes3D>().Any()) continue;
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
                            string png = reference == null ? null : Path.Combine(reference, recipe.Slug + ".png");
                            if (png != null && File.Exists(png))
                            {
                                double difference = MeanDifference(rgba, png);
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
            }
            Console.WriteLine(rendered + " recipes drawn with OpenGL, " + skipped + " skipped, " + failed + " failed");
            return failed;
        }

        private static double MeanDifference(byte[] rgba, string png)
        {
            int w, h;
            byte[] other = PngReader.Read(png, out w, out h);
            if (w != Width || h != Height) return double.PositiveInfinity;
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
