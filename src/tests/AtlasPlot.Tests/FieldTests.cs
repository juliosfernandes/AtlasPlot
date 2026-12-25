using System;
using System.Linq;
using AtlasPlot.Plot3D;
using AtlasPlot.Plot3D.Plottables;
using AtlasPlot.Plottables;
using Xunit;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Tests
{
    public class FieldTests
    {
        private static double[] Range(double min, double max, int count) { return Enumerable.Range(0, count).Select(i => min + (max - min) * i / (count - 1)).ToArray(); }

        private static double[,,] Radius(double[] xs, double[] ys, double[] zs)
        {
            var v = new double[xs.Length, ys.Length, zs.Length];
            for (int i = 0; i < xs.Length; i++)
                for (int j = 0; j < ys.Length; j++)
                    for (int k = 0; k < zs.Length; k++) v[i, j, k] = Math.Sqrt(xs[i] * xs[i] + ys[j] * ys[j] + zs[k] * zs[k]);
            return v;
        }

        [Fact]
        public void The_isosurface_of_a_distance_is_a_closed_sphere()
        {
            double[] xs = Range(-1.5, 1.5, 31), ys = Range(-1.4, 1.4, 27), zs = Range(-1.3, 1.3, 33);
            var sphere = new Isosurface3D(xs, ys, zs, Radius(xs, ys, zs), 1);
            double area = 0;
            var edges = new System.Collections.Generic.Dictionary<long, int>();
            for (int t = 0; t < sphere.Triangles.Length; t += 3)
            {
                int a = sphere.Triangles[t], b = sphere.Triangles[t + 1], c = sphere.Triangles[t + 2];
                Vector3d pa = At(sphere, a), pb = At(sphere, b), pc = At(sphere, c);
                area += Vector3d.Cross(pb - pa, pc - pa).Length / 2;
                foreach (int[] e in new[] { new[] { a, b }, new[] { b, c }, new[] { c, a } })
                {
                    long key = (long)Math.Min(e[0], e[1]) << 32 | (uint)Math.Max(e[0], e[1]);
                    int n;
                    edges.TryGetValue(key, out n);
                    edges[key] = n + 1;
                }
            }
            Assert.InRange(area, 4 * Math.PI * 0.985, 4 * Math.PI * 1.001);
            Assert.All(edges.Values, n => Assert.Equal(2, n));   // no holes, no cracks
            for (int i = 0; i < sphere.Xs.Length; i++) Assert.InRange(At(sphere, i).Length, 0.985, 1.005);

            sphere.Level = 5;   // no such value
            Assert.Equal(0, sphere.TriangleCount);
        }

        private static Vector3d At(TriSurface3D s, int i) { return new Vector3d(s.Xs[i], s.Ys[i], s.Zs[i]); }

        [Theory]
        [InlineData(AxisDimension.X)]
        [InlineData(AxisDimension.Y)]
        [InlineData(AxisDimension.Z)]
        public void A_slice_has_the_values_of_the_field(AxisDimension normal)
        {
            double[] xs = Range(0, 2, 5), ys = Range(0, 3, 7), zs = Range(0, 4, 9);
            var v = new double[5, 7, 9];
            for (int i = 0; i < 5; i++)
                for (int j = 0; j < 7; j++)
                    for (int k = 0; k < 9; k++) v[i, j, k] = xs[i] + 10 * ys[j] + 100 * zs[k];
            var slice = new Slice3D(xs, ys, zs, v, normal, 1.3);
            for (int i = 0; i < slice.Nu; i++)
                for (int j = 0; j < slice.Nv; j++)
                    Assert.Equal(slice.Xs[i, j] + 10 * slice.Ys[i, j] + 100 * slice.Zs[i, j], slice.ColorValues[i, j], 9);
            slice.Position = 99;   // outside: the last plane
            Assert.Equal(normal == AxisDimension.X ? 2 : normal == AxisDimension.Y ? 3 : 4, normal == AxisDimension.X ? slice.Xs[0, 0] : normal == AxisDimension.Y ? slice.Ys[0, 0] : slice.Zs[0, 0]);
        }

        [Fact]
        public void The_contour_of_a_cone_is_a_circle()
        {
            double[] xs = Range(-2, 2, 81);
            var zs = new double[81, 81];
            for (int i = 0; i < 81; i++)
                for (int j = 0; j < 81; j++) zs[i, j] = Math.Sqrt(xs[i] * xs[i] + xs[j] * xs[j]);
            double length = 0;
            ContourLines.Find(xs, xs, zs, new[] { 1.03 }, null, (level, x0, y0, x1, y1) =>
            {
                Assert.InRange(Math.Sqrt(x0 * x0 + y0 * y0), 1.025, 1.032);
                length += Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
            });
            Assert.InRange(length, 2 * Math.PI * 1.03 * 0.99, 2 * Math.PI * 1.03 * 1.002);
        }

        [Fact]
        public void A_bar_is_hit_on_its_faces()
        {
            var figure = new Figure();
            Plot plot = figure.AddAxes3D().Plot;
            Bars3D bars = plot.Add.Bars(new double[] { 0, 1, 2 }, new double[] { 0, 0, 0 }, new double[] { 3, 2, 1 });
            using (figure.GetImage(600, 450, 1)) { }
            for (int i = 0; i < 3; i++)
            {
                Pixel top;
                Assert.True(plot.TryGetPixel(new Coordinates3D(i, 0, bars.Heights[i]), out top));
                HitTestResult hit = plot.HitTest(top, 1);
                Assert.NotNull(hit);
                Assert.Equal(i, hit.Index);
                Assert.Equal(bars.Heights[i], hit.Coordinates.Z, 2);
            }
        }

        [Fact]
        public void Colors_and_sizes_need_one_value_per_point()
        {
            var points = new Scatter3D(new double[3], new double[3], new double[3]);
            Assert.Throws<ArgumentException>(() => points.ColorValues = new double[2]);
            Assert.Throws<ArgumentException>(() => points.PointSizes = new float[4]);
            points.PointSizes = new float[] { 1, 2, 3 };
            points.SetData(new double[2], new double[2], new double[2]);
            Assert.Null(points.PointSizes);
        }

        [Fact]
        public void A_thinned_scatter_looks_the_same()
        {
            var random = new Random(3);
            double[] xs = Range(0, 1, 60000), ys = xs.Select(x => Math.Sin(9 * x) + 0.2 * random.NextDouble()).ToArray();
            Func<int, SkiaSharp.SKBitmap> draw = thinning =>
            {
                var figure = new Figure();
                Scatter2D scatter = figure.AddAxes2D().Plot.Add.Scatter2D(xs, ys);
                scatter.LineWidth = 1;
                scatter.MarkerSize = 5;
                scatter.ThinningCount = thinning;
                using (SkiaSharp.SKImage image = figure.GetImage(500, 400, 1)) return SkiaSharp.SKBitmap.FromImage(image);
            };
            using (SkiaSharp.SKBitmap all = draw(int.MaxValue), thinned = draw(1000))
            {
                int different = 0;
                for (int y = 0; y < all.Height; y++)
                    for (int x = 0; x < all.Width; x++)
                        if (Math.Abs(all.GetPixel(x, y).Red - thinned.GetPixel(x, y).Red) > 100) different++;
                Assert.InRange(different, 0, all.Width * all.Height / 200);
            }
        }
    }
}
