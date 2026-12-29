using System;
using AtlasPlot.Animations;
using AtlasPlot.Skia;
using SkiaSharp;

namespace AtlasPlot.OpenGL
{
    /// <summary>
    /// Draws the frames of a video export on the GPU: the 3D axes with OpenGL, the rest with Skia, composited into an
    /// offscreen framebuffer and read back in the encoder's byte order. A control that draws with OpenGL gives one to
    /// its figure host; it is created, used and disposed on the export's drawing thread, which makes the context
    /// current there (the control does not draw while it exports).
    /// </summary>
    public sealed class GlExportRenderer : IExportFrameRenderer
    {
        private readonly Figure figure;
        private readonly int width, height;
        private readonly Action releaseContext;
        private readonly GlFigureRenderer renderer;
        private readonly GlFramebuffer framebuffer;

        /// <summary>
        /// A renderer for <paramref name="figure"/> at <paramref name="width"/> × <paramref name="height"/>:
        /// <paramref name="makeCurrent"/> makes the OpenGL context current on this thread, <paramref name="releaseContext"/>
        /// releases it when done, <paramref name="getProcAddress"/> gives its functions.
        /// </summary>
        public GlExportRenderer(Figure figure, int width, int height, Action makeCurrent, Action releaseContext,
                                Func<string, IntPtr> getProcAddress, GlProfile profile = GlProfile.Core33)
        {
            if (figure == null) throw new ArgumentNullException(nameof(figure));
            this.figure = figure;
            this.width = width;
            this.height = height;
            this.releaseContext = releaseContext;
            if (makeCurrent != null) makeCurrent();
            try
            {
                if (!GL.IsLoaded && getProcAddress != null) GL.Load(getProcAddress);
                renderer = new GlFigureRenderer(getProcAddress, profile)
                {
                    RenderOptions = new SkiaRenderOptions { Export = ExportOptions.Exporting(new ExportOptions { Supersampling = 1 }) },
                };
                framebuffer = new GlFramebuffer(0);
                framebuffer.Begin(width, height);   // fails here, not in the middle of the export, if the driver cannot
                GL.BindFramebuffer(GL.Framebuffer, 0);
            }
            catch
            {
                if (renderer != null) renderer.Dispose();
                if (framebuffer != null) framebuffer.Dispose();
                if (releaseContext != null) releaseContext();
                throw;
            }
        }

        string IExportFrameRenderer.Name { get { return "OpenGL"; } }

        void IExportFrameRenderer.Render(byte[] pixels, SKColorType format)
        {
            framebuffer.Begin(width, height);
            System.Threading.Interlocked.Increment(ref figure.Saving);
            try { using (Figure.DrawingForExport()) renderer.Render(figure, width, height, framebuffer.Id); }
            finally { System.Threading.Interlocked.Decrement(ref figure.Saving); }
            framebuffer.Read(pixels, null, format == SKColorType.Bgra8888);
            // the frame is opaque, as the Skia path's
            if (figure.Background.A < 255)
                for (int i = 3; i < width * height * 4; i += 4) pixels[i] = 255;
        }

        /// <summary>Frees the GPU objects and releases the context.</summary>
        public void Dispose()
        {
            try
            {
                renderer.Dispose();
                framebuffer.Dispose();
            }
            finally
            {
                if (releaseContext != null) releaseContext();
            }
        }
    }
}
