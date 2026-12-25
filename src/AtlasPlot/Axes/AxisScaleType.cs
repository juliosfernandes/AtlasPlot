namespace AtlasPlot
{
    /// <summary>How an axis spreads its values, in 2D (<see cref="Axes2D.XScale"/>) and in 3D (<see cref="Plot3D.IAxis3D.Scale"/>).</summary>
    public enum AxisScaleType
    {
        /// <summary>Equal steps are equally long.</summary>
        Linear,

        /// <summary>Equal ratios are equally long: each power of ten takes the same room. Values of zero or less are not drawn.</summary>
        Log10,
    }
}
