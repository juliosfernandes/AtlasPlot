namespace AtlasPlot.Plot3D
{
    /// <summary>
    /// Plottables that may be translucent. Transparent plottables are drawn after the opaque ones,
    /// sorted back-to-front, with depth writes disabled.
    /// </summary>
    public interface ITransparent
    {
        /// <summary>True if the plottable is drawn translucent (it is then drawn after the opaque ones).</summary>
        bool IsTransparent { get; }
    }
}
