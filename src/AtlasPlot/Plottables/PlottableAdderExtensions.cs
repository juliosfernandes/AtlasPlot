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
