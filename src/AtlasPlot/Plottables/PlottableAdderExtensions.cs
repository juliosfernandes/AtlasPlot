using System;
using AtlasPlot.Icons;

namespace AtlasPlot
{
    /// <summary>
    /// AtlasPlot's 2D plottables beside ScottPlot's, so that all of them are added the same way:
    /// <c>axes.Plot.Add.Scatter2D(xs, ys)</c> as <c>axes.Plot.Add.Signal(ys)</c>.
    /// </summary>
    public static class PlottableAdderExtensions
    {
        /// <summary>Points (and a line) that can be selected, highlighted and dragged, which those of <c>Add.Scatter</c> cannot, in the palette's next color.</summary>
        public static Plottables.Scatter2D Scatter2D(this ScottPlot.PlottableAdder add, double[] xs, double[] ys)
        {
            if (add == null) throw new ArgumentNullException(nameof(add));
            return Add(add, new Plottables.Scatter2D(xs, ys) { Color = add.GetNextColor() });
        }

        /// <summary>
        /// Points whose markers show a third and a fourth variable: their size (<paramref name="sizeValues"/>, by area) and their
        /// color through a colormap (<paramref name="colorValues"/>). Either can be left out: <c>Add.Scatter2D(xs, ys, colorValues: t)</c>.
        /// </summary>
        public static Plottables.Scatter2D Scatter2D(this ScottPlot.PlottableAdder add, double[] xs, double[] ys, double[] sizeValues = null, double[] colorValues = null)
        {
            if (add == null) throw new ArgumentNullException(nameof(add));
            return Add(add, new Plottables.Scatter2D(xs, ys) { Color = add.GetNextColor(), SizeValues = sizeValues, ColorValues = colorValues });
        }

        /// <summary>The scale of the sizes of <paramref name="scatter"/> (<see cref="Plottables.Scatter2D.SizeValues"/>), in a corner of the axes.</summary>
        public static Plottables.SizeLegend SizeLegend(this ScottPlot.PlottableAdder add, Plottables.Scatter2D scatter)
        {
            return Add(add, new Plottables.SizeLegend(scatter));
        }

        /// <summary>
        /// Contour lines of zs[i, j] over (xs[i], ys[j]), at the given <paramref name="levels"/> or at round values: thick lines
        /// with a label, thin ones between them, and the curve under the mouse highlighted, which those of <c>Add.ContourLines</c> do not have.
        /// </summary>
        public static Plottables.Contour2D Contour2D(this ScottPlot.PlottableAdder add, double[] xs, double[] ys, double[,] zs, double[] levels = null)
        {
            if (add == null) throw new ArgumentNullException(nameof(add));
            var contour = new Plottables.Contour2D(xs, ys, zs, levels);
            // the palette's first color, for when the colormap is taken away: it follows a dark theme
            contour.MajorLineStyle.Color = contour.MinorLineStyle.Color = add.Palette.GetColor(0);
            return Add(add, contour);
        }

        /// <summary>A button at a place of the data, showing <paramref name="text"/>.</summary>
        public static Plottables.Button2D Button2D(this ScottPlot.PlottableAdder add, string text, double x, double y)
        {
            return Add(add, new Plottables.Button2D(text, x, y));
        }

        /// <summary>A button at a place of the data, showing <paramref name="icon"/> (and <paramref name="text"/>, if given).</summary>
        public static Plottables.Button2D Button2D(this ScottPlot.PlottableAdder add, IconSource icon, double x, double y, string text = "")
        {
            return Add(add, new Plottables.Button2D(icon, x, y, text));
        }

        private static T Add<T>(ScottPlot.PlottableAdder add, T plottable) where T : ScottPlot.IPlottable
        {
            if (add == null) throw new ArgumentNullException(nameof(add));
            lock (add.Plot.Sync) add.Plottable(plottable);   // a frame may be being drawn on another thread
            return plottable;
        }
    }
}
