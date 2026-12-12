namespace AtlasPlot
{
    /// <summary>Ways to add 2D and polar axes to a figure (in namespace AtlasPlot, so <c>using AtlasPlot;</c> is enough).</summary>
    public static class FigureExtensions2D
    {
        /// <summary>Adds a 2D axes that fills the figure.</summary>
        public static Axes2D AddAxes2D(this Figure figure)
        {
            return figure.Add(new Axes2D(), FigureRect.Full);
        }

        /// <summary>Adds a 2D axes at the given place: a grid cell (<c>grid[0, 1]</c>), a <see cref="FigureRect"/> or an <see cref="InsetRect"/>.</summary>
        public static Axes2D AddAxes2D(this Figure figure, Placement placement)
        {
            return figure.Add(new Axes2D(), placement);
        }

        /// <summary>
        /// Adds a 2D axes inside <paramref name="parent"/>, as fractions of its rectangle (0 to 1, from its top-left
        /// corner), drawn over it (matplotlib's <c>ax.inset_axes</c>).
        /// </summary>
        public static Axes2D AddInset2D(this Figure figure, Axes parent, double x, double y, double width, double height)
        {
            return figure.Add(new Axes2D(), new InsetRect(parent, x, y, width, height));
        }

        /// <summary>Adds a polar axes that fills the figure.</summary>
        public static AxesPolar AddAxesPolar(this Figure figure)
        {
            return figure.Add(new AxesPolar(), FigureRect.Full);
        }

        /// <summary>Adds a polar axes at the given place (a grid cell, a <see cref="FigureRect"/> or an <see cref="InsetRect"/>).</summary>
        public static AxesPolar AddAxesPolar(this Figure figure, Placement placement)
        {
            return figure.Add(new AxesPolar(), placement);
        }

        /// <summary>Creates a grid of 2D axes (matplotlib's <c>plt.subplots(rows, columns)</c>), returned as [row, column].</summary>
        public static Axes2D[,] Subplots2D(this Figure figure, int rows, int columns)
        {
            return figure.Subplots(rows, columns, () => new Axes2D());
        }

        /// <summary>
        /// Creates a grid of 2D axes whose X limits (<paramref name="shareX"/>) and/or Y limits (<paramref name="shareY"/>)
        /// are shared by all of them, like matplotlib's <c>plt.subplots(rows, columns, sharex=True)</c>.
        /// </summary>
        public static Axes2D[,] Subplots2D(this Figure figure, int rows, int columns, bool shareX, bool shareY = false)
        {
            Axes2D[,] axes = figure.Subplots2D(rows, columns);
            foreach (Axes2D a in axes)
            {
                if (shareX && a != axes[0, 0]) axes[0, 0].ShareX(a);
                if (shareY && a != axes[0, 0]) axes[0, 0].ShareY(a);
            }
            return axes;
        }
    }
}
