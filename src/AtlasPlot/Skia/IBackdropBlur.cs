using System.Collections.Generic;
using SkiaSharp;

namespace AtlasPlot.Skia
{
    /// <summary>
    /// An element drawn over a blurred copy of what lies below it (frosted glass): the Skia backend draws that copy in
    /// <see cref="BackdropShapes"/> before the element draws itself (usually a translucent fill on top).
    /// </summary>
    internal interface IBackdropBlur
    {
        /// <summary>Blur of what lies below, in pixels (0: none).</summary>
        float BackdropBlur { get; }

        /// <summary>Where the blurred copy goes, in figure pixels.</summary>
        IEnumerable<SKRoundRect> BackdropShapes { get; }
    }
}
