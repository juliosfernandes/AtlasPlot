using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace AtlasPlot.OpenGL
{
    /// <summary>
    /// Where the time of <see cref="GlFigureRenderer.Render(Figure, int, int, int)"/> goes, for benchmarks: set <see cref="Current"/> and the
    /// renderer and <see cref="GlBackend3D"/> add up their stages into it, frame after frame. Each profiled frame ends
    /// with glFinish, so the GPU's work is counted apart from the CPU's (and no longer overlaps it). Not for
    /// production use: single-threaded, and the renderer does none of this while <see cref="Current"/> is null.
    /// </summary>
    internal sealed class GlFrameProfile
    {
        /// <summary>The profile the renderer adds to; null (the default) turns timing off.</summary>
        internal static GlFrameProfile Current { get; set; }

        public int Frames;
        /// <summary>CPU milliseconds, summed over the frames.</summary>
        public double Total, Layout, Axes3D, Backend, Sort, MeshUpload, Skia, TextureUpload, Finish, Gpu;
        /// <summary>Counts summed over the frames.</summary>
        public long DrawCalls, UniformCalls, MeshUploads;
        /// <summary>False where the context has no GL_TIME_ELAPSED query (ES): <see cref="Gpu"/> stays 0.</summary>
        public bool HasGpuTimer;

        internal static long Now() { return Stopwatch.GetTimestamp(); }

        internal static double Since(long start) { return (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency; }

        /// <summary>The averages per frame, one stage per line.</summary>
        public string Report(string indent = "  ")
        {
            if (Frames == 0) return indent + "no frame drawn";
            double n = Frames;
            double driver = Backend - Sort - MeshUpload;
            double core3D = Axes3D - Backend;
            double compose = Total - Layout - Axes3D - Skia - TextureUpload;
            var s = new StringBuilder();
            Action<string, double, string> line = (name, ms, note) =>
                s.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0}{1,-34}{2,8:F2} ms{3}", indent, name, ms / n, note));
            line("CPU, whole Render", Total, "");
            line("  layout of the figure", Layout, "");
            line("  3D: scene from the core", core3D, "  (plottables, ticks, labels; no GL)");
            line("  3D: GL backend, issuing commands", driver, string.Format(CultureInfo.InvariantCulture,
                "  ({0:F0} draw calls, {1:F0} uniforms per frame)", DrawCalls / n, UniformCalls / n));
            line("  3D: sorting transparent triangles", Sort, "");
            line("  3D: uploading changed meshes", MeshUpload, string.Format(CultureInfo.InvariantCulture, "  ({0:F1} per frame)", MeshUploads / n));
            line("  2D layers drawn by Skia", Skia, "");
            line("  2D layers uploaded as textures", TextureUpload, "");
            line("  composition and the rest", compose, "");
            line("GPU, whole frame", Gpu, HasGpuTimer ? "  (GL_TIME_ELAPSED)" : "  (no timer query on this context)");
            line("CPU waiting in glFinish", Finish, "  (GPU work left when the CPU was done)");
            return s.ToString();
        }
    }
}
