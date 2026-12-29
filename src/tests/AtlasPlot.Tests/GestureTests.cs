using System.Linq;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Plottables;
using Xunit;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Tests
{
    /// <summary>What the mouse does to one axis, to two Y axes, to a selection and to a ribbon with no room.</summary>
    public class GestureTests
    {
        private const int Width = 640, Height = 480;

        private static void Draw(Figure figure) { using (figure.GetImage(Width, Height, 1)) { } }

        private static Axes2D Sine()
        {
            var figure = new Figure();
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(Enumerable.Range(0, 200).Select(i => 3 * System.Math.Sin(i * 0.0316)).ToArray());
            Draw(figure);
            return axes;
        }

        private static void Drag(UserInputProcessor input, Pixel from, Pixel to)
        {
            input.Process(new LeftMouseDown(from));
            input.Process(new MouseMove(new Pixel((from.X + to.X) / 2, (from.Y + to.Y) / 2)));
            input.Process(new MouseMove(to));
            input.Process(new LeftMouseUp(to));
        }

        private static Pixel OverLeftAxis(Axes2D axes) { return new Pixel(axes.LastRect.Left + 12, axes.LastRect.Top + axes.LastRect.Height / 2); }

        [Fact]
        public void A_middle_drag_over_the_left_axis_pans_only_Y()
        {
            Axes2D axes = Sine();
            ScottPlot.AxisLimits before = axes.Plot.Axes.GetLimits();
            Pixel from = OverLeftAxis(axes);
            UserInputProcessor input = axes.Figure.Input;
            input.Process(new MiddleMouseDown(from));
            for (int k = 1; k <= 10; k++) input.Process(new MouseMove(new Pixel(from.X + 10 * k, from.Y + 10 * k)));
            input.Process(new MiddleMouseUp(new Pixel(from.X + 100, from.Y + 100)));
            ScottPlot.AxisLimits after = axes.Plot.Axes.GetLimits();
            Assert.Equal(before.Left, after.Left, 6);
            Assert.Equal(before.Right, after.Right, 6);
            Assert.True(after.Bottom > before.Bottom);
        }

        [Fact]
        public void A_middle_click_over_the_left_axis_fits_only_Y()
        {
            Axes2D axes = Sine();
            axes.Plot.Axes.SetLimits(60, 110, 0.5, 2);
            Draw(axes.Figure);
            axes.Figure.Input.Process(new MiddleMouseDown(OverLeftAxis(axes)));
            axes.Figure.Input.Process(new MiddleMouseUp(OverLeftAxis(axes)));
            ScottPlot.AxisLimits after = axes.Plot.Axes.GetLimits();
            Assert.Equal(60, after.Left, 6);
            Assert.Equal(110, after.Right, 6);
            Assert.True(after.Bottom <= -2.9 && after.Top >= 2.9);
        }

        [Fact]
        public void A_drag_from_left_to_right_zooms_and_from_right_to_left_resets()
        {
            Axes2D axes = Sine();
            double whole = axes.Plot.Axes.GetLimits().HorizontalSpan;
            Drag(axes.Figure.Input, new Pixel(220, 120), new Pixel(430, 330));
            Assert.True(axes.Plot.Axes.GetLimits().HorizontalSpan < 0.6 * whole);
            Draw(axes.Figure);
            Drag(axes.Figure.Input, new Pixel(430, 330), new Pixel(220, 120));
            Assert.Equal(whole, axes.Plot.Axes.GetLimits().HorizontalSpan, 3);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Two_Y_axes_stay_aligned(bool wheel)
        {
            var figure = new Figure();
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(Enumerable.Range(0, 200).Select(i => 21 + 12 * System.Math.Sin(i * 0.0316)).ToArray());
            var right = axes.Plot.Add.Signal(Enumerable.Range(0, 200).Select(i => 1013 + 35 * System.Math.Sin(i * 0.0316 + 1.3)).ToArray());
            right.Axes.YAxis = axes.Plot.Axes.Right;
            axes.AlignYAxes = true;
            Draw(figure);
            if (wheel)
            {
                Pixel center = axes.GetPixel(100, 21);
                for (int i = 0; i < 12; i++) figure.Input.Process(new MouseWheelDown(center));
            }
            else Drag(figure.Input, axes.GetPixel(60, 28), axes.GetPixel(140, 14));
            Draw(figure);
            double[] l = Major(axes.Plot.Axes.Left), r = Major(axes.Plot.Axes.Right);
            Assert.True(l.Length >= 2, l.Length + " ticks");
            Assert.Equal(l.Length, r.Length);
            for (int i = 0; i < l.Length; i++) Assert.Equal(l[i], r[i], 3);
        }

        // where the major ticks in view are, as fractions of the axis
        private static double[] Major(ScottPlot.IYAxis axis)
        {
            return axis.TickGenerator.Ticks.Where(t => t.IsMajor).Select(t => (t.Position - axis.Min) / (axis.Max - axis.Min))
                .Where(f => f > 0.001 && f < 0.999).OrderBy(f => f).ToArray();
        }

        [Fact]
        public void Ctrl_and_a_drag_to_the_left_deselect_when_released()
        {
            var figure = new Figure();
            Axes2D axes = figure.AddAxes2D();
            double[] xs = Enumerable.Range(0, 21).Select(i => (double)i).ToArray();
            Scatter2D points = axes.Plot.Add.Scatter2D(xs, xs);
            Draw(figure);
            UserInputProcessor input = figure.Input;
            input.Process(new KeyDown(Key.Control));
            Drag(input, new Pixel(axes.GetPixel(-0.5, 0).X, axes.GetPixel(0, 20.5).Y), new Pixel(axes.GetPixel(20.5, 0).X, axes.GetPixel(0, -0.5).Y));
            Assert.Equal(21, points.SelectedIndices.Count);
            int changes = 0;
            points.SelectionChanged += (sender, e) => changes++;
            Pixel from = axes.GetPixel(10.5, 10.5), to = axes.GetPixel(4.5, 4.5);
            input.Process(new LeftMouseDown(from));
            input.Process(new MouseMove(to));
            Assert.Equal(0, changes);   // the points look deselected already, but it is only a preview
            input.Process(new LeftMouseUp(to));
            Assert.Equal(15, points.SelectedIndices.Count);
            Assert.Equal(1, changes);
        }

        [Fact]
        public void Groups_with_no_room_are_listed_behind_a_button()
        {
            var figure = new Figure();
            var ribbon = new Ribbon();
            figure.Add(ribbon, AnchorPlacement.TopLeft(150, ribbon.DesiredSize.Height, 10));
            RibbonTab home = ribbon.AddTab("Home");
            foreach (string name in new[] { "View", "Plots", "Style", "Export" })
                foreach (string item in new[] { "One", "Two", "Three" }) (home.Groups.FirstOrDefault(g => g.Header == name) ?? home.AddGroup(name)).AddLarge(new FigureCommand(item, () => { }));
            Draw(figure);
            ribbon.OpenOverflow();
            Draw(figure);
            ContextMenu list = figure.Elements.OfType<ContextMenu>().Single();
            Assert.Contains("Export", list.Items.Select(i => i.Header));
            Assert.DoesNotContain("View", list.Items.Select(i => i.Header));
        }

        [Fact]
        public void The_row_under_the_mouse_is_told()
        {
            var figure = new Figure();
            var list = new ListBox();
            list.Add("first");
            ViewItem second = list.Add("second");
            figure.Add(list, new FigureRect(0.1, 0.1, 0.5, 0.5));
            Draw(figure);
            ViewItem hovered = null;
            list.ItemHovered += (sender, e) => hovered = e.Item;
            figure.Input.Process(new MouseMove(list.ItemRect(second).Center));
            Assert.Same(second, hovered);
        }
    }
}
