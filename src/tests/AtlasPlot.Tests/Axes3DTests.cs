using System;
using System.Linq;
using System.Numerics;
using AtlasPlot.Plot3D;
using AtlasPlot.Plot3D.Plottables;
using AtlasPlot.Plot3D.TickGenerators;
using Xunit;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Tests
{
    public class Axes3DTests
    {
        private const int Width = 600, Height = 450;

        private static Plot Draw(Action<Plot> build)
        {
            var figure = new Figure();
            Plot plot = figure.AddAxes3D().Plot;
            build(plot);
            using (figure.GetImage(Width, Height, 1)) { }
            return plot;
        }

        private static void AssertNear(Pixel expected, Pixel actual, float tolerance)
        {
            Assert.True(expected.DistanceFrom(actual) <= tolerance, expected + " is not near " + actual);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1e6)]
        [InlineData(1.7e9)]
        [InlineData(-3e12)]
        public void Points_are_where_they_are_at_any_distance_from_zero(double offset)
        {
            double[] xs = { 0, 0.25, 0.5, 1 }, ys = { 0, 1, 0.5, 0.25 }, zs = { 0, 0.5, 1, 0.75 };
            Plot near = Draw(p => p.Add.Scatter(xs, ys, zs));
            Plot far = Draw(p => p.Add.Scatter(xs.Select(x => x + offset).ToArray(), ys, zs));
            for (int i = 0; i < xs.Length; i++)
            {
                Pixel a, b;
                Assert.True(near.TryGetPixel(new Coordinates3D(xs[i], ys[i], zs[i]), out a));
                Assert.True(far.TryGetPixel(new Coordinates3D(xs[i] + offset, ys[i], zs[i]), out b));
                AssertNear(a, b, offset < -1e12 ? 0.5f : 0.05f);   // 3e12 leaves a double steps of 0.0005
                HitTestResult hit = far.HitTest(b, 3);
                Assert.NotNull(hit);
                Assert.Equal(i, hit.Index);
            }
        }

        [Fact]
        public void A_picture_far_from_zero_is_that_near_it()
        {
            Func<double, SkiaSharp.SKBitmap> draw = offset =>
            {
                var figure = new Figure();
                Plot plot = figure.AddAxes3D().Plot;
                plot.Add.Function((x, y) => Math.Sin(5 * (x - offset)) * Math.Cos(5 * y), offset, offset + 1, 0, 1).ShowEdges = true;
                plot.Axes.XAxis.TickLabelStyle.IsVisible = false;
                using (SkiaSharp.SKImage image = figure.GetImage(Width, Height, 1)) return SkiaSharp.SKBitmap.FromImage(image);
            };
            using (SkiaSharp.SKBitmap a = draw(0), b = draw(1 << 30))
            {
                int different = 0;
                for (int y = 0; y < a.Height; y++)
                    for (int x = 0; x < a.Width; x++)
                    {
                        SkiaSharp.SKColor p = a.GetPixel(x, y), q = b.GetPixel(x, y);
                        if (Math.Abs(p.Red - q.Red) + Math.Abs(p.Green - q.Green) + Math.Abs(p.Blue - q.Blue) > 60) different++;
                    }
                Assert.InRange(different, 0, a.Width * a.Height / 500);
            }
        }

        [Fact]
        public void The_meshes_are_not_rebuilt_while_the_limits_move_a_little()
        {
            var axis = new AtlasPlot.Plot3D.AxisPanels.XAxis3D { Min = 1e9, Max = 1e9 + 1 };
            axis.Range = new ScottPlot.CoordinateRange(1e9, 1e9 + 1);
            double before = axis.ToMesh(1e9);
            axis.Range = new ScottPlot.CoordinateRange(1e9 + 5, 1e9 + 7);
            Assert.Equal(before, axis.ToMesh(1e9));
            Assert.Equal(1e9 + 6, axis.FromMesh(axis.ToMesh(1e9 + 6)));
        }

        [Fact]
        public void A_logarithmic_axis_gives_each_decade_the_same_room()
        {
            Plot plot = Draw(p =>
            {
                p.Add.Scatter(new double[] { 1, 10, 100, 1000 }, new double[] { 0, 0, 0, 0 }, new double[] { 0, 1, 2, 3 });
                p.Axes.XAxis.Scale = AxisScaleType.Log10;
            });
            Assert.IsType<LogAutomatic>(plot.Axes.XAxis.TickGenerator);
            var at = new Pixel[4];
            for (int i = 0; i < 4; i++) Assert.True(plot.TryGetPixel(new Coordinates3D(Math.Pow(10, i), 0, 0), out at[i]));
            float step = at[0].DistanceFrom(at[1]);
            Assert.InRange(at[1].DistanceFrom(at[2]), step * 0.999f, step * 1.001f);
            Assert.InRange(at[2].DistanceFrom(at[3]), step * 0.999f, step * 1.001f);
            Pixel none;
            Assert.False(plot.TryGetPixel(new Coordinates3D(0, 0, 0), out none));
        }

        [Fact]
        public void A_logarithmic_axis_leaves_out_what_is_not_positive()
        {
            Plot plot = Draw(p =>
            {
                p.Add.Scatter(new double[] { -5, 0, 1, 100 }, new double[] { 0, 1, 2, 3 }, new double[] { 0, 1, 2, 3 });
                p.Axes.XAxis.Scale = AxisScaleType.Log10;
            });
            Assert.InRange(plot.Axes.XAxis.Min, 0.5, 1);
            Assert.InRange(plot.Axes.XAxis.Max, 100, 200);
            plot.Axes.XAxis.Scale = AxisScaleType.Linear;
            Assert.IsType<NumericAutomatic>(plot.Axes.XAxis.TickGenerator);
        }

        [Fact]
        public void A_transform_moves_and_turns_far_from_zero()
        {
            var t = new Transform3D { Pivot = new Coordinates3D(1e9, 0, 0), Translation = new Coordinates3D(0.5, 0, 0) };
            t.SetRotation(0, 0, 90);
            Coordinates3D p = t.Apply(new Coordinates3D(1e9 + 1, 0, 0));
            Assert.Equal(1e9 + 0.5, p.X, 6);
            Assert.Equal(1, p.Y, 6);
            Coordinates3D back = t.ApplyInverse(p);
            Assert.Equal(1e9 + 1, back.X, 5);
            Assert.Equal(0, back.Y, 5);
        }

        [Fact]
        public void A_transform_in_double_precision_is_its_matrix()
        {
            var parent = new Transform3D { Translation = new Coordinates3D(3, -1, 2), Pivot = new Coordinates3D(1, 1, 0) };
            parent.SetRotation(10, 20, 30);
            var t = new Transform3D { Parent = parent, Scale = new Vector3(2, 1, 0.5f), Pivot = new Coordinates3D(0.2, 0.3, 0.4), Translation = new Coordinates3D(-1, 0, 5) };
            t.SetRotation(-40, 5, 70);
            Vector3 expected = Vector3.Transform(new Vector3(1.5f, -2, 0.7f), t.Matrix);
            Coordinates3D actual = t.Apply(new Coordinates3D(1.5, -2, 0.7));
            Assert.Equal(expected.X, actual.X, 4);
            Assert.Equal(expected.Y, actual.Y, 4);
            Assert.Equal(expected.Z, actual.Z, 4);
        }

        [Fact]
        public void The_nearest_of_many_points_is_that_found_one_by_one()
        {
            var random = new Random(1);
            Func<double[]> values = () => Enumerable.Range(0, 5000).Select(i => random.NextDouble()).ToArray();
            double[] xs = values(), ys = values(), zs = values();
            Plot plot = Draw(p => p.Add.ScatterPoints(xs, ys, zs));
            var pixels = new Pixel[xs.Length];
            for (int i = 0; i < pixels.Length; i++) plot.TryGetPixel(new Coordinates3D(xs[i], ys[i], zs[i]), out pixels[i]);
            for (int k = 0; k < 300; k++)
            {
                var mouse = new Pixel((float)(random.NextDouble() * Width), (float)(random.NextDouble() * Height));
                float best = pixels.Min(p => p.DistanceFrom(mouse));
                HitTestResult hit = plot.HitTest(mouse, 6);
                if (best > 6) { Assert.Null(hit); continue; }
                Assert.NotNull(hit);
                Assert.Equal(best, pixels[hit.Index].DistanceFrom(mouse), 2);
            }
        }

        [Fact]
        public void A_face_of_a_dense_surface_is_hit_where_the_mouse_is()
        {
            ParametricSurface3D surface = null;
            Plot plot = Draw(p => surface = p.Add.Sphere(new Coordinates3D(0, 0, 0), 1, 80, 60));
            var random = new Random(2);
            int hits = 0;
            for (int k = 0; k < 200; k++)
            {
                var mouse = new Pixel((float)(random.NextDouble() * Width), (float)(random.NextDouble() * Height));
                HitTestResult hit = plot.HitTest(mouse, 3);
                if (hit == null) continue;
                hits++;
                Pixel at;
                Assert.True(plot.TryGetPixel(hit.Coordinates, out at));
                AssertNear(mouse, at, 0.5f);
                Coordinates3D c = hit.Coordinates;
                Assert.InRange(Math.Sqrt(c.X * c.X + c.Y * c.Y + c.Z * c.Z), 0.99, 1.001);
            }
            Assert.InRange(hits, 20, 180);
        }

        [Fact]
        public void The_camera_turns_and_looks_from_the_presets()
        {
            var camera = new Camera { Azimuth = 0, Elevation = 0 };
            Assert.InRange(Vector3.Dot(camera.Forward, -Vector3.Normalize(camera.Eye)), 0.9999f, 1.0001f);
            Assert.InRange(Math.Abs(Vector3.Dot(camera.Right, camera.Forward)), 0, 1e-5);
            Assert.InRange(Math.Abs(Vector3.Dot(camera.Up, camera.Forward)), 0, 1e-5);
            camera.SetView(ViewPreset.XY);
            Assert.InRange(camera.Forward.Z, -1.0001f, -0.999f);   // from above
            camera.SetView(ViewPreset.XZ);
            Assert.InRange(Math.Abs(camera.Forward.Y), 0.999f, 1.0001f);
        }
    }
}
