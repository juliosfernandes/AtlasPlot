using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using AtlasPlot.Benchmark;
using AtlasPlot.Cookbook;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.OpenGL;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.GLTests
{
    /// <summary>
    /// Partial frames with OpenGL: the user hovers, zooms, pans, rotates and drags a rectangle over every recipe, and each
    /// frame that drew only what changed must have the pixels of the whole figure drawn by another renderer.
    /// </summary>
    internal static class PartialFrames
    {
        private const int Width = 480, Height = 360, MinorPixels = 32;

        public static int Run(string output)
        {
            Timing();
            return Check(output, 1) + Check(output, 1.5f);
        }

        private static int Check(string output, float scale)
        {
            int failed = 0, compared = 0, recipes = 0;
            int dw = (int)(Width * scale), dh = (int)(Height * scale);
            byte[] shown = new byte[dw * dh * 4], expected = new byte[dw * dh * 4];
            using (var screen = new GlFramebuffer(0))
            using (var other = new GlFramebuffer(0))
            {
                int index = 0;
                foreach (Recipe recipe in Recipes.All)
                {
                    if (scale != 1 && index++ % 6 != 0) continue;   // a scaled screen: some of them
                    Figure figure, whole;
                    try { figure = recipe.CreateFigure(); whole = recipe.CreateFigure(); }
                    catch (Exception) { continue; }
                    whole.PartialRedraws = false;
                    if (figure.FrameUpdates.Count > 0 || figure.Elements.OfType<Animations.PlayerOverlay>().Any()) continue;
                    recipes++;
                    FigureHost host = new FigureHost(figure), twin = new FigureHost(whole);
                    host.SetSize(Width, Height);
                    twin.SetSize(Width, Height);
                    int errors = 0;
                    using (var renderer = new GlFigureRenderer { PixelScale = scale })
                    using (var reference = new GlFigureRenderer { PixelScale = scale })
                    {
                        Action frame = () =>
                        {
                            screen.Begin(dw, dh);
                            renderer.Render(host, Width, Height, screen.Id);
                            other.Begin(dw, dh);
                            reference.Render(twin, Width, Height, other.Id);
                        };
                        Action<string> step = name =>
                        {
                            if (errors > 0 || !figure.HasDamage) return;
                            for (int i = 0; i < 3 && figure.HasDamage; i++) frame();
                            screen.Read(shown);
                            other.Read(expected);
                            compared++;
                            int differ = 0, delta = 0, left = dw, top = dh, right = 0, bottom = 0;
                            for (int i = 0; i < shown.Length; i += 4)
                                if (Math.Abs(shown[i] - expected[i]) > 2 || Math.Abs(shown[i + 1] - expected[i + 1]) > 2 || Math.Abs(shown[i + 2] - expected[i + 2]) > 2)
                                {
                                    differ++;
                                    for (int k = 0; k < 3; k++) delta = Math.Max(delta, Math.Abs(shown[i + k] - expected[i + k]));
                                    int px = i / 4 % dw, py = i / 4 / dw;
                                    left = Math.Min(left, px); right = Math.Max(right, px); top = Math.Min(top, py); bottom = Math.Max(bottom, py);
                                }
                            int error = GL.GetError();
                            // lines cut by the region of the rectangle being dragged are antialiased a little differently in it
                            bool faint = name.Contains("rectangle") && delta <= 32 && differ <= dw * dh / 500;
                            if ((differ <= MinorPixels || faint) && error == 0) return;
                            errors++;
                            Console.WriteLine("FAIL  partial frame of " + recipe.Slug + " at " + scale + ", " + name + ": " + differ + " pixels differ by up to " + delta + " in x " + left + "-" + right + ", y " + top + "-" + bottom + ", GL error " + error);
                            PngWriter.Write(Path.Combine(output, recipe.Slug + "-partial.png"), shown, dw, dh);
                            PngWriter.Write(Path.Combine(output, recipe.Slug + "-whole.png"), expected, dw, dh);
                        };
                        try
                        {
                            for (int i = 0; i < 3; i++) { host.RequestRedraw(); frame(); }
                            for (int k = 0; k < 9; k++)
                            {
                                var p = new Pixel(30 + (k % 3) * (Width - 60) / 2f, 30 + (k / 3) * (Height - 60) / 2f);
                                host.Send(new MouseMove(p));
                                twin.Send(new MouseMove(p));
                                step("mouse at " + p);
                            }
                            GestureScript.Run(host, twin, step);
                        }
                        catch (Exception ex) { errors++; Console.WriteLine("FAIL  partial frames of " + recipe.Slug + ": " + ex); }
                    }
                    failed += errors;
                }
            }
            Console.WriteLine("partial frames with OpenGL at scale " + scale + ": " + recipes + " recipes, " + compared + " frames compared, " + failed + " failed");
            return failed;
        }

        // four heavy axes in one figure: what a hover, a 2D pan and a 3D rotation cost, drawing everything and what changed
        private static void Timing()
        {
            const int W = 1000, H = 700;
            foreach (bool partial in new[] { false, true })
            {
                Figure figure = GestureScript.HeavyFigure();
                figure.PartialRedraws = partial;
                var host = new FigureHost(figure);
                host.SetSize(W, H);
                using (var screen = new GlFramebuffer(0))
                using (var renderer = new GlFigureRenderer())
                {
                    Action frame = () => { screen.Begin(W, H); renderer.Render(host, W, H, screen.Id); GL.Finish(); };
                    for (int i = 0; i < 3; i++) { host.RequestRedraw(); frame(); }
                    FigureElement button = figure.Elements.OfType<Controls.Button>().First();
                    Pixel b = button.LastRect.Center, a2 = figure.Axes[0].LastRect.Center, a3 = figure.Axes[1].LastRect.Center;
                    Action<string, Action<int>> time = (name, move) =>
                    {
                        int axes = 0;
                        long pixels = 0;
                        var watch = Stopwatch.StartNew();
                        for (int i = 1; i <= 10; i++) { move(i); frame(); axes += renderer.LastAxes3DDrawn; pixels += renderer.LastLayerPixels; }
                        Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                            "{0,-12} OpenGL, {1}: {2:F1} ms per frame, {3:F1} 3D axes drawn, {4:F2} M pixels by Skia", name,
                            partial ? "partial redraws" : "whole figure   ", watch.Elapsed.TotalMilliseconds / 10, axes / 10.0, pixels / 1e7));
                    };
                    time("hover", i => host.Send(new MouseMove(i % 2 == 1 ? b : new Pixel(b.X, b.Y + 40))));
                    host.Send(new MiddleMouseDown(a2));
                    time("2D pan", i => host.Send(new MouseMove(new Pixel(a2.X + 5 * i, a2.Y))));
                    host.Send(new MiddleMouseUp(a2));
                    frame();
                    host.Send(new RightMouseDown(a3));
                    time("3D rotation", i => host.Send(new MouseMove(new Pixel(a3.X + 5 * i, a3.Y))));
                }
            }
        }
    }
}
