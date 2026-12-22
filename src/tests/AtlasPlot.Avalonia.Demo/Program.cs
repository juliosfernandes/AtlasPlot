using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AtlasPlot.Animations;
using AtlasPlot.Avalonia;
using AtlasPlot.Cookbook;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using FigureInspector = AtlasPlot.Controls.FigureInspector;

namespace AtlasPlot.Avalonia.Demo
{
    internal static class Program
    {
        /// <summary>
        /// Opens the demo window: the figure with subplots and insets of every kind (playing), then every cookbook
        /// recipe. <c>--smoke report.txt [Auto|OpenGL|Skia]</c> draws for a few seconds, copies the
        /// image, exports a GIF, goes fullscreen and back, writes what happened to report.txt, and exits (1 if anything failed).
        /// </summary>
        [STAThread]
        public static int Main(string[] args)
        {
            App.Smoke = args.Length > 1 && args[0] == "--smoke" ? args[1] : null;
            if (args.Length > 2) App.Rendering = (FigureRendering)Enum.Parse(typeof(FigureRendering), args[2]);
            AppBuilder builder = AppBuilder.Configure<App>().UsePlatformDetect();
            if (App.Smoke != null)
            {
                // the CI's X server has only Mesa's llvmpipe, which Avalonia refuses for GLX by default
                builder = builder.With(new X11PlatformOptions { GlxRendererBlacklist = new System.Collections.Generic.List<string>() });
                System.Diagnostics.Trace.Listeners.Add(new System.Diagnostics.TextWriterTraceListener(Console.Out));
                System.Diagnostics.Trace.AutoFlush = true;
                builder = builder.LogToTrace(global::Avalonia.Logging.LogEventLevel.Warning);
            }
            builder.StartWithClassicDesktopLifetime(args);
            return App.ExitCode;
        }
    }

    internal sealed class App : Application
    {
        public static string Smoke;
        public static FigureRendering Rendering = FigureRendering.Auto;
        public static int ExitCode;

        public override void Initialize()
        {
            Styles.Add(new FluentTheme());
        }

        public override void OnFrameworkInitializationCompleted()
        {
            var desktop = (IClassicDesktopStyleApplicationLifetime)ApplicationLifetime;
            var window = new DemoWindow(Rendering);
            desktop.MainWindow = window;
            if (Smoke != null)
            {
                var report = new System.Text.StringBuilder();
                Action<bool> finish = done =>
                {
                    ExitCode = done ? 0 : 1;
                    File.WriteAllText(Smoke, report.ToString());
                    desktop.Shutdown(ExitCode);
                };
                DispatcherTimer.RunOnce(() => { report.AppendLine("timed out"); finish(false); }, TimeSpan.FromSeconds(150));
                window.Opened += async (s, e) =>
                {
                    bool passed = false;
                    try { passed = await window.SmokeAsync(report); }
                    catch (Exception ex) { report.AppendLine("failed: " + ex); }
                    finish(passed);
                };
            }
            base.OnFrameworkInitializationCompleted();
        }
    }

    /// <summary>A list of figures on the left, the figure on the right.</summary>
    internal sealed class DemoWindow : Window
    {
        private readonly FigureView inspector;
        private readonly ToggleButton properties;

        public DemoWindow(FigureRendering rendering)
        {
            Title = "AtlasPlot Demo (Avalonia)";
            Width = 1300;
            Height = 850;
            View = new FigureView(rendering);
            inspector = new FigureView(rendering) { Width = 340, IsVisible = false };

            Recipe start = Recipes.All.First(r => r.Slug == "layout-insets-both-ways");
            var entries = new[] { new Entry("Demo: subplots and insets", () => Playing(start.CreateFigure())) }
                .Concat(Recipes.All.Select(r => new Entry(r.Category.Title + " · " + r.Title, r.CreateFigure))).ToList();
            var list = new ListBox { ItemsSource = entries };
            list.SelectionChanged += (s, e) =>
            {
                var entry = list.SelectedItem as Entry;
                if (entry == null) return;
                View.Figure = entry.Create();
                if (inspector.IsVisible) inspector.Figure = FigureInspector.CreateFigure(View.Figure);
            };
            properties = new ToggleButton { Content = "⚙ Properties", HorizontalAlignment = HorizontalAlignment.Stretch };
            properties.IsCheckedChanged += (s, e) =>
            {
                inspector.IsVisible = properties.IsChecked == true;
                if (inspector.IsVisible) inspector.Figure = FigureInspector.CreateFigure(View.Figure);
            };

            var panel = new DockPanel();
            DockPanel.SetDock(inspector, Dock.Right);
            panel.Children.Add(inspector);
            var left = new DockPanel { Width = 320 };
            DockPanel.SetDock(left, Dock.Left);
            DockPanel.SetDock(properties, Dock.Bottom);
            left.Children.Add(properties);
            left.Children.Add(list);
            panel.Children.Add(left);
            panel.Children.Add(View);
            Content = panel;
            list.SelectedIndex = 0;
        }

        public FigureView View { get; private set; }

        /// <summary>What the headless tests cannot try: the platform's OpenGL, clipboard and windows.</summary>
        public async Task<bool> SmokeAsync(System.Text.StringBuilder report)
        {
            bool passed = true;
            Action<bool, string> check = (ok, what) => { passed &= ok; report.AppendLine((ok ? "ok    " : "FAIL  ") + what); };
            await Task.Delay(4000);
            report.AppendLine("renderer: " + View.RendererInfo + ", scaling " + RenderScaling);
            check(View.FrameCount > 0 && View.LastRenderError == null, View.FrameCount + " frames, last error: " + (View.LastRenderError == null ? "none" : View.LastRenderError.ToString()));
            check(View.FallbackReason == null, "fallback: " + (View.FallbackReason ?? "none"));
            check(App.Rendering != FigureRendering.OpenGL || View.IsOpenGL, "drawn as asked");
            check(View.Figure.Elements.All(l => l.LastRect.Right <= View.Bounds.Width + 1), "laid out in the window's units, " + View.Bounds.Width + " wide");

            await View.CopyImageAsync();
            string formats = OperatingSystem.IsLinux() ? await OtherProgramAsync("xclip", "-selection clipboard -t TARGETS -o") : string.Join(" ", await Clipboard.GetFormatsAsync());
            check(formats.IndexOf("png", StringComparison.OrdinalIgnoreCase) >= 0, "image copied: " + formats.Replace('\n', ' '));

            View.Figure = Playing(Recipes.All.First(r => r.Slug == "animations-part-of-the-data").CreateFigure());
            await Task.Delay(1000);
            string gif = Path.Combine(Path.GetTempPath(), "atlasplot-smoke.gif");
            await View.ExportAnimationAsync(View.Figure.Elements.OfType<PlayerOverlay>().First(), gif);
            check(new FileInfo(gif).Length > 10000, "exported: " + View.LastExport);
            check(View.LastExport.Contains("OpenGL") == View.IsOpenGL, "exported with what draws the view");
            await Task.Delay(500);

            // the inspector beside it
            properties.IsChecked = true;
            await Task.Delay(1500);
            check(inspector.FrameCount > 0 && inspector.LastRenderError == null && inspector.Figure.Content is FigureInspector,
                "inspector: " + inspector.FrameCount + " frames, last error: " + (inspector.LastRenderError == null ? "none" : inspector.LastRenderError.ToString()));

            object parent = View.Parent;
            for (int i = 0; i < 2; i++)
            {
                long before = View.FrameCount;
                View.ToggleFullscreen();
                await Task.Delay(3000);
                View.Redraw();
                await Task.Delay(500);
                check(View.IsFullscreen == (i == 0) && (View.Parent == parent) == (i == 1), i == 0 ? "alone on the screen, " + View.Bounds.Size : "back in its window, " + View.Bounds.Size);
                check(View.FrameCount > before && View.LastRenderError == null && View.FallbackReason == null, "drawn there by " + View.RendererInfo);
            }
            return passed;
        }

        // what another program sees in the clipboard
        private static async Task<string> OtherProgramAsync(string name, string arguments)
        {
            using (var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(name, arguments) { RedirectStandardOutput = true, RedirectStandardError = true }))
                return await p.StandardOutput.ReadToEndAsync() + await p.StandardError.ReadToEndAsync();
        }

        private static Figure Playing(Figure figure)
        {
            foreach (PlayerOverlay overlay in figure.Elements.OfType<PlayerOverlay>()) overlay.Player.Play();
            return figure;
        }

        private sealed class Entry
        {
            public Entry(string name, Func<Figure> create) { Name = name; Create = create; }

            public string Name { get; private set; }
            public Func<Figure> Create { get; private set; }

            public override string ToString() { return Name; }
        }
    }
}
