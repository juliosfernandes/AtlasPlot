using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using AtlasPlot.Controls;
using AtlasPlot.Plot3D;
using AtlasPlot.Plot3D.Plottables;
using SkiaSharp;
using Xunit;
using Pixel = ScottPlot.Pixel;
using Plot = AtlasPlot.Plot3D.Plot;

namespace AtlasPlot.Tests
{
    /// <summary>What a program can do wrong, or at a bad time: bad data, code that throws, other threads, controls that come and go.</summary>
    public class RobustnessTests
    {
        private sealed class Failing3D : Plottable3DBase
        {
            public string Message = "no data";
            public bool Fails = true;
            public override AxisLimits3D GetAxisLimits() { return new AxisLimits3D(0, 1, 0, 1, 0, 1); }
            protected override void BuildGeometry() { }
            public override void Render(RenderPack rp) { if (Fails) throw new InvalidOperationException(Message); }
            protected override Coordinates3D GetElementCoordinates(int i) { return new Coordinates3D(); }
        }

        private sealed class Failing2D : ScottPlot.IPlottable
        {
            public bool IsVisible { get; set; } = true;
            public ScottPlot.IAxes Axes { get; set; } = new ScottPlot.Axes();
            public IEnumerable<ScottPlot.LegendItem> LegendItems { get { return ScottPlot.LegendItem.None; } }
            public ScottPlot.AxisLimits GetAxisLimits() { return new ScottPlot.AxisLimits(0, 1, 0, 1); }
            public void Render(ScottPlot.RenderPack rp) { rp.Canvas.Save(); rp.Canvas.Translate(500, 500); throw new InvalidOperationException("no data"); }
        }

        private sealed class FailingElement : FigureElement, Skia.ISkiaRenderable
        {
            public void Render(SKCanvas canvas, ScottPlot.PixelRect rect, Skia.SkiaRenderOptions options)
            {
                canvas.Save();
                canvas.ClipRect(new SKRect(0, 0, 1, 1));
                throw new InvalidOperationException("no data");
            }
        }

        private sealed class Model : INotifyPropertyChanged
        {
            private double value = 1;
            public event PropertyChangedEventHandler PropertyChanged;
            public double Value { get { return value; } set { this.value = value; Raise("Value"); } }
            public void Raise(string name) { PropertyChangedEventHandler h = PropertyChanged; if (h != null) h(this, new PropertyChangedEventArgs(name)); }
            public int Listeners { get { return PropertyChanged == null ? 0 : PropertyChanged.GetInvocationList().Length; } }
        }

        private static SKBitmap Draw(Figure figure, int width = 400, int height = 300)
        {
            using (SKImage image = figure.GetImage(width, height, 1)) return SKBitmap.FromImage(image);
        }

        private static bool HasBlue(SKBitmap b, int left, int right)
        {
            for (int x = left; x < right; x++)
                for (int y = 0; y < b.Height; y++) { SKColor c = b.GetPixel(x, y); if (c.Blue > 200 && c.Red < 80 && c.Green < 80) return true; }
            return false;
        }

        // ---- code that throws ----

        [Fact]
        public void A_2D_plottable_that_throws_does_not_take_the_others_with_it()
        {
            var figure = new Figure();
            Axes2D axes = figure.AddAxes2D();
            var bad = new Failing2D();
            axes.Add(bad);
            axes.Plot.Add.Line(0, 0, 1, 1).LineColor = new ScottPlot.Color(0, 0, 255);
            var failures = new List<RenderFailedEventArgs>();
            figure.RenderFailed += (s, e) => failures.Add(e);
            using (SKBitmap b = Draw(figure)) Assert.True(HasBlue(b, 0, 400));
            Draw(figure).Dispose();
            Assert.Equal(1, failures.Count);   // told once, not at every frame
            Assert.True(failures[0].Element == axes && failures[0].Plottable == bad);
            Assert.Equal("no data", failures[0].Exception.Message);
        }

        [Fact]
        public void A_3D_plottable_that_throws_does_not_take_the_others_with_it()
        {
            var figure = new Figure();
            GridSpec grid = figure.Grid(1, 2);
            Axes3D axes = figure.AddAxes3D(grid[0, 0]);
            var bad = new Failing3D();
            axes.Plot.Add.Plottable(bad);
            axes.Plot.Add.Scatter(new[] { 0.2, 0.5, 0.8 }, new[] { 0.2, 0.5, 0.8 }, new[] { 0.2, 0.5, 0.8 }).Color = new ScottPlot.Color(0, 0, 255);
            figure.AddAxes2D(grid[0, 1]).Plot.Add.Line(0, 0, 1, 1).LineColor = new ScottPlot.Color(0, 0, 255);
            var messages = new List<string>();
            figure.RenderFailed += (s, e) => { Assert.True(e.Plottable == bad); messages.Add(e.Exception.Message); };
            using (SKBitmap b = Draw(figure)) Assert.True(HasBlue(b, 0, 200) && HasBlue(b, 200, 400));
            bad.Message = "other";
            Draw(figure).Dispose();
            bad.Fails = false;
            Draw(figure).Dispose();
            bad.Fails = true;      // it had been drawn in between: news again
            Draw(figure).Dispose();
            Assert.Equal("no data,other,other", string.Join(",", messages));
        }

        [Fact]
        public void An_element_that_throws_leaves_the_canvas_as_it_was()
        {
            var figure = new Figure();
            GridSpec grid = figure.Grid(1, 2);
            var bad = figure.Add(new FailingElement(), grid[0, 0]);
            figure.AddAxes2D(grid[0, 1]).Plot.Add.Line(0, 0, 1, 1).LineColor = new ScottPlot.Color(0, 0, 255);
            RenderFailedEventArgs failure = null;
            figure.RenderFailed += (s, e) => failure = e;
            using (SKBitmap b = Draw(figure)) Assert.True(HasBlue(b, 200, 400));
            Assert.True(failure != null && failure.Element == bad && failure.Plottable == null);
        }

        [Fact]
        public void Without_a_handler_the_screen_is_drawn_and_a_file_is_not_saved()
        {
            var figure = new Figure();
            figure.AddAxes3D().Plot.Add.Plottable(new Failing3D());
            using (SKSurface surface = SKSurface.Create(new SKImageInfo(400, 300))) Skia.SkiaBackend.Render(figure, surface.Canvas, 400, 300);
            Assert.Throws<InvalidOperationException>(() => Draw(figure));
            Assert.Throws<InvalidOperationException>(() => figure.ToSvg(400, 300));
        }

        // ---- sizes ----

        [Theory]
        [InlineData(0, 0)]
        [InlineData(-5, 100)]
        [InlineData(100, 0)]
        public void A_size_that_is_no_size_is_refused_by_name(int width, int height)
        {
            Figure figure = new Figure();
            Assert.Throws<ArgumentOutOfRangeException>(() => figure.GetImage(width, height));
            Assert.Throws<ArgumentOutOfRangeException>(() => figure.ToSvg(width, height));
        }

        [Fact]
        public void An_image_too_large_is_refused() { Assert.Throws<ArgumentException>(() => new Figure().GetImage(60000, 60000)); }

        [Theory]
        [InlineData(1, 1)]
        [InlineData(5, 300)]
        [InlineData(300, 5)]
        public void Small_figures_are_drawn(int width, int height)
        {
            var figure = new Figure();
            GridSpec grid = figure.Grid(1, 2);
            figure.AddAxes2D(grid[0, 0]).Plot.Add.Signal(new double[] { 1, 2 });
            figure.AddAxes3D(grid[0, 1]).Plot.Add.Function((x, y) => x, -1, 1, -1, 1);
            Draw(figure, width, height).Dispose();
        }

        // ---- data ----

        private const double NaN = double.NaN, Infinity = double.PositiveInfinity;

        private static void Draws(Action<Plot> add)
        {
            var figure = new Figure();
            Plot plot = figure.AddAxes3D().Plot;
            add(plot);
            Draw(figure).Dispose();
            plot.HitTest(new Pixel(200, 150), 8);
        }

        [Fact]
        public void Scatters_of_bad_points_are_drawn()
        {
            Draws(p => p.Add.Scatter(new double[0], new double[0], new double[0]));
            Draws(p => p.Add.Scatter(new[] { NaN, NaN }, new[] { NaN, NaN }, new[] { NaN, NaN }));
            Draws(p => p.Add.Scatter(new[] { 0, 1, Infinity }, new[] { 0, 1, 2.0 }, new[] { 0, 1, 2.0 }));
            Draws(p => p.Add.Scatter(new[] { 1.0 }, new[] { 1.0 }, new[] { 1.0 }));
            Draws(p => p.Add.Scatter(new[] { -1e300, 1e300 }, new[] { 0, 1.0 }, new[] { 0, 1.0 }));
            Draws(p => p.Add.Scatter(new[] { 0, 1e-300 }, new[] { 0, 1.0 }, new[] { 0, 1.0 }));
        }

        [Fact]
        public void Fields_of_bad_values_are_drawn()
        {
            double[] two = { 0, 1 }, three = { 0, 1, 2 };
            Draws(p => p.Add.Surface(three, three, new[,] { { 0, NaN, 1 }, { Infinity, 1, 1 }, { 1, 1, 1 } }));
            Draws(p => p.Add.Surface(two, two, new double[,] { { 3, 3 }, { 3, 3 } }));
            Draws(p => p.Add.Function((x, y) => 1 / x, -1, 1, -1, 1));
            Draws(p => p.Add.Contour(two, two, new double[,] { { 3, 3 }, { 3, 3 } }));
            Draws(p => p.Add.Contour(new double[0], new double[0], new double[0, 0]));
            Draws(p => p.Add.Contour(two, two, new[,] { { NaN, NaN }, { NaN, NaN } }));
            Draws(p => p.Add.Bars(new double[0], new double[0], new double[0]));
            Draws(p => p.Add.Bars(two, two, new[] { NaN, 1.0 }));
            Draws(p => p.Add.VectorField(new Coordinates3D[2], new Coordinates3D[2]));
            Draws(p => p.Add.VectorField(new Coordinates3D[0], new Coordinates3D[0]).SizeMode = ArrowSizing.Pixels);
            Draws(p => p.Add.Isosurface(two, two, two, new double[2, 2, 2], 0));
        }

        [Fact]
        public void Bad_limits_are_drawn()
        {
            double[] two = { 0, 1 };
            Draws(p => { p.Add.Scatter(new[] { -1, -2.0 }, two, two); p.Axes.XAxis.Scale = AxisScaleType.Log10; });
            Draws(p => { p.Add.Scatter(two, two, two); p.Axes.SetLimitsX(5, 5); p.Axes.SetLimitsY(3, -3); });
            Draws(p => { p.Add.Scatter(two, two, two); p.Axes.SetLimitsX(NaN, 1); });
        }

        [Fact]
        public void Data_that_does_not_fit_together_is_refused()
        {
            Plot plot = new Figure().AddAxes3D().Plot;
            Assert.Throws<ArgumentNullException>(() => plot.Add.Scatter(null, new[] { 0.0 }, new[] { 0.0 }));
            Assert.Throws<ArgumentException>(() => plot.Add.Scatter(new double[3], new double[2], new double[2]));
            Assert.Throws<ArgumentException>(() => plot.Add.Surface(new[] { 0.0 }, new[] { 0.0 }, new double[1, 1]));
        }

        // ---- threads ----

        private static void WhileDrawing(Figure figure, Action change)
        {
            bool stop = false;
            Exception failed = null;
            var other = new Thread(() =>
            {
                try { while (!Volatile.Read(ref stop)) change(); }
                catch (Exception e) { failed = e; }
            });
            other.Start();
            try { for (int i = 0; i < 60; i++) Draw(figure, 200, 150).Dispose(); }
            finally { Volatile.Write(ref stop, true); other.Join(); }
            Assert.Null(failed);
        }

        [Fact]
        public void Elements_come_and_go_on_another_thread_while_the_figure_is_drawn()
        {
            var figure = new Figure();
            var panel = figure.Add(new StackPanel());
            var last = new Queue<FigureElement>();
            WhileDrawing(figure, () =>
            {
                last.Enqueue(figure.Add(new Button("a")));
                var child = new Button("b");
                panel.Children.Add(child);
                if (last.Count > 20) figure.Remove(last.Dequeue());
                panel.Children.Remove(child);
            });
        }

        [Fact]
        public void Plottables_are_added_on_another_thread_while_the_figure_is_drawn()
        {
            var figure = new Figure();
            GridSpec grid = figure.Grid(1, 2);
            Axes2D flat = figure.AddAxes2D(grid[0, 0]);
            Plot solid = figure.AddAxes3D(grid[0, 1]).Plot;
            double[] two = { 0, 1 };
            WhileDrawing(figure, () =>
            {
                flat.Add(new Plottables.Scatter2D(two, two));
                solid.Add.Scatter(two, two, two);
                Thread.Sleep(1);
            });
        }

        // ---- partial frames ----

        [Fact]
        public void An_element_recorded_for_a_scaled_screen_has_the_pixels_of_one_drawn()
        {
            var dots = new SKBitmap(16, 16);
            for (int i = 0; i < 256; i++) dots.SetPixel(i % 16, i / 16, i % 3 == 0 ? SKColors.Blue : SKColors.White);
            var button = new Button(Icons.IconSource.FromImage(SKImage.FromBitmap(dots))) { IconSize = 40 };
            button.Icon.Stretch = Icons.Stretch.None;
            var figure = new Figure();
            figure.Add(button, new FigureRect(0.123, 0.123, 0.5, 0.5));
            using (var cache = new Skia.ElementPictureCache())
            using (SKSurface drawn = SKSurface.Create(new SKImageInfo(300, 300)))
            using (SKSurface played = SKSurface.Create(new SKImageInfo(300, 300)))
            {
                foreach (SKSurface s in new[] { drawn, played }) s.Canvas.Scale(1.5f);
                Skia.SkiaBackend.Render(figure, drawn.Canvas, 200, 200);
                Skia.SkiaBackend.RenderRecorded(figure, played.Canvas, 200, 200, new Skia.SkiaRenderOptions(), cache);
                using (SKBitmap a = SKBitmap.FromImage(drawn.Snapshot()), b = SKBitmap.FromImage(played.Snapshot()))
                    for (int x = 0; x < 300; x++)
                        for (int y = 0; y < 300; y++) if (a.GetPixel(x, y) != b.GetPixel(x, y)) throw new Exception("differs at " + x + ", " + y);
            }
        }

        // ---- bindings ----

        [Fact]
        public void A_control_removed_from_the_figure_leaves_the_model()
        {
            var model = new Model();
            var figure = new Figure { DataContext = model };
            var slider = new Slider { Minimum = 0, Maximum = 10 };
            var box = new NumericUpDown { Minimum = 0, Maximum = 10 };
            figure.Add(slider);
            figure.Add(box);
            slider.Bind(model, m => m.Value);
            box.Bind(b => b.Value, new Binding("Value"));
            Assert.Equal(2, model.Listeners);
            figure.Remove(slider);
            Assert.Equal(1, model.Listeners);
            figure.Clear();
            Assert.Equal(0, model.Listeners);
            model.Value = 7;
            slider.Value = 3;   // it still writes what it is given
            Assert.Equal(3.0, model.Value);
            model.Value = 7;
            figure.Add(slider);   // back: what the model has by now, and what comes
            Assert.Equal(7.0, slider.Value);
            model.Value = 5;
            Assert.Equal(5.0, slider.Value);
            Assert.Equal(1, model.Listeners);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static WeakReference Show(Model model)
        {
            var figure = new Figure();
            figure.Add(new Slider { Maximum = 10 }).Bind(model, m => m.Value);
            return new WeakReference(figure);
        }

        [Fact]
        public void A_model_does_not_keep_the_figures_it_was_shown_in()
        {
            var model = new Model();
            WeakReference figure = Show(model);
            for (int i = 0; i < 3 && figure.IsAlive; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
            Assert.False(figure.IsAlive);
            model.Value = 2;   // whoever is gone is dropped at the next change
            Assert.Equal(0, model.Listeners);
        }

        [Fact]
        public void An_element_of_another_figure_is_refused()
        {
            Axes3D axes = new Figure().AddAxes3D();
            Assert.Throws<InvalidOperationException>(() => new Figure().Add(axes));
        }
    }
}
