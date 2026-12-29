using AtlasPlot.Controls;
using Xunit;

namespace AtlasPlot.Tests
{
    /// <summary>Where a WrapPanel puts its children, and the height it wants for the width it gets.</summary>
    public class WrapPanelTests
    {
        private static Border Box(float w, float h) { return new Border { Width = w, Height = h }; }

        [Fact]
        public void Children_go_on_to_a_new_line_where_the_room_ends()
        {
            var wrap = new WrapPanel { ItemSpacing = 10, LineSpacing = 5 };
            Border a = Box(100, 20), b = Box(100, 30), c = Box(100, 20);
            wrap.Children.Add(a); wrap.Children.Add(b); wrap.Children.Add(c);
            var figure = new Figure();
            figure.Add(wrap, new PixelPlacement(new ScottPlot.PixelRect(0, 250, 300, 0)));
            figure.Layout(400, 300);
            Assert.Equal(0, a.LastRect.Left, 1); Assert.Equal(110, b.LastRect.Left, 1);
            Assert.Equal(0, c.LastRect.Left, 1); Assert.Equal(35, c.LastRect.Top, 1);   // the first line as tall as its tallest, then the spacing
            Assert.Equal(55, wrap.DesiredSize.Height, 1);
            Assert.Equal(210, wrap.DesiredSize.Width, 1);
        }

        [Fact]
        public void In_a_stack_its_height_is_that_of_its_lines_in_the_width_it_gets_at_the_first_layout()
        {
            var wrap = new WrapPanel();
            for (int i = 0; i < 5; i++) wrap.Children.Add(Box(100, 20));
            var below = new Border { Height = 10 };
            var stack = new StackPanel();
            stack.Children.Add(wrap);
            stack.Children.Add(below);
            var figure = new Figure { Content = stack };
            figure.Layout(250, 400);   // two in a line: three lines
            Assert.Equal(60, wrap.LastRect.Height, 1);
            Assert.Equal(60, below.LastRect.Top, 1);
            figure.Layout(520, 400);   // five in a line
            Assert.Equal(20, wrap.LastRect.Height, 1);
            Assert.Equal(20, below.LastRect.Top, 1);
        }

        [Fact]
        public void One_not_stretched_grows_back_when_its_parent_has_more_room()
        {
            var wrap = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
            for (int i = 0; i < 5; i++) wrap.Children.Add(Box(100, 20));
            var stack = new StackPanel();
            stack.Children.Add(wrap);
            var figure = new Figure { Content = stack };
            figure.Layout(250, 400);   // two in a line
            Assert.Equal(200, wrap.LastRect.Width, 1);
            Assert.Equal(60, wrap.LastRect.Height, 1);
            figure.Layout(1000, 400);   // all five in one line, centered
            Assert.Equal(500, wrap.LastRect.Width, 1);
            Assert.Equal(20, wrap.LastRect.Height, 1);
            Assert.Equal(250, wrap.LastRect.Left, 1);
        }

        [Fact]
        public void A_WrapPanel_in_a_WrapPanel_wraps_in_the_line_it_is_given()
        {
            var inner = new WrapPanel();
            for (int i = 0; i < 10; i++) inner.Children.Add(Box(100, 20));
            var outer = new WrapPanel();
            outer.Children.Add(inner);
            var figure = new Figure { Content = outer };
            figure.Layout(400, 400);
            Assert.Equal(400, inner.LastRect.Width, 1);
            Assert.Equal(60, inner.LastRect.Height, 1);   // four, four and two
            Assert.True(inner.Children[9].LastRect.Right <= 400.5f);
        }

        [Fact]
        public void Item_sizes_and_the_vertical_orientation()
        {
            var wrap = new WrapPanel { Orientation = Orientation.Vertical, ItemWidth = 50, ItemHeight = 40 };
            Border a = Box(10, 10), b = Box(10, 10), c = Box(10, 10);
            wrap.Children.Add(a); wrap.Children.Add(b); wrap.Children.Add(c);
            var figure = new Figure();
            figure.Add(wrap, new PixelPlacement(new ScottPlot.PixelRect(0, 300, 100, 0)));
            figure.Layout(400, 300);
            Assert.Equal(40, b.LastRect.Top - a.LastRect.Top, 1);   // down, each in a room of 50 × 40
            Assert.Equal(50, c.LastRect.Left - a.LastRect.Left, 1); // the third in the next column
        }

        [Fact]
        public void A_drop_goes_between_two_children_or_at_the_end_of_a_line()
        {
            var wrap = new WrapPanel();
            for (int i = 0; i < 3; i++) wrap.Children.Add(Box(100, 20));
            var figure = new Figure();
            figure.Add(wrap, new PixelPlacement(new ScottPlot.PixelRect(0, 250, 300, 0)));
            figure.Layout(400, 300);
            ScottPlot.Pixel from, to;
            Assert.Equal(1, wrap.DropIndex(new ScottPlot.Pixel(80, 10), out from, out to));
            Assert.Equal(100, from.X, 1);
            Assert.Equal(2, wrap.DropIndex(new ScottPlot.Pixel(220, 10), out from, out to));   // after the last of the first line
            Assert.Equal(200, from.X, 1); Assert.Equal(0, from.Y, 1);
            Assert.Equal(3, wrap.DropIndex(new ScottPlot.Pixel(150, 30), out from, out to));   // after the one on the second line
        }
    }
}
