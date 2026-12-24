// Partial redraws: what a frame costs when only a control changed (the mouse moving over buttons and list rows above a
// dense plot), drawing the whole figure versus redrawing the control and replaying the rest; and a check that every
// partial frame of every recipe, while the mouse crosses it, has the same pixels as the whole figure drawn again.
using System;
using System.Diagnostics;
using System.Linq;
using AtlasPlot.Cookbook;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using AtlasPlot.Controls;
using SkiaSharp;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Benchmark
{
    internal static class Redraw
    {
        private const int Width = 1000, Height = 700;

        public static int Run()
        {
            Timing();
            GestureTiming();
            return Check() + CheckGestures();
        }

        // four heavy axes in one figure, the user pans one: drawing them all, and drawing only that one
        private static void GestureTiming()
        {
            foreach (bool partial in new[] { false, true })
            {
                Figure figure = GestureScript.HeavyFigure();
                figure.PartialRedraws = partial;
                var host = new FigureHost(figure);
                host.SetSize(Width, Height);
                using (var cache = new SkiaFrameCache())
                using (SKSurface screen = SKSurface.Create(new SKImageInfo(Width, Height)))
                {
                    for (int i = 0; i < 3; i++) { host.RequestRedraw(); cache.Render(host, screen.Canvas, Width, Height); }
                    Pixel c = figure.Axes[0].LastRect.Center;
                    host.Send(new MiddleMouseDown(c));
                    int full = cache.FullFrames;
                    var watch = Stopwatch.StartNew();
                    for (int i = 1; i <= 10; i++) { host.Send(new MouseMove(new Pixel(c.X + 6 * i, c.Y))); cache.Render(host, screen.Canvas, Width, Height); }
                    Console.WriteLine("pan one of four heavy axes, Skia, {0}: {1:F1} ms per frame ({2} of 10 frames whole)",
                        partial ? "partial redraws" : "whole figure", watch.Elapsed.TotalMilliseconds / 10, cache.FullFrames - full);
                }
            }
        }

        // every recipe: the user zooms, pans, rotates and drags a rectangle over its axes; each frame must match the whole figure
        private static int CheckGestures()
        {
            int failed = 0, compared = 0, recipes = 0, partial = 0;
            const int W = 640, H = 480;
            var info = new SKImageInfo(W, H, SKColorType.Rgba8888, SKAlphaType.Premul);
            foreach (Recipe recipe in Recipes.All)
            {
                Figure figure, whole;
                try { figure = recipe.CreateFigure(); whole = recipe.CreateFigure(); }
                catch (Exception) { continue; }
                whole.PartialRedraws = false;
                if (figure.Axes.Count == 0 || figure.FrameUpdates.Count > 0 || figure.Elements.OfType<Animations.PlayerOverlay>().Any()) continue;
                recipes++;
                FigureHost host = new FigureHost(figure), twin = new FigureHost(whole);
                host.SetSize(W, H);
                twin.SetSize(W, H);
                using (SkiaFrameCache cache = new SkiaFrameCache(), twinCache = new SkiaFrameCache())
                using (SKSurface screen = SKSurface.Create(info))
                using (SKSurface reference = SKSurface.Create(info))
                {
                    int errors = 0;
                    Action frame = () => { cache.Render(host, screen.Canvas, W, H); twinCache.Render(twin, reference.Canvas, W, H); };
                    try
                    {
                        for (int i = 0; i < 3; i++) { host.RequestRedraw(); frame(); }
                        GestureScript.Run(host, twin, step =>
                        {
                            if (errors > 0) return;
                            int before = cache.PartialFrames;
                            for (int i = 0; i < 3 && figure.HasDamage; i++) frame();
                            if (cache.PartialFrames == before) return;
                            partial += cache.PartialFrames - before;
                            compared++;
                            SKRectI box;
                            int delta;
                            int differ = Differ(screen, reference, info, out box, out delta);
                            // the edge of the rectangle being dragged may round differently, faintly, through a recording
                            if (differ <= MinorPixels || (differ <= 3 * MinorPixels && delta <= 20)) return;
                            errors++;
                            Console.WriteLine("FAIL  gesture in {0}, {1}: {2} pixels differ from the whole figure (by up to {3}), in {4}", recipe.Slug, step, differ, delta, box);
                        });
                    }
                    catch (Exception ex) { errors++; Console.WriteLine("FAIL  gesture in " + recipe.Slug + ": " + ex); }
                    failed += errors;
                }
            }
            Console.WriteLine("gestures: {0} recipes, {1} partial frames, {2} compared, {3} failed", recipes, partial, compared, failed);
            return failed;
        }

        // a dense plot with controls over it; the mouse goes back and forth over the buttons and the rows
        private static Figure Scene()
        {
            var figure = new Figure();
            Axes2D axes = figure.AddAxes2D();
            var random = new Random(1);
            double[] ys = new double[1000000];
            for (int i = 1; i < ys.Length; i++) ys[i] = ys[i - 1] + random.NextDouble() - 0.5;
            axes.Plot.Add.Signal(ys);
            double[] xs = new double[30000], zs = new double[30000];
            for (int i = 0; i < xs.Length; i++) { xs[i] = random.NextDouble() * 1000000; zs[i] = random.NextDouble() * 400 - 200; }
            axes.Plot.Add.ScatterPoints(xs, zs);
            for (int k = 0; k < 6; k++) figure.Add(new Button("Button " + (k + 1)), new FigureRect(0.03, 0.03 + 0.06 * k, 0.14, 0.05));
            var list = new ListBox();
            for (int k = 0; k < 30; k++) list.Add("Row " + (k + 1));
            figure.Add(list, new FigureRect(0.75, 0.03, 0.22, 0.45));
            figure.Add(new StatusBar { ShowPointer = true }, new FigureRect(0, 0.96, 1, 0.04));
            return figure;
        }

        // over each button, then down the rows of the list (after a first frame laid the figure out)
        private static Pixel[] Path(Figure figure)
        {
            var points = new System.Collections.Generic.List<Pixel>();
            foreach (Button b in figure.Elements.OfType<Button>()) points.Add(b.LastRect.Center);
            ListBox list = figure.Elements.OfType<ListBox>().First();
            for (int k = 0; k < 12; k++) points.Add(new Pixel(list.LastRect.Center.X, list.LastRect.Top + 40 + k * (list.LastRect.Height - 60) / 12));
            return points.ToArray();
        }

        private static void Timing()
        {
            FullFrameCost();
            foreach (bool partial in new[] { false, true })
            {
                Figure figure = Scene();
                figure.PartialRedraws = partial;
                var host = new FigureHost(figure);
                host.SetSize(Width, Height);
                var cache = new SkiaFrameCache();
                using (SKSurface screen = SKSurface.Create(new SKImageInfo(Width, Height)))
                {
                    for (int i = 0; i < 3; i++) { host.RequestRedraw(); cache.Render(host, screen.Canvas, Width, Height); }
                    Pixel[] path = Path(figure);
                    int full = cache.FullFrames;
                    int frames = 0;
                    var watch = Stopwatch.StartNew();
                    for (int round = 0; round < 4; round++)
                        foreach (Pixel p in path)
                        {
                            host.Send(new MouseMove(p));
                            if (!figure.HasDamage) continue;
                            cache.Render(host, screen.Canvas, Width, Height);
                            frames++;
                        }
                    double ms = watch.Elapsed.TotalMilliseconds / Math.Max(1, frames);
                    Console.WriteLine("hover over controls above 1M points, {0}: {1:F2} ms per frame ({2} frames: {3} whole, {4} partial; {5} recordings made, {6} replayed)",
                        partial ? "partial redraws" : "whole figure", ms, frames, cache.FullFrames - full, cache.PartialFrames,
                        cache.Pictures.Recorded, cache.Pictures.Replayed);
                }
                cache.Dispose();
            }
        }

        // what recording each element costs in a frame that draws everything
        private static void FullFrameCost()
        {
            foreach (bool partial in new[] { false, true })
            {
                Figure figure = Scene();
                figure.PartialRedraws = partial;
                var host = new FigureHost(figure);
                host.SetSize(Width, Height);
                using (var cache = new SkiaFrameCache())
                using (SKSurface screen = SKSurface.Create(new SKImageInfo(Width, Height)))
                {
                    for (int i = 0; i < 3; i++) { host.RequestRedraw(); cache.Render(host, screen.Canvas, Width, Height); }
                    var watch = Stopwatch.StartNew();
                    for (int i = 0; i < 20; i++) { host.RequestRedraw(); cache.Render(host, screen.Canvas, Width, Height); }
                    Console.WriteLine("whole frame, {0}: {1:F2} ms", partial ? "recording each element" : "drawn directly", watch.Elapsed.TotalMilliseconds / 20);
                }
            }
        }

        // every recipe: the mouse crosses it; each partial frame must match the whole figure drawn again
        private static int Check()
        {
            int failed = 0, partialFrames = 0, recipes = 0, inputRedraws = 0;
            var askedBy = new System.Collections.Generic.Dictionary<string, int>();
            const int W = 640, H = 480;
            var info = new SKImageInfo(W, H, SKColorType.Rgba8888, SKAlphaType.Premul);
            foreach (Recipe recipe in Recipes.All)
            {
                Figure figure;
                try { figure = recipe.CreateFigure(); }
                catch (Exception) { continue; }
                if (figure.Elements.OfType<Animations.PlayerOverlay>().Any()) continue;   // the animation changes every frame
                recipes++;
                var host = new FigureHost(figure);
                host.SetSize(W, H);
                using (var cache = new SkiaFrameCache())
                using (SKSurface screen = SKSurface.Create(info))
                using (SKSurface reference = SKSurface.Create(info))
                {
                    try
                    {
                        // a plot may change between its first frames (autoscaled by the first): compare once it is settled
                        for (int i = 0; i < 3; i++) { host.RequestRedraw(); cache.Render(host, screen.Canvas, W, H); }
                        // drawing must not mark anything as changed: the next frame would draw it again for nothing
                        if (figure.HasDamage)
                        {
                            failed++;
                            Console.WriteLine("FAIL  drawing {0} marks as changed: {1}", recipe.Slug, figure.DescribeDamage());
                            continue;
                        }
                        for (int y = 0; y < 6; y++)
                            for (int x = 0; x < 8; x++)
                            {
                                var p = new Pixel(20 + x * (W - 40) / 7f, 20 + y * (H - 40) / 5f);
                                host.Send(new MouseMove(p));
                                // the same move again changes nothing: no frame for it
                                int version = figure.DamageVersion;
                                string had = figure.DescribeDamage();
                                bool asked = host.Send(new MouseMove(p));
                                // a gesture in progress (a zoom rectangle, a pressed button) may redraw on each move: the
                                // input asked for it; a property or an event that marks a change on the same move is waste
                                if (asked)
                                {
                                    inputRedraws++;
                                    int n;
                                    askedBy.TryGetValue(recipe.Slug, out n);
                                    askedBy[recipe.Slug] = n + 1;
                                    continue;
                                }
                                if (figure.DamageVersion != version)
                                {
                                    failed++;
                                    Console.WriteLine("FAIL  in {0}, moving again to ({1:F0}, {2:F0}) marks as changed: {3} (after the first move: {4})",
                                        recipe.Slug, p.X, p.Y, figure.DescribeDamage(), had);
                                    x = 8; y = 6;
                                    continue;
                                }
                                if (!figure.HasDamage) continue;
                                int before = cache.PartialFrames;
                                cache.Render(host, screen.Canvas, W, H);
                                if (cache.PartialFrames == before) continue;
                                partialFrames++;
                                reference.Canvas.Clear();
                                SkiaBackend.Render(figure, reference.Canvas, W, H, new SkiaRenderOptions { SkipOverlays = true });
                                SkiaBackend.RenderOverlays(figure, reference.Canvas, new SkiaRenderOptions());
                                SKRectI box;
                                int delta;
                                int differ = Differ(screen, reference, info, out box, out delta);
                                if (differ > 0)
                                {
                                    // a few pixels may round differently through a recording (antialiased edges)
                                    bool minor = differ <= MinorPixels;
                                    if (!minor) failed++;
                                    Console.WriteLine("{0} partial frame of {1} at ({2:F0}, {3:F0}): {4} pixels differ from the whole figure (by up to {5}), in {6}; there: {7}",
                                        minor ? "minor" : "FAIL ", recipe.Slug, p.X, p.Y, differ, delta, box,
                                        string.Join(", ", figure.LastLayout.Where(l => l.Rect.Left < box.Right && l.Rect.Right > box.Left && l.Rect.Top < box.Bottom && l.Rect.Bottom > box.Top)
                                            .Select(l => l.Element.GetType().Name + " " + l.Rect)));
                                    if (!minor) { x = 8; y = 6; }
                                }
                            }
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        Console.WriteLine("FAIL  " + recipe.Slug + ": " + ex);
                    }
                }
            }
            Console.WriteLine("partial redraws: {0} recipes crossed by the mouse, {1} partial frames compared, {2} failed; {3} moves repeated where the input asked for a frame again",
                recipes, partialFrames, failed, inputRedraws);
            foreach (var pair in askedBy.OrderByDescending(p => p.Value)) Console.WriteLine("  {0,3} {1}", pair.Value, pair.Key);
            return failed;
        }

        // pixels where a channel differs by more than 2 (antialiasing may round differently)
        private const int MinorPixels = 32;

        private static int Differ(SKSurface a, SKSurface b, SKImageInfo info, out SKRectI box, out int delta)
        {
            delta = 0;
            int l = int.MaxValue, t = int.MaxValue, r = -1, bt = -1;
            using (var pa = new SKBitmap(info))
            using (var pb = new SKBitmap(info))
            {
                a.ReadPixels(info, pa.GetPixels(), info.RowBytes, 0, 0);
                b.ReadPixels(info, pb.GetPixels(), info.RowBytes, 0, 0);
                byte[] x = pa.Bytes, y = pb.Bytes;
                int count = 0;
                for (int i = 0; i < x.Length; i += 4)
                    if (Math.Abs(x[i] - y[i]) > 2 || Math.Abs(x[i + 1] - y[i + 1]) > 2 || Math.Abs(x[i + 2] - y[i + 2]) > 2 || Math.Abs(x[i + 3] - y[i + 3]) > 2)
                    {
                        count++;
                        for (int k = 0; k < 4; k++) delta = Math.Max(delta, Math.Abs(x[i + k] - y[i + k]));
                        int px = (i / 4) % info.Width, py = (i / 4) / info.Width;
                        l = Math.Min(l, px); t = Math.Min(t, py); r = Math.Max(r, px); bt = Math.Max(bt, py);
                    }
                box = new SKRectI(l, t, r + 1, bt + 1);
                return count;
            }
        }
    }
}
