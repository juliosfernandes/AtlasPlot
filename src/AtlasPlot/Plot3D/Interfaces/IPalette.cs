namespace AtlasPlot.Plot3D
{
    /// <summary>A list of distinct colors for categorical data (one color per series).</summary>
    public interface IPalette
    {
        /// <summary>All colors in this palette.</summary>
        Color[] Colors { get; }

        /// <summary>Display name.</summary>
        string Name { get; }

        /// <summary>Additional information, such as the palette's source.</summary>
        string Description { get; }

        /// <summary>The Nth color, wrapping around when N is larger than the number of colors.</summary>
        Color GetColor(int index);
    }
}
