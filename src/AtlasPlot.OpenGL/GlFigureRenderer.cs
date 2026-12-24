using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using AtlasPlot.Plot3D;
using AtlasPlot.Skia;
using SkiaSharp;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.OpenGL
{
    /// <summary>
    /// Draws a whole figure with the OpenGL context that is current: every <see cref="Axes3D"/> on the GPU with
    /// <see cref="GlBackend3D"/>, everything else (2D axes, controls, overlays, the title) with Skia into layers that are
    /// uploaded as textures. Layers and 3D axes are composited in the figure's z-order, so a 2D inset over a 3D axes
    /// or a 3D inset over a 2D axes come out as on the Skia path. Create, use and dispose it with the same context current.
    /// </summary>
    public sealed class GlFigureRenderer : IDisposable
    {
        private readonly Func<string, IntPtr> getProcAddress;
        private readonly Dictionary<Axes3D, AxesTarget> axesTargets = new Dictionary<Axes3D, AxesTarget>();
        private readonly List<int> layerTextures = new List<int>();
        private ShaderProgram composite;
        private int vertexArray, vertexBuffer;
        private byte[] layerPixels;

        /// <summary>
        /// A renderer for the current context. <paramref name="getProcAddress"/> gives the context's OpenGL functions
        /// (not needed when they are already loaded).
        /// </summary>
        public GlFigureRenderer(Func<string, IntPtr> getProcAddress = null, GlProfile profile = GlProfile.Core33)
        {
            this.getProcAddress = getProcAddress;
            Profile = profile;
            Backend3D = new GlBackend3D(getProcAddress, profile);
        }

        /// <summary>
        /// Options of the Skia layers (null: as on screen). With <see cref="SkiaRenderOptions.Export"/> set, the
        /// elements that are not exported (<see cref="FigureElement.IsExported"/>) are left out, 3D axes included.
        /// </summary>
        public SkiaRenderOptions RenderOptions { get; set; }

        /// <summary>The OpenGL flavor of the context.</summary>
        public GlProfile Profile { get; private set; }

        /// <summary>The backend that draws the 3D axes (its settings apply to all of them).</summary>
        public GlBackend3D Backend3D { get; private set; }

        /// <summary>Multisampling of the 3D axes (default 4; 0 for none).</summary>
        public int Samples { get; set; } = 4;

        /// <summary>
        /// Device pixels per figure pixel (default 1). The figure is laid out in figure pixels (<c>width</c> ×
        /// <c>height</c> of <see cref="Render"/>, the size of text and lines), and drawn into a framebuffer that many
        /// times larger: a phone screen (window.devicePixelRatio 2 to 3) shows it sharp, with the 3D axes multisampled
        /// at the full resolution.
        /// </summary>
        public float PixelScale { get; set; } = 1;

        /// <summary>
        /// Device pixels per figure pixel of the Skia layers (the parts of the figure that are not 3D axes), drawn on
        /// the CPU and uploaded every frame: lower than <see cref="PixelScale"/> to save time on large screens
        /// (0, the default: the same as <see cref="PixelScale"/>).
        /// </summary>
        public float LayerScale { get; set; }

        /// <summary>Number of Skia layers drawn in the last frame (the parts of the figure between 3D axes).</summary>
        public int LastLayerCount { get; private set; }

        /// <summary>
        /// Draws <paramref name="figure"/> at <paramref name="width"/> × <paramref name="height"/> figure pixels into
        /// <paramref name="targetFramebuffer"/> (0: the window), whose size is that times <see cref="PixelScale"/>.
        /// </summary>
        public void Render(Figure figure, int width, int height, int targetFramebuffer = 0)
        {
            if (figure == null) throw new ArgumentNullException(nameof(figure));
            if (width < 1 || height < 1) return;
            EnsureLoaded();
            GlFrameProfile profile = GlFrameProfile.Current;
            long frameStart = 0, drawCalls = GL.DrawCalls, uniformCalls = GL.UniformCalls;
            if (profile != null) frameStart = BeginProfile(profile);
            IReadOnlyList<ElementLayout> layout = figure.Layout(width, height);
            if (RenderOptions != null && RenderOptions.Export)
            {
                // an image or a video: what is not exported is left out (a player bar)
                var exported = new List<ElementLayout>();
                foreach (ElementLayout item in layout) if (item.Element.IsExportedWithContainers) exported.Add(item);
                layout = exported;
            }
            if (figure.PopupArea != null)
            {
                // the popups are in windows of their own: no layer for them
                var inside = new List<ElementLayout>();
                foreach (ElementLayout item in layout) if (!figure.ShowsOutside(item.Element)) inside.Add(item);
                layout = inside;
            }
            if (profile != null) profile.Layout += GlFrameProfile.Since(frameStart);

            // 3D axes first, each into its own framebuffer (they bind their own framebuffers and state)
            var used = new HashSet<Axes3D>();
            foreach (ElementLayout item in layout)
            {
                var axes = item.Element as Axes3D;
                if (axes == null) continue;
                PixelRect r = Whole(item.Rect, width, height);
                if (r.Width < 1 || r.Height < 1) continue;
                PixelRect visible = Snap(Intersect(item.Rect, item.Clip), width, height);
                if (visible.Width < 1 || visible.Height < 1) continue;   // scrolled away: not drawn
                AxesTarget target;
                if (!axesTargets.TryGetValue(axes, out target)) axesTargets[axes] = target = new AxesTarget(Samples);
                long start = GlFrameProfile.Now();
                target.Draw(axes, Backend3D, (int)r.Width, (int)r.Height, Scale);
                if (profile != null) profile.Axes3D += GlFrameProfile.Since(start);
                used.Add(axes);
            }
            foreach (Axes3D gone in new List<Axes3D>(axesTargets.Keys))
                if (!used.Contains(gone)) { axesTargets[gone].Dispose(); axesTargets.Remove(gone); }

            // then the composition, back to front
            GL.BindFramebuffer(GL.Framebuffer, targetFramebuffer);
            GL.Viewport(0, 0, Device(width, Scale), Device(height, Scale));
            GL.Disable(EnableCap.DepthTest);
            GL.Disable(EnableCap.ScissorTest);
            GL.DepthMask(true);
            Vector4 bg = figure.Background.ToVector4();
            GL.ClearColor(bg.X * bg.W, bg.Y * bg.W, bg.Z * bg.W, bg.W);
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);   // premultiplied colors

            var run = new List<ElementLayout>();
            bool title = !string.IsNullOrEmpty(figure.Title);
            int layer = 0;
            foreach (ElementLayout item in layout)
            {
                var axes = item.Element as Axes3D;
                if (axes == null) { run.Add(item); continue; }
                if (run.Count > 0 || title) DrawLayer(figure, width, height, run, title, layer++);
                run.Clear();
                title = false;
                AxesTarget target;
                if (axesTargets.TryGetValue(axes, out target))
                {
                    // whole, and cut to what can be seen of it: the figure and the viewport of the containers it is in
                    PixelRect seen = Snap(Intersect(item.Rect, item.Clip), width, height);
                    if (seen.Width < 1 || seen.Height < 1) continue;
                    GL.Enable(EnableCap.ScissorTest);
                    GL.Scissor((int)Math.Round(seen.Left * Scale), (int)Math.Round((height - seen.Bottom) * Scale),
                        (int)Math.Round(seen.Width * Scale), (int)Math.Round(seen.Height * Scale));
                    DrawQuad(target.Texture, Whole(item.Rect, width, height), width, height, true);
                    GL.Disable(EnableCap.ScissorTest);
                }
            }
            if (run.Count > 0 || title) DrawLayer(figure, width, height, run, title, layer++);
            LastLayerCount = layer;
            GL.BindVertexArray(0);
            GL.UseProgram(0);
            if (profile != null) EndProfile(profile, frameStart, drawCalls, uniformCalls);
        }

        private int timerQuery;
        private bool timerFailed;

        private long BeginProfile(GlFrameProfile profile)
        {
            GL.Finish();   // the previous frame's GPU work is not this one's
            profile.HasGpuTimer = GL.HasTimerQuery && !timerFailed;
            if (profile.HasGpuTimer)
            {
                if (timerQuery == 0) timerQuery = GL.GenQuery();
                GL.BeginTimeElapsed(timerQuery);
                if (GL.GetError() != 0) { timerFailed = true; profile.HasGpuTimer = false; }
            }
            return GlFrameProfile.Now();
        }

        private void EndProfile(GlFrameProfile profile, long frameStart, long drawCalls, long uniformCalls)
        {
            profile.Total += GlFrameProfile.Since(frameStart);
            if (profile.HasGpuTimer) GL.EndTimeElapsed();
            long start = GlFrameProfile.Now();
            GL.Finish();
            profile.Finish += GlFrameProfile.Since(start);
            if (profile.HasGpuTimer) profile.Gpu += GL.QueryResult(timerQuery) / 1e6;
            profile.DrawCalls += GL.DrawCalls - drawCalls;
            profile.UniformCalls += GL.UniformCalls - uniformCalls;
            profile.Frames++;
        }

        // the elements between two 3D axes (and the title), drawn by Skia into a transparent layer, shown as a texture
        private void DrawLayer(Figure figure, int width, int height, List<ElementLayout> elements, bool title, int index)
        {
            // the layer at its own resolution (LayerScale), drawn in figure pixels
            float scale = LayerScale > 0 ? LayerScale : Scale;
            int lw = Device(width, scale), lh = Device(height, scale);
            var info = new SKImageInfo(lw, lh, SKColorType.Rgba8888, SKAlphaType.Premul);
            // kept, with room to grow: a window being resized would otherwise allocate a large array at each size
            if (layerPixels == null || layerPixels.Length < lw * lh * 4) layerPixels = new byte[lw * lh * 4 + lw * lh];
            GCHandle pin = GCHandle.Alloc(layerPixels, GCHandleType.Pinned);
            try
            {
                using (SKSurface surface = SKSurface.Create(info, pin.AddrOfPinnedObject(), lw * 4))
                {
                    long start = GlFrameProfile.Now();
                    surface.Canvas.Clear(SKColors.Transparent);
                    surface.Canvas.Scale((float)lw / width, (float)lh / height);
                    SkiaBackend.RenderElements(figure, surface.Canvas, width, height, elements, title, RenderOptions);
                    surface.Canvas.Flush();
                    if (GlFrameProfile.Current != null) GlFrameProfile.Current.Skia += GlFrameProfile.Since(start);
                }
                while (layerTextures.Count <= index) layerTextures.Add(NewTexture(true));
                GL.BindTexture(TextureTarget.Texture2D, layerTextures[index]);
                long upload = GlFrameProfile.Now();
                GL.PixelStore(PixelStoreParameter.UnpackAlignment, 4);
                GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba, lw, lh, 0, PixelFormat.Rgba,
                              PixelType.UnsignedByte, pin.AddrOfPinnedObject());
                if (GlFrameProfile.Current != null) GlFrameProfile.Current.TextureUpload += GlFrameProfile.Since(upload);
            }
            finally { pin.Free(); }
            DrawQuad(layerTextures[index], PrimitiveExtensions.Edges(0, 0, width, height), width, height, false);
        }

        // a textured rectangle in figure pixels; GL framebuffer textures have their first row at the bottom
        private void DrawQuad(int texture, PixelRect r, int width, int height, bool bottomUp)
        {
            float v0 = bottomUp ? 1 : 0, v1 = bottomUp ? 0 : 1;
            float[] vertices =
            {
                r.Left, r.Top, 0, v0,   r.Right, r.Top, 1, v0,   r.Right, r.Bottom, 1, v1,
                r.Left, r.Top, 0, v0,   r.Right, r.Bottom, 1, v1,   r.Left, r.Bottom, 0, v1,
            };
            composite.Use();
            composite.Set("uSize", new System.Numerics.Vector2(width, height));
            composite.Set("uTexture", 0);
            GL.ActiveTexture(TextureUnit.Texture0);
            GL.BindTexture(TextureTarget.Texture2D, texture);
            GL.BindVertexArray(vertexArray);
            GL.BindBuffer(BufferTarget.ArrayBuffer, vertexBuffer);
            GL.BufferData(BufferTarget.ArrayBuffer, (IntPtr)(vertices.Length * 4), vertices, BufferUsageHint.StreamDraw);
            GL.DrawArrays(PrimitiveType.Triangles, 0, 6);
            GL.BindTexture(TextureTarget.Texture2D, 0);
        }

        private void EnsureLoaded()
        {
            if (!GL.IsLoaded)
            {
                if (getProcAddress == null) throw new InvalidOperationException("OpenGL functions are not loaded: pass getProcAddress or call GL.Load first.");
                GL.Load(getProcAddress);
            }
            if (composite != null) return;
            composite = new ShaderProgram("Composite", GlShaders.For(Profile, CompositeVertex), GlShaders.For(Profile, CompositeFragment));
            vertexArray = GL.GenVertexArray();
            vertexBuffer = GL.GenBuffer();
            GL.BindVertexArray(vertexArray);
            GL.BindBuffer(BufferTarget.ArrayBuffer, vertexBuffer);
            GL.EnableVertexAttribArray(0);
            GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 16, IntPtr.Zero);
            GL.EnableVertexAttribArray(1);
            GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 16, (IntPtr)8);
            GL.BindVertexArray(0);
        }

        // a scale of at least a quarter of a pixel; sizes in device pixels
        private float Scale { get { return PixelScale > 0.25f ? PixelScale : 1; } }

        private static int Device(int pixels, float scale) { return Math.Max(1, (int)Math.Round(pixels * scale)); }

        // linear: a texture shown at another size than its own (a layer at LayerScale)
        internal static int NewTexture(bool linear = false)
        {
            int texture = GL.GenTexture();
            GL.BindTexture(TextureTarget.Texture2D, texture);
            int filter = linear ? (int)TextureMagFilter.Linear : (int)TextureMagFilter.Nearest;
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, filter);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, filter);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
            GL.BindTexture(TextureTarget.Texture2D, 0);
            return texture;
        }

        // whole pixels inside the frame, so layers and 3D axes line up pixel for pixel
        // an axes' rectangle in whole pixels, as big as it is (a part may be out of the figure, scrolled in a panel),
        // but never more than twice the figure's size
        private static PixelRect Whole(PixelRect r, int width, int height)
        {
            float left = (float)Math.Round(r.Left), top = (float)Math.Round(r.Top);
            float w = (float)Math.Min(2 * width, Math.Round(r.Right) - left), h = (float)Math.Min(2 * height, Math.Round(r.Bottom) - top);
            return PrimitiveExtensions.Edges(left, top, left + Math.Max(0, w), top + Math.Max(0, h));
        }

        private static PixelRect Intersect(PixelRect a, PixelRect b)
        {
            float left = Math.Max(a.Left, b.Left), right = Math.Min(a.Right, b.Right);
            float top = Math.Max(a.Top, b.Top), bottom = Math.Min(a.Bottom, b.Bottom);
            return PrimitiveExtensions.Edges(left, top, Math.Max(left, right), Math.Max(top, bottom));
        }

        private static PixelRect Snap(PixelRect r, int width, int height)
        {
            float left = (float)Math.Max(0, Math.Round(r.Left)), top = (float)Math.Max(0, Math.Round(r.Top));
            float right = (float)Math.Min(width, Math.Round(r.Right)), bottom = (float)Math.Min(height, Math.Round(r.Bottom));
            return PrimitiveExtensions.Edges(left, top, Math.Max(left, right), Math.Max(top, bottom));
        }

        /// <summary>Frees the GPU resources (with the context current).</summary>
        public void Dispose()
        {
            foreach (AxesTarget target in axesTargets.Values) target.Dispose();
            axesTargets.Clear();
            foreach (int texture in layerTextures) GL.DeleteTexture(texture);
            layerTextures.Clear();
            if (composite != null) composite.Dispose();
            composite = null;
            if (vertexBuffer != 0) GL.DeleteBuffer(vertexBuffer);
            if (vertexArray != 0) GL.DeleteVertexArray(vertexArray);
            vertexBuffer = vertexArray = 0;
            Backend3D.Dispose();
        }

        private const string CompositeVertex = @"#version 330 core
layout(location = 0) in vec2 aPosition;
layout(location = 1) in vec2 aUv;
uniform vec2 uSize;
out vec2 vUv;
void main()
{
    vUv = aUv;
    gl_Position = vec4(aPosition.x / uSize.x * 2.0 - 1.0, 1.0 - aPosition.y / uSize.y * 2.0, 0.0, 1.0);
}";

        private const string CompositeFragment = @"#version 330 core
in vec2 vUv;
uniform sampler2D uTexture;
out vec4 FragColor;
void main() { FragColor = texture(uTexture, vUv); }";

        /// <summary>A 3D axes drawn offscreen: multisampled, then resolved into a texture.</summary>
        private sealed class AxesTarget : IDisposable
        {
            private readonly GlFramebuffer drawing;
            private int resolveFramebuffer, width, height;

            public AxesTarget(int samples) { drawing = new GlFramebuffer(samples); }

            public int Texture { get; private set; }

            // laid out in w × h figure pixels, drawn at scale times that (the backend scales its viewports)
            public void Draw(Axes3D axes, GlBackend3D backend, int w, int h, float scale)
            {
                int dw = Device(w, scale), dh = Device(h, scale);
                backend.PixelScale = (float)dw / w;
                try
                {
                    drawing.Begin(dw, dh);
                    axes.Plot.RenderScreen(backend, w, h);
                    if (axes.AutoZoomOnRender)
                    {
                        // as on the Skia path: the fit needs the size of the frame, then the frame is drawn again
                        axes.Plot.AutoZoom();
                        drawing.Begin(dw, dh);
                        axes.Plot.RenderScreen(backend, w, h);
                    }
                }
                finally { backend.PixelScale = 1; }
                if (Texture == 0 || dw != width || dh != height) Allocate(dw, dh);
                drawing.BlitTo(resolveFramebuffer);
            }

            private void Allocate(int w, int h)
            {
                Release();
                width = w;
                height = h;
                Texture = NewTexture();
                GL.BindTexture(TextureTarget.Texture2D, Texture);
                GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba, w, h, 0, PixelFormat.Rgba, PixelType.UnsignedByte, IntPtr.Zero);
                GL.BindTexture(TextureTarget.Texture2D, 0);
                resolveFramebuffer = GL.GenFramebuffer();
                GL.BindFramebuffer(GL.Framebuffer, resolveFramebuffer);
                GL.FramebufferTexture2D(GL.ColorAttachment0, Texture);
                uint status = GL.CheckFramebufferStatus();
                if (status != GL.FramebufferComplete) throw new InvalidOperationException("resolve framebuffer incomplete (0x" + status.ToString("X") + ")");
            }

            private void Release()
            {
                if (resolveFramebuffer != 0) GL.DeleteFramebuffer(resolveFramebuffer);
                if (Texture != 0) GL.DeleteTexture(Texture);
                resolveFramebuffer = 0;
                Texture = 0;
            }

            public void Dispose()
            {
                Release();
                drawing.Dispose();
            }
        }
    }
}
