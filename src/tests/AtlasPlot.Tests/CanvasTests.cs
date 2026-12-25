using AtlasPlot.Controls;
using Xunit;

namespace AtlasPlot.Tests
{
    /// <summary>Where a Canvas puts its children: distances to its edges, as in Avalonia, and stretched when held by both.</summary>
    public class CanvasTests
    {
        private static Canvas Laid(params FigureElement[] children)
        {
            var canvas = new Canvas();
            foreach (FigureElement c in children) canvas.Children.Add(c);
            var figure = new Figure();
            figure.Add(canvas, new PixelPlacement(new ScottPlot.PixelRect(0, 400, 300, 0)));
            figure.Layout(400, 300);
            return canvas;
        }

        [Fact]
        public void Held_by_the_left_and_top_or_by_the_right_and_bottom()
        {
            var a = new Border { Width = 50, Height = 20 };
            var b = new Border { Width = 60, Height = 30 };
            Canvas.SetLeft(a, 10); Canvas.SetTop(a, 5);
            Canvas.SetRight(b, 20); Canvas.SetBottom(b, 15);
            Laid(a, b);
            Assert.Equal(10, a.LastRect.Left, 1); Assert.Equal(5, a.LastRect.Top, 1); Assert.Equal(50, a.LastRect.Width, 1);
            Assert.Equal(400 - 20, b.LastRect.Right, 1); Assert.Equal(300 - 15, b.LastRect.Bottom, 1); Assert.Equal(60, b.LastRect.Width, 1);
        }

        [Fact]
        public void Held_by_both_edges_with_no_size_it_stretches()
        {
            var bar = new Border { Height = 20 };
            Canvas.SetLeft(bar, 10); Canvas.SetRight(bar, 30); Canvas.SetTop(bar, 0);
            var sized = new Border { Width = 50, Height = 20 };
            Canvas.SetLeft(sized, 10); Canvas.SetRight(sized, 30);   // a size of its own: the left wins, as in Avalonia
            Laid(bar, sized);
            Assert.Equal(10, bar.LastRect.Left, 1); Assert.Equal(400 - 30, bar.LastRect.Right, 1);
            Assert.Equal(10, sized.LastRect.Left, 1); Assert.Equal(50, sized.LastRect.Width, 1);
        }

        [Fact]
        public void Not_held_it_is_at_the_top_left_and_the_canvas_wants_room_for_its_children()
        {
            var free = new Border { Width = 40, Height = 10 };
            var far = new Border { Width = 30, Height = 20 };
            Canvas.SetLeft(far, 100); Canvas.SetTop(far, 50);
            Canvas canvas = Laid(free, far);
            Assert.Equal(0, free.LastRect.Left, 1); Assert.Equal(0, free.LastRect.Top, 1);
            Assert.True(double.IsNaN(Canvas.GetRight(far)));
            Assert.Equal(130, canvas.DesiredSize.Width, 1); Assert.Equal(70, canvas.DesiredSize.Height, 1);
        }
    }
}
