using System;
using System.IO;
using System.Linq;
using AtlasPlot.Avalonia;
using AtlasPlot.Cookbook;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;

namespace AtlasPlot.Avalonia.Tests
{
    /// <summary>
    /// Avalonia.Headless test of <see cref="FigureView"/> (Skia drawing): every recipe is shown in a window, captured
    /// into &lt;output&gt;/&lt;slug&gt;.png and compared with the same recipe saved by SavePng; then a right-button drag over a 3D
    /// axes must turn its camera and a wheel step over a 2D axes must zoom it, and the controls must do what <see cref="ControlTests"/> says. Exit code: the number of failures.
    /// Usage: AtlasPlot.Avalonia.Tests [output].
    /// </summary>
    internal static class Program
    {
        private const int Width = 640, Height = 480;
        private const double MaxMeanDifference = 10;

        private static int Main(string[] args)
        {
            string output = args.Length > 0 ? args[0] : "avalonia-output";
            Directory.CreateDirectory(output);
            AppBuilder.Configure<TestApp>()
                .UseSkia()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
                .SetupWithoutStarting();

            int failed = 0, drawn = 0;
            foreach (Recipe recipe in Recipes.All)
            {
                try
                {
                    Figure figure = recipe.CreateFigure();
                    var view = new FigureView(FigureRendering.Skia) { Figure = figure };
                    var window = new Window { Width = Width, Height = Height, Content = view };
                    window.Show();
                    Dispatcher.UIThread.RunJobs();
                    using (WriteableBitmap frame = window.CaptureRenderedFrame() as WriteableBitmap ?? ToWriteable(window.CaptureRenderedFrame()))
                    {
                        string png = Path.Combine(output, recipe.Slug + ".png");
                        frame.Save(png);
                        drawn++;
                        string line = "ok    " + recipe.Slug;
                        // the reference: the same recipe saved by Skia on this machine (same fonts)
                        string expected = Path.Combine(output, recipe.Slug + ".skia.png");
                        recipe.CreateFigure().SavePng(expected, Width, Height, new ExportOptions { IncludeAllElements = true });
                        {
                            double difference = MeanDifference(png, expected);
                            line += string.Format(System.Globalization.CultureInfo.InvariantCulture, "  (differs from SavePng by {0:0.0})", difference);
                            if (difference > MaxMeanDifference) { line = "FAIL" + line.Substring(4); failed++; }
                        }
                        if (view.LastRenderError != null) { line = "FAIL  " + recipe.Slug + ": " + view.LastRenderError.Message; failed++; }
                        Console.WriteLine(line);
                    }
                    window.Close();
                }
                catch (Exception ex)
                {
                    failed++;
                    Console.WriteLine("FAIL  " + recipe.Slug + ": " + ex);
                }
            }

            failed += Gestures();
            failed += ControlTests.All();
            failed += RecipeActionTests.All();
            Console.WriteLine(drawn + " recipes in a FigureView, " + failed + " failed");
            return failed;
        }

        // a right-button drag turns a 3D camera; a wheel step zooms a 2D axes
        private static int Gestures()
        {
            int failed = 0;
            var figure = new Figure();
            GridSpec grid = figure.Grid(1, 2);
            Axes2D signal = figure.AddAxes2D(grid[0, 0]);
            signal.Plot.Add.Signal(SampleData.Sin(100));
            Axes3D surface = figure.AddAxes3D(grid[0, 1]);
            surface.Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 30, 30);
            var view = new FigureView(FigureRendering.Skia) { Figure = figure };
            var window = new Window { Width = Width, Height = Height, Content = view };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.CaptureRenderedFrame();

            double azimuth = surface.Plot.Camera.Azimuth;
            var start = new Point(Width * 0.75, Height * 0.5);
            window.MouseDown(start, MouseButton.Right);
            for (int i = 1; i <= 5; i++) window.MouseMove(start + new Vector(10 * i, 0), RawInputModifiers.RightMouseButton);
            window.MouseUp(start + new Vector(50, 0), MouseButton.Right);
            Dispatcher.UIThread.RunJobs();
            bool turned = Math.Abs(surface.Plot.Camera.Azimuth - azimuth) > 1;
            Console.WriteLine((turned ? "ok    " : "FAIL  ") + "right drag turns the 3D camera (azimuth " + azimuth + " -> " + surface.Plot.Camera.Azimuth + ")");
            if (!turned) failed++;

            double span = signal.Plot.Axes.GetLimits().HorizontalSpan;
            window.MouseWheel(new Point(Width * 0.25, Height * 0.5), new Vector(0, 1));
            Dispatcher.UIThread.RunJobs();
            bool zoomed = signal.Plot.Axes.GetLimits().HorizontalSpan < span;
            Console.WriteLine((zoomed ? "ok    " : "FAIL  ") + "wheel zooms the 2D axes (span " + span + " -> " + signal.Plot.Axes.GetLimits().HorizontalSpan + ")");
            if (!zoomed) failed++;
            window.Close();
            return failed;
        }

        private static WriteableBitmap ToWriteable(Bitmap bitmap)
        {
            using (var stream = new MemoryStream())
            {
                bitmap.Save(stream);
                stream.Position = 0;
                return WriteableBitmap.Decode(stream);
            }
        }

        // both files decoded by Skia, compared as colors (the frame and the PNG may differ in byte order)
        private static double MeanDifference(string png, string expected)
        {
            using (SkiaSharp.SKBitmap a = SkiaSharp.SKBitmap.Decode(png))
            using (SkiaSharp.SKBitmap b = SkiaSharp.SKBitmap.Decode(expected))
            {
                if (a.Width != b.Width || a.Height != b.Height) return double.PositiveInfinity;
                long sum = 0;
                for (int y = 0; y < a.Height; y++)
                    for (int x = 0; x < a.Width; x++)
                    {
                        SkiaSharp.SKColor p = a.GetPixel(x, y), q = b.GetPixel(x, y);
                        sum += Math.Abs(p.Red - q.Red) + Math.Abs(p.Green - q.Green) + Math.Abs(p.Blue - q.Blue);
                    }
                return sum / (a.Width * a.Height * 3.0);
            }
        }
    }

    internal sealed class TestApp : Application
    {
        public override void Initialize()
        {
            Styles.Add(new FluentTheme());
        }
    }
}
