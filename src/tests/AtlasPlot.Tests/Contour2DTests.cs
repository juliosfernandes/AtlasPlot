using System;
using System.Linq;
using AtlasPlot.Plottables;
using Xunit;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Tests
{
    public class Contour2DTests
    {
        private static double[] Range(double min, double max, int count) { return Enumerable.Range(0, count).Select(i => min + (max - min) * i / (count - 1)).ToArray(); }

        private static Contour2D Of(Func<double, double, double> f, double[] levels = null, double half = 2, int count = 81)
        {
            double[] xs = Range(-half, half, count), ys = Range(-half, half, count + 10);
            var zs = new double[xs.Length, ys.Length];
            for (int i = 0; i < xs.Length; i++) for (int j = 0; j < ys.Length; j++) zs[i, j] = f(xs[i], ys[j]);
            return new Contour2D(xs, ys, zs, levels);
        }

        private static Axes2D Draw(Contour2D contour)
        {
            var axes = new Axes2D();
            axes.Add(contour);
            var figure = new Figure();
            figure.Add(axes);
            using (figure.GetImage(600, 400, 1)) { }
            return axes;
        }

        [Fact]
        public void The_contour_of_a_distance_is_one_closed_circle()
        {
            ContourCurve circle = Assert.Single(Of((x, y) => Math.Sqrt(x * x + y * y), new[] { 1.0 }).Curves);
            Assert.True(circle.IsClosed);
            Assert.All(circle.Points, p => Assert.InRange(Math.Sqrt(p.X * p.X + p.Y * p.Y), 0.998, 1.002));
            double length = 0;
            for (int i = 1; i < circle.Points.Count; i++) length += circle.Points[i].Distance(circle.Points[i - 1]);
            Assert.InRange(length, 2 * Math.PI * 0.995, 2 * Math.PI * 1.002);
        }

        [Fact]
        public void A_line_that_leaves_the_grid_is_one_open_curve()
        {
            ContourCurve line = Assert.Single(Of((x, y) => x + 0.5 * y, new[] { 0.25 }).Curves);
            Assert.False(line.IsClosed);
            Assert.All(line.Points, p => Assert.Equal(0.25, p.X + 0.5 * p.Y, 9));
            Assert.Equal(4, Math.Abs(line.Points[0].Y - line.Points[line.Points.Count - 1].Y), 9);
        }

        [Fact]
        public void The_curves_through_a_saddle_do_not_cross()
        {
            Contour2D saddle = Of((x, y) => x * y, new[] { -0.001, 0.001 });
            Assert.Equal(4, saddle.Curves.Count);   // two branches each
            Assert.All(saddle.Curves, c => Assert.False(c.IsClosed));
        }

        [Fact]
        public void Values_on_the_nodes_and_holes_break_nothing()
        {
            Assert.Single(Of((x, y) => Math.Round(4 * x) / 4, new[] { 0.5 }, count: 17).Curves);
            Assert.Empty(Of((x, y) => 3).Curves);
            Assert.Empty(Of((x, y) => double.NaN).Curves);
            Contour2D hole = Of((x, y) => Math.Abs(x) < 0.3 ? double.NaN : y, new[] { 0.01 });
            Assert.Equal(2, hole.Curves.Count);
            Draw(Of((x, y) => double.NaN));
            Draw(Of((x, y) => 3));
        }

        [Theory]
        [InlineData(5)]
        [InlineData(4)]
        [InlineData(0)]
        public void There_are_so_many_thin_lines_between_two_thick_ones(int minor)
        {
            Contour2D plane = Of((x, y) => 10 * x);
            plane.LevelStep = 0.5;
            plane.MinorPerMajor = minor;
            ContourCurve[] curves = plane.Curves.ToArray();
            int[] thick = Enumerable.Range(0, curves.Length).Where(i => curves[i].IsMajor).ToArray();
            Assert.Contains(thick, i => curves[i].Level == 0);
            for (int i = 1; i < thick.Length; i++) Assert.Equal(minor + 1, thick[i] - thick[i - 1]);
        }

        [Fact]
        public void The_levels_are_round_or_the_ones_given()
        {
            Contour2D plane = Of((x, y) => x);
            Assert.All(plane.Curves, c => Assert.Equal(Math.Round(c.Level / 0.2) * 0.2, c.Level, 9));
            plane.MajorLevels = new[] { 0.33 };
            Assert.Equal(new[] { 0.33 }, plane.Curves.Where(c => c.IsMajor).Select(c => c.Level));
            plane.MajorLevels = null;
            plane.Levels = new[] { 1.0, -1.0, 0.5 };
            Assert.Equal(new[] { -1.0, 0.5, 1.0 }, plane.Curves.Select(c => c.Level));
            Assert.True(plane.Curves[2].IsMajor);
            Assert.Throws<ArgumentOutOfRangeException>(() => plane.LevelStep = 0);
        }

        [Fact]
        public void The_mouse_highlights_the_curve_under_it()
        {
            Contour2D circles = Of((x, y) => Math.Sqrt(x * x + y * y), new[] { 0.5, 1.0, 1.5 });
            Axes2D axes = Draw(circles);
            Pixel on = axes.GetPixel(0, 1);
            HitTestResult hit = axes.HitTest(new Pixel(on.X, on.Y + 3), HitTestPurpose.Highlight);
            Assert.Equal(1.0, circles.Curves[hit.Index].Level);
            Assert.Equal(3, hit.Distance, 0);
            Assert.True(axes.Hover(hit));
            Assert.Same(hit, circles.Highlight);
            using (axes.Figure.GetImage(600, 400, 1)) { }
            axes.Hover(axes.HitTest(axes.GetPixel(0.7, 0.7), HitTestPurpose.Highlight));
            Assert.Same(hit, circles.Highlight);   // the same curve: its label stays where it is
            Assert.Null(axes.HitTest(axes.GetPixel(0, 0), HitTestPurpose.Highlight));
            Assert.True(axes.Hover(null));
            Assert.Null(circles.Highlight);
        }

        [Fact]
        public void A_label_opens_its_line_and_a_logarithmic_axis_leaves_out_what_it_cannot_show()
        {
            Contour2D plain = Of((x, y) => y, new[] { 1.0 });
            plain.ShowLabels = false;
            Assert.True(Dark(plain) > Dark(Of((x, y) => y, new[] { 1.0 })));

            Axes2D axes = Draw(Of((x, y) => y - x));
            axes.XScale = AxisScaleType.Log10;
            axes.AutoScale();
            using (axes.Figure.GetImage(600, 400, 1)) { }
            Assert.NotNull(axes.HitTest(axes.GetPixel(1, 1), HitTestPurpose.Highlight));
        }

        // the black pixels of the row of the line y = 1
        private static int Dark(Contour2D contour)
        {
            contour.Color = ScottPlot.Colors.Black;
            contour.LabelsInLineColor = false;
            contour.LabelStyle.ForeColor = ScottPlot.Colors.Red;
            contour.MajorLineStyle.Width = 3;
            Axes2D axes = Draw(contour);
            Pixel line = axes.GetPixel(0, 1);
            Pixel left = axes.GetPixel(-1.9, 1), right = axes.GetPixel(1.9, 1);
            using (SkiaSharp.SKImage image = axes.Figure.GetImage(600, 400, 1))
            using (SkiaSharp.SKBitmap bitmap = SkiaSharp.SKBitmap.FromImage(image))
                return Enumerable.Range((int)left.X, (int)(right.X - left.X)).Count(x => { SkiaSharp.SKColor c = bitmap.GetPixel(x, (int)line.Y); return c.Red < 60 && c.Green < 60 && c.Blue < 60; });
        }
    }
}
