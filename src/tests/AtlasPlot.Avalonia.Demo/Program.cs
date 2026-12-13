using System;
using System.IO;
using System.Linq;
using AtlasPlot.Animations;
using AtlasPlot.Avalonia;
using AtlasPlot.Cookbook;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;

namespace AtlasPlot.Avalonia.Demo
{
    internal static class Program
    {
        /// <summary>
        /// Opens the demo window: the figure with subplots and insets of every kind (playing), then every cookbook
        /// recipe. <c>--smoke report.txt [Auto|OpenGL|Skia]</c> waits a few seconds, writes the renderer, the frames
        /// drawn and the last error to report.txt, and exits (1 if nothing was drawn or a frame failed).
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
                DispatcherTimer.RunOnce(() =>
                {
                    FigureView view = window.View;
                    File.WriteAllText(Smoke, "renderer: " + view.RendererInfo + "\nframes: " + view.FrameCount
                        + "\nlast error: " + (view.LastRenderError == null ? "none" : view.LastRenderError.Message)
                        + "\nfallback: " + (view.FallbackReason == null ? "none" : view.FallbackReason.Message) + "\n");
                    ExitCode = view.FrameCount > 0 && view.LastRenderError == null ? 0 : 1;
                    desktop.Shutdown(ExitCode);
                }, TimeSpan.FromSeconds(5));
            }
            base.OnFrameworkInitializationCompleted();
        }
    }

    /// <summary>A list of figures on the left, the figure on the right.</summary>
    internal sealed class DemoWindow : Window
    {
        public DemoWindow(FigureRendering rendering)
        {
            Title = "AtlasPlot Demo (Avalonia)";
            Width = 1300;
            Height = 850;
            View = new FigureView(rendering);

            Recipe start = Recipes.All.First(r => r.Slug == "layout-insets-both-ways");
            var entries = new[] { new Entry("Demo: subplots and insets", () => Playing(start.CreateFigure())) }
                .Concat(Recipes.All.Select(r => new Entry(r.Category.Title + " · " + r.Title, r.CreateFigure))).ToList();
            var list = new ListBox { ItemsSource = entries, Width = 320 };
            list.SelectionChanged += (s, e) =>
            {
                var entry = list.SelectedItem as Entry;
                if (entry != null) View.Figure = entry.Create();
            };

            var panel = new DockPanel();
            DockPanel.SetDock(list, Dock.Left);
            panel.Children.Add(list);
            panel.Children.Add(View);
            Content = panel;
            list.SelectedIndex = 0;
        }

        public FigureView View { get; private set; }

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
