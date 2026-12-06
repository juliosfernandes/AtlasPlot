using System;

namespace Plot3D.Rendering.OpenGL
{
    /// <summary>
    /// Offscreen multisampled framebuffer (color + depth) the plot is drawn into, then resolved into the host's
    /// framebuffer with a blit. Hosts whose framebuffer has no depth buffer or no MSAA (Avalonia's
    /// OpenGlControlBase, WPF's D3DImage interop) get correct occlusion and anti-aliased edges this way.
    /// Works on OpenGL 3.0+ and OpenGL ES 3.0+. Create, use and dispose it with the same context current.
    /// </summary>
    public sealed class GlFramebuffer : IDisposable
    {
        private int framebuffer, color, depth;
        private int width, height, samples;

        /// <param name="samples">Requested MSAA samples (clamped to GL_MAX_SAMPLES; 0 = no multisampling).</param>
        public GlFramebuffer(int samples = 4)
        {
            RequestedSamples = samples;
        }

        public int RequestedSamples { get; private set; }

        /// <summary>Samples actually allocated (after clamping to what the driver supports).</summary>
        public int Samples { get { return samples; } }

        /// <summary>Binds the framebuffer for drawing, (re)allocating it for this size if needed.</summary>
        public void Begin(int width, int height)
        {
            width = Math.Max(1, width);
            height = Math.Max(1, height);
            if (framebuffer == 0 || width != this.width || height != this.height) Allocate(width, height);
            GL.BindFramebuffer(GL.Framebuffer, framebuffer);
        }

        /// <summary>Resolves (and downsamples) the drawing into <paramref name="target"/> (0 = the default framebuffer).</summary>
        public void BlitTo(int target)
        {
            GL.BindFramebuffer(GL.ReadFramebuffer, framebuffer);
            GL.BindFramebuffer(GL.DrawFramebuffer, target);
            GL.BlitFramebuffer(width, height);
            GL.BindFramebuffer(GL.Framebuffer, target);
        }

        private void Allocate(int w, int h)
        {
            Release();
            width = w;
            height = h;
            samples = Math.Max(0, Math.Min(RequestedSamples, GL.GetInteger(0x8D57)));   // GL_MAX_SAMPLES

            framebuffer = GL.GenFramebuffer();
            GL.BindFramebuffer(GL.Framebuffer, framebuffer);
            color = GL.GenRenderbuffer();
            GL.BindRenderbuffer(color);
            GL.RenderbufferStorageMultisample(samples, GL.Rgba8, w, h);
            GL.FramebufferRenderbuffer(GL.ColorAttachment0, color);
            depth = GL.GenRenderbuffer();
            GL.BindRenderbuffer(depth);
            GL.RenderbufferStorageMultisample(samples, GL.DepthComponent24, w, h);
            GL.FramebufferRenderbuffer(GL.DepthAttachment, depth);
            GL.BindRenderbuffer(0);
            uint status = GL.CheckFramebufferStatus();
            if (status != GL.FramebufferComplete)
            {
                Release();
                throw new InvalidOperationException("offscreen framebuffer incomplete (status 0x" + status.ToString("X") + ")");
            }
        }

        private void Release()
        {
            if (depth != 0) { GL.DeleteRenderbuffer(depth); depth = 0; }
            if (color != 0) { GL.DeleteRenderbuffer(color); color = 0; }
            if (framebuffer != 0) { GL.DeleteFramebuffer(framebuffer); framebuffer = 0; }
        }

        public void Dispose() { Release(); }
    }
}
