namespace AtlasPlot.Plot3D
{
    /// <summary>
    /// Plottables that may be translucent. Transparent plottables are drawn after the opaque ones,
    /// sorted back-to-front, with depth writes disabled.
    /// </summary>
    public interface ITransparent
    {
        bool IsTransparent { get; }
    }
}
