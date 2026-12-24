// Times what a redraw costs while the user turns a 3D view or an animation plays: the whole figure, each element,
// and the stages of a 3D axes (collecting the scene, the painter's sort, painting with Skia).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using AtlasPlot;
using AtlasPlot.Animations;
using AtlasPlot.Cookbook;
using AtlasPlot.Skia;
using AtlasPlot.Skia.Plot3D;
using SkiaSharp;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Benchmark
{
    internal static class Program
    {
        private const int Width = 1000, Height = 700, Frames = 30;

        private static int Main(string[] args)
        {
            EmbeddedFonts.UseForScottPlot();
            if (args.Length > 0 && args[0] == "export") return Exports(args.Skip(1).ToArray());
            if (args.Length > 0 && args[0] == "redraw") return Redraw.Run();
            if (args.Length > 0 && args[0] == "dragdrop") return DragDropTests.Run() + RectangleTests.Run() + SplitterTests.Run() + AxesToolbarTests.Run() + BindingTests.Run() + AxmlTests.Run() + SvgIconTests.Run() + PopupTests.Run() + PresenterTests.Run();
            string[] slugs = args.Length > 0 ? args : new[]
            {
                "layout-insets-both-ways", "animations-interlagos", "animations-whole-figure",
                "3d-auto-trajectory", "3d-auto-scattered", "3d-auto-grid",
            };
            foreach (string slug in slugs)
            {
                Recipe recipe = Recipes.All.FirstOrDefault(r => r.Slug == slug);
                if (recipe == null) { Console.WriteLine("no recipe " + slug); continue; }
                Run(recipe);
            }
            return 0;
        }

        // the video export of animated recipes, stage by stage, to GIF and (with ffmpeg on the PATH) MP4
        private static int Exports(string[] args)
        {
            string[] slugs = args.Length > 0 ? args : new[] { "animations-interlagos", "animations-whole-figure", "animations-part-of-the-data" };
            bool ffmpeg = HasFfmpeg();
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "atlasplot-export");
            System.IO.Directory.CreateDirectory(folder);
            foreach (string slug in slugs)
            {
                Recipe recipe = Recipes.All.FirstOrDefault(r => r.Slug == slug);
                if (recipe == null) { Console.WriteLine("no recipe " + slug); continue; }
                // on the same machine: frames drawn at twice the size (as before), then at the video's size
                foreach (string ext in ffmpeg ? new[] { ".gif", ".mp4" } : new[] { ".gif" })
                    foreach (int supersampling in new[] { 2, 1 })
                    {
                        Figure figure = recipe.CreateFigure();
                        AnimationPlayer player = figure.Elements.OfType<PlayerOverlay>().Select(o => o.Player).FirstOrDefault();
                        if (player == null) { Console.WriteLine(slug + ": no player"); break; }
                        player.ExportSupersampling = supersampling;
                        var stats = new ExportStats();
                        string path = System.IO.Path.Combine(folder, slug + "-" + supersampling + ext);
                        player.Export(path, 1280, 720, null, false, stats);
                        Console.WriteLine("export {0} supersampling {1}: {2}", slug, supersampling, stats);
                    }
            }
            if (!ffmpeg) Console.WriteLine("ffmpeg not found: MP4 not measured");
            return 0;
        }

        private static bool HasFfmpeg()
        {
            try
            {
                using (Process p = Process.Start(new ProcessStartInfo("ffmpeg", "-version") { RedirectStandardOutput = true, UseShellExecute = false }))
                {
                    p.StandardOutput.ReadToEnd();
                    p.WaitForExit();
                    return p.ExitCode == 0;
                }
            }
            catch (Exception) { return false; }
        }

        private static void Run(Recipe recipe)
        {
            Figure figure = recipe.CreateFigure();
            List<AnimationPlayer> players = figure.Elements.OfType<PlayerOverlay>().Select(o => o.Player).ToList();
            using (SKSurface surface = SKSurface.Create(new SKImageInfo(Width, Height)))
            {
                SKCanvas canvas = surface.Canvas;
                for (int i = 0; i < 3; i++) SkiaBackend.Render(figure, canvas, Width, Height);

                var watch = Stopwatch.StartNew();
                var stepping = new Stopwatch();
                for (int i = 0; i < Frames; i++)
                {
                    stepping.Start();
                    Step(figure, players, i);
                    stepping.Stop();
                    SkiaBackend.Render(figure, canvas, Width, Height);
                }
                double total = watch.Elapsed.TotalMilliseconds / Frames;
                Console.WriteLine("{0}: {1:F1} ms per frame ({2:F0} fps), {3}x{4}, of which {5:F1} ms moving the animation or the camera",
                    recipe.Slug, total, 1000 / total, Width, Height, stepping.Elapsed.TotalMilliseconds / Frames);

                foreach (ElementLayout item in figure.Layout(Width, Height))
                {
                    watch.Restart();
                    for (int i = 0; i < Frames; i++)
                    {
                        Step(figure, players, i);
                        SkiaBackend.RenderElements(figure, canvas, Width, Height, new[] { item }, false);
                    }
                    Console.WriteLine("  {0,-14} {1,5:F0}x{2,-4:F0} {3,7:F1} ms", item.Element.GetType().Name, item.Rect.Width, item.Rect.Height,
                        watch.Elapsed.TotalMilliseconds / Frames);
                    var axes = item.Element as Axes3D;
                    if (axes != null) Stages(axes, canvas, item.Rect);
                }
            }
        }

        // what the interaction or the animation changes between frames
        private static void Step(Figure figure, List<AnimationPlayer> players, int i)
        {
            if (players.Count > 0) { foreach (AnimationPlayer p in players) p.Seek((p.Time + 0.1) % Math.Max(0.1, p.Duration)); }
            else foreach (Axes3D a in figure.Elements.OfType<Axes3D>()) a.Plot.Camera.Azimuth += 3;
        }

        private static void Stages(Axes3D axes, SKCanvas canvas, PixelRect rect)
        {
            int w = (int)Math.Round(rect.Width), h = (int)Math.Round(rect.Height);
            double collect = 0, zoom = 0, sort = 0, resort = 0, paint = 0, crossings = 0, order = 0;
            int primitives = 0;
            var watch = new Stopwatch();
            var backend = new SkiaBackend3D();   // kept from frame to frame, as the figure renderer does
            long allocated = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < Frames; i++)
            {
                axes.Plot.Camera.Azimuth += 3;
                watch.Restart();
                axes.Plot.RenderScreen(backend, w, h);
                collect += watch.Elapsed.TotalMilliseconds;
                if (axes.AutoZoomOnRender)
                {
                    watch.Restart();
                    axes.Plot.AutoZoom();
                    axes.Plot.RenderScreen(backend, w, h);
                    zoom += watch.Elapsed.TotalMilliseconds;
                }
                watch.Restart();
                primitives = backend.GetSortedPrimitives().Count();
                sort += watch.Elapsed.TotalMilliseconds;
                crossings += backend.LastIntersectionStats.TotalMilliseconds;
                order += backend.LastIntersectionStats.OrderMilliseconds;
                watch.Restart();
                backend.GetSortedPrimitives().Count();
                resort += watch.Elapsed.TotalMilliseconds;
                watch.Restart();
                backend.Paint(canvas);   // sorts again inside
                paint += watch.Elapsed.TotalMilliseconds;
            }
            Console.WriteLine("    collect {0:F1}, auto zoom + collect again {1:F1}, first sort {2:F1} (crossings {3:F1}, order {4:F1}), "
                + "sort again {5:F1}, sort + paint {6:F1} ms; {7} primitives, {8} KB allocated per frame",
                collect / Frames, zoom / Frames, sort / Frames, crossings / Frames, order / Frames, resort / Frames, paint / Frames, primitives,
                (GC.GetAllocatedBytesForCurrentThread() - allocated) / Frames / 1024);
        }
    }
}
