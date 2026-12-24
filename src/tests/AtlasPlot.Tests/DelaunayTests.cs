using System;
using System.Collections.Generic;
using System.Diagnostics;
using AtlasPlot.Triangulation;
using Xunit;

namespace AtlasPlot.Tests
{
    public class DelaunayTests
    {
        private static double Cross(double[] xs, double[] ys, int a, int b, int c)
        {
            return (xs[b] - xs[a]) * (ys[c] - ys[a]) - (ys[b] - ys[a]) * (xs[c] - xs[a]);
        }

        private static double Area(double[] xs, double[] ys, int[] t)
        {
            double sum = 0;
            for (int i = 0; i < t.Length; i += 3)
            {
                double cross = Cross(xs, ys, t[i], t[i + 1], t[i + 2]);
                Assert.True(cross > 0, "a triangle is not counter-clockwise");
                sum += cross / 2;
            }
            return sum;
        }

        private static double HullArea(double[] xs, double[] ys)
        {
            var order = new int[xs.Length];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            Array.Sort(order, (a, b) => xs[a] != xs[b] ? xs[a].CompareTo(xs[b]) : ys[a].CompareTo(ys[b]));
            var hull = new List<int>();
            for (int side = 0; side < 2; side++)
            {
                int start = hull.Count;
                foreach (int p in order)
                {
                    while (hull.Count >= start + 2 && Cross(xs, ys, hull[hull.Count - 2], hull[hull.Count - 1], p) <= 0) hull.RemoveAt(hull.Count - 1);
                    hull.Add(p);
                }
                hull.RemoveAt(hull.Count - 1);
                Array.Reverse(order);
            }
            double area = 0;
            for (int i = 1; i + 1 < hull.Count; i++) area += Cross(xs, ys, hull[0], hull[i], hull[i + 1]) / 2;
            return area;
        }

        private static void Random(int seed, int count, out double[] xs, out double[] ys)
        {
            var random = new Random(seed);
            xs = new double[count];
            ys = new double[count];
            for (int i = 0; i < count; i++) { xs[i] = 100 * random.NextDouble(); ys[i] = random.NextDouble() * random.NextDouble() * 40; }
        }

        [Theory]
        [InlineData(1, 4)]
        [InlineData(2, 30)]
        [InlineData(3, 300)]
        public void No_point_is_inside_the_circle_of_a_triangle(int seed, int count)
        {
            double[] xs, ys;
            Random(seed, count, out xs, out ys);
            int[] t = Delaunay2D.Triangulate(xs, ys);
            for (int i = 0; i < t.Length; i += 3)
            {
                double ax = xs[t[i]], ay = ys[t[i]], bx = xs[t[i + 1]] - ax, by = ys[t[i + 1]] - ay, cx = xs[t[i + 2]] - ax, cy = ys[t[i + 2]] - ay;
                double d = 2 * (bx * cy - by * cx), ux = (cy * (bx * bx + by * by) - by * (cx * cx + cy * cy)) / d, uy = (bx * (cx * cx + cy * cy) - cx * (bx * bx + by * by)) / d;
                double r = Math.Sqrt(ux * ux + uy * uy);
                for (int p = 0; p < count; p++)
                    Assert.True(Math.Sqrt(Math.Pow(xs[p] - ax - ux, 2) + Math.Pow(ys[p] - ay - uy, 2)) > r * (1 - 1e-6), "a point is inside a circle");
            }
        }

        [Theory]
        [InlineData(1, 3)]
        [InlineData(4, 50)]
        [InlineData(5, 5000)]
        public void The_triangles_cover_the_convex_hull(int seed, int count)
        {
            double[] xs, ys;
            Random(seed, count, out xs, out ys);
            double hull = HullArea(xs, ys);
            Assert.InRange(Area(xs, ys, Delaunay2D.Triangulate(xs, ys)) / hull, 1 - 1e-7, 1 + 1e-7);
        }

        [Fact]
        public void A_regular_grid_gives_two_triangles_per_cell()
        {
            const int n = 40;
            var xs = new double[n * n];
            var ys = new double[n * n];
            for (int i = 0; i < n * n; i++) { xs[i] = 0.1 * (i / n); ys[i] = 0.3 * (i % n); }
            int[] t = Delaunay2D.Triangulate(xs, ys);
            Assert.Equal(2 * (n - 1) * (n - 1) * 3, t.Length);
            Assert.InRange(Area(xs, ys, t), 0.1 * 0.3 * (n - 1) * (n - 1) * (1 - 1e-9), 0.1 * 0.3 * (n - 1) * (n - 1) * (1 + 1e-9));
        }

        [Fact]
        public void Points_on_a_circle()
        {
            const int n = 64;
            var xs = new double[n];
            var ys = new double[n];
            for (int i = 0; i < n; i++) { xs[i] = Math.Cos(2 * Math.PI * i / n); ys[i] = Math.Sin(2 * Math.PI * i / n); }
            Assert.Equal((n - 2) * 3, Delaunay2D.Triangulate(xs, ys).Length);
        }

        [Fact]
        public void Points_in_line_or_too_few_give_nothing()
        {
            Assert.Empty(Delaunay2D.Triangulate(new double[] { 0, 1, 2, 3 }, new double[] { 0, 1, 2, 3 }));
            Assert.Empty(Delaunay2D.Triangulate(new double[] { 0, 1 }, new double[] { 0, 1 }));
            Assert.Empty(Delaunay2D.Triangulate(new double[] { 5, 5, 5 }, new double[] { 5, 5, 5 }));
        }

        [Fact]
        public void Duplicates_and_values_that_are_not_numbers_are_left_out()
        {
            double[] xs = { 0, 1, 1, 0, 1, 0.5, double.NaN, double.PositiveInfinity }, ys = { 0, 0, 1, 1, 0, 0.5, 0.2, 0.3 };
            int[] t = Delaunay2D.Triangulate(xs, ys);
            Assert.Equal(12, t.Length);
            Assert.DoesNotContain(6, t);
            Assert.DoesNotContain(7, t);
        }

        [Fact]
        public void Long_edges_can_be_dropped()
        {
            double[] xs = { 0, 1, 0, 10 }, ys = { 0, 0, 1, 10 };
            Assert.Equal(3, Delaunay2D.Triangulate(xs, ys, 2).Length);
        }

        [Fact]
        public void A_hundred_thousand_points_take_seconds_at_most()
        {
            double[] xs, ys;
            Random(9, 100000, out xs, out ys);
            var watch = Stopwatch.StartNew();
            int[] t = Delaunay2D.Triangulate(xs, ys);
            Assert.InRange(watch.Elapsed.TotalSeconds, 0, 10);   // well under a second on a desktop; minutes if every triangle were searched
            Assert.InRange(t.Length / 3, 199000, 200000);
        }
    }
}
