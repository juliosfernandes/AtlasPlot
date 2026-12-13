using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using AtlasPlot.Animations;
using AtlasPlot.Cookbook;
using AtlasPlot.OpenGL;
using AtlasPlot.WinForms;

namespace AtlasPlot.Demo
{
    /// <summary>
    /// <c>--bench out.txt [frames]</c>: times the window's redraws as the user turning a 3D view or an animation
    /// playing makes them, on this machine's GPU. For a few cookbook recipes and two synthetic figures (many small
    /// plottables; one large surface) it draws the frames in a FigureControl with OpenGL, then with Skia, and writes
    /// to out.txt the time per frame and, for OpenGL, where it goes (GlFrameProfile): the core building the 3D scene,
    /// the GL backend issuing commands, Skia drawing the 2D layers, their upload, and the GPU. Each profiled OpenGL frame
    /// ends with glFinish, as a frame that waits for the GPU. VSync is off in FigureControl.
    /// </summary>
    internal static class Bench
    {
        private const int Width = 1000, Height = 700;

        public static int Run(string[] args)
        {
            string path = args.Length > 1 ? args[1] : "bench.txt";
            int frames = args.Length > 2 ? int.Parse(args[2], CultureInfo.InvariantCulture) : 60;
            var report = new StringBuilder();
            int result = 1;
            Application.EnableVisualStyles();
            var form = new Form { Text = "AtlasPlot benchmark", ClientSize = new System.Drawing.Size(Width, Height), StartPosition = FormStartPosition.CenterScreen };
            form.Shown += (s, e) => form.BeginInvoke(new Action(() =>
            {
                try
                {
                    result = 0;
                    foreach (FigureRendering rendering in new[] { FigureRendering.OpenGL, FigureRendering.Skia })
                        result |= RunAll(form, rendering, frames, report);
                }
                catch (Exception ex) { report.AppendLine("benchmark failed: " + ex); result = 1; }
                File.WriteAllText(path, report.ToString());
                form.Close();
            }));
            Application.Run(form);
            return result;
        }

        private static int RunAll(Form form, FigureRendering rendering, int frames, StringBuilder report)
        {
            using (var control = new FigureControl(rendering) { Dock = DockStyle.Fill })
            {
                form.Controls.Add(control);
                int failed = 0;
                bool first = true;
                foreach (KeyValuePair<string, Func<Figure>> item in Cases())
                {
                    control.Figure = item.Value();
                    List<AnimationPlayer> players = control.Figure.Elements.OfType<PlayerOverlay>().Select(o => o.Player).ToList();
                    for (int i = 0; i < 5; i++) { Step(control.Figure, players, i); Draw(control); }   // meshes, textures, JIT
                    if (first)
                    {
                        report.AppendLine("== " + rendering + ": " + control.RendererInfo + ", " + control.ClientSize.Width + " x "
                                          + control.ClientSize.Height + " px, " + frames + " frames per figure");
                        first = false;
                    }
                    if (control.LastRenderError != null)
                    {
                        report.AppendLine(item.Key + ": failed: " + control.LastRenderError.Message);
                        failed = 1;
                        continue;
                    }
                    var profile = new GlFrameProfile();
                    if (control.IsOpenGL) GlFrameProfile.Current = profile;
                    var watch = Stopwatch.StartNew();
                    for (int i = 0; i < frames; i++) { Step(control.Figure, players, i); Draw(control); }
                    double ms = watch.Elapsed.TotalMilliseconds / frames;
                    GlFrameProfile.Current = null;
                    report.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0}: {1:F2} ms per frame ({2:F0} fps)", item.Key, ms, 1000 / ms));
                    if (control.IsOpenGL)
                    {
                        if (profile.Frames < frames) report.AppendLine("  only " + profile.Frames + " frames were drawn");
                        report.Append(profile.Report());
                    }
                }
                if (control.IsOpenGL != (rendering == FigureRendering.OpenGL))
                {
                    report.AppendLine("  (fell back: " + (control.FallbackReason == null ? "?" : control.FallbackReason.Message) + ")");
                    failed = 1;
                }
                report.AppendLine();
                form.Controls.Remove(control);
                return failed;
            }
        }

        // the figure is drawn when the window processes the paint message
        private static void Draw(FigureControl control)
        {
            control.Refresh();
            Application.DoEvents();
        }

        // what the interaction or the animation changes between frames
        private static void Step(Figure figure, List<AnimationPlayer> players, int i)
        {
            if (players.Count > 0) { foreach (AnimationPlayer p in players) p.Seek((p.Time + 0.1) % Math.Max(0.1, p.Duration)); }
            else foreach (Axes3D a in figure.Elements.OfType<Axes3D>()) a.Rotate(3, 0);   // as the mouse does: no auto zoom
        }

        private static IEnumerable<KeyValuePair<string, Func<Figure>>> Cases()
        {
            foreach (string slug in new[]
            {
                "layout-insets-both-ways", "animations-interlagos", "3d-surfaces-jet-with-edges", "3d-scatter-lorenz",
                "3d-geometry-stl-model", "3d-geometry-transparent-layers", "3d-text-point-labels",
            })
            {
                Recipe recipe = Recipes.All.FirstOrDefault(r => r.Slug == slug);
                if (recipe != null) yield return new KeyValuePair<string, Func<Figure>>(slug, recipe.CreateFigure);
            }
            yield return new KeyValuePair<string, Func<Figure>>("1000 small scatter lines (many draw calls)", ManyPlottables);
            yield return new KeyValuePair<string, Func<Figure>>("surface 400 x 400 with edges (large meshes)", LargeSurface);
        }

        private static Figure ManyPlottables()
        {
            var figure = new Figure();
            Axes3D axes = figure.AddAxes3D();
            var rand = new Random(1);
            for (int k = 0; k < 1000; k++)
            {
                double x0 = rand.NextDouble() * 10, y0 = rand.NextDouble() * 10, z0 = rand.NextDouble() * 10;
                double[] xs = new double[8], ys = new double[8], zs = new double[8];
                for (int i = 0; i < 8; i++) { xs[i] = x0 + 0.1 * i; ys[i] = y0 + 0.3 * Math.Sin(i + k); zs[i] = z0 + 0.05 * i; }
                axes.Plot.Add.Scatter(xs, ys, zs);
            }
            return figure;
        }

        private static Figure LargeSurface()
        {
            var figure = new Figure();
            Axes3D axes = figure.AddAxes3D();
            var surface = axes.Plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y) * Math.Exp(-0.05 * (x * x + y * y)), -8, 8, -8, 8, 400, 400);
            surface.ShowEdges = true;
            return figure;
        }
    }
}
