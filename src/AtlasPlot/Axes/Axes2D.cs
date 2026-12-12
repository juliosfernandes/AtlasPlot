using AtlasPlot.Skia;
using SkiaSharp;

namespace AtlasPlot
{
    /// <summary>
    /// A 2D Cartesian axes, drawn by <a href="https://scottplot.net">ScottPlot</a> 5. Its content is built with
    /// ScottPlot's API on <see cref="Plot"/> (<c>axes.Plot.Add.Scatter(xs, ys)</c>); AtlasPlot places it in the figure,
    /// draws it in z-order with the other axes and exports it to PNG and SVG.
    /// </summary>
    /// <remarks>
    /// The figure area of the ScottPlot plot (around the data, where tick labels and titles go) is transparent, so the
    /// figure background shows through; the data area is white, so an inset hides what is under it.
    /// </remarks>
    public class Axes2D : Axes, ISkiaRenderable, IPannable, IZoomable, IZoomToRectangle, IAutoScalable
    {
        public Axes2D()
        {
            NativeSkia.EnsureLoaded();   // ScottPlot touches SkiaSharp (fonts) as soon as a plot is created
            Plot = new ScottPlot.Plot();
            Plot.FigureBackground.Color = ScottPlot.Colors.Transparent;
            Plot.DataBackground.Color = ScottPlot.Colors.White;
            // ScottPlot clears the whole canvas before drawing when its background is transparent; in a figure that
            // would erase the axes drawn before this one
            Plot.RenderManager.ClearCanvasBeforeEachRender = false;
            ApplyDefaultStyle(Plot);
        }

        private const float MajorTickLength = 6;

        /// <summary>
        /// AtlasPlot's look for 2D axes: major tick marks inside the data area, no minor tick marks, a light gray
        /// major grid and a very light minor grid with ten divisions per major step.
        /// </summary>
        private static void ApplyDefaultStyle(ScottPlot.Plot plot)
        {
            plot.Grid.MajorLineColor = ScottPlot.Color.FromHex("#D4D4D4");
            plot.Grid.MajorLineWidth = 1;
            plot.Grid.MinorLineColor = ScottPlot.Color.FromHex("#EFEFEF");
            plot.Grid.MinorLineWidth = 1;

            foreach (ScottPlot.IAxis axis in new ScottPlot.IAxis[] { plot.Axes.Bottom, plot.Axes.Left })
            {
                var numeric = axis.TickGenerator as ScottPlot.TickGenerators.NumericAutomatic;
                if (numeric != null) numeric.MinorTickGenerator = new ScottPlot.TickGenerators.EvenlySpacedMinorTickGenerator(10);

                // a negative length draws the tick marks inward, into the data area
                axis.MajorTickStyle.Length = -MajorTickLength;
                // no minor tick marks: the minor positions only place the minor grid lines
                axis.MinorTickStyle.Length = 0;
                axis.MinorTickStyle.Color = ScottPlot.Colors.Transparent;
            }

            // ScottPlot places tick labels past the tick's end: with inward ticks, move them back outside the frame
            plot.Axes.Bottom.TickLabelStyle.OffsetY = MajorTickLength + 2;
            plot.Axes.Left.TickLabelStyle.OffsetX = -MajorTickLength;
            // the bottom axis measures its height with the (now negative) tick length: give the axis label that room back
            var bottom = plot.Axes.Bottom as ScottPlot.AxisPanels.AxisBase;
            if (bottom != null)
            {
                ScottPlot.PixelPadding padding = bottom.PaddingBetweenTickAndAxisLabels;
                padding.Top += 2 * MajorTickLength + 2;
                bottom.PaddingBetweenTickAndAxisLabels = padding;
            }
        }

        /// <summary>The ScottPlot plot that holds this axes' content: add plottables, set labels and limits on it.</summary>
        public ScottPlot.Plot Plot { get; private set; }

        public override CoordinateSystem CoordinateSystem { get { return CoordinateSystem.Cartesian2D; } }

        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            canvas.Save();
            Plot.Render(canvas, new ScottPlot.PixelRect(rect.Left, rect.Right, rect.Bottom, rect.Top));
            canvas.Restore();
        }

        public void Pan(float dx, float dy)
        {
            // ScottPlot moves the limits, the opposite way to the content, and its Y axis points up
            Plot.Axes.Pan(new ScottPlot.PixelOffset(-dx, dy));
        }

        public void Zoom(double factor, Pixel center)
        {
            Plot.Axes.Zoom(new ScottPlot.Pixel(center.X, center.Y), factor, factor);
        }

        public void ZoomTo(PixelRect rectangle)
        {
            ScottPlot.Coordinates a = Plot.GetCoordinates(rectangle.Left, rectangle.Bottom);
            ScottPlot.Coordinates b = Plot.GetCoordinates(rectangle.Right, rectangle.Top);
            Plot.Axes.SetLimits(a.X, b.X, a.Y, b.Y);
        }

        public void AutoScale()
        {
            Plot.Axes.AutoScale();
        }
    }
}
