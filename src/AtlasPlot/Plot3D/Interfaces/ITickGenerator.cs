using CoordinateRange = ScottPlot.CoordinateRange;
using Tick = ScottPlot.Tick;

namespace AtlasPlot.Plot3D
{
    /// <summary>Computes tick positions and labels for an axis (like ScottPlot's ITickGenerator).</summary>
    public interface ITickGenerator
    {
        /// <summary>Ticks from the last call to <see cref="Regenerate"/>.</summary>
        Tick[] Ticks { get; set; }

        /// <summary>About how many major ticks to make.</summary>
        int TargetTickCount { get; set; }

        /// <summary>Makes the ticks for <paramref name="range"/>.</summary>
        void Regenerate(CoordinateRange range);
    }
}
