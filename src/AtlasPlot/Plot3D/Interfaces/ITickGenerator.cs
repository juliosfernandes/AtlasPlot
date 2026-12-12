namespace AtlasPlot.Plot3D
{
    /// <summary>Computes tick positions and labels for an axis (like ScottPlot's ITickGenerator).</summary>
    public interface ITickGenerator
    {
        /// <summary>Ticks from the last call to <see cref="Regenerate"/>.</summary>
        Tick[] Ticks { get; set; }

        int TargetTickCount { get; set; }

        void Regenerate(CoordinateRange range);
    }
}
