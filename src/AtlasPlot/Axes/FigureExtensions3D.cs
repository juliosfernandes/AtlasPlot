namespace AtlasPlot
{
    /// <summary>Ways to add 3D axes to a figure (in namespace AtlasPlot, so <c>using AtlasPlot;</c> is enough).</summary>
    public static class FigureExtensions3D
    {
        /// <summary>Adds a 3D axes that fills the figure.</summary>
        public static Axes3D AddAxes3D(this Figure figure)
        {
            return figure.Add(new Axes3D(), FigureRect.Full);
        }

        /// <summary>Adds a 3D axes at the given place (a grid cell, a <see cref="FigureRect"/> or an <see cref="InsetRect"/>).</summary>
        public static Axes3D AddAxes3D(this Figure figure, Placement placement)
        {
            return figure.Add(new Axes3D(), placement);
        }
    }
}
