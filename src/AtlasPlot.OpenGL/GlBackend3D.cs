using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AtlasPlot.Plot3D;
using AtlasPlot.Plot3D.Rendering;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelSize = ScottPlot.PixelSize;
using Alignment = ScottPlot.Alignment;
using MarkerShape = ScottPlot.MarkerShape;

namespace AtlasPlot.OpenGL
{
    /// <summary>
    /// Interactive GPU backend (OpenGL 3.3 core). Each <see cref="MeshData"/> is compiled once into a VAO/VBO
    /// and re-uploaded only when its <see cref="MeshData.Version"/> changes, so camera moves cost only a
    /// uniform update per draw. All methods must be called with the GL context current.
    /// </summary>
    public sealed class GlBackend3D : IRenderBackend
    {
        private readonly Dictionary<MeshData, GlMesh> meshes = new Dictionary<MeshData, GlMesh>();
        private readonly GlLabelRenderer labels = new GlLabelRenderer();
        private ShaderProgram meshShader;
        private ShaderProgram textShader;
        private ShaderProgram strokeShader;
        private readonly GlStrokeBatch strokes = new GlStrokeBatch();
        private readonly Dictionary<MeshData, GlStrokeMesh> lineQuads = new Dictionary<MeshData, GlStrokeMesh>();
        private readonly Dictionary<MeshData, GlStrokeMesh> pointQuads = new Dictionary<MeshData, GlStrokeMesh>();
        private PixelSize size;
        private int viewportWidth, viewportHeight;
        private long frame;

        private readonly Func<string, IntPtr> getProcAddress;

        /// <summary>
        /// Backend for a context created by the host. <paramref name="getProcAddress"/> returns OpenGL function
        /// pointers of that context (wglGetProcAddress + opengl32 fallback, glXGetProcAddress, eglGetProcAddress...);
        /// functions are loaded on the first frame, with the context current. Null: <see cref="GL.Load"/> was already
        /// called by the host.
        /// </summary>
        /// <param name="getProcAddress">See above.</param>
        /// <param name="profile">Desktop GL 3.3 core (default) or OpenGL ES 3.0 / WebGL2.</param>
        public GlBackend3D(Func<string, IntPtr> getProcAddress = null, GlProfile profile = GlProfile.Core33)
        {
            this.getProcAddress = getProcAddress;
            Profile = profile;
        }

        /// <summary>Shading language and feature set (fixed at construction).</summary>
        public GlProfile Profile { get; private set; }

        /// <summary>
        /// The shader sources the backend compiles for a profile, by file-like name ("mesh.vert", "text.frag"...):
        /// for validation with external tools (CI runs glslangValidator on both profiles) and debugging.
        /// </summary>
        public static IDictionary<string, string> GetShaderSources(GlProfile profile)
        {
            return new Dictionary<string, string>
            {
                { "mesh.vert", GlShaders.For(profile, GlShaders.MeshVertex) },
                { "mesh.frag", GlShaders.For(profile, GlShaders.MeshFragment) },
                { "stroke.vert", GlShaders.For(profile, GlShaders.StrokeVertex) },
                { "stroke.frag", GlShaders.For(profile, GlShaders.StrokeFragment) },
                { "text.vert", GlShaders.For(profile, GlShaders.TextVertex) },
                { "text.frag", GlShaders.For(profile, GlShaders.TextFragment) },
            };
        }

        /// <inheritdoc/>
        public string Name { get { return "OpenGL"; } }
        /// <inheritdoc/>
        public bool IsInteractive { get { return true; } }

        /// <summary>Meshes not drawn for this many frames are freed (they are re-uploaded if drawn again).</summary>
        public int EvictAfterFrames { get; set; } = 600;

        /// <summary>Number of meshes currently held on the GPU.</summary>
        public int CachedMeshCount { get { return meshes.Count + lineQuads.Count + pointQuads.Count; } }

        /// <summary>Number of uploads since creation; stays constant while only the camera moves.</summary>
        public int UploadCount { get; private set; }

        /// <summary>
        /// Re-sorts the triangles of transparent meshes (<see cref="DepthMode.ReadOnly"/>) back-to-front every frame,
        /// so a translucent surface blends correctly with itself. Only an index buffer is uploaded per frame.
        /// </summary>
        public bool SortTransparentTriangles { get; set; } = true;

        /// <summary>Meshes with more triangles than this are drawn unsorted (sorting cost grows as n·log n).</summary>
        public int MaxSortedTriangles { get; set; } = 500000;

        /// <summary>
        /// How far a fill drawn under edges or markers is pushed back, in pixels of its own depth slope (the factor of
        /// glPolygonOffset). Edges are drawn as screen-space quads half their width plus one pixel wide on each side of
        /// the true edge; on a slanted face the surface beside the edge is nearer than the quad, so a small offset
        /// hides part of the line. The default covers lines up to about 6 px wide.
        /// </summary>
        public float PushBackFactor { get; set; } = 4f;

        /// <summary>Smooths lines when the context has no multisampling (MSAA already anti-aliases lines).</summary>
        public bool SmoothLines { get; set; } = true;

        /// <summary>
        /// Draws lines and markers as screen-space quads (any width, round caps, markers clipped per pixel instead
        /// of vanishing when their center leaves the view). False: GL_LINES / point sprites, as before.
        /// </summary>
        public bool ScreenSpaceStrokes { get; set; } = true;

        /// <summary>
        /// Device pixels per pixel of the frame (default 1): the viewports are this much larger than the pixels the
        /// plot is laid out in, so the same picture is drawn at a higher resolution (a phone's devicePixelRatio).
        /// The framebuffer must have that size. Set by <see cref="GlFigureRenderer.PixelScale"/>.
        /// </summary>
        public float PixelScale { get; set; } = 1;

        private int Device(int pixels) { return (int)Math.Round(pixels * PixelScale); }

        /// <inheritdoc/>
        public void BeginFrame(PixelSize canvasSize)
        {
            GlFrameProfile profile = GlFrameProfile.Current;
            if (profile == null) { BeginFrameCore(canvasSize); return; }
            long start = GlFrameProfile.Now();
            BeginFrameCore(canvasSize);
            profile.Backend += GlFrameProfile.Since(start);
        }

        private void BeginFrameCore(PixelSize canvasSize)
        {
            strokes.BeginFrame();
            size = canvasSize;
            frame++;
            zOrder = 0;
            EvictStaleMeshes();

            if (!GL.IsLoaded)
            {
                if (getProcAddress == null)
                    throw new InvalidOperationException("OpenGL functions are not loaded: pass getProcAddress to GlBackend3D or call GL.Load first.");
                GL.Load(getProcAddress);
            }

            if (meshShader == null)
            {
                meshShader = new ShaderProgram("Mesh", GlShaders.For(Profile, GlShaders.MeshVertex), GlShaders.For(Profile, GlShaders.MeshFragment));
                textShader = new ShaderProgram("Text", GlShaders.For(Profile, GlShaders.TextVertex), GlShaders.For(Profile, GlShaders.TextFragment));
                strokeShader = new ShaderProgram("Stroke", GlShaders.For(Profile, GlShaders.StrokeVertex), GlShaders.For(Profile, GlShaders.StrokeFragment));
            }

            ResetViewport();
            GL.Enable(EnableCap.DepthTest);
            GL.DepthFunc(DepthFunction.Lequal);
            GL.DepthMask(true);
            GL.Enable(EnableCap.Blend);
            // colors blend with alpha; the alpha channel accumulates coverage (a + d(1 - a)), so a transparent layer
            // over an opaque pixel leaves it opaque. With SrcAlpha for alpha too, read-back pixels (exports, tests)
            // came out partly transparent and looked washed out once composited on white
            GL.BlendFuncSeparate(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha, BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);
            GL.Disable(EnableCap.CullFace);
            // desktop-only switches (on ES they are always on, or do not exist and would raise GL errors)
            bool desktop = Profile == GlProfile.Core33;
            if (desktop)
            {
                GL.Enable(EnableCap.ProgramPointSize);
                GL.Enable(EnableCap.Multisample);
            }
            if (SmoothLines && desktop)
            {
                GL.Enable(EnableCap.LineSmooth);
                GL.Hint(HintTarget.LineSmoothHint, HintMode.Nicest);
            }
            else
            {
                GL.Disable(EnableCap.LineSmooth);
            }
        }

        /// <inheritdoc/>
        public void Clear(Color background)
        {
            FlushStrokes();
            Vector4 bg = background.ToVector4();
            GL.ClearColor(bg.X, bg.Y, bg.Z, bg.W);
            GL.DepthMask(true);
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        }

        /// <summary>
        /// Z-order of what is drawn next: going up a z-order clears the depth buffer, so the new layer is drawn over
        /// everything drawn so far, whatever its depth (see <see cref="IRenderBackend.ZOrder"/>).
        /// </summary>
        public int ZOrder
        {
            get { return zOrder; }
            set
            {
                if (value > zOrder)
                {
                    FlushStrokes();
                    GL.DepthMask(true);
                    GL.Clear(ClearBufferMask.DepthBufferBit);
                }
                zOrder = value;
            }
        }

        private int zOrder;

        /// <inheritdoc/>
        public void EndFrame()
        {
            FlushStrokes();
            GL.BindVertexArray(0);
            GL.UseProgram(0);
        }

        /// <inheritdoc/>
        public void SetViewport(int x, int y, int width, int height)
        {
            FlushStrokes();
            // GL viewports start at the bottom-left corner
            GL.Viewport(Device(x), Device((int)size.Height - y - height), Device(width), Device(height));
            viewportWidth = width;
            viewportHeight = height;
        }

        /// <inheritdoc/>
        public void ResetViewport()
        {
            FlushStrokes();
            GL.Viewport(0, 0, Device((int)size.Width), Device((int)size.Height));
            viewportWidth = (int)size.Width;
            viewportHeight = (int)size.Height;
        }

        /// <inheritdoc/>
        public void Draw(MeshData mesh, PrimitiveKind kind, Matrix4x4 toClip, DrawStyle style)
        {
            GlFrameProfile profile = GlFrameProfile.Current;
            if (profile == null) { DrawCore(mesh, kind, toClip, style); return; }
            long start = GlFrameProfile.Now();
            DrawCore(mesh, kind, toClip, style);
            profile.Backend += GlFrameProfile.Since(start);
        }

        private void DrawCore(MeshData mesh, PrimitiveKind kind, Matrix4x4 toClip, DrawStyle style)
        {
            if (mesh == null || mesh.IsEmpty) return;
            if (ScreenSpaceStrokes && kind != PrimitiveKind.Triangles)
            {
                DrawStrokes(mesh, kind, toClip, style);
                return;
            }
            FlushStrokes();
            GlMesh gl = GetCompiled(mesh);
            if (!gl.HasColors && !style.Color.HasValue) return; // nothing to color it with

            ApplyDepth(style.Depth);
            if (style.PushBack)
            {
                GL.Enable(EnableCap.PolygonOffsetFill);
                GL.PolygonOffset(PushBackFactor, PushBackFactor);
            }

            var s = meshShader;
            s.Use();
            s.Set("uMvp", toClip);
            s.Set("uPointSize", style.PointSize * PixelScale);
            s.Set("uNormalMatrix", style.NormalMatrix);
            s.Set("uNormalScale", style.NormalScale);
            s.Set("uUseVertexColor", style.Color.HasValue ? 0 : 1);
            s.Set("uColor", style.Color.HasValue ? style.Color.Value.ToVector4() : Vector4.One);
            bool points = kind == PrimitiveKind.Points;
            s.Set("uPointShape", points ? GlShaders.MarkerCode(style.PointShape) : 0);
            s.Set("uPointStroke", points && style.PointSize > 0 ? MathUtil.Clamp(style.PointLineWidth / style.PointSize, 0.02f, 0.5f) : 0f);
            s.Set("uLit", style.Lit && gl.HasNormals ? 1 : 0);
            s.Set("uLightDir", style.LightDirection);
            s.Set("uViewDir", style.ViewDirection);
            s.Set("uAmbient", style.Ambient);
            s.Set("uOpacity", style.Opacity);

            if (kind == PrimitiveKind.Lines || kind == PrimitiveKind.LineStrip) GL.LineWidth(style.LineWidth * PixelScale);
            if (kind == PrimitiveKind.Triangles && style.Depth == DepthMode.ReadOnly && SortTransparentTriangles
                && mesh.ElementCount / 3 <= MaxSortedTriangles)
            {
                GlFrameProfile profile = GlFrameProfile.Current;
                long start = profile == null ? 0 : GlFrameProfile.Now();
                uint[] order = SortBackToFront(mesh, toClip);
                if (profile != null) profile.Sort += GlFrameProfile.Since(start);
                gl.DrawWithIndices(PrimitiveType.Triangles, order);
            }
            else
                gl.Draw(ToGl(kind));
            GL.LineWidth(1f);

            GL.Disable(EnableCap.PolygonOffsetFill);
            ApplyDepth(DepthMode.Normal);
        }

        private void DrawStrokes(MeshData mesh, PrimitiveKind kind, Matrix4x4 toClip, DrawStyle style)
        {
            bool points = kind == PrimitiveKind.Points;
            var cache = points ? pointQuads : lineQuads;
            GlStrokeMesh quads;
            if (!cache.TryGetValue(mesh, out quads)) { quads = new GlStrokeMesh(); cache[mesh] = quads; }
            if (quads.UploadedVersion != mesh.Version)
            {
                // the same mesh object can come back with new vertices in one frame (the scratch mesh of axis lines,
                // tick marks and legend boxes): draw what the pending batch holds of it before it is overwritten.
                // Otherwise the earlier strokes were lost and the new ones drawn twice, once with the earlier
                // transform, as stray short lines (or, matched with last frame's batch, last frame's ticks).
                if (strokes.Contains(quads)) FlushStrokes();
                long start = GlFrameProfile.Now();
                quads.Upload(mesh, kind);
                UploadCount++;
                CountUpload(start);
            }
            quads.LastUsedFrame = frame;
            if (!quads.HasColors && !style.Color.HasValue) return;

            Vector2 viewport = new Vector2(Math.Max(1, viewportWidth), Math.Max(1, viewportHeight));
            Vector4 look = StrokeStyle(points, style);
            if (quads.Vertices != null && BatchStrokes)
            {
                if (!strokes.Fits(quads, toClip, viewport, style.Depth)) FlushStrokes();
                strokes.Add(quads, toClip, viewport, style.Depth, look, style.Color);
                return;
            }
            FlushStrokes();
            ShaderProgram s = UseStrokeShader(toClip, viewport, style.Depth);
            s.Set("uUseVertexColor", style.Color.HasValue ? 0 : 1);
            s.Set("uColor", style.Color.HasValue ? style.Color.Value.ToVector4() : Vector4.One);
            GL.VertexAttrib4(5, look.X, look.Y, look.Z, look.W);   // the mesh's buffer has no style
            DrawPasses(s, style.Depth, quads.Draw);
        }

        // aStyle of the stroke shader: width or size, -1 (line) or the marker shape, marker stroke, opacity
        private static Vector4 StrokeStyle(bool points, DrawStyle style)
        {
            if (!points) return new Vector4(Math.Max(0.1f, style.LineWidth), -1, 0, style.Opacity);
            return new Vector4(style.PointSize, GlShaders.MarkerCode(style.PointShape),
                style.PointSize > 0 ? MathUtil.Clamp(style.PointLineWidth / style.PointSize, 0.02f, 0.5f) : 0f, style.Opacity);
        }

        private ShaderProgram UseStrokeShader(Matrix4x4 toClip, Vector2 viewport, DepthMode depth)
        {
            ApplyDepth(depth);
            ShaderProgram s = strokeShader;
            s.Use();
            s.Set("uMvp", toClip);
            s.Set("uViewport", viewport);
            return s;
        }

        // depth-tested strokes: first the solid cores, which write depth, then the anti-aliased fringes, which do not
        private static void DrawPasses(ShaderProgram s, DepthMode depth, Action draw)
        {
            if (depth == DepthMode.Normal)
            {
                s.Set("uPass", 1);
                draw();
                GL.DepthMask(false);
                s.Set("uPass", 2);
                draw();
            }
            else
            {
                s.Set("uPass", 0);
                draw();
            }
            ApplyDepth(DepthMode.Normal);
        }

        /// <summary>
        /// Gather the lines and markers of small meshes into batches, a few draw calls for many plottables (default
        /// true). False: every mesh is drawn on its own, as before.
        /// </summary>
        public bool BatchStrokes { get; set; } = true;

        /// <summary>Number of stroke batches whose vertices were uploaded again (content changed), since creation.</summary>
        public int BatchUploadCount { get; private set; }

        // draws the batched strokes, before anything that must come after them
        private void FlushStrokes()
        {
            if (!strokes.HasPending) return;
            long start = GlFrameProfile.Now();
            int indexCount;
            bool uploaded;
            DepthMode depth = strokes.Depth;
            ShaderProgram s = UseStrokeShader(strokes.ToClip, strokes.Viewport, depth);
            int vao = strokes.Take(out indexCount, out uploaded);
            if (uploaded) { BatchUploadCount++; CountUpload(start); }
            s.Set("uUseVertexColor", 1);
            DrawPasses(s, depth, () =>
            {
                GL.BindVertexArray(vao);
                GL.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedInt, IntPtr.Zero);
                GL.BindVertexArray(0);
            });
        }

        /// <inheritdoc/>
        public void DrawText(string text, Pixel anchor, float fontSizePx, Color color, Alignment alignment)
        {
            GlFrameProfile profile = GlFrameProfile.Current;
            if (profile == null) { DrawTextCore(text, anchor, fontSizePx, color, alignment); return; }
            long start = GlFrameProfile.Now();
            DrawTextCore(text, anchor, fontSizePx, color, alignment);
            profile.Backend += GlFrameProfile.Since(start);
        }

        private void DrawTextCore(string text, Pixel anchor, float fontSizePx, Color color, Alignment alignment)
        {
            FlushStrokes();
            GL.Disable(EnableCap.DepthTest);
            TextLayout.DrawLines(text, anchor, fontSizePx, alignment, labels.Measure,
                (line, lineAnchor, lineAlignment) => labels.DrawText(textShader, size, line, lineAnchor, fontSizePx, color, lineAlignment));
            GL.Enable(EnableCap.DepthTest);
        }

        /// <inheritdoc/>
        public void DrawTextInFrame(string text, TextFrame frame, Color color, Alignment alignment, DepthMode depth)
        {
            GlFrameProfile profile = GlFrameProfile.Current;
            if (profile == null) { DrawTextInFrameCore(text, frame, color, alignment, depth); return; }
            long start = GlFrameProfile.Now();
            DrawTextInFrameCore(text, frame, color, alignment, depth);
            profile.Backend += GlFrameProfile.Since(start);
        }

        private void DrawTextInFrameCore(string text, TextFrame frame, Color color, Alignment alignment, DepthMode depth)
        {
            FlushStrokes();
            if (depth == DepthMode.Disabled) GL.Disable(EnableCap.DepthTest);
            else GL.Enable(EnableCap.DepthTest);
            GL.DepthMask(false); // text never hides what is drawn after it
            TextLayout.DrawLines(text, frame, alignment, labels.Measure,
                (line, lineFrame, lineAlignment) => labels.DrawTextInFrame(textShader, size, line, lineFrame, color, lineAlignment));
            GL.Enable(EnableCap.DepthTest);
            GL.DepthMask(true);
        }

        /// <inheritdoc/>
        public PixelSize MeasureText(string text, float fontSizePx)
        {
            return TextLayout.Measure(text, fontSizePx, labels.Measure);
        }

        private GlMesh GetCompiled(MeshData mesh)
        {
            GlMesh gl;
            if (!meshes.TryGetValue(mesh, out gl))
            {
                gl = new GlMesh();
                meshes[mesh] = gl;
            }
            if (gl.UploadedVersion != mesh.Version)
            {
                long start = GlFrameProfile.Now();
                gl.Upload(mesh);
                UploadCount++;
                CountUpload(start);
            }
            gl.LastUsedFrame = frame;
            return gl;
        }

        private static void CountUpload(long start)
        {
            GlFrameProfile profile = GlFrameProfile.Current;
            if (profile == null) return;
            profile.MeshUpload += GlFrameProfile.Since(start);
            profile.MeshUploads++;
        }

        /// <summary>Triangle indices ordered from farthest to nearest for the given transform.</summary>
        private static uint[] SortBackToFront(MeshData mesh, Matrix4x4 toClip)
        {
            int n = mesh.VertexCount;
            var depth = new float[n];
            for (int v = 0; v < n; v++)
            {
                Vector4 clip = MathUtil.Transform(new Vector4(mesh.GetPosition(v), 1f), toClip);
                depth[v] = clip.W > 1e-6f ? clip.Z / clip.W : float.MaxValue;
            }

            int triangles = mesh.ElementCount / 3;
            var keys = new float[triangles];
            var order = new int[triangles];
            for (int t = 0; t < triangles; t++)
            {
                int a = mesh.GetIndex(t * 3), b = mesh.GetIndex(t * 3 + 1), c = mesh.GetIndex(t * 3 + 2);
                keys[t] = -(depth[a] + depth[b] + depth[c]); // negative: descending depth = far first
                order[t] = t;
            }
            Array.Sort(keys, order);

            var sorted = new uint[triangles * 3];
            for (int t = 0; t < triangles; t++)
            {
                int src = order[t] * 3;
                sorted[t * 3] = (uint)mesh.GetIndex(src);
                sorted[t * 3 + 1] = (uint)mesh.GetIndex(src + 1);
                sorted[t * 3 + 2] = (uint)mesh.GetIndex(src + 2);
            }
            return sorted;
        }

        private void EvictStaleMeshes()
        {
            var stale = meshes
                .Where(kv => kv.Key.IsReleased || frame - kv.Value.LastUsedFrame > EvictAfterFrames)
                .Select(kv => kv.Key)
                .ToList();
            foreach (var key in stale)
            {
                meshes[key].Dispose();
                meshes.Remove(key);
            }
            foreach (var cache in new[] { lineQuads, pointQuads })
            {
                var old = cache.Where(kv => kv.Key.IsReleased || frame - kv.Value.LastUsedFrame > EvictAfterFrames).Select(kv => kv.Key).ToList();
                foreach (var key in old) { cache[key].Dispose(); cache.Remove(key); }
            }
        }

        private static void ApplyDepth(DepthMode mode)
        {
            switch (mode)
            {
                case DepthMode.Disabled:
                    GL.Disable(EnableCap.DepthTest);
                    GL.DepthMask(false);
                    break;
                case DepthMode.ReadOnly:
                    GL.Enable(EnableCap.DepthTest);
                    GL.DepthMask(false);
                    break;
                default:
                    GL.Enable(EnableCap.DepthTest);
                    GL.DepthMask(true);
                    break;
            }
        }

        private static PrimitiveType ToGl(PrimitiveKind kind)
        {
            switch (kind)
            {
                case PrimitiveKind.Points: return PrimitiveType.Points;
                case PrimitiveKind.Lines: return PrimitiveType.Lines;
                case PrimitiveKind.LineStrip: return PrimitiveType.LineStrip;
                default: return PrimitiveType.Triangles;
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            foreach (var m in meshes.Values) m.Dispose();
            meshes.Clear();
            foreach (var m in lineQuads.Values.Concat(pointQuads.Values)) m.Dispose();
            lineQuads.Clear();
            pointQuads.Clear();
            if (strokeShader != null) strokeShader.Dispose();
            strokeShader = null;
            strokes.Dispose();
            labels.Dispose();
            if (meshShader != null) meshShader.Dispose();
            if (textShader != null) textShader.Dispose();
            meshShader = textShader = null;
        }
    }
}
