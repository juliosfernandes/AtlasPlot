using System;
using System.Linq;
using AtlasPlot.Plottables;
using SkiaSharp;
using Xunit;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Tests
{
    public class Axes2DTests
    {
        private static Axes2D Draw(Axes2D axes)
        {
            Figure figure = axes.Figure ?? new Figure();
            if (axes.Figure == null) figure.Add(axes);
            using (axes.Figure.GetImage(600, 400, 1)) { }
            return axes;
        }

        private static Axes2D Log(double[] xs, double[] ys, bool x = true, bool y = true)
        {
            var axes = new Axes2D();
            axes.Plot.Add.Scatter2D(xs, ys);
            if (x) axes.XScale = AxisScaleType.Log10;
            if (y) axes.YScale = AxisScaleType.Log10;
            return Draw(axes);
        }

        private static readonly double[] Decades = { 1, 10, 100, 1000 };

        [Fact]
        public void Each_decade_takes_the_same_room()
        {
            Axes2D axes = Log(Decades, Decades);
            Pixel[] p = Decades.Select(v => axes.GetPixel(v, v)).ToArray();
            for (int i = 1; i < 4; i++)
            {
                Assert.Equal(p[1].X - p[0].X, p[i].X - p[i - 1].X, 1);
                Assert.Equal(p[1].Y - p[0].Y, p[i].Y - p[i - 1].Y, 1);
            }
            Assert.True(p[1].X > p[0].X && p[1].Y < p[0].Y);
        }

        [Theory]
        [InlineData(3.0, 20.0)]
        [InlineData(700.0, 1.5)]
        public void A_pixel_goes_back_to_its_value(double x, double y)
        {
            Axes2D axes = Log(Decades, Decades);
            ScottPlot.Coordinates c = axes.GetCoordinates(axes.GetPixel(x, y));
            Assert.InRange(c.X / x, 0.999, 1.001);
            Assert.InRange(c.Y / y, 0.999, 1.001);
        }

        [Fact]
        public void The_limits_hold_the_data_above_zero()
        {
            Axes2D axes = Log(new[] { -5, 0, 0.1, 1000 }, new[] { 1.0, 2, 3, 4 }, y: false);
            Assert.InRange(axes.Plot.Axes.Bottom.Min, 0.03, 0.1);
            Assert.InRange(axes.Plot.Axes.Bottom.Max, 1000, 2000);
            Assert.True(axes.Plot.Axes.Left.Min < 1);
            // and fitting again, as with margins of its own
            axes.AutoScale();
            Assert.InRange(axes.Plot.Axes.Bottom.Min, 0.03, 0.1);
            axes.Plot.Axes.Margins(0, 0);
            axes.AutoScale();
            Assert.Equal(0.1, axes.Plot.Axes.Bottom.Min, 6);
            Assert.Equal(1000, axes.Plot.Axes.Bottom.Max, 6);
        }

        [Fact]
        public void Nothing_to_show_is_no_error()
        {
            Draw(Log(new double[0], new double[0]));
            Draw(Log(new[] { -1.0, -2 }, new[] { 0.0, 0 }));
            Axes2D axes = Log(Decades, Decades);
            axes.Plot.Axes.SetLimitsX(-3, 50);   // three decades under the upper limit
            Draw(axes);
            Assert.True(axes.GetPixel(0.05, 1).X < axes.GetPixel(0.06, 1).X);
            Assert.True(axes.GetPixel(-1, 1).X < axes.LastRect.Left);
        }

        [Fact]
        public void A_scale_set_later_fits_limits_that_were_not_above_zero()
        {
            var axes = new Axes2D();
            axes.Plot.Add.Scatter2D(new[] { 0.0, 10, 1000 }, new[] { 1.0, 2, 3 });
            Draw(axes);
            Assert.True(axes.Plot.Axes.Bottom.Min < 0);
            axes.XScale = AxisScaleType.Log10;
            Draw(axes);
            Assert.InRange(axes.Plot.Axes.Bottom.Min, 5, 10);
            axes.XScale = AxisScaleType.Linear;
            Draw(axes);
            Assert.Equal(axes.GetPixel(10, 1).X + axes.GetPixel(30, 1).X, 2 * axes.GetPixel(20, 1).X, 0);
        }

        [Fact]
        public void Panning_and_zooming_follow_the_mouse()
        {
            Axes2D axes = Log(Decades, Decades);
            Pixel p = axes.GetPixel(20, 30);
            axes.Pan(40, -25);
            Pixel moved = axes.GetPixel(20, 30);
            Assert.Equal(p.X + 40, moved.X, 0);
            Assert.Equal(p.Y - 25, moved.Y, 0);
            Pixel other = axes.GetPixel(200, 300);
            axes.Zoom(2, moved);
            Assert.Equal(moved.X, axes.GetPixel(20, 30).X, 0);
            Assert.Equal(moved.X + 2 * (other.X - moved.X), axes.GetPixel(200, 300).X, 0);
            for (int i = 0; i < 2000; i++) axes.Zoom(0.5, moved);   // far out: it stops before the numbers do
            Assert.True(axes.Plot.Axes.Bottom.Min > 0 && axes.Plot.Axes.Bottom.Max < 1e301);
        }

        [Fact]
        public void The_ticks_are_the_powers_of_ten()
        {
            Axes2D axes = Log(Decades, Decades);
            var labels = axes.Plot.Axes.Bottom.TickGenerator.Ticks.Where(t => t.IsMajor && t.Label != "").Select(t => t.Label);
            Assert.Equal("1,10,100,1000", string.Join(",", labels));
        }

        [Fact]
        public void Axes_that_share_limits_share_the_scale()
        {
            var figure = new Figure();
            Axes2D[,] axes = figure.Subplots(1, 2, shareX: true);
            axes[0, 0].Plot.Add.Scatter2D(Decades, Decades);
            axes[0, 1].XScale = AxisScaleType.Log10;
            Assert.Equal(AxisScaleType.Log10, axes[0, 0].XScale);
        }

        [Fact]
        public void An_added_axis_cannot_be_logarithmic()
        {
            var axes = new Axes2D();
            axes.Plot.Axes.DateTimeTicksBottom();
            Assert.Throws<NotSupportedException>(() => axes.XScale = AxisScaleType.Log10);
        }

        [Fact]
        public void Every_plottable_is_added_from_one_place()
        {
            var axes = new Axes2D();
            Scatter2D points = axes.Plot.Add.Scatter2D(Decades, Decades);
            Button2D button = axes.Plot.Add.Button2D("here", 10, 10);
            Assert.True(axes.Plot.GetPlottables().SequenceEqual(new ScottPlot.IPlottable[] { points, button }));
        }
    }
}
