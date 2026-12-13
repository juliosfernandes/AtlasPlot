using System;
using AtlasPlot.Plot3D;
using AtlasPlot.Plot3D.Rendering;

namespace AtlasPlot.OpenGL
{
    /// <summary>
    /// Renders a plot offscreen at any size with the OpenGL context that is current, and returns the pixels: frames
    /// for animation exports, screenshots larger than the window. The plot's backend must be an
    /// <see cref="GlBackend3D"/> of this context. Create, use and dispose it with the same context current.
    /// </summary>
    public sealed class GlFrameCapture : IDisposable
    {
        private readonly GlFramebuffer multisampled;
        private readonly GlFramebuffer resolve = new GlFramebuffer(0);

        /// <param name="samples">MSAA samples of the offscreen drawing (default 8).</param>
        public GlFrameCapture(int samples = 8)
        {
            multisampled = new GlFramebuffer(samples);
        }

        /// <summary>Draws <paramref name="plot"/> at <paramref name="width"/> × <paramref name="height"/>; RGBA, first row at the top.</summary>
        public byte[] Render(Plot plot, int width, int height)
        {
            var rgba = new byte[width * height * 4];
            Render(plot, width, height, rgba);
            return rgba;
        }

        /// <summary>Same as <see cref="Render(Plot, int, int)"/>, into an existing buffer.</summary>
        public void Render(Plot plot, int width, int height, byte[] rgba)
        {
            if (plot == null) throw new ArgumentNullException(nameof(plot));
            multisampled.Begin(width, height);
            plot.Render(width, height);
            multisampled.Read(rgba, resolve);
        }

        /// <summary>Frees the framebuffers (with the context current).</summary>
        public void Dispose()
        {
            multisampled.Dispose();
            resolve.Dispose();
        }
    }
}
