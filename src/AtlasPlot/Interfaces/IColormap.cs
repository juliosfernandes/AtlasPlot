namespace AtlasPlot
{
    /// <summary>A colormap: a color for each fraction from 0 to 1, for surfaces, heatmaps and colorbars.</summary>
    public interface IColormap
    {
        /// <summary>The colormap's name, such as "Viridis".</summary>
        string Name { get; }

        /// <summary>Color for a normalized value in [0, 1] (values outside are clamped).</summary>
        Color GetColor(double fraction);
    }
}
