using System.Diagnostics;

namespace AtlasPlot.Animations
{
    /// <summary>Where the time of a video export went, for benchmarks: ticks of <see cref="Stopwatch"/> per stage.</summary>
    internal sealed class ExportStats
    {
        public string Encoder;
        public int Width, Height, Frames;
        public double FrameRate;
        public long Prepare, Render, Read, Encode, Wait, Wall, Bytes;

        private static double Ms(long ticks) { return ticks * 1000.0 / Stopwatch.Frequency; }

        public double TotalMs { get { return Wall > 0 ? Ms(Wall) : Ms(Prepare + Render + Read + Encode); } }

        public override string ToString()
        {
            int n = System.Math.Max(1, Frames);
            return string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0} {1}x{2} {3} frames at {4:0.#} fps: {5:F0} ms in all, {6:F1} ms per frame; drawing thread: animation {7:F1} + drawing and reading {8:F1} + waiting for a buffer {9:F1}; encoding thread: {10:F1}; file {11:F2} MB ({12:F0} kbit/s)",
                Encoder, Width, Height, Frames, FrameRate, TotalMs, TotalMs / n, Ms(Prepare) / n, Ms(Render + Read) / n, Ms(Wait) / n, Ms(Encode) / n,
                Bytes / 1048576.0, Frames > 0 ? Bytes * 8 / 1000.0 / (Frames / FrameRate) : 0);
        }
    }
}
