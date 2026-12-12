namespace AtlasPlot
{
    /// <summary>
    /// A figure: what a control displays. It holds any number of axes (2D, 3D, polar, ...), their layout and z-order,
    /// and the theme, input and commands they share, after matplotlib's Figure.
    /// </summary>
    /// <remarks>Skeleton: the figure model (axes, layout, input) comes in the next step.</remarks>
    public class Figure
    {
        /// <summary>Text shown by tools and window titles.</summary>
        public string Title { get; set; } = "";
    }
}
