using System.Linq;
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

        // where a drop goes, as the designer asks: the children's rectangles and the lines the panel put them on
        private static int Drop(WrapPanel wrap, float x, float y, out ScottPlot.Pixel from, out ScottPlot.Pixel to)
        {
            var rects = wrap.Children.Select(c => c.LastRect).ToList();
            var lines = wrap.Children.Select(c => wrap.LineOf(c)).ToList();
            return WrapPanel.DropIndex(rects, lines, wrap.Orientation == Orientation.Horizontal, new ScottPlot.Pixel(x, y), wrap.LastRect, out from, out to);
        }

        private static WrapPanel Laid(Orientation orientation, float width, float height, params Border[] children)
        {
            var wrap = new WrapPanel { Orientation = orientation };
            foreach (Border b in children) wrap.Children.Add(b);
            var figure = new Figure();
            figure.Add(wrap, new PixelPlacement(new ScottPlot.PixelRect(0, width, height, 0)));
            figure.Layout(400, 300);
            return wrap;
        }

        [Fact]
        public void A_drop_goes_between_two_children_or_at_the_end_of_a_line()
        {
            WrapPanel wrap = Laid(Orientation.Horizontal, 250, 300, Box(100, 20), Box(100, 20), Box(100, 20));
            ScottPlot.Pixel from, to;
            Assert.Equal(1, Drop(wrap, 80, 10, out from, out to));
            Assert.Equal(100, from.X, 1);
            Assert.Equal(2, Drop(wrap, 220, 10, out from, out to));   // after the last of the first line
            Assert.Equal(201, from.X, 1); Assert.Equal(0, from.Y, 1);
            Assert.Equal(3, Drop(wrap, 150, 30, out from, out to));   // after the one on the second line
            Assert.Equal(0, WrapPanel.DropIndex(new ScottPlot.PixelRect[0], new int[0], true, new ScottPlot.Pixel(5, 5), wrap.LastRect, out from, out to));
        }

        [Fact]
        public void A_drop_with_one_child_a_line_across_and_down()
        {
            // every child starts at the same left: each its own line all the same
            WrapPanel wrap = Laid(Orientation.Horizontal, 150, 300, Box(100, 20), Box(100, 20), Box(100, 20));
            ScottPlot.Pixel from, to;
            Assert.Equal(new[] { 0, 1, 2 }, wrap.Children.Select(c => wrap.LineOf(c)).ToArray());
            Assert.Equal(1, Drop(wrap, 20, 25, out from, out to));    // before the second, on its line
            Assert.Equal(20, from.Y, 1);
            Assert.Equal(2, Drop(wrap, 90, 30, out from, out to));    // after the second, at the end of its line
            Assert.Equal(3, Drop(wrap, 90, 55, out from, out to));
            WrapPanel down = Laid(Orientation.Vertical, 300, 30, Box(60, 20), Box(60, 20), Box(60, 20));
            Assert.Equal(new[] { 0, 1, 2 }, down.Children.Select(c => down.LineOf(c)).ToArray());
            Assert.Equal(1, Drop(down, 65, 5, out from, out to));     // the second column, above its child
            Assert.Equal(2, Drop(down, 70, 15, out from, out to));    // below it
            Assert.Equal(2, Drop(down, 125, 5, out from, out to));
        }

        [Fact]
        public void A_drop_among_children_with_different_margins()
        {
            Border a = Box(100, 20), b = Box(100, 20), c = Box(80, 20);
            b.Margin = new Thickness(70, 0, 0, 0);   // on a new line, yet further right than a: not a line of its own
            c.Margin = new Thickness(0, 12, 0, 0);   // lower than b, on the same line
            WrapPanel wrap = Laid(Orientation.Horizontal, 260, 300, a, b, c);
            Assert.Equal(new[] { 0, 1, 1 }, wrap.Children.Select(x => wrap.LineOf(x)).ToArray());
            ScottPlot.Pixel from, to;
            Assert.Equal(1, Drop(wrap, 30, 30, out from, out to));    // the second line, before b
            Assert.Equal(2, Drop(wrap, 200, 30, out from, out to));   // between b and c
            Assert.Equal(3, Drop(wrap, 255, 30, out from, out to));
            Assert.Equal(1, Drop(wrap, 150, 5, out from, out to));    // the end of the first line
        }
    }
}
