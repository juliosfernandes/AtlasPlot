using System;
using System.Linq;
using AtlasPlot.Plottables;
using SkiaSharp;
using Xunit;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Tests
{
    public class ScatterValuesTests
    {
        private static Axes2D Draw(Scatter2D scatter)
        {
            var axes = new Axes2D();
            axes.Add(scatter);
            var figure = new Figure();
            figure.Add(axes);
            axes.Plot.Axes.SetLimits(-1, 5, -1, 5);
            using (figure.GetImage(600, 400, 1)) { }
            return axes;
        }

        private static SKColor ColorAt(Axes2D axes, double x, double y)
        {
            Pixel p = axes.GetPixel(x, y);
            using (SKImage image = axes.Figure.GetImage(600, 400, 1))
            using (SKBitmap bitmap = SKBitmap.FromImage(image)) return bitmap.GetPixel((int)p.X, (int)p.Y);
        }

        [Fact]
        public void The_area_of_a_marker_is_in_proportion_to_its_value()
        {
            var s = new Scatter2D(new double[] { 0, 1, 2, 3 }, new double[4]) { SizeValues = new double[] { 100, 50, 25, 0.0001 } };
            Assert.Equal(40, s.GetMarkerSize(100), 3);
            Assert.Equal(2, Math.Pow(s.GetMarkerSize(100) / s.GetMarkerSize(50), 2), 3);
            Assert.Equal(20, s.GetMarkerSize(25), 3);
            Assert.Equal(3, s.GetMarkerSize(0.0001), 3);   // still seen
            foreach (double none in new[] { 0, -5, double.NaN }) Assert.Equal(0, s.GetMarkerSize(none));
            s.SizeScale = MarkerSizeScale.Diameter;
            Assert.Equal(20, s.GetMarkerSize(50), 3);
            s.SizeValueMax = 200;
            Assert.Equal(20, s.GetMarkerSize(100), 3);
        }

        [Fact]
        public void The_mouse_reaches_a_marker_by_its_edge_and_the_small_one_over_a_large_one()
        {
            var s = new Scatter2D(new double[] { 2, 2.1, 4 }, new double[] { 2, 2, 4 }) { PointSizes = new float[] { 12, 120, 0 } };
            Axes2D axes = Draw(s);
            Pixel small = axes.GetPixel(2, 2), large = axes.GetPixel(2.1, 2);
            Assert.Equal(0, axes.HitTest(small).Index);
            Assert.Equal(1, axes.HitTest(new Pixel(large.X + 55, large.Y)).Index);
            Assert.Equal(1, axes.HitTest(new Pixel(large.X + 64, large.Y)).Index);   // 4 pixels off its edge
            Assert.Null(axes.HitTest(new Pixel(large.X + 80, large.Y)));
            Assert.Null(axes.HitTest(axes.GetPixel(4, 4)));   // no marker
        }

        [Fact]
        public void The_colors_are_those_of_the_colormap()
        {
            var s = new Scatter2D(new double[] { 0, 2, 4 }, new double[] { 0, 2, 4 }) { MarkerSize = 20, ColorValues = new[] { 10, 20, double.NaN } };
            Assert.NotNull(s.Colormap);
            Assert.Equal(10, s.GetRange().Min);
            Assert.Equal(20, s.GetRange().Max);
            Axes2D axes = Draw(s);
            ScottPlot.Color low = s.Colormap.GetColor(0), high = s.Colormap.GetColor(1);
            Assert.Equal(new SKColor(low.R, low.G, low.B), ColorAt(axes, 0, 0));
            Assert.Equal(new SKColor(high.R, high.G, high.B), ColorAt(axes, 2, 2));
            Assert.Equal(new SKColor(160, 160, 160), ColorAt(axes, 4, 4));

            s.PointColors = new[] { ScottPlot.Colors.Red, ScottPlot.Colors.Blue, ScottPlot.Colors.Lime };
            Assert.Equal(new SKColor(0, 0, 255), ColorAt(axes, 2, 2));
            s.PointColors = null;
            s.ColormapRange = new ScottPlot.CoordinateRange(0, 20);
            ScottPlot.Color middle = s.Colormap.GetColor(128 / 255.0);
            Assert.Equal(new SKColor(middle.R, middle.G, middle.B), ColorAt(axes, 0, 0));
        }

        [Fact]
        public void The_style_of_the_markers_is_left_as_it_was()
        {
            var s = new Scatter2D(new double[] { 0, 2 }, new double[] { 0, 2 }) { MarkerSize = 9, Color = ScottPlot.Colors.Red, SizeValues = new double[] { 1, 2 }, ColorValues = new double[] { 1, 2 } };
            Draw(s);
            Assert.Equal(9, s.MarkerSize);
            Assert.Equal(ScottPlot.Colors.Red, s.MarkerColor);
        }

        [Fact]
        public void The_values_go_with_their_points()
        {
            var s = new Scatter2D(new double[] { 0, 1, 2 }, new double[] { 0, 1, 2 }) { SizeValues = new double[] { 1, 2, 3 }, ColorValues = new double[] { 4, 5, 6 } };
            int changes = 0;
            s.Select(new HitTestResult(s, 1, new Coordinates3D(1, 1, 0), 0), false);
            s.SelectionChanged += (o, e) => { changes++; Assert.Equal(s.Count, s.SizeValues.Length); };
            Assert.Equal(1, s.RemoveSelected());
            Assert.Equal(1, changes);
            Assert.Equal(new double[] { 1, 3 }, s.SizeValues);
            Assert.Equal(new double[] { 4, 6 }, s.ColorValues);
            s.SetData(new double[2], new double[2]);
            Assert.NotNull(s.SizeValues);   // as many points: they still fit
            s.SetData(new double[5], new double[5]);
            Assert.Null(s.SizeValues);
            Assert.Null(s.ColorValues);
            Assert.Throws<ArgumentException>(() => s.SizeValues = new double[4]);
            Draw(s);
        }

        [Theory]
        [InlineData(100, new double[] { 100, 50, 20 })]
        [InlineData(0.37, new double[] { 0.2, 0.1, 0.05 })]
        [InlineData(7300, new double[] { 5000, 2000, 1000 })]
        public void The_size_legend_shows_round_values(double max, double[] expected)
        {
            var s = new Scatter2D(new double[] { 0, 2 }, new double[] { 0, 2 }) { SizeValues = new[] { max, max / 3 } };
            var legend = new SizeLegend(s);
            Assert.Equal(expected, legend.GetValues().Select(v => Math.Round(v, 9)));
            Axes2D axes = Draw(s);
            axes.Add(legend);
            foreach (ScottPlot.Alignment a in Enum.GetValues(typeof(ScottPlot.Alignment))) { legend.Alignment = a; using (axes.Figure.GetImage(600, 400, 1)) { } }
        }
    }
}
