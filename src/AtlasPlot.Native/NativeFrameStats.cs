using System.Diagnostics;
using System.Globalization;

namespace AtlasPlot.Native
{
    /// <summary>
    /// Where a <see cref="FigureForm"/>'s time goes, added up since the last <see cref="Reset"/>: to find what makes a
    /// window slow on a given machine (a resize, an animation).
    /// </summary>
    public sealed class NativeFrameStats
    {
        /// <summary>Size changes of the window (WM_SIZE).</summary>
        public int Sizes { get; internal set; }

        /// <summary>Paint requests handled (WM_PAINT, of the window and its OpenGL surface).</summary>
        public int Paints { get; internal set; }

        /// <summary>Frames drawn.</summary>
        public int Frames { get; internal set; }

        /// <summary>Milliseconds laying the figure out for a new size (the window's part of a resize).</summary>
        public double ResizeMs { get; internal set; }

        /// <summary>Milliseconds preparing frames (animations, layout).</summary>
        public double PrepareMs { get; internal set; }

        /// <summary>Milliseconds drawing frames (Skia, or the OpenGL renderer with its Skia layers).</summary>
        public double DrawMs { get; internal set; }

        /// <summary>Milliseconds showing frames: the copy to the window (Skia) or the buffer swap (OpenGL).</summary>
        public double PresentMs { get; internal set; }

        /// <summary>The time of each frame (prepare, draw, present), in milliseconds, in order (the last 10000).</summary>
        public System.Collections.Generic.List<double> FrameTimes { get; } = new System.Collections.Generic.List<double>();

        internal void AddFrame(double ms)
        {
            if (FrameTimes.Count >= 10000) FrameTimes.RemoveAt(0);
            FrameTimes.Add(ms);
        }

        /// <summary>Starts counting again.</summary>
        public void Reset()
        {
            Sizes = Paints = Frames = 0;
            ResizeMs = PrepareMs = DrawMs = PresentMs = 0;
            FrameTimes.Clear();
        }

        /// <inheritdoc/>
        public override string ToString()
        {
            double f = System.Math.Max(1, Frames);
            return string.Format(CultureInfo.InvariantCulture,
                "{0} sizes, {1} paints, {2} frames; per frame: prepare {3:0.0} ms, draw {4:0.0} ms, present {5:0.0} ms; resize layout {6:0.0} ms in all",
                Sizes, Paints, Frames, PrepareMs / f, DrawMs / f, PresentMs / f, ResizeMs);
        }

        internal static double Ms(long start) { return (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency; }
    }
}
