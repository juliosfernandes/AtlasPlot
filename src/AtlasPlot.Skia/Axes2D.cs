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
        }

        /// <summary>The ScottPlot plot that holds this axes' content: add plottables, set labels and limits on it.</summary>
        public ScottPlot.Plot Plot { get; private set; }

        public override CoordinateSystem CoordinateSystem { get { return CoordinateSystem.Cartesian2D; } }

        public void Render(SKCanvas canvas, PixelRect rect)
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
