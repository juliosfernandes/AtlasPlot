using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;
using PixelSize = ScottPlot.PixelSize;
using Alignment = ScottPlot.Alignment;
using MarkerShape = ScottPlot.MarkerShape;

namespace AtlasPlot.Plot3D.Rendering.Software
{
    /// <summary>What a 2D primitive is.</summary>
    internal enum Primitive2DKind
    {
        /// <summary>A filled triangle.</summary>
        Triangle,

        /// <summary>A line segment.</summary>
        Line,

        /// <summary>A marker.</summary>
        Point,

        /// <summary>A text.</summary>
        Text,
    }

    /// <summary>A projected, shaded primitive in pixel space, ready to be painted by a 2D engine.</summary>
    internal sealed class Primitive2D
    {
        /// <summary>What the primitive is.</summary>
        public Primitive2DKind Kind;
        /// <summary>The corners (a line uses P0 and P1, a point P0), in pixels.</summary>
        public Pixel P0, P1, P2;

        /// <summary>Final RGBA (0..1) after lighting and opacity (flat color: average of the vertices).</summary>
        public Vector4 Color;

        /// <summary>Per-vertex colors of a triangle (after lighting), for smooth (Gouraud) shading.</summary>
        public Vector4 C0, C1, C2;

        /// <summary>True when the triangle's vertex colors differ and should be interpolated.</summary>
        public bool Smooth;

        /// <summary>Line width or marker diameter, in screen pixels.</summary>
        public float Size;

        /// <summary>Marker shape (points only).</summary>
        public MarkerShape Shape;

        /// <summary>Marker stroke width in screen pixels (open shapes, cross, eks).</summary>
        public float StrokeWidth;

        /// <summary>The text of a text primitive.</summary>
        public string Text;
        /// <summary>Text size, in pixels.</summary>
        public float FontSize;
        /// <summary>Which point of the text is at P0.</summary>
        public Alignment Alignment;

        /// <summary>Text drawn in an affine frame (<see cref="TextFrame"/>) instead of upright at <see cref="P0"/>.</summary>
        public bool InFrame;
        /// <summary>For text drawn in a frame (labels on planes): the frame.</summary>
        public TextFrame Frame;

        /// <summary>Normalized device depth (larger = farther). Only meaningful in layer 0.</summary>
        public double Depth;

        /// <summary>
        /// Per-vertex normalized device depth of a scene triangle, without the push-back bias (front/back tests between
        /// meshes use the true geometry; the bias only keeps a mesh's own lines above its faces).
        /// </summary>
        public float Z0, Z1, Z2;

        /// <summary>Which deferred mesh a scene triangle came from (-1: none); ordering is refined between meshes.</summary>
        public int MeshId = -1;

        /// <summary>Z0..Z2 are set (scene triangles and line segments; a segment repeats its end point as P2/Z2).</summary>
        public bool HasVertexDepth;

        /// <summary>-1 = background (call order), 0 = depth-sorted scene, 1 = overlay (call order), 2 = text (call order).</summary>
        public int Layer;
        /// <summary>For the scene layer: the plottable's z-order. Lower z-orders are painted first, whatever their depth.</summary>
        public int ZOrder;
        /// <summary>Call order, to keep it within a layer.</summary>
        public long Order;

        /// <summary>Back to the state of a new primitive (the backend reuses them from frame to frame).</summary>
        internal void Reset()
        {
            Kind = default(Primitive2DKind);
            P0 = P1 = P2 = default(Pixel);
            Color = C0 = C1 = C2 = default(Vector4);
            Smooth = false;
            Size = 0;
            Shape = default(MarkerShape);
            StrokeWidth = 0;
            Text = null;
            FontSize = 0;
            Alignment = default(Alignment);
            InFrame = false;
            Frame = default(TextFrame);
            Depth = 0;
            Z0 = Z1 = Z2 = 0;
            MeshId = -1;
            HasVertexDepth = false;
            Layer = 0;
            ZOrder = 0;
            Order = 0;
        }
    }

    /// <summary>
    /// Base for 2D engines (SVG, Skia...): projects meshes on the CPU, applies the same lighting as the GPU
    /// shader and collects <see cref="Primitive2D"/>s. <see cref="GetSortedPrimitives"/> returns them in
    /// painter's-algorithm order (far to near, then overlays and text), which replaces the depth buffer.
    /// </summary>
    internal abstract class SoftwareBackendBase : IRenderBackend
    {
        private readonly List<Primitive2D> items = new List<Primitive2D>();
        // primitives reused from frame to frame: a scene of 15000 triangles otherwise allocates megabytes per frame,
        // which the garbage collector of WebAssembly pays for dearly
        private readonly List<Primitive2D> pool = new List<Primitive2D>();
        private int pooled;

        /// <summary>A primitive in its initial state, from the pool when one is free (primitives live until the next frame).</summary>
        private Primitive2D Rent()
        {
            Primitive2D p;
            if (pooled < pool.Count) { p = pool[pooled]; p.Reset(); }
            else { p = new Primitive2D(); pool.Add(p); }
            pooled++;
            return p;
        }
        private int vpX, vpY, vpW, vpH;
        private long order;
        private int emitZOrder;   // z-order of the primitives being added

        /// <inheritdoc/>
        public int ZOrder { get; set; }

        /// <inheritdoc/>
        public abstract string Name { get; }
        /// <inheritdoc/>
        public bool IsInteractive { get { return false; } }

        /// <summary>The frame size, in pixels.</summary>
        public PixelSize CanvasSize { get; private set; }

        /// <summary>
        /// Interpolate colors inside triangles (Gouraud shading: lighting computed per vertex with the vertex normal),
        /// like the GPU does. When false each triangle gets one flat color.
        /// </summary>
        public bool SmoothShading { get; set; } = true;

        /// <summary>Triangles whose vertex colors differ by less than this (per channel, 0..1) are drawn flat.</summary>
        public float SmoothThreshold { get; set; } = 1.5f / 255f;
        /// <summary>The color the frame was cleared with.</summary>
        public Color Background { get; private set; } = Colors.White;

        /// <summary>
        /// Depth bias for <see cref="DrawStyle.PushBack"/> geometry, as a fraction of the mesh's depth range, so lines
        /// lying on a surface (wireframe, markers) are painted after the triangles they rest on.
        /// </summary>
        public double PushBackFraction { get; set; } = 0.05;

        /// <summary>Minimum absolute depth bias for <see cref="DrawStyle.PushBack"/> geometry.</summary>
        public double PushBackMinimum { get; set; } = 1e-5;

        /// <inheritdoc/>
        public virtual void BeginFrame(PixelSize size)
        {
            CanvasSize = size;
            items.Clear();
            pending.Clear();
            pooled = 0;   // last frame's primitives are free again
            edgesAttached = false;
            meshesInFrame = 0;
            order = 0;
            ZOrder = 0;
            ResetViewport();
        }

        /// <inheritdoc/>
        public virtual void Clear(Color background)
        {
            Background = background;
            items.Clear();
        }

        /// <inheritdoc/>
        public virtual void EndFrame() { }

        /// <inheritdoc/>
        public void SetViewport(int x, int y, int width, int height)
        {
            vpX = x; vpY = y; vpW = width; vpH = height;
        }

        /// <inheritdoc/>
        public void ResetViewport()
        {
            SetViewport(0, 0, (int)CanvasSize.Width, (int)CanvasSize.Height);
        }

        /// <inheritdoc/>
        public void Draw(MeshData mesh, PrimitiveKind kind, Matrix4x4 toClip, DrawStyle style)
        {
            if (mesh == null || mesh.IsEmpty) return;
            if (!mesh.HasColors && !style.Color.HasValue) return;

            int layer = style.Background ? -1 : (style.Depth == DepthMode.Disabled ? 1 : 0);
            if (kind == PrimitiveKind.Triangles && layer == 0 && ResolveIntersections)
            {
                // scene triangles wait for the end of the frame: crossings with other meshes are split first
                pending.Add(new PendingMesh { Mesh = mesh, ToClip = toClip, Style = style, Layer = layer, ZOrder = ZOrder });
                return;
            }
            emitZOrder = ZOrder;
            Emit(mesh, kind, toClip, style, layer, null, null, -1);
        }

        private void Emit(MeshData mesh, PrimitiveKind kind, Matrix4x4 toClip, DrawStyle style, int layer,
                          MeshTriangles triangles, Dictionary<int, List<Plane3>> cuts, int meshId)
        {

            int n = mesh.VertexCount;
            var pixels = new Pixel[n];
            var depths = new double[n];
            var visible = new bool[n];
            for (int v = 0; v < n; v++)
            {
                Vector4 clip = MathUtil.Transform(new Vector4(mesh.GetPosition(v), 1f), toClip);
                if (!(clip.W > 1e-6f)) continue;   // behind the camera, or NaN
                float nx = clip.X / clip.W, ny = clip.Y / clip.W;
                pixels[v] = new Pixel(vpX + (nx + 1f) * 0.5f * vpW, vpY + (1f - ny) * 0.5f * vpH);
                depths[v] = clip.Z / clip.W;
                visible[v] = true;
            }

            double bias = 0;
            if (style.PushBack)
            {
                double minDepth = double.MaxValue, maxDepth = double.MinValue;
                for (int v = 0; v < n; v++)
                {
                    if (!visible[v]) continue;
                    minDepth = System.Math.Min(minDepth, depths[v]);
                    maxDepth = System.Math.Max(maxDepth, depths[v]);
                }
                bias = maxDepth > minDepth ? System.Math.Max(PushBackMinimum, (maxDepth - minDepth) * PushBackFraction) : PushBackMinimum;
            }
            int count = mesh.ElementCount;

            switch (kind)
            {
                case PrimitiveKind.Triangles:
                    for (int e = 0; e + 2 < count; e += 3)
                    {
                        int a = mesh.GetIndex(e), b = mesh.GetIndex(e + 1), c = mesh.GetIndex(e + 2);
                        if (!visible[a] || !visible[b] || !visible[c]) continue;
                        // shade each vertex with its own color and normal (Gouraud), flat color = average
                        Vector4 c0 = style.Shade(VertexColor(mesh, a), VertexNormal(mesh, a));
                        Vector4 c1 = style.Shade(VertexColor(mesh, b), VertexNormal(mesh, b));
                        Vector4 c2 = style.Shade(VertexColor(mesh, c), VertexNormal(mesh, c));
                        Vector4 color = (c0 + c1 + c2) / 3f;
                        if (color.W <= 0) continue;

                        List<Plane3> planes;
                        if (cuts != null && cuts.TryGetValue(e, out planes))
                        {
                            EmitPieces(mesh, triangles, e, a, b, c, c0, c1, c2, planes, toClip, bias, layer,
                                       mesh.TrianglesPerPart > 0 ? meshId + e / 3 / mesh.TrianglesPerPart : meshId);
                            continue;
                        }
                        Primitive2D q = Rent();
                        q.Kind = Primitive2DKind.Triangle;
                        q.P0 = pixels[a];
                        q.P1 = pixels[b];
                        q.P2 = pixels[c];
                        q.Color = color;
                        q.C0 = c0;
                        q.C1 = c1;
                        q.C2 = c2;
                        q.Smooth = SmoothShading && (MaxDifference(c0, c1) > SmoothThreshold || MaxDifference(c0, c2) > SmoothThreshold);
                        q.Depth = (depths[a] + depths[b] + depths[c]) / 3 + bias;
                        q.Z0 = (float)depths[a];
                        q.Z1 = (float)depths[b];
                        q.Z2 = (float)depths[c];
                        q.MeshId = mesh.TrianglesPerPart > 0 && meshId >= 0 ? meshId + e / 3 / mesh.TrianglesPerPart : meshId;
                        q.HasVertexDepth = true;
                        q.Layer = layer;
                        Add(q);
                    }
                    break;

                case PrimitiveKind.Lines:
                case PrimitiveKind.LineStrip:
                    bool strip = kind == PrimitiveKind.LineStrip;
                    for (int e = strip ? 1 : 0; strip ? e < count : e + 1 < count; e += strip ? 1 : 2)
                    {
                        int a = mesh.GetIndex(strip ? e - 1 : e), b = mesh.GetIndex(strip ? e : e + 1);
                        if (!visible[a] || !visible[b]) continue;
                        Vector4 color = style.Shade((VertexColor(mesh, a) + VertexColor(mesh, b)) / 2f, Vector3.UnitZ);
                        if (color.W <= 0) continue;
                        Primitive2D q = Rent();
                        q.Kind = Primitive2DKind.Line;
                        q.P0 = pixels[a];
                        q.P1 = pixels[b];
                        q.P2 = pixels[b];
                        q.Color = color;
                        q.Size = style.LineWidth;
                        q.Depth = (depths[a] + depths[b]) / 2 + bias;
                        q.Z0 = (float)depths[a];
                        q.Z1 = (float)depths[b];
                        q.Z2 = (float)depths[b];
                        q.HasVertexDepth = true;
                        q.Layer = layer;
                        Add(q);
                    }
                    break;

                case PrimitiveKind.Points:
                    if (style.PointShape == MarkerShape.None || style.PointSize <= 0) break;
                    for (int e = 0; e < count; e++)
                    {
                        int a = mesh.GetIndex(e);
                        if (!visible[a]) continue;
                        Vector4 color = style.Shade(VertexColor(mesh, a), Vector3.UnitZ);
                        if (color.W <= 0) continue;
                        Primitive2D q = Rent();
                        q.Kind = Primitive2DKind.Point;
                        q.P0 = pixels[a];
                        q.Color = color;
                        q.Size = style.PointSize;
                        q.Shape = style.PointShape;
                        q.StrokeWidth = style.PointLineWidth;
                        q.Depth = depths[a] + bias;
                        q.Layer = layer;
                        Add(q);
                    }
                    break;
            }
        }

        /// <summary>Emits the pieces of a triangle split by the planes of the triangles that cross it.</summary>
        private void EmitPieces(MeshData mesh, MeshTriangles triangles, int element, int a, int b, int c,
                                Vector4 c0, Vector4 c1, Vector4 c2, List<Plane3> planes, Matrix4x4 toClip, double bias, int layer, int meshId)
        {
            int t = triangles.FindTriangle(element);
            if (t < 0) return;
            List<List<Vector3d>> pieces = TriangleSplitter.Split(triangles, t, planes);
            Vector3d q0 = triangles.Positions[a], q1 = triangles.Positions[b], q2 = triangles.Positions[c];
            foreach (var piece in pieces)
            {
                int n = piece.Count;
                var px = new Pixel[n];
                var depth = new double[n];
                var col = new Vector4[n];
                bool ok = true;
                for (int k = 0; k < n; k++)
                {
                    Vector3d w = piece[k];
                    Vector3d p = TriangleSplitter.ToPosition(w, q0, q1, q2);
                    Vector4 clip = MathUtil.Transform(new Vector4((float)p.X, (float)p.Y, (float)p.Z, 1f), toClip);
                    if (clip.W <= 1e-6f) { ok = false; break; }
                    float nx = clip.X / clip.W, ny = clip.Y / clip.W;
                    px[k] = new Pixel(vpX + (nx + 1f) * 0.5f * vpW, vpY + (1f - ny) * 0.5f * vpH);
                    depth[k] = clip.Z / clip.W;
                    col[k] = c0 * (float)w.X + c1 * (float)w.Y + c2 * (float)w.Z;
                }
                if (!ok) continue;
                for (int k = 1; k + 1 < n; k++)
                {
                    Vector4 color = (col[0] + col[k] + col[k + 1]) / 3f;
                    if (color.W <= 0) continue;
                    Primitive2D q = Rent();
                    q.Kind = Primitive2DKind.Triangle;
                    q.P0 = px[0];
                    q.P1 = px[k];
                    q.P2 = px[k + 1];
                    q.Color = color;
                    q.C0 = col[0];
                    q.C1 = col[k];
                    q.C2 = col[k + 1];
                    q.Smooth = SmoothShading && (MaxDifference(col[0], col[k]) > SmoothThreshold || MaxDifference(col[0], col[k + 1]) > SmoothThreshold);
                    q.Depth = (depth[0] + depth[k] + depth[k + 1]) / 3 + bias;
                    q.Z0 = (float)depth[0];
                    q.Z1 = (float)depth[k];
                    q.Z2 = (float)depth[k + 1];
                    q.MeshId = meshId;
                    q.HasVertexDepth = true;
                    q.Layer = layer;
                    Add(q);
                    LastIntersectionStats.EmittedPieces++;
                }
            }
        }

        #region Intersections between meshes (exact crossings in SVG, PDF and Skia)

        private sealed class PendingMesh
        {
            public MeshData Mesh;
            public Matrix4x4 ToClip;
            public DrawStyle Style;
            public int Layer;
            public int ZOrder;
            public MeshTriangles Triangles;
            public Dictionary<int, List<Plane3>> Cuts;
        }

        private sealed class PairResult
        {
            public readonly List<int> TrianglesA = new List<int>(), TrianglesB = new List<int>();
        }

        private struct PairKey : System.IEquatable<PairKey>
        {
            public MeshTriangles A, B;
            public bool Equals(PairKey o) { return ReferenceEquals(A, o.A) && ReferenceEquals(B, o.B); }
            public override bool Equals(object obj) { return obj is PairKey && Equals((PairKey)obj); }
            public override int GetHashCode()
            {
                return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(A) * 397 ^ System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(B);
            }
        }

        private readonly List<PendingMesh> pending = new List<PendingMesh>();
        private int meshesInFrame;
        private readonly Dictionary<MeshData, MeshTriangles> triangleCache = new Dictionary<MeshData, MeshTriangles>();
        private readonly Dictionary<PairKey, PairResult> pairCache = new Dictionary<PairKey, PairResult>();

        /// <summary>
        /// Splits scene triangles where meshes drawn with the same transform cross each other, so crossings are exact
        /// in the painter's algorithm (as with the GPU's depth buffer). Results depend only on the data: they are
        /// cached by mesh version and reused while the camera moves.
        /// </summary>
        public bool ResolveIntersections { get; set; } = true;

        /// <summary>What the last frame spent on intersections.</summary>
        internal IntersectionStats LastIntersectionStats { get; private set; } = new IntersectionStats();

        private void FlushPending()
        {
            if (pending.Count == 0) return;
            var stats = new IntersectionStats();
            LastIntersectionStats = stats;
            var watch = System.Diagnostics.Stopwatch.StartNew();

            var usedMeshes = new HashSet<MeshData>();
            foreach (var p in pending)
            {
                MeshTriangles tri;
                if (!triangleCache.TryGetValue(p.Mesh, out tri) || tri.Version != p.Mesh.Version)
                {
                    tri = new MeshTriangles(p.Mesh);
                    triangleCache[p.Mesh] = tri;
                    stats.BuiltMeshes++;
                }
                p.Triangles = tri;
                usedMeshes.Add(p.Mesh);
                stats.Triangles += tri.Count;
            }

            var usedPairs = new HashSet<PairKey>();
            for (int i = 0; i < pending.Count; i++)
                for (int j = i + 1; j < pending.Count; j++)
                {
                    PendingMesh pi = pending[i], pj = pending[j];
                    // meshes of different z-orders never mix in the paint order: their crossings do not matter
                    if (ReferenceEquals(pi.Mesh, pj.Mesh) || pi.ToClip != pj.ToClip || pi.ZOrder != pj.ZOrder) continue;
                    var key = new PairKey { A = pi.Triangles, B = pj.Triangles };
                    PairResult result;
                    if (!pairCache.TryGetValue(key, out result))
                    {
                        result = new PairResult();
                        int tested = 0;
                        MeshTriangles.FindCrossings(pi.Triangles, pj.Triangles, result.TrianglesA, result.TrianglesB, ref tested);
                        pairCache[key] = result;
                        stats.ComputedPairs++;
                        stats.TestedTrianglePairs += tested;
                    }
                    usedPairs.Add(key);
                    stats.Crossings += result.TrianglesA.Count;
                    AddCuts(pi, result.TrianglesA, pj.Triangles, result.TrianglesB);
                    AddCuts(pj, result.TrianglesB, pi.Triangles, result.TrianglesA);
                }

            // forget caches of meshes and pairs no longer drawn
            foreach (var m in new List<MeshData>(triangleCache.Keys)) if (!usedMeshes.Contains(m)) triangleCache.Remove(m);
            foreach (var k in new List<PairKey>(pairCache.Keys)) if (!usedPairs.Contains(k)) pairCache.Remove(k);
            stats.SearchMilliseconds = watch.Elapsed.TotalMilliseconds;

            int id = 0;
            for (int i = 0; i < pending.Count; i++)
            {
                var p = pending[i];
                if (p.Cuts != null) stats.SplitTriangles += p.Cuts.Count;
                emitZOrder = p.ZOrder;
                Emit(p.Mesh, PrimitiveKind.Triangles, p.ToClip, p.Style, p.Layer, p.Triangles, p.Cuts, id);
                id += p.Mesh.TrianglesPerPart > 0 ? p.Mesh.ElementCount / 3 / p.Mesh.TrianglesPerPart + 1 : 1;
            }
            meshesInFrame = id;
            stats.TotalMilliseconds = watch.Elapsed.TotalMilliseconds;
            pending.Clear();
        }

        private static void AddCuts(PendingMesh target, List<int> targetTriangles, MeshTriangles other, List<int> otherTriangles)
        {
            if (targetTriangles.Count == 0) return;
            if (target.Cuts == null) target.Cuts = new Dictionary<int, List<Plane3>>();
            for (int k = 0; k < targetTriangles.Count; k++)
            {
                int element = target.Triangles.SourceIndex[targetTriangles[k]];
                List<Plane3> planes;
                if (!target.Cuts.TryGetValue(element, out planes)) target.Cuts[element] = planes = new List<Plane3>();
                planes.Add(other.Planes[otherTriangles[k]]);
            }
        }

        #endregion

        /// <inheritdoc/>
        public void DrawText(string text, Pixel anchor, float fontSizePx, Color color, Alignment alignment)
        {
            if (string.IsNullOrEmpty(text) || float.IsNaN(anchor.X) || float.IsNaN(anchor.Y)) return;
            TextLayout.DrawLines(text, anchor, fontSizePx, alignment, MeasureLine,
                (line, lineAnchor, lineAlignment) => AddText(line, lineAnchor, fontSizePx, color, lineAlignment));
        }

        private void AddText(string text, Pixel anchor, float fontSizePx, Color color, Alignment alignment)
        {
            Primitive2D q = Rent();
            q.Kind = Primitive2DKind.Text;
            q.P0 = anchor;
            q.Color = color.ToVector4();
            q.Text = text;
            q.FontSize = fontSizePx;
            q.Alignment = alignment;
            q.Layer = 2;
            Add(q);
        }

        /// <inheritdoc/>
        public void DrawTextInFrame(string text, TextFrame frame, Color color, Alignment alignment, DepthMode depth)
        {
            if (string.IsNullOrEmpty(text) || float.IsNaN(frame.Origin.X) || float.IsNaN(frame.Origin.Y)) return;
            TextLayout.DrawLines(text, frame, alignment, MeasureLine,
                (line, lineFrame, lineAlignment) => AddTextInFrame(line, lineFrame, color, lineAlignment, depth));
        }

        private void AddTextInFrame(string text, TextFrame frame, Color color, Alignment alignment, DepthMode depth)
        {
            Primitive2D q = Rent();
            q.Kind = Primitive2DKind.Text;
            q.P0 = frame.Origin;
            q.Color = color.ToVector4();
            q.Text = text;
            q.FontSize = 1f;
            q.Alignment = alignment;
            q.InFrame = true;
            q.Frame = frame;
            q.Depth = frame.Depth;
            q.Layer = depth == DepthMode.Disabled ? 2 : 0;   // depth-sorted with the scene unless drawn on top
            Add(q);
        }

        /// <summary>Box of the text; text with line breaks is measured as a block (see <see cref="TextLayout"/>).</summary>
        public PixelSize MeasureText(string text, float fontSizePx)
        {
            return TextLayout.Measure(text, fontSizePx, MeasureLine);
        }

        /// <summary>Box of one line of text, as this backend draws it.</summary>
        protected virtual PixelSize MeasureLine(string text, float fontSizePx)
        {
            return TextMeasurer.Measure(text, fontSizePx);
        }

        /// <summary>Primitives in paint order: background, scene far→near (one z-order after another), overlays, text.</summary>
        internal IEnumerable<Primitive2D> GetSortedPrimitives()
        {
            FlushPending();
            AttachEdgesToFaces();
            // the lists are kept from frame to frame (no allocation); the result is valid until the next call
            sorted.Clear();
            sorted.AddRange(items);
            if (!ResolveIntersections || meshesInFrame < 2)
            {
                sorted.Sort(PaintOrder.Instance);
                return sorted;
            }

            // background and overlays in call order, the scene one z-order after another (each in call order here)
            sorted.Sort(CallOrder.Instance);
            var result = paintList;
            result.Clear();
            int count = sorted.Count, k = 0;
            while (k < count && sorted[k].Layer < 0) result.Add(sorted[k++]);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (k < count && sorted[k].Layer == 0)
            {
                int zOrder = sorted[k].ZOrder;
                sceneList.Clear();
                while (k < count && sorted[k].Layer == 0 && sorted[k].ZOrder == zOrder) sceneList.Add(sorted[k++]);
                SceneOrder.Sort(sceneList, vpH, LastIntersectionStats, sortScratch, result);
            }
            LastIntersectionStats.OrderMilliseconds = watch.Elapsed.TotalMilliseconds;
            while (k < count) result.Add(sorted[k++]);
            return result;
        }

        private readonly List<Primitive2D> sorted = new List<Primitive2D>(), sceneList = new List<Primitive2D>(), paintList = new List<Primitive2D>();

        /// <summary>Layer, z-order, far to near in the scene, call order.</summary>
        private sealed class PaintOrder : IComparer<Primitive2D>
        {
            public static readonly PaintOrder Instance = new PaintOrder();
            public int Compare(Primitive2D a, Primitive2D b)
            {
                if (a.Layer != b.Layer) return a.Layer.CompareTo(b.Layer);
                if (a.ZOrder != b.ZOrder) return a.ZOrder.CompareTo(b.ZOrder);
                if (a.Layer == 0)
                {
                    int byDepth = b.Depth.CompareTo(a.Depth);
                    if (byDepth != 0) return byDepth;
                }
                return a.Order.CompareTo(b.Order);
            }
        }

        /// <summary>Layer, z-order, call order.</summary>
        private sealed class CallOrder : IComparer<Primitive2D>
        {
            public static readonly CallOrder Instance = new CallOrder();
            public int Compare(Primitive2D a, Primitive2D b)
            {
                if (a.Layer != b.Layer) return a.Layer.CompareTo(b.Layer);
                if (a.ZOrder != b.ZOrder) return a.ZOrder.CompareTo(b.ZOrder);
                return a.Order.CompareTo(b.Order);
            }
        }

        /// <summary>
        /// A mesh edge (a line lying on the border of scene triangles) is painted right after the nearest triangle that
        /// contains it, instead of relying only on the push-back bias of the faces. The bias is a fraction of the whole
        /// mesh's depth range, which can exceed the local thickness of a thin feature (the tip of a peak seen up close):
        /// edges of the back side then showed through the front faces. Edges are matched by their screen end points
        /// (the same vertices project to the same pixels).
        /// </summary>
        private readonly SceneOrder.Scratch sortScratch = new SceneOrder.Scratch();
        private readonly Dictionary<EdgeKey, double> nearestFace = new Dictionary<EdgeKey, double>();

        private void AttachEdgesToFaces()
        {
            if (edgesAttached) return;
            edgesAttached = true;
            bool lines = false;
            foreach (var p in items) if (p.Layer == 0 && p.Kind == Primitive2DKind.Line) { lines = true; break; }
            if (!lines) return;
            nearestFace.Clear();   // kept between frames: its tables are reused
            foreach (var p in items)
            {
                if (p.Layer != 0 || p.Kind != Primitive2DKind.Triangle) continue;
                AddFaceEdge(nearestFace, p.P0, p.P1, p.Depth);
                AddFaceEdge(nearestFace, p.P1, p.P2, p.Depth);
                AddFaceEdge(nearestFace, p.P2, p.P0, p.Depth);
            }
            if (nearestFace.Count == 0) return;
            foreach (var p in items)
            {
                if (p.Layer != 0 || p.Kind != Primitive2DKind.Line) continue;
                double depth;
                if (nearestFace.TryGetValue(new EdgeKey(p.P0, p.P1), out depth)) p.Depth = depth - 1e-9;
            }
        }

        private bool edgesAttached;

        private static void AddFaceEdge(Dictionary<EdgeKey, double> map, Pixel a, Pixel b, double depth)
        {
            var key = new EdgeKey(a, b);
            double current;
            if (!map.TryGetValue(key, out current) || depth < current) map[key] = depth;
        }

        /// <summary>Unordered pair of screen points, quantized to 1/64 pixel.</summary>
        private struct EdgeKey : System.IEquatable<EdgeKey>
        {
            private readonly int x0, y0, x1, y1;

            public EdgeKey(Pixel a, Pixel b)
            {
                int ax = Q(a.X), ay = Q(a.Y), bx = Q(b.X), by = Q(b.Y);
                bool swap = ax > bx || (ax == bx && ay > by);
                x0 = swap ? bx : ax; y0 = swap ? by : ay; x1 = swap ? ax : bx; y1 = swap ? ay : by;
            }

            private static int Q(float v) { return float.IsNaN(v) ? int.MinValue : (int)System.Math.Round(v * 64.0); }

            public bool Equals(EdgeKey o) { return x0 == o.x0 && y0 == o.y0 && x1 == o.x1 && y1 == o.y1; }
            public override bool Equals(object obj) { return obj is EdgeKey && Equals((EdgeKey)obj); }
            public override int GetHashCode() { unchecked { return ((x0 * 397 ^ y0) * 397 ^ x1) * 397 ^ y1; } }
        }

        /// <summary>Number of primitives of the frame.</summary>
        public int PrimitiveCount { get { FlushPending(); return items.Count; } }

        private void Add(Primitive2D p)
        {
            p.Order = order++;
            p.ZOrder = p.Layer == 0 ? emitZOrder : 0;
            items.Add(p);
        }

        private static float MaxDifference(Vector4 a, Vector4 b)
        {
            return System.Math.Max(System.Math.Max(System.Math.Abs(a.X - b.X), System.Math.Abs(a.Y - b.Y)),
                                   System.Math.Max(System.Math.Abs(a.Z - b.Z), System.Math.Abs(a.W - b.W)));
        }

        private static Vector4 VertexColor(MeshData mesh, int v) { return mesh.HasColors ? mesh.GetColor(v) : Vector4.One; }
        private static Vector3 VertexNormal(MeshData mesh, int v) { return mesh.HasNormals ? mesh.GetNormal(v) : Vector3.UnitZ; }

        /// <inheritdoc/>
        public virtual void Dispose() { items.Clear(); }
    }
}
